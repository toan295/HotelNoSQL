namespace HotelNoSQL.Web.Models.Home;

public class ServiceViewModel
{
    public string MaDV { get; set; } = null!;
    public string TenDV { get; set; } = null!;
    public decimal GiaDV { get; set; }
    public string DonViTinh { get; set; } = null!;
    public List<ServiceDetailViewModel> ChiTiets { get; set; } = new();
}

public class ServiceDetailViewModel
{
    public string MaCTDV { get; set; } = null!;
    public string TieuDe { get; set; } = null!;
    public string NoiDung { get; set; } = null!;
    public int ThuTu { get; set; }
}
