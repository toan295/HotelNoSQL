using System.Net;
using System.Net.Http.Headers;
using HotelNoSQL.Api.DTOs.Stays;
using HotelNoSQL.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ReceptionistDeepRoomChangeTests : ReceptionistDeep2Base
{
    public ReceptionistDeepRoomChangeTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private static object Doi(string? phongMoi, string? ghiChu = "Khách yêu cầu đổi phòng LTDOI")
        => new { maPhongMoi = phongMoi, ghiChu };

    private Task<KetQua> DoiAsync(string pn, string phong, object body, AuthenticationHeaderValue? auth = null)
        => ThuAsync(HttpMethod.Post, $"{UrlLuot(pn, phong)}/change-room", auth ?? AuthLeTan, body);

    private Task<KetQua> XemTruocAsync(string pn, string phong, string? phongMoi, AuthenticationHeaderValue? auth = null)
        => ThuAsync(HttpMethod.Get, $"{UrlLuot(pn, phong)}/change-room-preview?maPhongMoi={phongMoi}", auth ?? AuthLeTan);

    private Task<KetQua> GiaHanAsync(string pn, string phong, DateOnly? ngay, string? lyDo = null, AuthenticationHeaderValue? auth = null)
        => ThuAsync(HttpMethod.Post, $"{UrlLuot(pn, phong)}/extend", auth ?? AuthLeTan, new { ngayTraMoi = ngay, lyDo });

    private Task<KetQua> XemTruocGiaHanAsync(string pn, string phong, DateOnly ngay, AuthenticationHeaderValue? auth = null)
        => ThuAsync(HttpMethod.Get, $"{UrlLuot(pn, phong)}/extend-preview?ngayTraMoi={ngay:yyyy-MM-dd}", auth ?? AuthLeTan);

    private Task<int> DemPhieuDoiAsync(string pn) => DocCsdlAsync(db => db.PhieuDoiPhongs.CountAsync(x => x.MaPhieuNhan == pn));



    [Fact]
    public async Task LTDOI02_DoiPhong_DuLieuSai_BaoDungLoiVaKhongDoiDuLieu()
    {
        await DangNhap2Async();
        var (maLoai, p) = await TaoLoaiPhongGiaAsync("LT DOI2", 500_000m, "LT221", "LT222", "LT223", "LT224", "LT225", "LT226", "LT227");
        var (_, pn) = await VangLaiNhanAsync(p[0], "0389200011", 1, 3);
        await DatTinhTrangAsync(p[2], TinhTrangPhong.VD);
        await DatTinhTrangAsync(p[3], TinhTrangPhong.OOO);
        await VangLaiNhanAsync(p[4], "0389200012");
        var khachGiu = await TaoKhachAsync(AuthLeTan, "0389200013");
        var giu = await TaoPhieuDatAsync(AuthLeTan, khachGiu, maLoai, 1, HomNay, HomNay.AddDays(1));
        var phongGiu = giu.PhongDaGiu[0].MaPhong;
        var truoc = await AnhChupAsync(giu.MaPhieuDat, p.ToArray());
        var truocDoi = await DemPhieuDoiAsync(pn);

        Mong("DOI-02a phòng mới rỗng", await DoiAsync(pn, p[0], Doi("")), HttpStatusCode.BadRequest, "THIEU_PHONG_MOI");
        MongLoi4xx("DOI-02a2 thiếu phòng mới", await ThuAsync(HttpMethod.Post, $"{UrlLuot(pn, p[0])}/change-room", AuthLeTan, raw: "{\"ghiChu\":\"x\"}"));
        Mong("DOI-02b phòng mới = phòng cũ", await DoiAsync(pn, p[0], Doi(p[0])), HttpStatusCode.BadRequest, "PHONG_MOI_TRUNG_PHONG_CU");
        Mong("DOI-02c thiếu lý do", await DoiAsync(pn, p[0], Doi(p[1], null)), HttpStatusCode.BadRequest, "THIEU_LY_DO");
        Mong("DOI-02c2 lý do rỗng", await DoiAsync(pn, p[0], Doi(p[1], "")), HttpStatusCode.BadRequest, "THIEU_LY_DO");
        Mong("DOI-02c3 lý do toàn khoảng trắng", await DoiAsync(pn, p[0], Doi(p[1], "    ")), HttpStatusCode.BadRequest, "THIEU_LY_DO");
        MongLoi4xx("DOI-02c4 lý do 256 ký tự", await DoiAsync(pn, p[0], Doi(p[1], new string('x', 256))));
        Mong("DOI-02d phòng mới không tồn tại", await DoiAsync(pn, p[0], Doi("P-KHONG-CO")), HttpStatusCode.NotFound, "KHONG_TIM_THAY_PHONG");
        Mong("DOI-02e phòng mới chưa dọn", await DoiAsync(pn, p[0], Doi(p[2])), HttpStatusCode.Conflict, "PHONG_CHUA_SAN_SANG");
        Mong("DOI-02f phòng mới đang bảo trì", await DoiAsync(pn, p[0], Doi(p[3])), HttpStatusCode.Conflict, "PHONG_CHUA_SAN_SANG");
        Mong("DOI-02g phòng mới đang có khách", await DoiAsync(pn, p[0], Doi(p[4])), HttpStatusCode.Conflict, "PHONG_CHUA_SAN_SANG");
        if (await TinhTrangAsync(phongGiu) == "VC" && phongGiu != p[0])
            Mong("DOI-02h phòng mới đã giữ cho khách đến hôm nay", await DoiAsync(pn, p[0], Doi(phongGiu)), HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");
        Mong("DOI-02i phiếu nhận không tồn tại", await DoiAsync("CI-KHONG-CO", p[0], Doi(p[1])), HttpStatusCode.NotFound, "KHONG_TIM_THAY_LUOT_LUU_TRU");
        Mong("DOI-02j phòng cũ không thuộc phiếu nhận", await DoiAsync(pn, p[6], Doi(p[1])), HttpStatusCode.NotFound, "KHONG_TIM_THAY_LUOT_LUU_TRU");
        MongLoi4xx("DOI-02l body rỗng", await ThuAsync(HttpMethod.Post, $"{UrlLuot(pn, p[0])}/change-room", AuthLeTan, raw: ""));
        MongLoi4xx("DOI-02l2 JSON hỏng", await ThuAsync(HttpMethod.Post, $"{UrlLuot(pn, p[0])}/change-room", AuthLeTan, raw: "{\"maPhongMoi\":"));
        KhangBang("DOI-02m", truoc, await AnhChupAsync(giu.MaPhieuDat, p.ToArray()), "sau cả chuỗi lỗi các phòng và phiếu không đổi");
        KhangBang("DOI-02m2", truocDoi, await DemPhieuDoiAsync(pn), "không sinh phiếu đổi rác");

        var (_, pBe) = await TaoLoaiTuyChinhAsync("LT DOI2S", 1, 300_000m, 50_000m, "LT231");
        var (_, pG) = await TaoLoaiPhongGiaAsync("LT DOI2G", 500_000m, "LT232", "LT233", "LT234");
        var (_, pn3) = await VangLaiNhanAsync(pG[0], "0389200014", 3, 2);
        Mong("DOI-02n 3 người sang phòng tối đa 2", await DoiAsync(pn3, pG[0], Doi(pBe[0])), HttpStatusCode.Conflict, "VUOT_SUC_CHUA");
        var xt = await XemTruocAsync(pn3, pG[0], pBe[0]);
        if (xt.Status == HttpStatusCode.OK)
        {
            var d = xt.Doc<ChangeRoomPreviewDto>()!;
            KhangBang("DOI-02n2", false, d.CoTheDoi, "xem trước cũng báo không đổi được");
            KhangBang("DOI-02n3", "VUOT_SUC_CHUA", d.MaLoi, "mã lỗi xem trước");
        }

        var (_, pnTra) = await VangLaiNhanAsync(p[6], "0389200015");
        await TraPhongAsync(pnTra, p[6]);
        await DatTinhTrangAsync(p[6], TinhTrangPhong.VC);
        Mong("DOI-02o lượt đã trả phòng", await DoiAsync(pnTra, p[6], Doi(p[5])), HttpStatusCode.Conflict, "LUOT_LUU_TRU_DA_KET_THUC");

        var (_, pnQ) = await VangLaiNhanAsync(pG[1], "0389200016", 1, 2);
        Mong("DOI-02p đổi đi lần một", await DoiAsync(pnQ, pG[1], Doi(pG[2])), HttpStatusCode.OK);
        await DatTinhTrangAsync(pG[1], TinhTrangPhong.VC);
        Mong("DOI-02q quay lại phòng đã ở trong cùng lượt", await DoiAsync(pnQ, pG[2], Doi(pG[1])), HttpStatusCode.Conflict, "PHONG_DA_TUNG_O_TRONG_LUOT");
        KhangBang("DOI-02r", "OC", await TinhTrangAsync(pG[2]), "khách vẫn ở phòng thứ hai");
        KetThuc();
    }


    [Fact]
    public async Task LTDOI03_DoiPhong_ThaoTacDung_NangHaNgangHang()
    {
        await DangNhap2Async();
        var (_, thap) = await TaoLoaiTuyChinhAsync("LT DOI3 THAP", 2, 500_000m, 100_000m, "LT241", "LT242", "LT243");
        var (_, cao) = await TaoLoaiTuyChinhAsync("LT DOI3 CAO", 2, 800_000m, 100_000m, "LT244", "LT245");

        var (khach, pn) = await VangLaiNhanAsync(thap[0], "0389200021", 2, 3);
        var kq = await DoiAsync(pn, thap[0], Doi(cao[0], "Khách muốn phòng đẹp hơn LTDOI03"));
        Mong("DOI-03a nâng hạng", kq, HttpStatusCode.OK);
        if (kq.Status == HttpStatusCode.OK)
        {
            var r = kq.Doc<ChangeRoomResultDto>()!;
            KhangBang("DOI-03b", "NANG_HANG", r.LoaiDoi, "loại đổi");
            KhangBang("DOI-03b2", 300_000m, r.ChenhLechGia, "chênh lệch đơn giá/đêm");
            KhangBang("DOI-03b3", "VD", r.TinhTrangPhongCu, "phòng cũ trong kết quả");
            KhangBang("DOI-03b4", "OC", r.TinhTrangPhongMoi, "phòng mới trong kết quả");
            Khang("DOI-03b5", r.MaPhieuDoi.StartsWith($"RM{HomNay:yyyyMMdd}-"), $"mã phiếu đổi có dạng RMyyyyMMdd-nnnn, thực tế {r.MaPhieuDoi}");
            KhangBang("DOI-03c", "VD", await TinhTrangAsync(thap[0]), "phòng cũ");
            KhangBang("DOI-03c2", "OC", await TinhTrangAsync(cao[0]), "phòng mới");
            var luots = await DocCsdlAsync(db => db.ChiTietPhieuNhans.Where(x => x.MaPhieuNhan == pn).OrderBy(x => x.MaPhong).Select(x => new { x.MaPhong, x.TrangThai, x.NgayTra, x.DonGia, x.SoNguoi, x.NgayTraDuKien }).ToListAsync());
            KhangBang("DOI-03d", 2, luots.Count, "lượt cũ được giữ làm lịch sử + lượt mới");
            var cu = luots.FirstOrDefault(x => x.MaPhong == thap[0]);
            var moi = luots.FirstOrDefault(x => x.MaPhong == cao[0]);
            Khang("DOI-03d2", cu is not null && cu.TrangThai == TrangThaiChiTietPhieuNhan.DA_TRA_PHONG && cu.NgayTra == HomNay, "lượt cũ đóng hôm nay");
            Khang("DOI-03d3", moi is not null && moi.TrangThai == TrangThaiChiTietPhieuNhan.DANG_O && moi.DonGia == 800_000m && moi.SoNguoi == 2 && moi.NgayTraDuKien == HomNay.AddDays(3), "lượt mới mở: giá 800.000, 2 người, giữ ngày trả dự kiến");
            var folio = await FolioAsync(pn, cao[0]);
            KhangBang("DOI-03e", 800_000m, folio.TongHopFolio.TienPhong, "đổi trong ngày nhận: phòng cũ 0 đêm, phòng mới 1 đêm");
            Khang("DOI-03e2", folio.ChiTiet.Count(x => x.LoaiKhoanMuc == "TIEN_PHONG") == 1, "folio chỉ còn một dòng tiền phòng");
            var nk = await NhatKyAsync($"q={pn}");
            var dong = nk.FirstOrDefault(x => x.HanhDong == "DOI_PHONG");
            Khang("DOI-03f", dong is not null && dong.TaiKhoan == "letan" && (dong.ChiTiet ?? "").Contains("Khách muốn phòng đẹp hơn LTDOI03") && (dong.ChiTiet ?? "").Contains("NANG_HANG"), "nhật ký ghi người đổi, lý do, loại đổi");
            var phieuDoi = await DocCsdlAsync(db => db.PhieuDoiPhongs.Where(x => x.MaPhieuNhan == pn).Select(x => new { x.MaPhongCu, x.MaPhongMoi, x.ChenhLechGia, x.GhiChu }).ToListAsync());
            Khang("DOI-03g", phieuDoi.Count == 1 && phieuDoi[0].MaPhongCu == thap[0] && phieuDoi[0].MaPhongMoi == cao[0] && phieuDoi[0].ChenhLechGia == 300_000m, "phiếu đổi lưu đúng phòng cũ / mới / chênh lệch");

            Mong("DOI-03h hạ hạng thiếu lý do", await DoiAsync(pn, cao[0], Doi(thap[1], null)), HttpStatusCode.BadRequest, "THIEU_LY_DO");
            var ha = await DoiAsync(pn, cao[0], Doi(thap[1], "Khách chê giá cao LTDOI03"));
            Mong("DOI-03i hạ hạng", ha, HttpStatusCode.OK);
            if (ha.Status == HttpStatusCode.OK)
            {
                var r2 = ha.Doc<ChangeRoomResultDto>()!;
                KhangBang("DOI-03j", "HA_HANG", r2.LoaiDoi, "loại đổi");
                KhangBang("DOI-03j2", -300_000m, r2.ChenhLechGia, "chênh lệch âm");
                var f2 = await FolioAsync(pn, thap[1]);
                KhangBang("DOI-03k", 500_000m, f2.TongHopFolio.TienPhong, "đổi tiếp trong ngày: chỉ tính phòng cuối 1 đêm");
                KhangBang("DOI-03k2", 3, await DocCsdlAsync(db => db.ChiTietPhieuNhans.CountAsync(x => x.MaPhieuNhan == pn)), "ba lượt trong lịch sử");
            }

            var ng = await DoiAsync(pn, thap[1], Doi(thap[2], "Phòng ồn LTDOI03"));
            Mong("DOI-03l ngang hạng", ng, HttpStatusCode.OK);
            if (ng.Status == HttpStatusCode.OK)
            {
                var r3 = ng.Doc<ChangeRoomResultDto>()!;
                KhangBang("DOI-03m", "NGANG_HANG", r3.LoaiDoi, "loại đổi");
                KhangBang("DOI-03m2", 0m, r3.ChenhLechGia, "không chênh lệch");
                KhangBang("DOI-03m3", 500_000m, (await FolioAsync(pn, thap[2])).TongHopFolio.TienPhong, "tiền phòng không đổi");
            }
        }
        _ = khach;
        KetThuc();
    }


    [Fact]
    public async Task LTDOI04_XemTruocDoiPhong_KhongGhiGiVaKhopDoiThat()
    {
        await DangNhap2Async();
        var (_, thap) = await TaoLoaiTuyChinhAsync("LT DOI4 THAP", 2, 500_000m, 100_000m, "LT251", "LT252");
        var (_, cao) = await TaoLoaiTuyChinhAsync("LT DOI4 CAO", 2, 900_000m, 150_000m, "LT253", "LT254");
        var (khach, pn) = await VangLaiNhanAsync(thap[0], "0389200031", 2, 4);

        var truoc = await AnhChupAsync(null, thap[0], thap[1], cao[0], cao[1]);
        var khong = await XemTruocAsync(pn, thap[0], null);
        Mong("DOI-04a chưa chọn phòng mới", khong, HttpStatusCode.OK);
        if (khong.Status == HttpStatusCode.OK)
        {
            var d = khong.Doc<ChangeRoomPreviewDto>()!;
            KhangBang("DOI-04a2", false, d.CoTheDoi, "chưa chọn phòng thì chưa đổi được");
            Khang("DOI-04a3", !string.IsNullOrWhiteSpace(d.HuongDan), "có hướng dẫn chọn phòng");
            KhangBang("DOI-04a4", khach, d.MaKhach, "đúng khách");
            KhangBang("DOI-04a5", thap[0], d.MaPhongCu, "đúng phòng cũ");
            KhangBang("DOI-04a6", 500_000m, d.DonGiaCu, "đơn giá hiện tại");
            KhangBang("DOI-04a7", 4, d.SoDemConLai, "số đêm còn lại tới ngày trả dự kiến");
        }
        var nang = await XemTruocAsync(pn, thap[0], cao[0]);
        Mong("DOI-04b xem trước nâng hạng", nang, HttpStatusCode.OK);
        ChangeRoomPreviewDto? dn = null;
        if (nang.Status == HttpStatusCode.OK)
        {
            dn = nang.Doc<ChangeRoomPreviewDto>()!;
            KhangBang("DOI-04c", true, dn.CoTheDoi, "đổi được");
            KhangBang("DOI-04c2", "NANG_HANG", dn.LoaiDoi, "loại đổi");
            KhangBang("DOI-04c3", 900_000m, dn.DonGiaApDung, "đơn giá áp dụng");
            KhangBang("DOI-04c4", 400_000m, dn.ChenhLechMoiDem, "chênh lệch mỗi đêm");
            KhangBang("DOI-04c5", 1_600_000m, dn.TacDongTong, "tác động tổng = 400.000 × 4 đêm (cùng phụ thu người)");
        }
        KhangBang("DOI-04d", truoc, await AnhChupAsync(null, thap[0], thap[1], cao[0], cao[1]), "xem trước không đổi trạng thái phòng");
        KhangBang("DOI-04d2", 0, await DemPhieuDoiAsync(pn), "xem trước không sinh phiếu đổi");
        KhangBang("DOI-04d3", 0, await DemNhatKyAsync("DOI_PHONG", pn), "xem trước không ghi nhật ký đổi phòng");

        await DatTinhTrangAsync(cao[1], TinhTrangPhong.VD);
        var bẩn = await XemTruocAsync(pn, thap[0], cao[1]);
        Mong("DOI-04e phòng chưa dọn", bẩn, HttpStatusCode.OK);
        if (bẩn.Status == HttpStatusCode.OK)
        {
            var d = bẩn.Doc<ChangeRoomPreviewDto>()!;
            KhangBang("DOI-04e2", false, d.CoTheDoi, "phòng bẩn không đổi được");
            KhangBang("DOI-04e3", "PHONG_CHUA_SAN_SANG", d.MaLoi, "mã lỗi");
            Khang("DOI-04e4", !string.IsNullOrWhiteSpace(d.LyDoKhongDoi), "có lý do bằng chữ");
        }
        await DatTinhTrangAsync(cao[1], TinhTrangPhong.VC);
        var la = await XemTruocAsync(pn, thap[0], "P-KHONG-CO");
        Mong("DOI-04f phòng lạ", la, HttpStatusCode.OK);
        if (la.Status == HttpStatusCode.OK) KhangBang("DOI-04f2", "KHONG_TIM_THAY_PHONG", la.Doc<ChangeRoomPreviewDto>()!.MaLoi, "mã lỗi phòng lạ");
        var chinhNo = await XemTruocAsync(pn, thap[0], thap[0]);
        Mong("DOI-04g phòng mới = phòng cũ", chinhNo, HttpStatusCode.OK);
        if (chinhNo.Status == HttpStatusCode.OK) KhangBang("DOI-04g2", false, chinhNo.Doc<ChangeRoomPreviewDto>()!.CoTheDoi, "không đổi sang chính nó");
        Mong("DOI-04h lượt lạ", await XemTruocAsync("CI-KHONG-CO", thap[0], cao[0]), HttpStatusCode.NotFound, "KHONG_TIM_THAY_LUOT_LUU_TRU");
        Mong("DOI-04h2 phòng cũ lạ", await XemTruocAsync(pn, "P-KHONG-CO", cao[0]), HttpStatusCode.NotFound, "KHONG_TIM_THAY_LUOT_LUU_TRU");

        var that = await DoiAsync(pn, thap[0], Doi(cao[0], "Đổi theo xem trước LTDOI04"));
        Mong("DOI-04i đổi thật", that, HttpStatusCode.OK);
        if (that.Status == HttpStatusCode.OK && dn is not null)
        {
            var r = that.Doc<ChangeRoomResultDto>()!;
            KhangBang("DOI-04j", dn.LoaiDoi, r.LoaiDoi, "loại đổi khớp xem trước");
            KhangBang("DOI-04j2", dn.ChenhLechMoiDem, r.ChenhLechGia, "chênh lệch khớp xem trước");
        }
        var sau = await XemTruocAsync(pn, thap[0], thap[1]);
        Mong("DOI-04k xem trước lượt đã đổi đi", sau, HttpStatusCode.OK);
        if (sau.Status == HttpStatusCode.OK)
        {
            var d = sau.Doc<ChangeRoomPreviewDto>()!;
            KhangBang("DOI-04k2", false, d.CoTheDoi, "lượt cũ đã đóng không đổi nữa");
            KhangBang("DOI-04k3", "LUOT_LUU_TRU_DA_KET_THUC", d.MaLoi, "mã lỗi");
        }
        KetThuc();
    }


    [Fact]
    public async Task LTDOI05_PhongMoiCoPhieuDatNhungNgaySau()
    {
        await DangNhap2Async();
        var (_, cu) = await TaoLoaiPhongGiaAsync("LT DOI5 CU", 500_000m, "LT261", "LT262", "LT263", "LT264");
        var (loaiB, pB) = await TaoLoaiPhongGiaAsync("LT DOI5 B", 500_000m, "LT265");
        var (loaiC, pC) = await TaoLoaiPhongGiaAsync("LT DOI5 C", 500_000m, "LT266");
        var (loaiD, pD) = await TaoLoaiPhongGiaAsync("LT DOI5 D", 500_000m, "LT267");
        var (loaiE, pE) = await TaoLoaiPhongGiaAsync("LT DOI5 E", 500_000m, "LT268");
        var chu = await TaoKhachAsync(AuthLeTan, "0389200041");

        await TaoPhieuDatAsync(AuthLeTan, chu, loaiB, 1, HomNay.AddDays(1), HomNay.AddDays(2));
        var (_, pn1) = await VangLaiNhanAsync(cu[0], "0389200042", 1, 3);
        Mong("DOI-05a phòng mới có phiếu đặt đón ngày mai", await DoiAsync(pn1, cu[0], Doi(pB[0])), HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");
        var xt = await XemTruocAsync(pn1, cu[0], pB[0]);
        if (xt.Status == HttpStatusCode.OK)
        {
            var d = xt.Doc<ChangeRoomPreviewDto>()!;
            KhangBang("DOI-05a2", false, d.CoTheDoi, "xem trước báo không đổi được");
            KhangBang("DOI-05a3", "ROOM_NOT_AVAILABLE", d.MaLoi, "mã lỗi xem trước");
        }
        KhangBang("DOI-05a4", "OC", await TinhTrangAsync(cu[0]), "phòng cũ vẫn có khách");
        KhangBang("DOI-05a5", "VC", await TinhTrangAsync(pB[0]), "phòng B vẫn trống");

        await TaoPhieuDatAsync(AuthLeTan, chu, loaiC, 1, HomNay.AddDays(5), HomNay.AddDays(6));
        var (_, pn2) = await VangLaiNhanAsync(cu[1], "0389200043", 1, 3);
        Mong("DOI-05b phòng mới có phiếu đặt sau ngày trả của khách", await DoiAsync(pn2, cu[1], Doi(pC[0])), HttpStatusCode.OK);

        await TaoPhieuDatAsync(AuthLeTan, chu, loaiD, 1, HomNay.AddDays(3), HomNay.AddDays(4));
        var (_, pn3) = await VangLaiNhanAsync(cu[2], "0389200044", 1, 3);
        Mong("DOI-05c phòng mới có phiếu đặt đón đúng ngày khách trả", await DoiAsync(pn3, cu[2], Doi(pD[0])), HttpStatusCode.OK);

        var huy = await TaoPhieuDatAsync(AuthLeTan, chu, loaiE, 1, HomNay.AddDays(1), HomNay.AddDays(2));
        await HuyPhieuAsync(huy.MaPhieuDat);
        var (_, pn4) = await VangLaiNhanAsync(cu[3], "0389200045", 1, 3);
        Mong("DOI-05d phòng mới có phiếu đặt đã hủy", await DoiAsync(pn4, cu[3], Doi(pE[0])), HttpStatusCode.OK);
        KetThuc();
    }


    [Fact]
    public async Task LTDOI06_NangHangLuonThuChenhLech_KhongConGiayPhepMienPhi()
    {
        await DangNhap2Async();
        var (_, thap) = await TaoLoaiTuyChinhAsync("LT DOI6 THAP", 2, 500_000m, 100_000m, "LT271", "LT272");
        var (_, cao) = await TaoLoaiTuyChinhAsync("LT DOI6 CAO", 2, 800_000m, 100_000m, "LT273", "LT274");
        var (_, pn) = await VangLaiNhanAsync(thap[0], "0389200051", 1, 3);

        var xt = await XemTruocAsync(pn, thap[0], cao[0]);
        Mong("DOI-06a xem trước nâng hạng", xt, HttpStatusCode.OK);
        if (xt.Status == HttpStatusCode.OK)
        {
            var d = xt.Doc<ChangeRoomPreviewDto>()!;
            KhangBang("DOI-06b", "NANG_HANG", d.LoaiDoi, "loại đổi");
            KhangBang("DOI-06c", 800_000m, d.DonGiaApDung, "đơn giá áp dụng theo bảng giá phòng mới");
            Khang("DOI-06d", (d.HuongDan ?? "").Contains("CÓ TÍNH TIỀN") && !(d.HuongDan ?? "").Contains("miễn phí", StringComparison.OrdinalIgnoreCase), d.HuongDan);
        }

        var doi = await DoiAsync(pn, thap[0], new { maPhongMoi = cao[0], ghiChu = "Khách muốn phòng đẹp hơn", maYeuCauNangHang = 1 });
        Mong("DOI-06e đổi phòng", doi, HttpStatusCode.OK);
        if (doi.Status == HttpStatusCode.OK)
        {
            var r = doi.Doc<ChangeRoomResultDto>()!;
            KhangBang("DOI-06f", "NANG_HANG", r.LoaiDoi, "loại đổi");
            KhangBang("DOI-06g", 300_000m, r.ChenhLechGia, "chênh lệch đơn giá/đêm");
        }
        Mong("DOI-06h không còn endpoint phê duyệt", await ThuAsync(HttpMethod.Post, "/api/v1/approvals", AuthLeTan, new { loai = "NANG_HANG_MIEN_PHI", maThamChieu = pn, maPhong = thap[0], maPhongMoi = cao[0], lyDo = "x" }), HttpStatusCode.NotFound);
        KetThuc();
    }


    [Fact]
    public async Task LTDOI07_DongThoi_KhongBaoGioHaiKhachCungMotPhong()
    {
        await DangNhap2Async();
        var (_, p) = await TaoLoaiPhongGiaAsync("LT DOI7", 500_000m, "LT281", "LT282", "LT283", "LT284", "LT285");
        var (_, pn1) = await VangLaiNhanAsync(p[0], "0389200061", 1, 2);
        var (_, pn2) = await VangLaiNhanAsync(p[1], "0389200062", 1, 2);

        var kq = await ChayDongThoiAsync(6, i => i % 2 == 0
            ? GuiAsync(HttpMethod.Post, $"{UrlLuot(pn1, p[0])}/change-room", AuthLeTan, Doi(p[2]))
            : GuiAsync(HttpMethod.Post, $"{UrlLuot(pn2, p[1])}/change-room", AuthLeTan2, Doi(p[2])));
        KhangBang("DOI-07a", 1, kq.Count(x => x.Status == HttpStatusCode.OK), "đúng 1 lần đổi thành công\n" + MoTa(kq));
        Khang("DOI-07a2", kq.All(x => (int)x.Status < 500), "không lỗi 500\n" + MoTa(kq));
        KhangBang("DOI-07b", 1, await DemLuotDangOAsync(p[2]), "phòng đích chỉ có 1 khách");
        var dangO = await DocCsdlAsync(db => db.ChiTietPhieuNhans.CountAsync(x => (x.MaPhieuNhan == pn1 || x.MaPhieuNhan == pn2) && x.TrangThai == TrangThaiChiTietPhieuNhan.DANG_O));
        KhangBang("DOI-07b2", 2, dangO, "mỗi khách vẫn đúng 1 lượt đang ở");

        var (_, pn3) = await VangLaiNhanAsync(p[3], "0389200063", 1, 2);
        var kq2 = await ChayDongThoiAsync(6, i => GuiAsync(HttpMethod.Post, $"{UrlLuot(pn3, p[3])}/change-room", i % 2 == 0 ? AuthLeTan : AuthLeTan2, Doi(i < 3 ? p[4] : "P-KHONG-CO")));
        KhangBang("DOI-07c", 1, kq2.Count(x => x.Status == HttpStatusCode.OK), "đúng 1 lần đổi thành công\n" + MoTa(kq2));
        Khang("DOI-07c2", kq2.All(x => (int)x.Status < 500), "không lỗi 500\n" + MoTa(kq2));
        KhangBang("DOI-07d", 1, await DocCsdlAsync(db => db.ChiTietPhieuNhans.CountAsync(x => x.MaPhieuNhan == pn3 && x.TrangThai == TrangThaiChiTietPhieuNhan.DANG_O)), "khách chỉ có 1 lượt đang ở");
        KhangBang("DOI-07d2", 1, await DemPhieuDoiAsync(pn3), "chỉ 1 phiếu đổi");
        KetThuc();
    }


    [Fact]
    public async Task LTDOI08_GiaHan_DuLieuSai_BaoDungLoi()
    {
        await DangNhap2Async();
        var (_, p) = await TaoLoaiPhongGiaAsync("LT DOI8", 500_000m, "LT291", "LT292");
        var (loaiB, pB) = await TaoLoaiPhongGiaAsync("LT DOI8 B", 500_000m, "LT293");
        var (_, pn) = await VangLaiNhanAsync(p[0], "0389200071", 1, 1);
        var chu = await TaoKhachAsync(AuthLeTan, "0389200072");
        var truoc = (await LayAsync<List<StaySummaryDto>>($"/api/v1/stays?maPhong={p[0]}", AuthLeTan)).Single().NgayTraDuKien;

        Mong("DOI-08a ngày trả mới là hôm nay", await GiaHanAsync(pn, p[0], HomNay), HttpStatusCode.BadRequest, "NGAY_TRA_KHONG_HOP_LE");
        Mong("DOI-08a2 ngày trả mới ở quá khứ", await GiaHanAsync(pn, p[0], HomNay.AddDays(-2)), HttpStatusCode.BadRequest, "NGAY_TRA_KHONG_HOP_LE");
        Mong("DOI-08b bằng ngày trả hiện tại", await GiaHanAsync(pn, p[0], HomNay.AddDays(1)), HttpStatusCode.BadRequest, "NGAY_TRA_KHONG_HOP_LE");
        Mong("DOI-08c quá 90 đêm", await GiaHanAsync(pn, p[0], HomNay.AddDays(91)), HttpStatusCode.BadRequest, "SO_DEM_QUA_DAI");
        Mong("DOI-08d thiếu ngày trả mới", await ThuAsync(HttpMethod.Post, $"{UrlLuot(pn, p[0])}/extend", AuthLeTan, new { }), HttpStatusCode.BadRequest, "NGAY_TRA_KHONG_HOP_LE");
        MongLoi4xx("DOI-08e ngày sai định dạng", await ThuAsync(HttpMethod.Post, $"{UrlLuot(pn, p[0])}/extend", AuthLeTan, raw: "{\"ngayTraMoi\":\"2026-13-40\"}"));
        MongLoi4xx("DOI-08f body rỗng", await ThuAsync(HttpMethod.Post, $"{UrlLuot(pn, p[0])}/extend", AuthLeTan, raw: ""));
        MongLoi4xx("DOI-08g lý do 256 ký tự", await GiaHanAsync(pn, p[0], HomNay.AddDays(2), new string('x', 256)));
        Mong("DOI-08h lượt lạ", await GiaHanAsync("CI-KHONG-CO", p[0], HomNay.AddDays(2)), HttpStatusCode.NotFound, "KHONG_TIM_THAY_LUOT_LUU_TRU");
        Mong("DOI-08h2 phòng không thuộc phiếu", await GiaHanAsync(pn, p[1], HomNay.AddDays(2)), HttpStatusCode.NotFound, "KHONG_TIM_THAY_LUOT_LUU_TRU");
        KhangBang("DOI-08i", truoc, (await LayAsync<List<StaySummaryDto>>($"/api/v1/stays?maPhong={p[0]}", AuthLeTan)).Single().NgayTraDuKien, "ngày trả không đổi sau các lần lỗi");
        KhangBang("DOI-08i2", 0, await DemNhatKyAsync("GIA_HAN", pn), "không ghi nhật ký gia hạn khi lỗi");

        await TaoPhieuDatAsync(AuthLeTan, chu, loaiB, 1, HomNay.AddDays(3), HomNay.AddDays(4));
        var (_, pnB) = await VangLaiNhanAsync(pB[0], "0389200073", 1, 1);
        Mong("DOI-08j gia hạn chồng lên phiếu đặt đón +3", await GiaHanAsync(pnB, pB[0], HomNay.AddDays(4)), HttpStatusCode.Conflict, "ROOM_NOT_AVAILABLE");
        var xt = await XemTruocGiaHanAsync(pnB, pB[0], HomNay.AddDays(4));
        if (xt.Status == HttpStatusCode.OK)
        {
            var d = xt.Doc<ExtendPreviewDto>()!;
            KhangBang("DOI-08k", false, d.CoTheGiaHan, "xem trước báo không gia hạn được");
            KhangBang("DOI-08k2", HomNay.AddDays(3), d.NgayToiDaGiaHan, "ngày tối đa gia hạn = ngày phiếu kế tiếp đón");
            Khang("DOI-08k3", !string.IsNullOrWhiteSpace(d.MaPhieuDatKeTiep), "nêu mã phiếu đặt kế tiếp");
        }
        else Mong("DOI-08k xem trước", xt, HttpStatusCode.OK);
        Mong("DOI-08l gia hạn tới đúng ngày phiếu kế tiếp đón", await GiaHanAsync(pnB, pB[0], HomNay.AddDays(3)), HttpStatusCode.OK);

        await TraPhongAsync(pn, p[0]);
        Mong("DOI-08m lượt đã trả phòng", await GiaHanAsync(pn, p[0], HomNay.AddDays(3)), HttpStatusCode.Conflict, "LUOT_LUU_TRU_DA_KET_THUC");
        var xt2 = await XemTruocGiaHanAsync(pn, p[0], HomNay.AddDays(3));
        if (xt2.Status == HttpStatusCode.OK) KhangBang("DOI-08m2", false, xt2.Doc<ExtendPreviewDto>()!.CoTheGiaHan, "xem trước lượt đã trả");
        Mong("DOI-08n xem trước lượt lạ", await XemTruocGiaHanAsync("CI-KHONG-CO", p[0], HomNay.AddDays(3)), HttpStatusCode.NotFound, "KHONG_TIM_THAY_LUOT_LUU_TRU");
        KetThuc();
    }


    [Fact]
    public async Task LTDOI09_GiaHan_ThaoTacDung_TienVaNgay()
    {
        await DangNhap2Async();
        var (_, p) = await TaoLoaiPhongGiaAsync("LT DOI9", 500_000m, "LT301", "LT302");
        var (khach, pn) = await VangLaiNhanAsync(p[0], "0389200081", 2, 1);
        var ngayMoi = HomNay.AddDays(3);

        var xt = await XemTruocGiaHanAsync(pn, p[0], ngayMoi);
        Mong("DOI-09a xem trước gia hạn", xt, HttpStatusCode.OK);
        ExtendPreviewDto? d = null;
        if (xt.Status == HttpStatusCode.OK)
        {
            d = xt.Doc<ExtendPreviewDto>()!;
            KhangBang("DOI-09b", true, d.CoTheGiaHan, "gia hạn được");
            KhangBang("DOI-09b2", 2, d.SoDemThem, "từ +1 đến +3 là 2 đêm");
            KhangBang("DOI-09b3", 1_000_000m, d.TienThemDuKien, "tiền thêm = 2 × 500.000");
            KhangBang("DOI-09b4", HomNay.AddDays(1), d.NgayTraDuKienCu, "ngày trả cũ");
            Khang("DOI-09b5", d.NgayToiDaGiaHan is null, "không có phiếu kế tiếp → không giới hạn");
        }
        KhangBang("DOI-09c", 0, await DemNhatKyAsync("GIA_HAN", pn), "xem trước không ghi nhật ký");

        var kq = await GiaHanAsync(pn, p[0], ngayMoi, "Khách ở thêm LTDOI09");
        Mong("DOI-09d gia hạn", kq, HttpStatusCode.OK);
        if (kq.Status == HttpStatusCode.OK)
        {
            var r = kq.Doc<ExtendStayResultDto>()!;
            KhangBang("DOI-09e", 2, r.SoDemThem, "số đêm thêm");
            KhangBang("DOI-09e2", 1_000_000m, r.TienThemDuKien, "tiền thêm");
            KhangBang("DOI-09e3", ngayMoi, r.NgayTraDuKienMoi, "ngày trả mới");
            if (d is not null) KhangBang("DOI-09e4", d.TienThemDuKien, r.TienThemDuKien, "kết quả khớp xem trước");
            var ds = await LayAsync<List<StaySummaryDto>>($"/api/v1/stays?maPhong={p[0]}", AuthLeTan);
            KhangBang("DOI-09f", ngayMoi, ds.Single().NgayTraDuKien, "danh sách đang ở thấy ngày trả mới");
            var info = await InfoTraAsync(pn, p[0]);
            KhangBang("DOI-09f2", ngayMoi, info.NgayTraDuKien, "màn trả phòng thấy ngày trả mới");
            KhangBang("DOI-09f3", "SOM", info.ThoiDiemTra, "hôm nay còn trước ngày trả mới");
            var nk = await NhatKyAsync($"q={pn}");
            var dong = nk.FirstOrDefault(x => x.HanhDong == "GIA_HAN");
            Khang("DOI-09g", dong is not null && dong.TaiKhoan == "letan" && (dong.ChiTiet ?? "").Contains("Khách ở thêm LTDOI09") && (dong.ChiTiet ?? "").Contains("soDemThem=2"), "nhật ký ghi người, số đêm, lý do");
            Mong("DOI-09h gia hạn tiếp lần hai", await GiaHanAsync(pn, p[0], HomNay.AddDays(5)), HttpStatusCode.OK);
            Mong("DOI-09i gia hạn lùi lại (ngắn hơn)", await GiaHanAsync(pn, p[0], HomNay.AddDays(4)), HttpStatusCode.BadRequest, "NGAY_TRA_KHONG_HOP_LE");
            await LuiNgayNhanAsync(pn, 4);
            var f = await FolioAsync(pn, p[0]);
            KhangBang("DOI-09j", 2_000_000m, f.TongHopFolio.TienPhong, "ở 4 đêm × 500.000");
            KhangBang("DOI-09j2", 2 * 100_000m * 4 * 0, f.TongHopFolio.PhuThu, "2 người trong phòng tiêu chuẩn 2: không phụ thu");
        }

        var kh = await TaoKhachAsync(AuthLeTan, "0389200082");
        var phieu = await PhieuCocAsync(kh, (await DocCsdlAsync(db => db.Phongs.Where(x => x.MaPhong == p[1]).Select(x => x.MaLoai).FirstAsync())), 1, 0, 1);
        var phongP = phieu.PhongDaGiu[0].MaPhong;
        var nhan = await NhanTheoPhieuAsync(phieu.MaPhieuDat, 1, phongP);
        Mong("DOI-09k gia hạn lượt của phiếu đặt", await GiaHanAsync(nhan.MaPhieuNhan, phongP, HomNay.AddDays(3)), HttpStatusCode.OK);
        var sauP = await LayAsync<HotelNoSQL.Api.DTOs.Bookings.BookingDto>($"/api/v1/bookings/{phieu.MaPhieuDat}", AuthQuanLy);
        KhangBang("DOI-09l", HomNay.AddDays(3), sauP.NgayTraDuKien, "ngày trả dự kiến của phiếu đặt được kéo dài");
        _ = khach;
        KetThuc();
    }


}
