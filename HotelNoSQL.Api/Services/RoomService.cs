using HotelNoSQL.Api.Auditing;
using HotelNoSQL.Api.DTOs.Rooms;
using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Domain;
using HotelNoSQL.Domain.Enums;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace HotelNoSQL.Api.Services;

public partial class RoomService : IRoomService
{
    private readonly HotelNoSQLDbContext _context;
    private readonly IAuditTrail _audit;
    private readonly IPermissionService _permissions;

    public RoomService(HotelNoSQLDbContext context, IAuditTrail audit, IPermissionService permissions)
    {
        _context = context;
        _audit = audit;
        _permissions = permissions;
    }

    public async Task<List<RoomDto>> GetAllAsync()
    {
        var dong = await _context.Phongs.AsNoTracking()
            .Include(x => x.LoaiPhong)
            .OrderBy(x => x.MaPhong)
            .Select(x => new
            {
                Phong = x,
                Cuoi = _context.LichSuTinhTrangPhongs.Where(h => h.MaPhong == x.MaPhong && h.DenTinhTrang == x.TinhTrang)
                    .OrderByDescending(h => h.ThoiGian).ThenByDescending(h => h.MaLichSu)
                    .Select(h => new { h.ThoiGian, h.LyDo }).FirstOrDefault()
            })
            .ToListAsync();

        var ketQua = dong.Select(x =>
        {
            var dto = ToDto(x.Phong);
            dto.TinhTrangTuLuc = x.Cuoi?.ThoiGian;
            dto.LyDoTinhTrang = x.Cuoi?.LyDo;
            return dto;
        }).ToList();
        await BoSungThongTinSoDoAsync(ketQua);
        return ketQua;
    }

    public async Task<RoomDto> CreateAsync(RoomRequest request)
    {
        request.TenPhong = ChuanHoaTenPhong(request.TenPhong);
        KiemTraTang(request.Tang);
        await KiemTraLoaiPhongTonTaiAsync(request.MaLoai);

        var maPhong = $"P{request.TenPhong}";
        if (await _context.Phongs.AnyAsync(x => x.MaPhong == maPhong || x.TenPhong == request.TenPhong))
            throw new ApiException(StatusCodes.Status409Conflict, "PHONG_DA_TON_TAI", "Phòng với tên này đã tồn tại.", nameof(request.TenPhong));

        var tinhTrang = ParseTinhTrang(request.TinhTrang ?? nameof(TinhTrangPhong.VC));
        if (tinhTrang is TinhTrangPhong.OC or TinhTrangPhong.OD)
            throw new ApiException(StatusCodes.Status422UnprocessableEntity, "INVALID_STATUS_TRANSITION",
                "Phòng mới tạo chưa có khách nên chỉ được ở trạng thái VC, VD, VI hoặc OOO.", "tinhTrang");

        if (tinhTrang == TinhTrangPhong.OOO)
        {
            KiemTraLyDoBaoTri(tinhTrang, request.GhiChu);
            _audit.LyDoTinhTrangPhong = request.GhiChu?.Trim();
        }

        var phong = new Phong
        {
            MaPhong = maPhong,
            TenPhong = request.TenPhong,
            Tang = request.Tang,
            MaLoai = request.MaLoai,
            TinhTrang = tinhTrang,
            NgayTao = DateTime.Now
        };

        _context.Phongs.Add(phong);
        _audit.Ghi("TAO_PHONG", maPhong, $"ten={phong.TenPhong}; tang={phong.Tang}; loai={phong.MaLoai}; tinhTrang={tinhTrang}");
        await _context.SaveChangesAsync();

        return await LayTheoMaAsync(maPhong);
    }

    public async Task<RoomDto> UpdateAsync(string maPhong, RoomRequest request, string? tenDN = null)
    {
        var phong = await TimPhongAsync(maPhong);
        request.TenPhong = ChuanHoaTenPhong(request.TenPhong);
        KiemTraTang(request.Tang);
        await KiemTraLoaiPhongTonTaiAsync(request.MaLoai);
        if (request.TenPhong != phong.TenPhong
            && await _context.Phongs.AnyAsync(x => x.MaPhong != maPhong && (x.TenPhong == request.TenPhong || x.MaPhong == $"P{request.TenPhong}")))
            throw new ApiException(StatusCodes.Status409Conflict, "PHONG_DA_TON_TAI", "Đã có phòng khác mang tên này.", nameof(request.TenPhong));
        if (request.MaLoai != phong.MaLoai)
        {
            var (duoc, lyDo) = CoTheDoiLoaiPhong(phong, (await LayPhatSinhAsync(new List<string> { maPhong }))[maPhong]);
            if (!duoc)
                throw new ApiException(StatusCodes.Status409Conflict, "PHONG_KHONG_DOI_LOAI_DUOC", lyDo!, "maLoai");
        }
        var thayDoi = new List<string>();
        if (request.TenPhong != phong.TenPhong) thayDoi.Add($"ten: {phong.TenPhong} -> {request.TenPhong}");
        if (request.Tang != phong.Tang) thayDoi.Add($"tang: {phong.Tang} -> {request.Tang}");
        if (request.MaLoai != phong.MaLoai) thayDoi.Add($"loai: {phong.MaLoai} -> {request.MaLoai}");
        if (thayDoi.Count > 0) _audit.Ghi("SUA_PHONG", maPhong, string.Join("; ", thayDoi));

        TinhTrangPhong? tinhTrangMoi = null;
        if (!string.IsNullOrEmpty(request.TinhTrang))
        {
            var yeuCau = ParseTinhTrang(request.TinhTrang);
            if (yeuCau != phong.TinhTrang)
                tinhTrangMoi = yeuCau;
        }
        if (tinhTrangMoi is not null)
        {
            await KiemTraChuyenTrangThaiAsync(phong, tinhTrangMoi.Value);
            await KiemTraQuyenKhoaMoAsync(phong.TinhTrang, tinhTrangMoi.Value, tenDN);
            KiemTraLyDoBaoTri(tinhTrangMoi.Value, request.GhiChu);
            _audit.LyDoTinhTrangPhong = request.GhiChu?.Trim();
            _audit.Ghi("DOI_TINH_TRANG_PHONG", maPhong, ChiTietDoiTinhTrang(phong.TinhTrang, tinhTrangMoi.Value, request.GhiChu));
        }

        phong.TenPhong = request.TenPhong;
        phong.Tang = request.Tang;
        phong.MaLoai = request.MaLoai;
        if (tinhTrangMoi is not null)
            phong.TinhTrang = tinhTrangMoi.Value;

        await _context.SaveChangesAsync();
        return await LayTheoMaAsync(maPhong);
    }

    public async Task DeleteAsync(string maPhong)
    {
        var phong = await TimPhongAsync(maPhong);
        var (duocXoa, lyDoKhongXoa) = CoTheXoaPhong((await LayPhatSinhAsync(new List<string> { maPhong }))[maPhong]);
        if (!duocXoa)
            throw new ApiException(StatusCodes.Status409Conflict, "PHONG_DANG_DUOC_SU_DUNG", lyDoKhongXoa!);
        _audit.Ghi("XOA_PHONG", maPhong, $"ten={phong.TenPhong}; tang={phong.Tang}; loai={phong.MaLoai}; tinhTrang={phong.TinhTrang}");
        _context.Phongs.Remove(phong);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "PHONG_DANG_DUOC_SU_DUNG", "Không thể xóa phòng vì đang có dữ liệu liên quan (đặt phòng, cơ sở vật chất...).");
        }
    }

    private static readonly Dictionary<TinhTrangPhong, TinhTrangPhong[]> ChuyenTrangThaiHopLe = new()
    {
        [TinhTrangPhong.VD] = new[] { TinhTrangPhong.VC, TinhTrangPhong.OOO },
        [TinhTrangPhong.VC] = new[] { TinhTrangPhong.VI, TinhTrangPhong.VD, TinhTrangPhong.OOO },
        [TinhTrangPhong.VI] = new[] { TinhTrangPhong.VD, TinhTrangPhong.OOO },
        [TinhTrangPhong.OC] = new[] { TinhTrangPhong.OD },
        [TinhTrangPhong.OD] = new[] { TinhTrangPhong.OC, TinhTrangPhong.VD },
        [TinhTrangPhong.OOO] = new[] { TinhTrangPhong.VD, TinhTrangPhong.VC }
    };

    public async Task<RoomDto> UpdateStatusAsync(string maPhong, string tinhTrang, string? ghiChu, string tenDN, string? tinhTrangCu = null)
    {
        await using var transaction = _context.Database.IsSqlServer() ? await _context.Database.BeginTransactionAsync() : null;
        var phong = transaction is null
            ? await TimPhongAsync(maPhong)
            : (await _context.Phongs.FromSql($"SELECT * FROM Phongs WITH (UPDLOCK, HOLDLOCK) WHERE MaPhong = {maPhong}").ToListAsync()).FirstOrDefault()
              ?? throw new ApiException(StatusCodes.Status404NotFound, "KHONG_TIM_THAY_PHONG", "Không tìm thấy phòng.");
        var moi = ParseTinhTrang(tinhTrang);
        var cu = phong.TinhTrang;

        if (!string.IsNullOrWhiteSpace(tinhTrangCu) && ParseTinhTrang(tinhTrangCu) != cu)
            throw new ApiException(StatusCodes.Status409Conflict, "XUNG_DOT_TINH_TRANG",
                $"Phòng {maPhong} vừa được người khác đổi sang {cu} (bạn đang thấy {tinhTrangCu.Trim().ToUpperInvariant()}). Hãy tải lại sơ đồ phòng rồi thao tác lại.", "tinhTrang");

        await KiemTraChuyenTrangThaiAsync(phong, moi);
        await KiemTraQuyenKhoaMoAsync(cu, moi, tenDN);
        KiemTraLyDoBaoTri(moi, ghiChu);

        phong.TinhTrang = moi;

        _audit.LyDoTinhTrangPhong = ghiChu?.Trim();
        var anhHuong = moi == TinhTrangPhong.OOO ? await DatPhongBiAnhHuongAsync(maPhong) : "";
        _audit.Ghi("DOI_TINH_TRANG_PHONG", maPhong, ChiTietDoiTinhTrang(cu, moi, ghiChu) + anhHuong);

        await _context.SaveChangesAsync();
        if (transaction is not null) await transaction.CommitAsync();
        return await LayTheoMaAsync(maPhong);
    }

    private async Task KiemTraQuyenKhoaMoAsync(TinhTrangPhong cu, TinhTrangPhong moi, string? tenDN)
    {
        if (cu != TinhTrangPhong.OOO && moi != TinhTrangPhong.OOO) return;
        if (string.IsNullOrEmpty(tenDN) || !await _permissions.CoQuyenAsync(tenDN, Permissions.KhoaMoPhong))
            throw new ApiException(StatusCodes.Status403Forbidden, "CAN_QUYEN_KHOA_MO_PHONG",
                cu == TinhTrangPhong.OOO
                    ? "Mở lại phòng đang bảo trì cần quyền KHOA_MO_PHONG (chỉ quản lý). Buồng phòng không tự mở phòng đang bảo trì."
                    : "Đưa phòng vào bảo trì / khóa phòng cần quyền KHOA_MO_PHONG (chỉ quản lý). Buồng phòng hãy báo sự cố để quản lý quyết định.", "tinhTrang");
    }

    private static void KiemTraLyDoBaoTri(TinhTrangPhong moi, string? ghiChu)
    {
        if (moi == TinhTrangPhong.OOO && string.IsNullOrWhiteSpace(ghiChu))
            throw new ApiException(StatusCodes.Status400BadRequest, "THIEU_LY_DO_BAO_TRI", "Cần nhập lý do khi đưa phòng vào bảo trì / khóa phòng (OOO).", "ghiChu");
    }

    private static string ChiTietDoiTinhTrang(TinhTrangPhong cu, TinhTrangPhong moi, string? ghiChu)
        => string.IsNullOrWhiteSpace(ghiChu) ? $"{cu} -> {moi}" : $"{cu} -> {moi}; {ghiChu.Trim()}";

    private async Task KiemTraChuyenTrangThaiAsync(Phong phong, TinhTrangPhong moi)
    {
        var cu = phong.TinhTrang;
        var maPhong = phong.MaPhong;

        if (!ChuyenTrangThaiHopLe[cu].Contains(moi))
            throw new ApiException(StatusCodes.Status422UnprocessableEntity, "INVALID_STATUS_TRANSITION",
                $"Không thể chuyển phòng từ {cu} sang {moi}. Các trạng thái được phép từ {cu}: {string.Join(", ", ChuyenTrangThaiHopLe[cu])}.", "tinhTrang");

        var conKhach = await _context.ChiTietPhieuNhans.AnyAsync(x => x.MaPhong == maPhong && x.TrangThai == TrangThaiChiTietPhieuNhan.DANG_O);
        if (moi is TinhTrangPhong.VC or TinhTrangPhong.VD or TinhTrangPhong.VI or TinhTrangPhong.OOO && conKhach)
            throw new ApiException(StatusCodes.Status409Conflict, "PHONG_DANG_CO_KHACH",
                $"Phòng {maPhong} đang có khách lưu trú, không thể chuyển sang {moi}. Hãy làm thủ tục trả phòng trước.", "tinhTrang");
        if (moi is TinhTrangPhong.OC && !conKhach)
            throw new ApiException(StatusCodes.Status409Conflict, "PHONG_KHONG_CO_KHACH",
                $"Phòng {maPhong} không có khách đang lưu trú nên không thể đặt là OC. Hãy làm thủ tục nhận phòng.", "tinhTrang");
    }

    private async Task<Phong> TimPhongAsync(string maPhong)
    {
        var phong = await _context.Phongs.FirstOrDefaultAsync(x => x.MaPhong == maPhong);
        if (phong is null)
            throw new ApiException(StatusCodes.Status404NotFound, "KHONG_TIM_THAY_PHONG", "Không tìm thấy phòng.");
        return phong;
    }

    private async Task<RoomDto> LayTheoMaAsync(string maPhong)
    {
        var phong = await _context.Phongs.Include(x => x.LoaiPhong).FirstAsync(x => x.MaPhong == maPhong);
        return ToDto(phong);
    }

    private async Task KiemTraLoaiPhongTonTaiAsync(string maLoai)
    {
        if (!await _context.LoaiPhongs.AnyAsync(x => x.MaLoai == maLoai))
            throw new ApiException(StatusCodes.Status404NotFound, "KHONG_TIM_THAY_LOAI_PHONG", "Không tìm thấy loại phòng.", nameof(maLoai));
    }

    private static TinhTrangPhong ParseTinhTrang(string tinhTrang)
    {
        if (!EnumParser.TryParse<TinhTrangPhong>(tinhTrang, out var ketQua))
            throw new ApiException(StatusCodes.Status400BadRequest, "TINH_TRANG_KHONG_HOP_LE", "Tình trạng phòng không hợp lệ. Chỉ chấp nhận: VC, VD, VI, OC, OD, OOO.", "tinhTrang");
        return ketQua;
    }

    private static RoomDto ToDto(Phong x) => new()
    {
        MaPhong = x.MaPhong,
        TenPhong = x.TenPhong,
        Tang = x.Tang,
        TinhTrang = x.TinhTrang.ToString(),
        MaLoai = x.MaLoai,
        TenLoaiPhong = x.LoaiPhong.TenLoai
    };
}
