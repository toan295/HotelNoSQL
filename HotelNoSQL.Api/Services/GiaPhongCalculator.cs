using HotelNoSQL.Domain;

namespace HotelNoSQL.Api.Services;

public record KetQuaGia(decimal DonGiaBinhQuan, decimal TongTien, List<(DateOnly Dem, decimal Gia)> TheoDem);

public static class GiaPhongCalculator
{
    public static KetQuaGia Tinh(LoaiPhong loai, DateOnly nhan, DateOnly tra)
    {
        var soDem = Math.Max(1, tra.DayNumber - nhan.DayNumber);
        var theoDem = new List<(DateOnly Dem, decimal Gia)>();
        for (var i = 0; i < soDem; i++)
            theoDem.Add((nhan.AddDays(i), loai.DonGia));
        return new KetQuaGia(loai.DonGia, loai.DonGia * soDem, theoDem);
    }

    public static List<GiaDemDatPhong> TaoGiaChot(string maPhieuDat, string maPhong, LoaiPhong loai, KetQuaGia kq)
        => kq.TheoDem.Select(d => new GiaDemDatPhong
        {
            MaPhieuDat = maPhieuDat, MaPhong = maPhong, Dem = d.Dem, GiaCoBan = loai.DonGia, Gia = d.Gia
        }).ToList();
}
