using HotelNoSQL.Api.Services;

namespace HotelNoSQL.Api.Tests.Component;

public class NhatKyDeDocTests
{
    [Theory]
    [InlineData("POST_/api/v1/bookings/PD001/preview-update", "Xem trước thay đổi phiếu đặt phòng")]
    [InlineData("GET_/api/v1/bookings/PD001/swap-rooms", "Xem danh sách phòng có thể đổi")]
    [InlineData("GET_/api/v1/audit-logs", "Xem nhật ký hệ thống")]
    [InlineData("POST_/api/v1/bookings/PD001/cancel", "Hủy phiếu đặt phòng")]
    [InlineData("PUT_/api/v1/bookings/PD001", "Cập nhật phiếu đặt phòng")]
    [InlineData("POST_/api/v1/guests", "Thực hiện thao tác với khách hàng")]
    [InlineData("DELETE_/api/v1/services/DV01", "Xóa dịch vụ")]
    [InlineData("GET_/api/v1/system/backups", "Xem sao lưu dữ liệu")]
    [InlineData("POST_/api/v1/stays/PN001/check-out", "Trả phòng")]
    public void MoTaHanhDong_TheoDuongDan_LaCauTiengViet(string hanhDong, string mong)
        => Assert.Equal(mong, NhatKyMoTa.MoTaHanhDong(hanhDong));

    [Fact]
    public void MoTaHanhDong_MaDaBiet_VaMaLa_GiuNguyen()
    {
        Assert.Equal("Tạo phiếu đặt phòng", NhatKyMoTa.MoTaHanhDong("TAO_DAT_PHONG"));
        Assert.Equal("MA_LA_CHUA_BIET", NhatKyMoTa.MoTaHanhDong("MA_LA_CHUA_BIET"));
    }

    [Theory]
    [InlineData("/api/v1/bookings/PD001/preview-update", "PD001")]
    [InlineData("/api/v1/audit-logs", null)]
    [InlineData("PD001", "PD001")]
    public void DoiTuong_ChiGiuMaDoiTuong(string raw, string? mong) => Assert.Equal(mong, NhatKyDeDoc.DoiTuong(raw));

    [Fact]
    public void ChiTiet_SuaPhieu_NhanTiengViet_NgayDDMMYYYY_TienCoDonVi_MuiTen()
    {
        var kq = NhatKyDeDoc.ChiTiet("ngayCu=2026-12-01..2026-12-03; ngayMoi=2026-12-02..2026-12-03; tongCu=1500000; tongMoi=750000; tienCoc=750000->375000; trangThai=CHO_XAC_NHAN; phong=P101->P102; lyDo=Khách đổi ý", "THANH_CONG")!;
        Assert.Contains("Ngày cũ: 01/12/2026 → 03/12/2026", kq);
        Assert.Contains("Ngày mới: 02/12/2026 → 03/12/2026", kq);
        Assert.Contains("Tổng tiền cũ: 1.500.000đ", kq);
        Assert.Contains("Tổng tiền mới: 750.000đ", kq);
        Assert.Contains("Tiền cọc: 750.000đ → 375.000đ", kq);
        Assert.Contains("Trạng thái: Chờ xác nhận cọc", kq);
        Assert.Contains("Phòng: P101 → P102", kq);
        Assert.Contains("Lý do: Khách đổi ý", kq);
        Assert.DoesNotContain("tongCu", kq);
        Assert.DoesNotContain("=", kq);
    }

    [Fact]
    public void ChiTiet_ThuTien_HinhThucVaCoCo()
    {
        var kq = NhatKyDeDoc.ChiTiet("hinhThuc=TIEN_MAT; soTien=500000; thuNgan=letan; conNo=500000->0; trangThai=CHUA_THANH_TOAN->DA_THANH_TOAN", "THANH_CONG")!;
        Assert.Contains("Hình thức: Tiền mặt", kq);
        Assert.Contains("Số tiền: 500.000đ", kq);
        Assert.Contains("Còn nợ: 500.000đ → 0đ", kq);
        Assert.Contains("Trạng thái: Chưa thanh toán → Đã thanh toán", kq);
    }

    [Fact]
    public void ChiTiet_BoolVaCapDoiKhongKhoa()
    {
        var kq = NhatKyDeDoc.ChiTiet("PHUC_VU -> NGUNG; ten=Giặt ủi; hoanCoc=True", "THANH_CONG")!;
        Assert.Contains("Đang phục vụ → Ngừng phục vụ", kq);
        Assert.Contains("Được hoàn cọc: Có", kq);
    }

    [Theory]
    [InlineData(403, "Bị từ chối vì tài khoản không có quyền")]
    [InlineData(404, "Không tìm thấy dữ liệu")]
    [InlineData(409, "trạng thái hiện tại của dữ liệu không cho phép")]
    [InlineData(400, "chưa hợp lệ")]
    [InlineData(500, "Hệ thống gặp lỗi")]
    public void ChiTiet_ThatBai_GiaiThichTheoMaHttp(int status, string mong)
        => Assert.Contains(mong, NhatKyDeDoc.ChiTiet($"httpStatus={status}; maLoi=ABC", "THAT_BAI")!);

    [Fact]
    public void ChiTiet_ThatBai_KemThongBaoCuaHeThong()
    {
        var kq = NhatKyDeDoc.ChiTiet("httpStatus=409; maLoi=ROOM_NOT_AVAILABLE; thongBao=Phòng P101 không trống.", "THAT_BAI")!;
        Assert.EndsWith("Lý do: Phòng P101 không trống.", kq);
    }

    [Fact]
    public void ChiTiet_Rong_LaNull() => Assert.Null(NhatKyDeDoc.ChiTiet("  ", "THANH_CONG"));
}
