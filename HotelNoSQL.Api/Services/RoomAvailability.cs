using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Domain;
using HotelNoSQL.Domain.Enums;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.Services;

public static class RoomAvailability
{
    public static async Task<HashSet<string>> GetOccupiedRoomIdsAsync(HotelNoSQLDbContext context, DateOnly nhan, DateOnly tra, string? boQuaMaPhieuDat = null)
    {
        var daDat = await context.ChiTietPhieuDats
            .Where(ct => ct.PhieuDatPhong.TrangThai != TrangThaiPhieuDat.DA_HUY
                      && ct.PhieuDatPhong.TrangThai != TrangThaiPhieuDat.KHONG_DEN
                      && ct.PhieuDatPhong.TrangThai != TrangThaiPhieuDat.CHO_XAC_NHAN
                      && ct.MaPhieuDat != boQuaMaPhieuDat
                      && ct.PhieuDatPhong.NgayDonDuKien < tra
                      && ct.PhieuDatPhong.NgayTraDuKien > nhan
                      && !(ct.PhieuDatPhong.PhieuNhanPhong != null
                           && ct.PhieuDatPhong.PhieuNhanPhong.ChiTietPhieuNhans.Any(n => n.MaPhong == ct.MaPhong && n.TrangThai == TrangThaiChiTietPhieuNhan.DA_TRA_PHONG)))
            .Select(ct => ct.MaPhong)
            .Distinct()
            .ToListAsync();

        var homNay = DateOnly.FromDateTime(DateTime.Now);
        var ngayMai = homNay.AddDays(1);
        var dangO = await context.ChiTietPhieuNhans
            .Where(ct => ct.TrangThai == TrangThaiChiTietPhieuNhan.DANG_O
                      && ct.NgayNhan < tra
                      && (ct.NgayTra == null
                          ? (ct.NgayTraDuKien == null || ct.NgayTraDuKien < homNay || (ct.NgayTraDuKien > ngayMai ? ct.NgayTraDuKien : ngayMai) > nhan)
                          : ct.NgayTra > nhan))
            .Select(ct => ct.MaPhong)
            .Distinct()
            .ToListAsync();

        return daDat.Concat(dangO).ToHashSet();
    }

    public static async Task<string?> GiuPhongKhiDatCocAsync(HotelNoSQLDbContext context, PhieuDatPhong phieu, bool chiKiemTra = false)
    {
        var chiTiets = await context.ChiTietPhieuDats
            .Include(x => x.Phong).ThenInclude(p => p.LoaiPhong)
            .Include(x => x.GiaTheoDems)
            .Where(x => x.MaPhieuDat == phieu.MaPhieuDat)
            .ToListAsync();

        if (!chiKiemTra)
            foreach (var maLoai in chiTiets.Select(x => x.Phong.MaLoai).Distinct().OrderBy(x => x, StringComparer.Ordinal))
                await context.Phongs.FromSql($"SELECT * FROM Phongs WITH (UPDLOCK, HOLDLOCK) WHERE MaLoai = {maLoai}").AsNoTracking().ToListAsync();

        var daChiem = await GetOccupiedRoomIdsAsync(context, phieu.NgayDonDuKien, phieu.NgayTraDuKien, phieu.MaPhieuDat);
        var dangGiu = chiTiets.Select(x => x.MaPhong).ToHashSet();

        var keHoach = new List<(ChiTietPhieuDat Cu, Phong Moi)>();
        foreach (var ct in chiTiets.OrderBy(x => x.MaPhong, StringComparer.Ordinal))
        {
            if (ct.Phong.TinhTrang != TinhTrangPhong.OOO && !daChiem.Contains(ct.MaPhong)) continue;

            var maLoai = ct.Phong.MaLoai;
            var thay = await context.Phongs.AsNoTracking()
                .Where(p => p.MaLoai == maLoai && p.TinhTrang != TinhTrangPhong.OOO)
                .OrderBy(p => p.MaPhong).ToListAsync();
            var phongMoi = thay.FirstOrDefault(p => !daChiem.Contains(p.MaPhong) && !dangGiu.Contains(p.MaPhong));
            if (phongMoi is null)
                return $"Loại phòng {ct.Phong.LoaiPhong.TenLoai} đã hết phòng trong khoảng {phieu.NgayDonDuKien:dd/MM/yyyy} - {phieu.NgayTraDuKien:dd/MM/yyyy} " +
                       "(khách khác đã đặt cọc trước). Phiếu này chưa được xác nhận.";
            keHoach.Add((ct, phongMoi));
            dangGiu.Remove(ct.MaPhong);
            dangGiu.Add(phongMoi.MaPhong);
        }

        if (chiKiemTra) return null;

        foreach (var (ct, phongMoi) in keHoach)
        {
            var moi = new ChiTietPhieuDat { MaPhieuDat = ct.MaPhieuDat, MaPhong = phongMoi.MaPhong, SoLuong = ct.SoLuong, DonGiaApDung = ct.DonGiaApDung, ThanhTien = ct.ThanhTien };
            foreach (var g in ct.GiaTheoDems)
                moi.GiaTheoDems.Add(new GiaDemDatPhong
                {
                    MaPhieuDat = g.MaPhieuDat, MaPhong = phongMoi.MaPhong, Dem = g.Dem, GiaCoBan = g.GiaCoBan, Gia = g.Gia
                });
            var maCu = ct.MaPhong;
            context.GiaDemDatPhongs.RemoveRange(ct.GiaTheoDems);
            context.ChiTietPhieuDats.Remove(ct);
            context.ChiTietPhieuDats.Add(moi);
            var maPhongMoi = phongMoi.MaPhong;
            await context.KhachDiCungs.Where(x => x.MaPhieuDat == ct.MaPhieuDat && x.MaPhong == maCu).ExecuteUpdateAsync(s => s.SetProperty(x => x.MaPhong, maPhongMoi));
        }
        return null;
    }

    public static void EnsureReady(Phong phong)
    {
        if (phong.TinhTrang is not (TinhTrangPhong.VC or TinhTrangPhong.VI))
            throw new ApiException(StatusCodes.Status409Conflict, "PHONG_CHUA_SAN_SANG", $"Phòng {phong.MaPhong} đang ở trạng thái {phong.TinhTrang}, chưa sẵn sàng để nhận.");
    }

    public static async Task EnsureFreeTodayAsync(HotelNoSQLDbContext context, string maPhong, DateOnly homNay, string? field = null, DateOnly? denNgay = null)
    {
        var den = denNgay is { } d && d > homNay ? d : homNay.AddDays(1);
        var dangO = await context.ChiTietPhieuNhans.AnyAsync(x => x.MaPhong == maPhong && x.TrangThai == TrangThaiChiTietPhieuNhan.DANG_O);
        var phieuVuong = await context.ChiTietPhieuDats
            .Where(x => x.MaPhong == maPhong
                && x.PhieuDatPhong.TrangThai == TrangThaiPhieuDat.DA_XAC_NHAN
                && x.PhieuDatPhong.NgayDonDuKien < den && x.PhieuDatPhong.NgayTraDuKien > homNay)
            .OrderBy(x => x.PhieuDatPhong.NgayDonDuKien)
            .Select(x => new { x.MaPhieuDat, x.PhieuDatPhong.NgayDonDuKien })
            .FirstOrDefaultAsync();
        if (dangO)
            throw new ApiException(StatusCodes.Status409Conflict, "ROOM_NOT_AVAILABLE", $"Phòng {maPhong} đang có khách hoặc đã được đặt cho hôm nay.", field);
        if (phieuVuong is not null)
            throw new ApiException(StatusCodes.Status409Conflict, "ROOM_NOT_AVAILABLE",
                phieuVuong.NgayDonDuKien <= homNay
                    ? $"Phòng {maPhong} đang có khách hoặc đã được đặt cho hôm nay."
                    : $"Phòng {maPhong} đã có phiếu đặt {phieuVuong.MaPhieuDat} từ {phieuVuong.NgayDonDuKien:dd/MM/yyyy}, trong khi khách ở tới {den:dd/MM/yyyy}. Hãy chọn phòng khác hoặc ngày trả sớm hơn.", field);
    }
}
