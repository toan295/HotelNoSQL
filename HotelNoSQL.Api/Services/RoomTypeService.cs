using HotelNoSQL.Api.Auditing;
using HotelNoSQL.Api.DTOs.RoomTypes;
using System.Text.Json;
using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.NoSql;
using HotelNoSQL.Api.NoSql.Cassandra;
using HotelNoSQL.Domain;
using HotelNoSQL.Domain.Enums;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HotelNoSQL.Api.Services;

public partial class RoomTypeService : IRoomTypeService
{
    private readonly HotelNoSQLDbContext _context;
    private readonly IAuditTrail _audit;
    private readonly IPermissionService _permissions;

    private readonly IHotelRedis _redis;
    private readonly RedisOptions _redisOptions;
    private readonly AvailabilityCacheInfo _cacheInfo;
    private readonly IHotelLog _log;

    public RoomTypeService(HotelNoSQLDbContext context, IAuditTrail audit, IPermissionService permissions,
        IHotelRedis? redis = null, IOptions<RedisOptions>? redisOptions = null, AvailabilityCacheInfo? cacheInfo = null, IHotelLog? log = null)
    {
        _context = context;
        _audit = audit;
        _permissions = permissions;
        _redis = redis ?? NullHotelRedis.Instance;
        _redisOptions = redisOptions?.Value ?? new RedisOptions();
        _cacheInfo = cacheInfo ?? new AvailabilityCacheInfo();
        _log = log ?? NullHotelLog.Instance;
    }

    public async Task<List<RoomTypeDto>> GetAllAsync()
    {
        return await _context.LoaiPhongs
            .OrderBy(x => x.MaLoai)
            .Select(x => ToDto(x))
            .ToListAsync();
    }

    public async Task<RoomTypeDto> GetByIdAsync(string maLoai)
    {
        var loaiPhong = await TimLoaiPhongAsync(maLoai);
        return ToDto(loaiPhong);
    }

    public async Task<RoomTypeDto> CreateAsync(RoomTypeRequest request)
    {
        await ChuanHoaVaKiemTraAsync(request, null);
        await using var transaction = await _context.Database.BeginTransactionAsync();
        var maLoai = await MaCodeGenerator.GenerateNextAsync(_context, _context.LoaiPhongs.Select(x => x.MaLoai), "LP", 2);

        var loaiPhong = new LoaiPhong
        {
            MaLoai = maLoai,
            TenLoai = request.TenLoai,
            SoNguoiTieuChuan = request.SoNguoiTieuChuan,
            DonGia = request.DonGia,
            PhuThu = request.PhuThu,
            DienTich = request.DienTich,
            LoaiGiuong = request.LoaiGiuong,
            TienNghi = request.TienNghi,
            MoTa = request.MoTa
        };

        _context.LoaiPhongs.Add(loaiPhong);
        _audit.Ghi("TAO_LOAI_PHONG", maLoai, $"ten={request.TenLoai}; sucChua={request.SoNguoiTieuChuan}; donGia={Math.Round(request.DonGia, 0)}; phuThu={Math.Round(request.PhuThu, 0)}; dienTich={request.DienTich}; giuong={request.LoaiGiuong}");

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "XUNG_DOT_DU_LIEU", "Có xung đột dữ liệu khi tạo loại phòng, vui lòng thử lại.");
        }

        await transaction.CommitAsync();
        return ToDto(loaiPhong);
    }

    public async Task<RoomTypeDto> UpdateAsync(string maLoai, RoomTypeRequest request)
    {
        var loaiPhong = await TimLoaiPhongAsync(maLoai);
        await ChuanHoaVaKiemTraAsync(request, maLoai);

        if (request.DonGia != loaiPhong.DonGia)
        {
                _audit.Ghi("DOI_GIA_LOAI_PHONG", maLoai, $"donGia={Math.Round(loaiPhong.DonGia, 0)} -> {Math.Round(request.DonGia, 0)}");
        }

        var thayDoi = new List<string>();
        void So(string ten, string? a, string? b) { if (!string.Equals(a ?? "", b ?? "", StringComparison.Ordinal)) thayDoi.Add($"{ten}: {(string.IsNullOrEmpty(a) ? "(trống)" : a)} -> {(string.IsNullOrEmpty(b) ? "(trống)" : b)}"); }
        So("ten", loaiPhong.TenLoai, request.TenLoai);
        So("sucChua", loaiPhong.SoNguoiTieuChuan.ToString(), request.SoNguoiTieuChuan.ToString());
        So("donGia", Math.Round(loaiPhong.DonGia, 0).ToString(), Math.Round(request.DonGia, 0).ToString());
        So("phuThu", Math.Round(loaiPhong.PhuThu, 0).ToString(), Math.Round(request.PhuThu, 0).ToString());
        So("dienTich", loaiPhong.DienTich?.ToString(), request.DienTich?.ToString());
        So("giuong", loaiPhong.LoaiGiuong, request.LoaiGiuong);
        So("tienNghi", loaiPhong.TienNghi, request.TienNghi);
        So("moTa", loaiPhong.MoTa, request.MoTa);
        if (thayDoi.Count > 0) _audit.Ghi("SUA_LOAI_PHONG", maLoai, string.Join("; ", thayDoi));

        loaiPhong.TenLoai = request.TenLoai;
        loaiPhong.SoNguoiTieuChuan = request.SoNguoiTieuChuan;
        loaiPhong.DonGia = request.DonGia;
        loaiPhong.PhuThu = request.PhuThu;
        loaiPhong.DienTich = request.DienTich;
        loaiPhong.LoaiGiuong = request.LoaiGiuong;
        loaiPhong.TienNghi = request.TienNghi;
        loaiPhong.MoTa = request.MoTa;

        await _context.SaveChangesAsync();
        return ToDto(loaiPhong);
    }

    public async Task DeleteAsync(string maLoai)
    {
        var loaiPhong = await TimLoaiPhongAsync(maLoai);
        var (duoc, lyDo) = await CoTheXoaLoaiAsync(maLoai);
        if (!duoc)
            throw new ApiException(StatusCodes.Status409Conflict, "LOAI_PHONG_DANG_DUOC_SU_DUNG", lyDo!);
        _audit.Ghi("XOA_LOAI_PHONG", maLoai, $"ten={loaiPhong.TenLoai}; donGia={Math.Round(loaiPhong.DonGia, 0)}");
        _context.LoaiPhongs.Remove(loaiPhong);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "LOAI_PHONG_DANG_DUOC_SU_DUNG", "Không thể xóa loại phòng vì vẫn còn phòng thuộc loại này.");
        }
    }

    public async Task<List<RoomTypeAvailabilityDto>> GetAvailabilityAsync(DateOnly checkin, DateOnly checkout, int guests)
    {
        if (checkout <= checkin)
            throw new ApiException(StatusCodes.Status400BadRequest, "KHOANG_NGAY_KHONG_HOP_LE", "Ngày trả phải sau ngày nhận.");
        if (guests < 1)
            throw new ApiException(StatusCodes.Status400BadRequest, "SO_KHACH_KHONG_HOP_LE", "Số khách phải từ 1 trở lên.", "guests");
        if (checkin < DateOnly.FromDateTime(DateTime.Now))
            throw new ApiException(StatusCodes.Status400BadRequest, "NGAY_NHAN_TRONG_QUA", "Ngày nhận phòng không được ở quá khứ.", "checkin");

        // Cache-aside: có trong Redis thì trả luôn, không thì truy vấn SQL rồi SET (TTL ngắn; bị xóa khi tồn phòng đổi).
        var cacheKey = $"{HotelRedis.AvailabilityPrefix}{checkin:yyyyMMdd}:{checkout:yyyyMMdd}:{guests}";
        var cached = await _redis.GetCacheAsync(cacheKey);
        if (cached is not null)
        {
            try
            {
                var hit = JsonSerializer.Deserialize<List<RoomTypeAvailabilityDto>>(cached);
                if (hit is not null) { _cacheInfo.Hit = true; GhiNhatKyTimKiem(checkin, checkout, guests, hit); return hit; }
            }
            catch (JsonException) { /* cache hỏng → coi như MISS */ }
        }
        _cacheInfo.Hit = false;
        var ketQua = await TinhTonPhongAsync(checkin, checkout, guests);
        await _redis.SetCacheAsync(cacheKey, JsonSerializer.Serialize(ketQua), TimeSpan.FromSeconds(Math.Max(1, _redisOptions.AvailabilityCacheSeconds)));
        GhiNhatKyTimKiem(checkin, checkout, guests, ketQua);
        return ketQua;
    }

    // Nhật ký tìm kiếm → Cassandra search_log_by_day (chỉ Enqueue, rẻ, không chặn; ghi cả khi trả từ cache Redis).
    private void GhiNhatKyTimKiem(DateOnly checkin, DateOnly checkout, int guests, List<RoomTypeAvailabilityDto> kq)
    {
        var bayGio = DateTimeOffset.Now;
        _log.EnqueueSearch(new SearchLogEvent(DateOnly.FromDateTime(bayGio.DateTime), bayGio, Guid.NewGuid(), null, checkin, checkout, guests, kq.Count(x => x.SoPhongTrong > 0)));
    }

    private async Task<List<RoomTypeAvailabilityDto>> TinhTonPhongAsync(DateOnly checkin, DateOnly checkout, int guests)
    {
        var maPhongKhongTrong = await RoomAvailability.GetOccupiedRoomIdsAsync(_context, checkin, checkout);

        var loaiPhongs = await _context.LoaiPhongs
            .Where(lp => lp.SoNguoiTieuChuan + CheckInService.NguoiThemToiDa >= guests)
            .Include(lp => lp.Phongs)
            .OrderBy(lp => lp.MaLoai)
            .ToListAsync();


        return loaiPhongs.Select(lp =>
        {
            var gia = GiaPhongCalculator.Tinh(lp, checkin, checkout);
            return new RoomTypeAvailabilityDto
            {
                MaLoai = lp.MaLoai,
                TenLoai = lp.TenLoai,
                SoNguoiTieuChuan = lp.SoNguoiTieuChuan,
                SucChuaToiDa = lp.SoNguoiTieuChuan + CheckInService.NguoiThemToiDa,
                DonGia = gia.DonGiaBinhQuan,
                DonGiaCoBan = lp.DonGia,
                SoDem = gia.TheoDem.Count,
                TongTienDuKien = gia.TongTien,
                PhuThu = lp.PhuThu,
                SoPhongTrong = lp.Phongs.Count(p => p.TinhTrang != TinhTrangPhong.OOO && !maPhongKhongTrong.Contains(p.MaPhong))
            };
        }).ToList();
    }

    private async Task<LoaiPhong> TimLoaiPhongAsync(string maLoai)
    {
        var loaiPhong = await _context.LoaiPhongs.FirstOrDefaultAsync(x => x.MaLoai == maLoai);
        if (loaiPhong is null)
            throw new ApiException(StatusCodes.Status404NotFound, "KHONG_TIM_THAY_LOAI_PHONG", "Không tìm thấy loại phòng.");
        return loaiPhong;
    }

    private static RoomTypeDto ToDto(LoaiPhong x) => new()
    {
        MaLoai = x.MaLoai,
        TenLoai = x.TenLoai,
        SoNguoiTieuChuan = x.SoNguoiTieuChuan,
        DonGia = x.DonGia,
        PhuThu = x.PhuThu,
        DienTich = x.DienTich,
        LoaiGiuong = x.LoaiGiuong,
        TienNghi = x.TienNghi,
        MoTa = x.MoTa
    };
}
