using System.Globalization;
using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.NoSql.Mongo;

// ===================== Hồ sơ loại phòng =====================
public interface IProfileService
{
    Task<ProfileDto> GetAsync(string maLoai);
    Task<ProfileDto> UpsertAsync(string maLoai, ProfileRequest request);
    Task<List<ProfileDto>> SearchAsync(string? amenity, string? view);
}

public class ProfileService : IProfileService
{
    private readonly HotelNoSQLDbContext _context;
    private readonly IProfileRepository _repo;
    private readonly MongoExecutor _mongo;
    private readonly TimeProvider _clock;

    public ProfileService(HotelNoSQLDbContext context, IProfileRepository repo, MongoExecutor mongo, TimeProvider? clock = null)
    {
        _context = context;
        _repo = repo;
        _mongo = mongo;
        _clock = clock ?? TimeProvider.System;
    }

    private static ProfileDto ToDto(RoomTypeProfileDoc d) => new()
    {
        RoomTypeId = d.RoomTypeId, Name = d.Name, Description = d.Description, Amenities = d.Amenities,
        Attributes = BsonJson.ToJsonObject(d.Attributes), Images = d.Images, Policies = BsonJson.ToJsonObject(d.Policies), UpdatedAt = d.UpdatedAt
    };

    public async Task<ProfileDto> GetAsync(string maLoai)
    {
        var d = await _mongo.RunAsync(() => _repo.GetAsync(maLoai))
            ?? throw new ApiException(404, "KHONG_TIM_THAY_HO_SO_LOAI_PHONG", $"Loại phòng {maLoai} chưa có hồ sơ mô tả chi tiết.");
        return ToDto(d);
    }

    public async Task<ProfileDto> UpsertAsync(string maLoai, ProfileRequest request)
    {
        if (!await _context.LoaiPhongs.AnyAsync(x => x.MaLoai == maLoai))
            throw new ApiException(404, "KHONG_TIM_THAY_LOAI_PHONG", "Không tìm thấy loại phòng.");
        if (string.IsNullOrWhiteSpace(request.Name))
            throw new ApiException(400, "THIEU_TEN", "Tên hồ sơ là bắt buộc.", "name");

        var doc = new RoomTypeProfileDoc
        {
            RoomTypeId = maLoai,
            Name = request.Name.Trim(),
            Description = request.Description ?? new ProfileDescription(),
            Amenities = (request.Amenities ?? new()).Select(x => x.Trim()).Where(x => x.Length > 0).Distinct().ToList(),
            Attributes = BsonJson.ToBson(request.Attributes),
            Images = request.Images ?? new(),
            Policies = BsonJson.ToBson(request.Policies),
            UpdatedAt = _clock.GetUtcNow().UtcDateTime
        };
        await _mongo.RunAsync(() => _repo.UpsertAsync(doc));
        return ToDto(doc);
    }

    public async Task<List<ProfileDto>> SearchAsync(string? amenity, string? view)
        => (await _mongo.RunAsync(() => _repo.SearchAsync(amenity, view))).Select(ToDto).ToList();
}

// ===================== FAQ =====================
public interface IFaqService
{
    Task<List<FaqDto>> SearchAsync(string? q);
    Task<FaqPageDto> ListAdminAsync(string? category, string? q, bool includeInactive, int page, int pageSize);
    Task<FaqDto> CreateAsync(FaqRequest request);
    Task<FaqDto> UpdateAsync(string id, FaqRequest request);
    Task DeleteAsync(string id);
    Task<FaqImportResultDto> ImportFromSqlAsync();
}

public class FaqService : IFaqService
{
    private readonly HotelNoSQLDbContext _context;
    private readonly IFaqRepository _repo;
    private readonly MongoExecutor _mongo;

    public FaqService(HotelNoSQLDbContext context, IFaqRepository repo, MongoExecutor mongo)
    {
        _context = context;
        _repo = repo;
        _mongo = mongo;
    }

    private static FaqDto ToDto(FaqDoc d) => new()
    {
        Id = d.Id!, Category = d.Category, Question = d.Question, Answer = d.Answer, Keywords = d.Keywords, IsActive = d.IsActive,
        Score = d.Score is { } s ? Math.Round(s, 3) : null
    };

    private static void Kiem(FaqRequest r)
    {
        if (string.IsNullOrWhiteSpace(r.Question)) throw new ApiException(400, "THIEU_CAU_HOI", "Câu hỏi là bắt buộc.", "question");
        if (string.IsNullOrWhiteSpace(r.Answer)) throw new ApiException(400, "THIEU_CAU_TRA_LOI", "Câu trả lời là bắt buộc.", "answer");
        if (r.Question.Length > 300) throw new ApiException(400, "CAU_HOI_QUA_DAI", "Câu hỏi tối đa 300 ký tự.", "question");
        if (r.Answer.Length > 3000) throw new ApiException(400, "CAU_TRA_LOI_QUA_DAI", "Câu trả lời tối đa 3000 ký tự.", "answer");
    }

    private static List<string> Tu(FaqRequest r) => (r.Keywords ?? new()).Select(x => x.Trim()).Where(x => x.Length > 0).Distinct().ToList();

    public async Task<List<FaqDto>> SearchAsync(string? q)
    {
        var ds = string.IsNullOrWhiteSpace(q)
            ? await _mongo.RunAsync(() => _repo.ListByCategoryAsync())
            : await _mongo.RunAsync(() => _repo.SearchTextAsync(q.Trim(), 10));
        return ds.Select(ToDto).ToList();
    }

    public async Task<FaqPageDto> ListAdminAsync(string? category, string? q, bool includeInactive, int page, int pageSize)
    {
        var (p, ps) = Paging.Normalize(page, pageSize, 20, 100);
        var (items, total) = await _mongo.RunAsync(() => _repo.ListAdminAsync(new FaqAdminQuery(category, q, includeInactive, p, ps)));
        return new FaqPageDto { Items = items.Select(ToDto).ToList(), Total = total, Page = p, PageSize = ps };
    }

    public async Task<FaqDto> CreateAsync(FaqRequest r)
    {
        Kiem(r);
        var d = new FaqDoc { Category = r.Category?.Trim() ?? "", Question = r.Question.Trim(), Answer = r.Answer.Trim(), Keywords = Tu(r), IsActive = r.IsActive ?? true };
        await _mongo.RunAsync(() => _repo.InsertAsync(d));
        return ToDto(d);
    }

    public async Task<FaqDto> UpdateAsync(string id, FaqRequest r)
    {
        Kiem(r);
        var d = await _mongo.RunAsync(() => _repo.GetByIdAsync(id)) ?? throw new ApiException(404, "KHONG_TIM_THAY_FAQ", "Không tìm thấy câu hỏi thường gặp.");
        d.Category = r.Category?.Trim() ?? d.Category;
        d.Question = r.Question.Trim();
        d.Answer = r.Answer.Trim();
        d.Keywords = Tu(r);
        d.IsActive = r.IsActive ?? d.IsActive;
        await _mongo.RunAsync(() => _repo.ReplaceAsync(d));
        return ToDto(d);
    }

    public async Task DeleteAsync(string id)
    {
        if (!await _mongo.RunAsync(() => _repo.DeleteAsync(id)))
            throw new ApiException(404, "KHONG_TIM_THAY_FAQ", "Không tìm thấy câu hỏi thường gặp.");
    }

    // SQL CauHoiThuongGaps: TuKhoa = "k1,k2,..." ; CauTraLoi = nội dung. Câu hỏi = từ khóa đầu tiên; bỏ qua câu đã có cùng question.
    public async Task<FaqImportResultDto> ImportFromSqlAsync()
    {
        var nguon = await _context.CauHoiThuongGaps.AsNoTracking().OrderBy(x => x.MaCauHoi).ToListAsync();
        var daCo = await _mongo.RunAsync(() => _repo.ExistingQuestionsAsync());
        var moi = new List<FaqDoc>();
        var boQua = 0;
        foreach (var c in nguon)
        {
            var tu = c.TuKhoa.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
            var cauHoi = tu.FirstOrDefault();
            if (cauHoi is null || !daCo.Add(cauHoi)) { boQua++; continue; }
            moi.Add(new FaqDoc { Category = "chatbot-sql", Question = cauHoi, Answer = c.CauTraLoi, Keywords = tu, IsActive = true });
        }
        await _mongo.RunAsync(() => _repo.InsertManyAsync(moi));
        return new FaqImportResultDto { Imported = moi.Count, Skipped = boQua };
    }
}

// ===================== Nhật ký ca =====================
public interface IShiftLogService
{
    Task<ShiftLogDto> CreateAsync(ShiftLogRequest request, CurrentUser user);
    Task<ShiftLogPageDto> ListAsync(string? from, string? to, string? shift, int page, int pageSize);
    Task<ShiftLogDto> GetAsync(string id);
    Task<ShiftLogDto> UpdateAsync(string id, ShiftLogRequest request);
    Task DeleteAsync(string id);
    Task<ShiftLogStats> StatsAsync(string? from, string? to);
}

public class ShiftLogService : IShiftLogService
{
    public static readonly string[] CacHopLe = ["SANG", "CHIEU", "DEM"];

    private readonly IShiftLogRepository _repo;
    private readonly MongoExecutor _mongo;
    private readonly TimeProvider _clock;

    public ShiftLogService(IShiftLogRepository repo, MongoExecutor mongo, TimeProvider? clock = null)
    {
        _repo = repo;
        _mongo = mongo;
        _clock = clock ?? TimeProvider.System;
    }

    private static string Ngay(string? s, string truong)
        => DateOnly.TryParseExact(s, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)
            ? d.ToString("yyyy-MM-dd")
            : throw new ApiException(400, "NGAY_KHONG_HOP_LE", $"{truong} phải có dạng yyyy-MM-dd.", truong);

    private static string? NgayTuyChon(string? s, string truong) => string.IsNullOrWhiteSpace(s) ? null : Ngay(s, truong);

    private static string KiemCa(string? shift)
        => shift?.ToUpperInvariant() is { } s && CacHopLe.Contains(s) ? s : throw new ApiException(400, "CA_KHONG_HOP_LE", "Ca chỉ nhận SANG, CHIEU hoặc DEM.", "shift");

    private static ShiftLogDto ToDto(ShiftLogDoc d) => new()
    {
        Id = d.Id!, Date = d.Date, Shift = d.Shift, AuthorUserName = d.AuthorUserName, Summary = d.Summary, Issues = d.Issues,
        HandoverNotes = d.HandoverNotes, CreatedAt = d.CreatedAt, UpdatedAt = d.UpdatedAt
    };

    private static void Do(ShiftLogDoc d, ShiftLogRequest r)
    {
        d.Date = Ngay(r.Date, "date");
        d.Shift = KiemCa(r.Shift);
        d.Summary = r.Summary?.Trim() ?? "";
        if (string.IsNullOrWhiteSpace(d.Summary)) throw new ApiException(400, "THIEU_TOM_TAT", "Tóm tắt ca là bắt buộc.", "summary");
        if (d.Summary.Length > 2000) throw new ApiException(400, "TOM_TAT_QUA_DAI", "Tóm tắt tối đa 2000 ký tự.", "summary");
        d.Issues = (r.Issues ?? new()).Where(x => !string.IsNullOrWhiteSpace(x.Description))
            .Select(x => new ShiftIssue { Room = x.Room?.Trim(), Description = x.Description.Trim(), Resolved = x.Resolved }).ToList();
        d.HandoverNotes = r.HandoverNotes?.Trim();
    }

    public async Task<ShiftLogDto> CreateAsync(ShiftLogRequest request, CurrentUser user)
    {
        var d = new ShiftLogDoc { AuthorUserName = user.TenDN, CreatedAt = _clock.GetUtcNow().UtcDateTime };
        Do(d, request);
        d.UpdatedAt = d.CreatedAt;
        await _mongo.RunAsync(() => _repo.InsertAsync(d));
        return ToDto(d);
    }

    public async Task<ShiftLogPageDto> ListAsync(string? from, string? to, string? shift, int page, int pageSize)
    {
        var (p, ps) = Paging.Normalize(page, pageSize);
        var ca = string.IsNullOrWhiteSpace(shift) ? null : KiemCa(shift);
        var (items, total) = await _mongo.RunAsync(() => _repo.ListAsync(new ShiftLogQuery(NgayTuyChon(from, "from"), NgayTuyChon(to, "to"), ca, p, ps)));
        return new ShiftLogPageDto { Items = items.Select(ToDto).ToList(), Total = total, Page = p, PageSize = ps };
    }

    private async Task<ShiftLogDoc> LayAsync(string id)
        => await _mongo.RunAsync(() => _repo.GetByIdAsync(id)) ?? throw new ApiException(404, "KHONG_TIM_THAY_NHAT_KY_CA", "Không tìm thấy nhật ký ca.");

    public async Task<ShiftLogDto> GetAsync(string id) => ToDto(await LayAsync(id));

    public async Task<ShiftLogDto> UpdateAsync(string id, ShiftLogRequest request)
    {
        var d = await LayAsync(id);
        Do(d, request);
        d.UpdatedAt = _clock.GetUtcNow().UtcDateTime;
        await _mongo.RunAsync(() => _repo.ReplaceAsync(d));
        return ToDto(d);
    }

    public async Task DeleteAsync(string id)
    {
        if (!await _mongo.RunAsync(() => _repo.DeleteAsync(id)))
            throw new ApiException(404, "KHONG_TIM_THAY_NHAT_KY_CA", "Không tìm thấy nhật ký ca.");
    }

    public Task<ShiftLogStats> StatsAsync(string? from, string? to)
        => _mongo.RunAsync(() => _repo.StatsAsync(NgayTuyChon(from, "from"), NgayTuyChon(to, "to")));
}
