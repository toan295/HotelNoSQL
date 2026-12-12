namespace HotelNoSQL.Api.DTOs.Media;

public class RoomImageDto
{
    public string Slot { get; set; } = null!;
    public string TenFile { get; set; } = null!;
    public string Url { get; set; } = null!;
    public long PhienBan { get; set; }
    public long KichThuocByte { get; set; }
}
