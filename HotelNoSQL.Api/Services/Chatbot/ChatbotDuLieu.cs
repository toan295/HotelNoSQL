using HotelNoSQL.Domain;

namespace HotelNoSQL.Api.Services.Chatbot;

public static class ChatbotDuLieu
{
    private static long _phienBan;

    public static long PhienBan => Interlocked.Read(ref _phienBan);

    public static void DaThayDoi() => Interlocked.Increment(ref _phienBan);

    public static bool LienQuan(object thucThe) => thucThe is LoaiPhong or Phong or DichVu or KhuyenMai
        or CauHoiThuongGap or PhieuDatPhong or ChiTietPhieuDat or PhieuNhanPhong or ChiTietPhieuNhan;
}
