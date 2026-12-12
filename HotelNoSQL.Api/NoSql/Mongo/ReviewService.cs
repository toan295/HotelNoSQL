using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Domain.Enums;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.NoSql.Mongo;

public interface IReviewService
{
    Task<ReviewDto> CreateAsync(CreateReviewRequest request, CurrentUser user);
    Task<ReviewPageDto> ListByRoomTypeAsync(string maLoai, int? minRating, string? sort, int page, int pageSize);
    Task<ReviewAdminPageDto> ListAdminAsync(string? status, string? roomTypeId, int? minRating, int? maxRating, string? q, string? sort, int page, int pageSize);
    Task<ReviewStatsDto> StatsAsync(string maLoai);
    Task<List<RoomTypeRatingDto>> OverviewAsync();
    Task<ReviewDto> UpdateAsync(string id, UpdateReviewRequest request, CurrentUser user);
    Task<ReviewDto> SetStatusAsync(string id, ReviewStatusRequest request, CurrentUser user);
    Task DeleteAsync(string id, CurrentUser user);
    Task<List<ReviewDto>> MineAsync(CurrentUser user);
}

public class ReviewService : IReviewService
{
    private readonly HotelNoSQLDbContext _context;
    private readonly IReviewRepository _repo;
    private readonly MongoExecutor _mongo;
    private readonly TimeProvider _clock;

    public ReviewService(HotelNoSQLDbContext context, IReviewRepository repo, MongoExecutor mongo, TimeProvider? clock = null)
    {
        _context = context;
        _repo = repo;
        _mongo = mongo;
        _clock = clock ?? TimeProvider.System;
    }

    private static ApiException Loi(int code, string ma, string msg, string? field = null) => new(code, ma, msg, field);

    private static void KiemTraNoiDung(int? rating, ReviewCriteria? c, string? comment)
    {
        if (!ReviewRules.HopLeSao(rating, true))
            throw Loi(400, "RATING_KHONG_HOP_LE", "Điểm đánh giá phải từ 1 đến 5 sao.", "rating");
        if (c is not null && !(ReviewRules.HopLeSao(c.Cleanliness, false) && ReviewRules.HopLeSao(c.Location, false)
                               && ReviewRules.HopLeSao(c.Service, false) && ReviewRules.HopLeSao(c.Value, false)))
            throw Loi(400, "TIEU_CHI_KHONG_HOP_LE", "Điểm từng tiêu chí phải từ 1 đến 5 sao.", "criteria");
        if (comment is not null && comment.Trim().Length > ReviewRules.DoDaiComment)
            throw Loi(400, "NHAN_XET_QUA_DAI", $"Nhận xét tối đa {ReviewRules.DoDaiComment} ký tự.", "comment");
    }

    private static ReviewDto ToDto(ReviewDoc d) => new()
    {
        Id = d.Id!, BookingRoomId = d.BookingRoomId, RoomTypeId = d.RoomTypeId, GuestName = d.GuestName, Rating = d.Rating,
        Criteria = d.Criteria, Comment = d.Comment, Status = d.Status, CreatedAt = d.CreatedAt, UpdatedAt = d.UpdatedAt, StatusReason = d.StatusReason
    };

    private static string MaKhachCuaToi(CurrentUser user)
        => user.LaKhachHang && !string.IsNullOrEmpty(user.MaKhach)
            ? user.MaKhach
            : throw Loi(403, "KHONG_CO_QUYEN_TRUY_CAP", "Chỉ khách hàng đã đăng nhập mới dùng được chức năng này.");

    public async Task<ReviewDto> CreateAsync(CreateReviewRequest request, CurrentUser user)
    {
        var maKhach = MaKhachCuaToi(user);
        KiemTraNoiDung(request.Rating, request.Criteria, request.Comment);

        // Kiểm tra nghiệp vụ trên SQL Server (nguồn chính).
        var phieu = await _context.PhieuDatPhongs.AsNoTracking()
            .Include(x => x.ChiTietPhieuDats).ThenInclude(c => c.Phong)
            .FirstOrDefaultAsync(x => x.MaPhieuDat == request.MaPhieuDat)
            ?? throw Loi(404, "KHONG_TIM_THAY_DAT_PHONG", "Không tìm thấy phiếu đặt phòng.");
        if (phieu.MaKhach != maKhach)
            throw Loi(403, "KHONG_CO_QUYEN_TRUY_CAP", "Phiếu đặt phòng này không thuộc về bạn.");
        if (phieu.TrangThai != TrangThaiPhieuDat.DA_TRA_PHONG)
            throw Loi(409, "CHUA_TRA_PHONG", "Chỉ đánh giá được sau khi đã trả phòng.");
        var chiTiet = phieu.ChiTietPhieuDats.FirstOrDefault(x => x.MaPhong == request.MaPhong)
            ?? throw Loi(400, "PHONG_KHONG_THUOC_PHIEU", "Phòng này không nằm trong phiếu đặt phòng.", "maPhong");
        var khach = await _context.Khachs.AsNoTracking().FirstAsync(x => x.MaKhach == maKhach);

        var doc = new ReviewDoc
        {
            BookingRoomId = ReviewRules.BookingRoomId(request.MaPhieuDat, request.MaPhong),
            RoomTypeId = chiTiet.Phong.MaLoai,
            GuestId = maKhach,
            GuestName = khach.HoTen,
            Rating = request.Rating!.Value,
            Criteria = request.Criteria,
            Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim(),
            Status = "visible",
            CreatedAt = _clock.GetUtcNow().UtcDateTime
        };
        try
        {
            await _mongo.RunAsync(() => _repo.InsertAsync(doc));
        }
        catch (DuplicateKeyException)
        {
            throw Loi(409, "DANH_GIA_DA_TON_TAI", "Bạn đã đánh giá lượt ở này rồi. Hãy sửa đánh giá cũ thay vì tạo mới.");
        }
        return ToDto(doc);
    }

    public async Task<ReviewPageDto> ListByRoomTypeAsync(string maLoai, int? minRating, string? sort, int page, int pageSize)
    {
        await KiemTraLoaiPhongAsync(maLoai);
        if (minRating is < 1 or > 5) throw Loi(400, "RATING_KHONG_HOP_LE", "minRating phải từ 1 đến 5.", "minRating");
        var (p, ps) = Paging.Normalize(page, pageSize);
        var (items, total) = await _mongo.RunAsync(() => _repo.ListVisibleAsync(new ReviewListQuery(maLoai, minRating, sort ?? "newest", p, ps)));
        return new ReviewPageDto { Items = items.Select(ToDto).ToList(), Total = total, Page = p, PageSize = ps };
    }

    public async Task<ReviewAdminPageDto> ListAdminAsync(string? status, string? roomTypeId, int? minRating, int? maxRating, string? q, string? sort, int page, int pageSize)
    {
        if (!string.IsNullOrWhiteSpace(status) && status is not ("visible" or "hidden"))
            throw Loi(400, "TRANG_THAI_DANH_GIA_KHONG_HOP_LE", "status chỉ nhận 'visible' hoặc 'hidden'.", "status");
        if (minRating is < 1 or > 5) throw Loi(400, "RATING_KHONG_HOP_LE", "minRating phải từ 1 đến 5.", "minRating");
        if (maxRating is < 1 or > 5) throw Loi(400, "RATING_KHONG_HOP_LE", "maxRating phải từ 1 đến 5.", "maxRating");
        var (p, ps) = Paging.Normalize(page, pageSize, 20, 100);
        var query = new ReviewAdminQuery(string.IsNullOrWhiteSpace(status) ? null : status, string.IsNullOrWhiteSpace(roomTypeId) ? null : roomTypeId.Trim(),
            minRating, maxRating, q, sort ?? "newest", p, ps);
        var (items, total) = await _mongo.RunAsync(() => _repo.ListAdminAsync(query));
        return new ReviewAdminPageDto
        {
            Items = items.Select(d => new ReviewAdminDto
            {
                Id = d.Id!, BookingRoomId = d.BookingRoomId, RoomTypeId = d.RoomTypeId, GuestName = d.GuestName, Rating = d.Rating,
                Criteria = d.Criteria, Comment = d.Comment, Status = d.Status, CreatedAt = d.CreatedAt, UpdatedAt = d.UpdatedAt, StatusReason = d.StatusReason,
                GuestId = d.GuestId, StatusChangedBy = d.StatusChangedBy, StatusChangedAt = d.StatusChangedAt, IsSeed = d.IsSeed
            }).ToList(),
            Total = total, Page = p, PageSize = ps
        };
    }

    public async Task<ReviewStatsDto> StatsAsync(string maLoai)
    {
        await KiemTraLoaiPhongAsync(maLoai);
        var r = await _mongo.RunAsync(() => _repo.StatsAsync(maLoai));
        return new ReviewStatsDto
        {
            RoomTypeId = maLoai, AverageRating = r.AverageRating, TotalReviews = r.TotalReviews,
            Histogram = r.Histogram.ToDictionary(x => x.Key.ToString(), x => x.Value), Criteria = r.Criteria
        };
    }

    public async Task<List<RoomTypeRatingDto>> OverviewAsync()
    {
        var rows = await _mongo.RunAsync(() => _repo.OverviewAsync());
        var ten = await _context.LoaiPhongs.AsNoTracking().ToDictionaryAsync(x => x.MaLoai, x => x.TenLoai);
        return rows.Select(r => new RoomTypeRatingDto { RoomTypeId = r.RoomTypeId, TenLoai = ten.GetValueOrDefault(r.RoomTypeId, ""), AverageRating = r.AverageRating, TotalReviews = r.TotalReviews }).ToList();
    }

    private async Task<ReviewDoc> LayAsync(string id)
        => await _mongo.RunAsync(() => _repo.GetByIdAsync(id)) ?? throw Loi(404, "KHONG_TIM_THAY_DANH_GIA", "Không tìm thấy đánh giá.");

    public async Task<ReviewDto> UpdateAsync(string id, UpdateReviewRequest request, CurrentUser user)
    {
        var maKhach = MaKhachCuaToi(user);
        var doc = await LayAsync(id);
        if (doc.GuestId != maKhach) throw Loi(403, "KHONG_CO_QUYEN_TRUY_CAP", "Bạn chỉ được sửa đánh giá của chính mình.");
        var bayGio = _clock.GetUtcNow().UtcDateTime;
        if (!ReviewRules.CoTheSua(doc.CreatedAt, bayGio))
            throw Loi(409, "HET_HAN_SUA_DANH_GIA", $"Chỉ được sửa đánh giá trong {ReviewRules.SoNgayDuocSua} ngày kể từ lúc tạo.");

        KiemTraNoiDung(request.Rating, request.Criteria ?? doc.Criteria, request.Comment);
        doc.Rating = request.Rating!.Value;
        if (request.Criteria is not null) doc.Criteria = request.Criteria;
        doc.Comment = string.IsNullOrWhiteSpace(request.Comment) ? null : request.Comment.Trim();
        doc.UpdatedAt = bayGio;
        await _mongo.RunAsync(() => _repo.ReplaceAsync(doc));
        return ToDto(doc);
    }

    public async Task<ReviewDto> SetStatusAsync(string id, ReviewStatusRequest request, CurrentUser user)
    {
        if (request.Status is not ("visible" or "hidden"))
            throw Loi(400, "TRANG_THAI_DANH_GIA_KHONG_HOP_LE", "status chỉ nhận 'visible' hoặc 'hidden'.", "status");
        if (request.Status == "hidden" && string.IsNullOrWhiteSpace(request.LyDo))
            throw Loi(400, "THIEU_LY_DO", "Cần nhập lý do khi ẩn đánh giá.", "lyDo");
        var doc = await LayAsync(id);
        doc.Status = request.Status;
        doc.StatusReason = request.LyDo?.Trim();
        doc.StatusChangedBy = user.TenDN;
        doc.StatusChangedAt = _clock.GetUtcNow().UtcDateTime;
        await _mongo.RunAsync(() => _repo.ReplaceAsync(doc));
        return ToDto(doc);
    }

    public async Task DeleteAsync(string id, CurrentUser user)
    {
        var doc = await LayAsync(id);
        // Khách chỉ xóa của mình; nhân viên đã được kiểm quyền ở controller.
        if (user.LaKhachHang && doc.GuestId != user.MaKhach)
            throw Loi(403, "KHONG_CO_QUYEN_TRUY_CAP", "Bạn chỉ được xóa đánh giá của chính mình.");
        await _mongo.RunAsync(() => _repo.DeleteAsync(id));
    }

    public async Task<List<ReviewDto>> MineAsync(CurrentUser user)
    {
        var maKhach = MaKhachCuaToi(user);
        return (await _mongo.RunAsync(() => _repo.ListByGuestAsync(maKhach))).Select(ToDto).ToList();
    }

    private async Task KiemTraLoaiPhongAsync(string maLoai)
    {
        if (!await _context.LoaiPhongs.AnyAsync(x => x.MaLoai == maLoai))
            throw Loi(404, "KHONG_TIM_THAY_LOAI_PHONG", "Không tìm thấy loại phòng.");
    }
}
