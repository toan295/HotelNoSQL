using HotelNoSQL.Domain.Enums;

namespace HotelNoSQL.Domain;

public class DichVu
{
    public string MaDV { get; set; } = null!;
    public string TenDV { get; set; } = null!;
    public decimal GiaDV { get; set; }
    public string DonViTinh { get; set; } = null!;

    public bool HoatDong { get; set; } = true;
    public LoaiDoanhThuDichVu LoaiDoanhThu { get; set; } = LoaiDoanhThuDichVu.DICH_VU;

    public ICollection<ChiTietSuDungDV> ChiTietSuDungDVs { get; set; } = new List<ChiTietSuDungDV>();
    public ICollection<ChiTietDichVu> ChiTietDichVus { get; set; } = new List<ChiTietDichVu>();
}
