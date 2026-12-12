using System.Globalization;
using System.Text.RegularExpressions;

namespace HotelNoSQL.Api.Services;

public static partial class NhatKyDeDoc
{

    private static readonly Dictionary<string, string> DanhTu = new(StringComparer.OrdinalIgnoreCase)
    {
        ["audit-logs"] = "nhật ký hệ thống", ["auth"] = "tài khoản", ["bookings"] = "phiếu đặt phòng", ["chatbot"] = "chatbot",
        ["check-ins"] = "nhận phòng", ["guests"] = "khách hàng", ["invoices"] = "hóa đơn", ["media"] = "ảnh phòng", ["payments"] = "thanh toán",
        ["promotions"] = "khuyến mãi", ["reports"] = "báo cáo", ["room-types"] = "loại phòng", ["rooms"] = "phòng", ["services"] = "dịch vụ",
        ["stays"] = "lượt lưu trú", ["system"] = "hệ thống", ["users"] = "tài khoản", ["facilities"] = "cơ sở vật chất", ["backups"] = "sao lưu dữ liệu"
    };

    private static readonly Dictionary<string, (string Cau, bool GhepDanhTu)> HanhDongTheoDoan = new(StringComparer.OrdinalIgnoreCase)
    {
        ["preview-update"] = ("Xem trước thay đổi phiếu đặt phòng", false), ["swap-rooms"] = ("Xem danh sách phòng có thể đổi", false),
        ["check-in-info"] = ("Xem thông tin nhận phòng", false), ["check-out-info"] = ("Xem thông tin trả phòng", false),
        ["change-room-preview"] = ("Xem trước đổi phòng", false), ["extend-preview"] = ("Xem trước gia hạn lưu trú", false),
        ["change-room"] = ("Đổi phòng cho khách đang ở", false), ["extend"] = ("Gia hạn lưu trú", false), ["check-in"] = ("Nhận phòng", false),
        ["check-out"] = ("Trả phòng", false), ["cancel"] = ("Hủy", true), ["confirm-deposit"] = ("Xác nhận đặt cọc", false),
        ["no-show"] = ("Đánh dấu khách không đến", false), ["lock"] = ("Khóa tài khoản nhân viên", false), ["unlock"] = ("Mở khóa tài khoản nhân viên", false),
        ["delete"] = ("Xóa nhân viên", false), ["payments"] = ("Thu tiền hóa đơn", false), ["guests"] = ("Người ở cùng / khách hàng", false),
        ["quote"] = ("Báo giá", false), ["pause"] = ("Tạm ngưng khuyến mãi", false), ["resume"] = ("Tiếp tục áp dụng khuyến mãi", false),
        ["restore"] = ("Phục hồi dữ liệu từ bản sao lưu", false), ["restore-preview"] = ("Xem trước phục hồi dữ liệu", false),
        ["verify"] = ("Kiểm tra bản sao lưu", false), ["export"] = ("Xuất", true), ["overview"] = ("Xem tổng quan", true), ["history"] = ("Xem lịch sử", true),
        ["permissions"] = ("Xem danh sách quyền", false), ["roles"] = ("vai trò", true), ["employees"] = ("nhân viên", true), ["password"] = ("Đặt mật khẩu nhân viên", false),
        ["status"] = ("Đổi trạng thái", true), ["transfer"] = ("Điều chuyển thiết bị", false), ["folio"] = ("Xem bảng kê chi phí lưu trú", false),
        ["catalog"] = ("Xem danh mục", true), ["availability"] = ("Xem phòng còn trống", false), ["stats"] = ("Xem thống kê", true),
        ["revenue"] = ("Xem báo cáo doanh thu", false), ["occupancy"] = ("Xem báo cáo công suất", false), ["debts"] = ("Xem công nợ", false),
        ["settings"] = ("Xem cấu hình", false), ["details"] = ("Chi tiết dịch vụ", true), ["facilities"] = ("thiết bị", true)
    };

    private static bool LaMaDoiTuong(string s) => s.Any(char.IsDigit) || s.StartsWith('{');

    public static string? MoTaTuDuongDan(string hanhDong)
    {
        var m = DuongDanRegex().Match(hanhDong);
        if (!m.Success) return null;
        var phuongThuc = m.Groups[1].Value.ToUpperInvariant();
        var doan = m.Groups[2].Value.Split('/', StringSplitOptions.RemoveEmptyEntries).ToList();
        if (doan.Count == 0) return null;

        var danhTu = DanhTu.TryGetValue(doan[0], out var dt) ? dt : doan[0];
        if (doan[0].Equals("system", StringComparison.OrdinalIgnoreCase) && doan.Count > 1 && DanhTu.TryGetValue(doan[1], out var dt2)) danhTu = dt2;
        if (doan[0].Equals("users", StringComparison.OrdinalIgnoreCase)) danhTu = "tài khoản của tôi";

        var chu = doan.Where(x => !LaMaDoiTuong(x)).ToList();
        var cuoi = chu.Count > 1 ? chu[^1] : null;
        if (cuoi is not null && HanhDongTheoDoan.TryGetValue(cuoi, out var rieng))
        {
            if (!char.IsUpper(rieng.Cau[0])) return ChuHoa(PhuongThucDong(phuongThuc)) + " " + rieng.Cau;
            return rieng.GhepDanhTu ? $"{rieng.Cau} {danhTu}" : rieng.Cau;
        }
        return ChuHoa(PhuongThucDong(phuongThuc)) + " " + danhTu;
    }

    private static string PhuongThucDong(string pt) => pt switch
    {
        "GET" => "xem", "POST" => "thực hiện thao tác với", "PUT" => "cập nhật", "PATCH" => "cập nhật", "DELETE" => "xóa", _ => "thao tác"
    };

    private static string ChuHoa(string s) => s.Length == 0 ? s : char.ToUpper(s[0], CultureInfo.CurrentCulture) + s[1..];

    public static string? DoiTuong(string? doiTuong)
    {
        if (string.IsNullOrEmpty(doiTuong) || !doiTuong.StartsWith("/api/", StringComparison.OrdinalIgnoreCase)) return doiTuong;
        var ma = doiTuong.Split('/', StringSplitOptions.RemoveEmptyEntries).Skip(2).FirstOrDefault(LaMaDoiTuong);
        return ma;
    }


    private static readonly Dictionary<string, string> Nhan = new(StringComparer.OrdinalIgnoreCase)
    {
        ["khach"] = "Khách", ["nguon"] = "Nguồn", ["loai"] = "Loại", ["ngay"] = "Ngày ở", ["soPhong"] = "Số phòng", ["tongTien"] = "Tổng tiền",
        ["tienCoc"] = "Tiền cọc", ["khuyenMai"] = "Khuyến mãi", ["hinhThuc"] = "Hình thức", ["thuBoi"] = "Người thu", ["trangThai"] = "Trạng thái",
        ["ngayCu"] = "Ngày cũ", ["ngayMoi"] = "Ngày mới", ["tongCu"] = "Tổng tiền cũ", ["tongMoi"] = "Tổng tiền mới", ["phong"] = "Phòng",
        ["hoanCoc"] = "Được hoàn cọc", ["soTienHoan"] = "Số tiền hoàn", ["soNgayConLai"] = "Số ngày còn tới ngày đón", ["nguoiHuy"] = "Người hủy",
        ["coHoanTien"] = "Có hoàn tiền", ["lyDo"] = "Lý do", ["matCoc"] = "Tiền cọc bị giữ lại", ["ngayDonDuKien"] = "Ngày đón dự kiến",
        ["hoTen"] = "Họ tên", ["coGiayTo"] = "Có giấy tờ", ["phieuNhan"] = "Phiếu nhận phòng", ["ngayDonCu"] = "Ngày đón cũ", ["ngayNhan"] = "Ngày nhận",
        ["cccd"] = "CCCD", ["ten"] = "Tên", ["gia"] = "Giá", ["donVi"] = "Đơn vị", ["phucVu"] = "Đang phục vụ", ["nhomDoanhThu"] = "Nhóm doanh thu",
        ["giaCu"] = "Giá cũ", ["giaMoi"] = "Giá mới", ["muc"] = "Mục", ["tieuDe"] = "Tiêu đề", ["thuTu"] = "Thứ tự", ["hienThi"] = "Hiển thị",
        ["noiDungDoi"] = "Nội dung có đổi", ["soLuong"] = "Số lượng", ["tinhTrang"] = "Tình trạng", ["viTri"] = "Vị trí", ["dinhDang"] = "Định dạng",
        ["tuNgay"] = "Từ ngày", ["denNgay"] = "Đến ngày", ["soPhan"] = "Số phần", ["soDT"] = "Số điện thoại", ["email"] = "Email", ["diaChi"] = "Địa chỉ",
        ["soTien"] = "Số tiền", ["maGiaoDich"] = "Mã giao dịch", ["thuNgan"] = "Người thu tiền", ["conNo"] = "Còn nợ", ["quyen"] = "Quyền",
        ["vaiTro"] = "Vai trò", ["capThem"] = "Cấp thêm quyền", ["thuHoi"] = "Thu hồi quyền", ["nhanVienAnhHuong"] = "Số nhân viên bị ảnh hưởng",
        ["tenDangNhap"] = "Tên đăng nhập", ["chucVu"] = "Chức vụ", ["daApDung"] = "Số phiếu đã áp dụng", ["tongDaGiam"] = "Tổng tiền đã giảm",
        ["hoTenMoi"] = "Họ tên mới", ["lyDoTamNgungTruoc"] = "Lý do tạm ngưng trước đó", ["truoc"] = "Trước khi sửa", ["sau"] = "Sau khi sửa",
        ["httpStatus"] = "Mã HTTP", ["maLoi"] = "Mã lỗi", ["thongBao"] = "Thông báo của hệ thống"
    };

    private static readonly HashSet<string> KhoaTien = new(StringComparer.OrdinalIgnoreCase)
    {
        "tongTien", "tienCoc", "tongCu", "tongMoi", "soTienHoan", "matCoc", "gia", "giaCu", "giaMoi", "soTien", "conNo", "tongDaGiam"
    };

    private static readonly Dictionary<string, string> GiaTri = new(StringComparer.Ordinal)
    {
        ["TIEN_MAT"] = "Tiền mặt", ["CHUYEN_KHOAN"] = "Chuyển khoản", ["CHO_XAC_NHAN"] = "Chờ xác nhận cọc", ["DA_XAC_NHAN"] = "Đã xác nhận cọc",
        ["DA_HUY"] = "Đã hủy", ["KHONG_DEN"] = "Không đến", ["DA_NHAN_PHONG"] = "Đã nhận phòng", ["DA_TRA_PHONG"] = "Đã trả phòng",
        ["CHUA_THANH_TOAN"] = "Chưa thanh toán", ["DA_THANH_TOAN"] = "Đã thanh toán", ["THANH_TOAN_MOT_PHAN"] = "Thanh toán một phần",
        ["CA_NHAN"] = "Cá nhân", ["DOAN"] = "Đoàn", ["WEBSITE"] = "Website", ["QUAY_LE_TAN"] = "Quầy lễ tân", ["PHUC_VU"] = "Đang phục vụ", ["NGUNG"] = "Ngừng phục vụ",
        ["QUAN_LY"] = "Quản lý", ["LE_TAN"] = "Lễ tân", ["KHACH_HANG"] = "Khách hàng", ["VC"] = "Trống, đã dọn", ["VD"] = "Trống, chưa dọn", ["OC"] = "Đang có khách",
        ["OD"] = "Có khách, cần dọn", ["OOO"] = "Ngừng phục vụ / bảo trì", ["True"] = "Có", ["False"] = "Không", ["true"] = "Có", ["false"] = "Không",
        ["khach"] = "Khách", ["nhan vien"] = "Nhân viên", ["chua xep"] = "chưa xếp phòng", ["kho"] = "Kho", ["khong"] = "Không", ["co"] = "Có"
    };

    public static string? ChiTiet(string? chiTiet, string ketQua)
    {
        if (string.IsNullOrWhiteSpace(chiTiet)) return null;
        var token = chiTiet.Split(new[] { "; " }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()).Where(x => x.Length > 0).ToList();

        var http = token.FirstOrDefault(x => x.StartsWith("httpStatus=", StringComparison.Ordinal));
        if (http is not null && int.TryParse(http["httpStatus=".Length..], out var status))
        {
            var thongBao = token.FirstOrDefault(x => x.StartsWith("thongBao=", StringComparison.Ordinal))?["thongBao=".Length..];
            var cau = status switch
            {
                401 => "Chưa đăng nhập hoặc phiên đăng nhập đã hết hạn.",
                403 => "Bị từ chối vì tài khoản không có quyền thực hiện chức năng này.",
                404 => "Không tìm thấy dữ liệu được yêu cầu.",
                409 => "Không thực hiện được vì trạng thái hiện tại của dữ liệu không cho phép.",
                423 => "Tài khoản đang bị khóa.",
                400 or 422 => "Dữ liệu gửi lên chưa hợp lệ.",
                >= 500 => "Hệ thống gặp lỗi khi xử lý.",
                _ => "Thao tác không thành công."
            };
            return string.IsNullOrWhiteSpace(thongBao) ? cau : $"{cau} Lý do: {thongBao}";
        }

        return string.Join("  ·  ", token.Select(DeDocToken));
    }

    private static string DeDocToken(string token)
    {
        var kv = KhoaGiaTriRegex().Match(token);
        if (!kv.Success) return ThayGiaTri(token, null);
        var khoa = kv.Groups[1].Value;
        var giaTri = kv.Groups[3].Value.Trim();
        var nhan = Nhan.TryGetValue(khoa, out var n) ? n : TachCamelCase(khoa);
        if (khoa.Equals("ngay", StringComparison.OrdinalIgnoreCase) || khoa.Equals("ngayCu", StringComparison.OrdinalIgnoreCase) || khoa.Equals("ngayMoi", StringComparison.OrdinalIgnoreCase))
            giaTri = giaTri.Replace("..", " → ");
        return $"{nhan}: {ThayGiaTri(giaTri, khoa)}";
    }

    private static string ThayGiaTri(string giaTri, string? khoa)
    {
        if (giaTri.Length == 0) return "(trống)";
        var ve = giaTri.Split(new[] { " -> ", "->" }, StringSplitOptions.None);
        if (ve.Length > 1) return string.Join(" → ", ve.Select(x => ThayGiaTri(x.Trim(), khoa)));

        if (khoa is not null && KhoaTien.Contains(khoa) && decimal.TryParse(giaTri, NumberStyles.Number, CultureInfo.InvariantCulture, out var tien))
            return tien.ToString("N0", CultureInfo.GetCultureInfo("vi-VN")) + "đ";
        if (GiaTri.TryGetValue(giaTri, out var rieng)) return rieng;

        var kq = NgayRegex().Replace(giaTri, m => $"{m.Groups[3].Value}/{m.Groups[2].Value}/{m.Groups[1].Value}");
        kq = MaHoaRegex().Replace(kq, m => GiaTri.TryGetValue(m.Value, out var v) ? v : m.Value);
        return kq;
    }

    private static string TachCamelCase(string s)
    {
        var tach = CamelRegex().Replace(s, " $1").ToLowerInvariant();
        return ChuHoa(tach);
    }

    [GeneratedRegex(@"^(GET|POST|PUT|PATCH|DELETE)_/api/v\d+/(.*)$", RegexOptions.IgnoreCase)]
    private static partial Regex DuongDanRegex();

    [GeneratedRegex(@"^([A-Za-z][A-Za-z0-9]*)(=|: )(.*)$")]
    private static partial Regex KhoaGiaTriRegex();

    [GeneratedRegex(@"(\d{4})-(\d{2})-(\d{2})")]
    private static partial Regex NgayRegex();

    [GeneratedRegex(@"\b[A-Z][A-Z_]{1,}\b")]
    private static partial Regex MaHoaRegex();

    [GeneratedRegex(@"([A-Z])")]
    private static partial Regex CamelRegex();
}
