namespace HotelNoSQL.Api.Services;

public static class TenTepXuat
{
    public static string Tao(string loai, string duoi, string? maHoacKy = null, DateTime? luc = null)
        => $"HotelNoSQLHotel_{loai}{(string.IsNullOrWhiteSpace(maHoacKy) ? "" : "-" + maHoacKy)}_{(luc ?? DateTime.Now):dd.MM.yyyy_HHmm}.{duoi.TrimStart('.')}";
}
