namespace HotelNoSQL.Api.Services.Finance;

public static class CongNoQuaHan
{
    public const int NghiemTrongSauNgay = 30;

    public static (bool QuaHan, int SoNgay) Tinh(decimal tongTien, decimal daThu, bool dangO, DateOnly? ngayTraCuoi, DateOnly homNay, int soNgayHan)
    {
        if (tongTien <= daThu || dangO || ngayTraCuoi is not { } tra) return (false, 0);
        var soNgay = homNay.DayNumber - tra.DayNumber;
        return soNgay >= Math.Max(soNgayHan, 0) ? (true, soNgay) : (false, 0);
    }
}
