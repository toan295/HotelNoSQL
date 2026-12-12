namespace HotelNoSQL.Domain;

public class LoaiPhong
{
    public string MaLoai { get; set; } = null!;
    public string TenLoai { get; set; } = null!;
    public int SoNguoiTieuChuan { get; set; }
    public decimal DonGia { get; set; }
    public decimal PhuThu { get; set; }

    public decimal? DienTich { get; set; }
    public string? LoaiGiuong { get; set; }
    public string? TienNghi { get; set; }
    public string? MoTa { get; set; }

    public int SoGiuong
    {
        get
        {
            if (string.IsNullOrWhiteSpace(LoaiGiuong)) return 1;
            var tong = System.Text.RegularExpressions.Regex.Matches(LoaiGiuong, @"(\d+)\s*giường", System.Text.RegularExpressions.RegexOptions.IgnoreCase)
                .Sum(m => int.Parse(m.Groups[1].Value));
            return tong > 0 ? tong : 1;
        }
    }

    public ICollection<Phong> Phongs { get; set; } = new List<Phong>();
}
