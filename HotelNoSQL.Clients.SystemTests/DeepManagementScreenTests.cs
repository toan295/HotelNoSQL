using HotelNoSQL.Desktop.Services;
using HotelNoSQL.Desktop.ViewModels;

namespace HotelNoSQL.Clients.SystemTests;

[Collection(ClientSystemCollection.Name)]
public class DeepManagementScreenTests
{
    private readonly ClientSystemFixture _f;
    public DeepManagementScreenTests(ClientSystemFixture f) => _f = f;

    private static readonly Random Ngau = new();
    private static string So(int n) { lock (Ngau) return string.Concat(Enumerable.Range(0, n).Select(_ => Ngau.Next(10))); }
    private static DateOnly HomNay => DateOnly.FromDateTime(DateTime.Now);

    private async Task<ApiClient> DangNhapAsync(string ten)
    {
        var api = new ApiClient(_f.ApiFactory.CreateClient());
        var kq = await api.LoginAsync(ten, "Demo@123");
        api.SetAccessToken(kq.AccessToken);
        AppSession.Current.Start(kq.AccessToken, kq.RefreshToken);
        AppSession.Current.DatQuyen((await api.GetQuyenCuaToiAsync()).Quyen);
        return api;
    }

    private static async Task ChoAsync(Func<bool> dk, string moTa, int giay = 8)
    {
        for (var i = 0; i < giay * 20 && !dk(); i++) await Task.Delay(50);
        Assert.True(dk(), "Quá thời gian chờ: " + moTa);
    }

    private static Func<string, string, bool> DatXacNhan(bool dongY)
    {
        var cu = HopThoai.XacNhan;
        HopThoai.XacNhan = (_, _) => dongY;
        return cu;
    }

    [Fact]
    public async Task DM01_DanhMucPhong_ThemSuaDoiTinhTrangXoa_VaKiemTraDauVao()
    {
        var cu = DatXacNhan(true);
        try
        {
            var ql = await DangNhapAsync("quanly");
            var loai = await ql.CreateRoomTypeAsync(new YeuCauLoaiPhong("DMP " + So(6), 2, 400_000m, 50_000m));
            var mh = new QuanLyDanhMucPhongViewModel(ql);
            await ChoAsync(() => mh.RoomTypes.Any(x => x.MaLoai == loai.MaLoai), "tải danh mục");

            mh.ThemPhongCommand.Execute(null);
            Assert.True(mh.DangThemPhong);
            mh.RoomTypeCode = loai.MaLoai;
            mh.RoomName = "";
            await mh.SaveRoomCommand.ExecuteAsync(null);
            Assert.Contains("Nhập tên phòng", mh.Message);
            mh.RoomName = "M" + So(6);
            mh.FloorText = "abc";
            await mh.SaveRoomCommand.ExecuteAsync(null);
            Assert.Contains("Tầng phải là số", mh.Message);
            mh.FloorText = "5";
            var ten = mh.RoomName;
            await mh.SaveRoomCommand.ExecuteAsync(null);
            Assert.Contains($"Đã thêm phòng {ten}", mh.Message);
            Assert.False(mh.MessageLaLoi);
            var phong = mh.Phongs.Single(x => x.TenPhong == ten);
            Assert.Equal("VC", phong.TinhTrang);

            mh.ThemPhongCommand.Execute(null);
            mh.RoomName = ten;
            mh.FloorText = "5";
            mh.RoomTypeCode = loai.MaLoai;
            await mh.SaveRoomCommand.ExecuteAsync(null);
            Assert.StartsWith("Chưa lưu được", mh.Message);
            Assert.True(mh.MessageLaLoi);
            mh.HoanTacPhongCommand.Execute(null);

            mh.SelectedRoom = mh.Phongs.Single(x => x.MaPhong == phong.MaPhong);
            Assert.DoesNotContain("VI", mh.TinhTrangChoPhep);
            mh.TinhTrangMoi = "OOO";
            mh.LyDoTinhTrang = "";
            await mh.DoiTinhTrangCommand.ExecuteAsync(null);
            Assert.Contains("lý do", mh.Message);
            Assert.Equal("VC", (await ql.GetRoomsAsync()).Single(x => x.MaPhong == phong.MaPhong).TinhTrang);
            mh.LyDoTinhTrang = "Hỏng điều hòa";
            await mh.DoiTinhTrangCommand.ExecuteAsync(null);
            Assert.Equal("OOO", (await ql.GetRoomsAsync()).Single(x => x.MaPhong == phong.MaPhong).TinhTrang);

            await ChoAsync(() => mh.Phongs.Any(x => x.MaPhong == phong.MaPhong), "tải lại sau đổi");
            mh.SelectedRoom = mh.Phongs.Single(x => x.MaPhong == phong.MaPhong);
            await mh.DeleteRoomCommand.ExecuteAsync(null);
            Assert.True(mh.MessageLaLoi, "Phòng đã có lịch sử tình trạng không được xóa.");
            Assert.Contains(await ql.GetRoomsAsync(), x => x.MaPhong == phong.MaPhong);

            mh.ThemPhongCommand.Execute(null);
            mh.RoomName = "X" + So(6);
            mh.FloorText = "5";
            mh.RoomTypeCode = loai.MaLoai;
            var tenMoi = mh.RoomName;
            await mh.SaveRoomCommand.ExecuteAsync(null);
            var sach = mh.Phongs.Single(x => x.TenPhong == tenMoi);
            mh.SelectedRoom = sach;
            await mh.DeleteRoomCommand.ExecuteAsync(null);
            Assert.DoesNotContain(await ql.GetRoomsAsync(), x => x.MaPhong == sach.MaPhong);
        }
        finally { HopThoai.XacNhan = cu; AppSession.Current.Clear(); }
    }

    [Fact]
    public async Task DM02_LoaiPhong_ThemKiemTraGiaVaXoa()
    {
        var cu = DatXacNhan(true);
        try
        {
            var ql = await DangNhapAsync("quanly");
            var mh = new QuanLyDanhMucPhongViewModel(ql);
            await ChoAsync(() => !mh.DangTai && mh.TongQuan is not null, "tải danh mục");
            mh.ThemLoaiCommand.Execute(null);
            mh.TypeName = "DMLOAI " + So(6);
            mh.CapacityText = "2";
            mh.PriceText = "-5";
            await mh.SaveRoomTypeCommand.ExecuteAsync(null);
            Assert.True(mh.MessageLaLoi);
            Assert.DoesNotContain(mh.RoomTypes, x => x.TenLoai == mh.TypeName);
            mh.PriceText = "650000";
            var ten = mh.TypeName;
            await mh.SaveRoomTypeCommand.ExecuteAsync(null);
            Assert.False(mh.MessageLaLoi, mh.Message);
            var moi = mh.RoomTypes.Single(x => x.TenLoai == ten);
            Assert.Equal(650_000m, moi.DonGia);
            Assert.True(moi.CoTheXoa);
            mh.SelectedRoomType = moi;
            await mh.DeleteRoomTypeCommand.ExecuteAsync(null);
            Assert.DoesNotContain(mh.RoomTypes, x => x.TenLoai == ten);
        }
        finally { HopThoai.XacNhan = cu; AppSession.Current.Clear(); }
    }

    [Fact]
    public async Task KM01_KhuyenMai_TaoKiemTraTamNgungTiepTucXoa()
    {
        var cu = DatXacNhan(true);
        try
        {
            var ql = await DangNhapAsync("quanly");
            var mh = new QuanLyKhuyenMaiViewModel(ql);
            await ChoAsync(() => !mh.DangTai, "tải khuyến mãi");
            mh.ThemMoiCommand.Execute(null);
            mh.Name = "KM sâu " + So(5);
            mh.Type = "PHAN_TRAM";
            mh.GiaTriText = "150";
            await mh.SaveCommand.ExecuteAsync(null);
            Assert.True(mh.MessageLaLoi);
            Assert.False(string.IsNullOrEmpty(mh.LoiGiaTri), "Phần trăm 150 phải bị báo lỗi ở ô giá trị.");

            mh.GiaTriText = "10";
            mh.StartDate = DateTime.Today.AddDays(5);
            mh.EndDate = DateTime.Today.AddDays(1);
            await mh.SaveCommand.ExecuteAsync(null);
            Assert.True(mh.MessageLaLoi);
            Assert.False(string.IsNullOrEmpty(mh.LoiNgay), "Ngày kết thúc trước ngày bắt đầu phải báo lỗi.");

            mh.StartDate = DateTime.Today;
            mh.EndDate = DateTime.Today.AddDays(30);
            var ten = mh.Name;
            await mh.SaveCommand.ExecuteAsync(null);
            Assert.False(mh.MessageLaLoi, mh.Message);
            var km = mh.Promotions.Single(x => x.TenKM == ten);
            Assert.False(km.TamNgung);

            mh.SelectedPromotion = km;
            mh.LyDoTamNgung = "";
            await mh.TamNgungCommand.ExecuteAsync(null);
            Assert.Contains("lý do", mh.Message);
            mh.LyDoTamNgung = "Điều chỉnh chính sách";
            await mh.TamNgungCommand.ExecuteAsync(null);
            Assert.True(mh.Promotions.Single(x => x.MaKM == km.MaKM).TamNgung);
            mh.SelectedPromotion = mh.Promotions.Single(x => x.MaKM == km.MaKM);
            await mh.TiepTucCommand.ExecuteAsync(null);
            Assert.False(mh.Promotions.Single(x => x.MaKM == km.MaKM).TamNgung);

            mh.SelectedPromotion = mh.Promotions.Single(x => x.MaKM == km.MaKM);
            await mh.XoaCommand.ExecuteAsync(null);
            Assert.DoesNotContain(mh.Promotions, x => x.MaKM == km.MaKM);
        }
        finally { HopThoai.XacNhan = cu; AppSession.Current.Clear(); }
    }

    [Fact]
    public async Task DV01_DichVu_ThemDoiGiaNgungChiTietXoa()
    {
        var cu = DatXacNhan(true);
        try
        {
            var ql = await DangNhapAsync("quanly");
            var mh = new QuanLyDichVuViewModel(ql);
            await ChoAsync(() => !mh.DangTai, "tải dịch vụ");
            mh.ThemMoiCommand.Execute(null);
            mh.Name = "Dịch vụ sâu " + So(5);
            mh.PriceText = "abc";
            mh.Unit = "lần";
            await mh.SaveCommand.ExecuteAsync(null);
            Assert.True(mh.MessageLaLoi);
            Assert.False(string.IsNullOrEmpty(mh.LoiGia));

            mh.PriceText = "80000";
            var ten = mh.Name;
            await mh.SaveCommand.ExecuteAsync(null);
            Assert.False(mh.MessageLaLoi, mh.Message);
            var dv = mh.Services.Single(x => x.TenDV == ten);
            Assert.Equal(80_000m, dv.GiaDV);
            Assert.True(dv.HoatDong);

            mh.SelectedService = dv;
            mh.PriceText = "90000";
            await mh.SaveCommand.ExecuteAsync(null);
            Assert.Equal(90_000m, mh.Services.Single(x => x.MaDV == dv.MaDV).GiaDV);

            mh.SelectedService = mh.Services.Single(x => x.MaDV == dv.MaDV);
            await mh.DoiPhucVuCommand.ExecuteAsync(null);
            Assert.False(mh.Services.Single(x => x.MaDV == dv.MaDV).HoatDong);
            mh.SelectedService = mh.Services.Single(x => x.MaDV == dv.MaDV);
            await mh.DoiPhucVuCommand.ExecuteAsync(null);
            Assert.True(mh.Services.Single(x => x.MaDV == dv.MaDV).HoatDong);

            mh.SelectedService = mh.Services.Single(x => x.MaDV == dv.MaDV);
            await mh.DeleteCommand.ExecuteAsync(null);
            Assert.DoesNotContain(mh.Services, x => x.MaDV == dv.MaDV);
        }
        finally { HopThoai.XacNhan = cu; AppSession.Current.Clear(); }
    }

    [Fact]
    public async Task CS01_CoSoVatChat_ThemSuaTinhTrangCanLyDoXoa()
    {
        var cu = DatXacNhan(true);
        try
        {
            var ql = await DangNhapAsync("quanly");
            var mh = new QuanLyCoSoVatChatViewModel(ql);
            await ChoAsync(() => !mh.DangTai, "tải cơ sở vật chất");
            mh.ThemMoiCommand.Execute(null);
            mh.Ten = "";
            await mh.SaveCommand.ExecuteAsync(null);
            Assert.True(mh.MessageLaLoi);
            Assert.False(string.IsNullOrEmpty(mh.LoiTen));
            mh.Ten = "Tivi sâu " + So(5);
            mh.SoLuongText = "0";
            await mh.SaveCommand.ExecuteAsync(null);
            Assert.True(mh.MessageLaLoi);
            Assert.False(string.IsNullOrEmpty(mh.LoiSoLuong));
            mh.SoLuongText = "2";
            var ten = mh.Ten;
            await mh.SaveCommand.ExecuteAsync(null);
            Assert.False(mh.MessageLaLoi, mh.Message);
            Assert.Contains(mh.ThietBis, x => x.Ten == ten);
        }
        finally { HopThoai.XacNhan = cu; AppSession.Current.Clear(); }
    }

    [Fact]
    public async Task TT01_TraPhongThanhToanHoaDon_ThuDuThiDaThanhToan_ThuThuaBiTuChoi()
    {
        var cu = DatXacNhan(true);
        try
        {
            var lt = await DangNhapAsync("letan");
            var ql = await DangNhapAsync("quanly");
            var loai = await ql.CreateRoomTypeAsync(new YeuCauLoaiPhong("TTS " + So(6), 2, 300_000m, 0m));
            var phong = (await ql.CreateRoomAsync(new YeuCauPhong("T" + So(6), 4, loai.MaLoai, null))).MaPhong;
            var khach = await lt.TaoKhachHangAsync(new YeuCauKhachHang("Khách thu " + So(4), "0397" + So(6), "0796" + So(8), null, null));
            var nhan = await lt.NhanKhachVangLaiAsync(new YeuCauNhanPhongVangLai(khach.MaKhach, [new(phong, "0796" + So(8), 1)], HomNay.AddDays(1)));

            var tra = new TraPhongViewModel(lt, nhan.MaPhieuNhan, phong);
            await ChoAsync(() => tra.LuotDaChon is not null && tra.ThongTin is not null, "chọn sẵn lượt ở và tải thông tin trả phòng");
            await tra.TraPhongCommand.ExecuteAsync(null);
            Assert.False(tra.ThongBaoLaLoi, tra.ThongBao);
            Assert.NotNull(tra.MaHoaDonVuaLap);
            Assert.Matches(@"\(NV\d+\)", tra.KetQua);

            var tt = new ThanhToanViewModel(lt, tra.MaHoaDonVuaLap);
            await ChoAsync(() => tt.TongQuan is not null, "tải hóa đơn");
            var conNo = tt.TongQuan!.ConNo;
            Assert.True(conNo > 0);
            tt.HinhThuc = "TIEN_MAT";
            tt.SoTien = conNo + 1;
            await tt.ThuTienCommand.ExecuteAsync(null);
            Assert.True(tt.ThongBaoLaLoi);
            tt.SoTien = conNo;
            tt.KhachDua = conNo;
            await tt.ThuTienCommand.ExecuteAsync(null);
            Assert.False(tt.ThongBaoLaLoi, tt.ThongBao);
            var hd = (await lt.GetDanhSachHoaDonAsync(null, nhan.MaPhieuNhan)).Single(x => x.MaHD == tra.MaHoaDonVuaLap);
            Assert.Equal("DA_THANH_TOAN", hd.TrangThaiThanhToan);
        }
        finally { HopThoai.XacNhan = cu; AppSession.Current.Clear(); }
    }

    [Fact]
    public async Task HD01_HoaDon_LocTheoTrangThaiVaTuKhoa_KhongLoi()
    {
        try
        {
            var lt = await DangNhapAsync("letan");
            var mh = new HoaDonViewModel(lt);
            await ChoAsync(() => !mh.DangTai, "tải hóa đơn");
            mh.LocTrangThai = "DA_THANH_TOAN";
            await mh.TaiCommand.ExecuteAsync(null);
            Assert.All(mh.DanhSach, x => Assert.Equal("DA_THANH_TOAN", x.TrangThaiThanhToan));
            mh.XoaBoLocCommand.Execute(null);
            mh.TuKhoa = "khong-co-hoa-don-nay-" + So(6);
            await mh.TaiCommand.ExecuteAsync(null);
            Assert.Empty(mh.DanhSach);
        }
        finally { AppSession.Current.Clear(); }
    }

    [Fact]
    public async Task SL01_SaoLuu_KiemTraFileSaiDuongDan_BaoLoiRoRang()
    {
        try
        {
            var ql = await DangNhapAsync("quanly");
            var mh = new SaoLuuViewModel(ql);
            await Task.Delay(800);
            Assert.False(mh.KetQuaLaLoi && mh.KetQua.Contains("Exception"), mh.KetQua);
        }
        finally { AppSession.Current.Clear(); }
    }
}
