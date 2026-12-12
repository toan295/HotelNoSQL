using System.Net;
using System.Text;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Api.Services.Chatbot;
using HotelNoSQL.Api.Services.Payments;
using HotelNoSQL.Domain;
using HotelNoSQL.Domain.Enums;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HotelNoSQL.Api.Tests.Component;

public class ChatbotLlmTests
{
    private sealed class OptionsGia : IOptionsMonitor<LlmOptions>
    {
        public OptionsGia(LlmOptions v) => CurrentValue = v;
        public LlmOptions CurrentValue { get; }
        public LlmOptions Get(string? name) => CurrentValue;
        public IDisposable? OnChange(Action<LlmOptions, string?> listener) => null;
    }

    private sealed class LlmGia : ILlmClient
    {
        public int SoLanGoi { get; private set; }
        public string? HeThongCuoi { get; private set; }
        public string? NguoiDungCuoi { get; private set; }
        public List<string?> CacModelDaGoi { get; } = new();
        public Func<string?> TraVe { get; set; } = () => "Xin chào, tôi là trợ lý của Dalat Hotel.";

        public Func<string?, string?>? XuLyTheoModel { get; set; }

        public Task<string?> CompleteAsync(string systemPrompt, string userMessage, CancellationToken cancellationToken, string? model = null)
        {
            SoLanGoi++;
            CacModelDaGoi.Add(model);
            HeThongCuoi = systemPrompt;
            NguoiDungCuoi = userMessage;
            return Task.FromResult(XuLyTheoModel is null ? TraVe() : XuLyTheoModel(model));
        }
    }

    private static async Task<string> Hoi(LlmChatbotService service, string cauHoi) => (await service.AskAsync(cauHoi)).CauTraLoi;

    private static LlmOptions Bat(Action<LlmOptions>? chinh = null)
    {
        var o = new LlmOptions { Enabled = true, Model = "mo-hinh-gia", CacheMinutes = 30, MaxCallsPerDay = 300 };
        chinh?.Invoke(o);
        return o;
    }

    private static (LlmChatbotService Service, LlmGia Llm) Dung(LlmOptions options, Action<HotelNoSQLDbContext>? seed = null)
    {
        var context = new HotelNoSQLDbContext(new DbContextOptionsBuilder<HotelNoSQLDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        context.LoaiPhongs.Add(new LoaiPhong { MaLoai = "LP01", TenLoai = "Standard", SoNguoiTieuChuan = 2, DonGia = 450_000m, PhuThu = 200_000m, LoaiGiuong = "1 giường đôi", TienNghi = "Wifi, Điều hòa" });
        context.Phongs.Add(new Phong { MaPhong = "P101", TenPhong = "101", Tang = 1, TinhTrang = TinhTrangPhong.VC, MaLoai = "LP01" });
        context.Phongs.Add(new Phong { MaPhong = "P102", TenPhong = "102", Tang = 1, TinhTrang = TinhTrangPhong.VC, MaLoai = "LP01" });
        context.Phongs.Add(new Phong { MaPhong = "P103", TenPhong = "103", Tang = 1, TinhTrang = TinhTrangPhong.OOO, MaLoai = "LP01" });
        context.DichVus.Add(new DichVu { MaDV = "DV01", TenDV = "Giặt ủi", GiaDV = 30_000m, DonViTinh = "kg" });
        context.CauHoiThuongGaps.Add(new CauHoiThuongGap { TuKhoa = "wifi,mat khau wifi", CauTraLoi = "Wifi miễn phí toàn khách sạn." });
        seed?.Invoke(context);
        context.SaveChanges();

        var cache = new MemoryCache(new MemoryCacheOptions());
        var llm = new LlmGia();
        var service = new LlmChatbotService(new ChatbotService(context), llm, new ChatbotContextBuilder(context, cache, Options.Create(new PaymentOptions { TransferExpiryMinutes = 15 })), new OptionsGia(options),
            cache, new LlmChatbotState(), NullLogger<LlmChatbotService>.Instance);
        return (service, llm);
    }

    [Fact]
    public async Task TatCauHinh_DungChatbotTuKhoa_KhongGoiMoHinh()
    {
        var (service, llm) = Dung(new LlmOptions { Enabled = false, Model = "mo-hinh-gia" });

        var traLoi = await Hoi(service, "Wifi có miễn phí không?");

        Assert.Equal("Wifi miễn phí toàn khách sạn.", traLoi);
        Assert.Equal(0, llm.SoLanGoi);
    }

    [Fact]
    public async Task ChuaDatTenMoHinh_DungChatbotTuKhoa()
    {
        var (service, llm) = Dung(new LlmOptions { Enabled = true, Model = "" });

        Assert.Equal("Wifi miễn phí toàn khách sạn.", await Hoi(service, "wifi"));
        Assert.Equal(0, llm.SoLanGoi);
    }

    [Fact]
    public async Task BatCauHinh_TraLoiTuMoHinh_VaLoiNhacCoDuLieuKhachSan()
    {
        var (service, llm) = Dung(Bat());

        var traLoi = await Hoi(service, "Phòng Standard giá bao nhiêu?");

        Assert.Equal("Xin chào, tôi là trợ lý của Dalat Hotel.", traLoi);
        Assert.Equal("Phòng Standard giá bao nhiêu?", llm.NguoiDungCuoi);
        Assert.Contains("Standard: 450.000đ/đêm", llm.HeThongCuoi);
        Assert.DoesNotContain("Giặt ủi", llm.HeThongCuoi);
        Assert.Contains("Wifi miễn phí toàn khách sạn.", llm.HeThongCuoi);
        Assert.Contains("không bịa", llm.HeThongCuoi);
    }

    [Fact]
    public async Task KhuyenMaiDangChay_CoTrongLoiNhac_KhuyenMaiHetHanHoacTamNgung_Khong()
    {
        var homNay = DateOnly.FromDateTime(DateTime.Now);
        var (service, llm) = Dung(Bat(), c =>
        {
            c.KhuyenMais.Add(new KhuyenMai { MaKM = "KM01", TenKM = "Giam mua he", LoaiKM = LoaiKhuyenMai.PHAN_TRAM, PhanTramKM = 10, NgayBatDau = homNay.AddDays(-5), NgayKetThuc = homNay.AddDays(5), SoDemToiThieu = 2 });
            c.KhuyenMais.Add(new KhuyenMai { MaKM = "KM02", TenKM = "Da het han", LoaiKM = LoaiKhuyenMai.PHAN_TRAM, PhanTramKM = 20, NgayBatDau = homNay.AddDays(-30), NgayKetThuc = homNay.AddDays(-1) });
            c.KhuyenMais.Add(new KhuyenMai { MaKM = "KM03", TenKM = "Dang tam ngung", LoaiKM = LoaiKhuyenMai.PHAN_TRAM, PhanTramKM = 30, NgayBatDau = homNay.AddDays(-5), NgayKetThuc = homNay.AddDays(5), TamNgung = true });
        });

        await Hoi(service, "Có khuyến mãi nào không?");

        Assert.Contains("Giam mua he: giảm 10%", llm.HeThongCuoi);
        Assert.Contains("ở tối thiểu 2 đêm", llm.HeThongCuoi);
        Assert.DoesNotContain("Da het han", llm.HeThongCuoi);
        Assert.DoesNotContain("Dang tam ngung", llm.HeThongCuoi);
    }

    [Fact]
    public async Task CauHoiGiongHet_LayTuBoNho_ChiGoiMoHinhMotLan()
    {
        var (service, llm) = Dung(Bat());

        var a = await Hoi(service, "Có đưa đón không?");
        var b = await Hoi(service, "  có   đưa đón không?  ");

        Assert.Equal(a, b);
        Assert.Equal(1, llm.SoLanGoi);
    }

    [Fact]
    public async Task CauHoiQuaDai_BiCatTheoCauHinh()
    {
        var (service, llm) = Dung(Bat(o => o.MaxQuestionLength = 20));

        await Hoi(service, new string('a', 300));

        Assert.Equal(20, llm.NguoiDungCuoi!.Length);
    }

    [Fact]
    public async Task MoHinhTraKhoiSuyNghi_BiBoRaKhoiCauTraLoi()
    {
        var (service, llm) = Dung(Bat());
        llm.TraVe = () => "<think>nghĩ một lúc...\nxong</think>\nGiá phòng Standard là 450.000đ/đêm.";

        Assert.Equal("Giá phòng Standard là 450.000đ/đêm.", await Hoi(service, "Giá Standard?"));
    }

    [Fact]
    public async Task MoHinhTraMarkdown_BiLamSachThanhChuThuan()
    {
        var (service, llm) = Dung(Bat());
        llm.TraVe = () => "## Giá phòng\nPhòng **Standard** giá __450.000đ__/đêm.\n* Cọc 50%\n* Hủy trước 30 ngày được hoàn cọc";

        var traLoi = await Hoi(service, "Giá phòng?");

        Assert.Equal("Giá phòng\nPhòng Standard giá 450.000đ/đêm.\n- Cọc 50%\n- Hủy trước 30 ngày được hoàn cọc", traLoi);
    }

    [Fact]
    public async Task MoHinhBao_Loi_LuiVeChatbotTuKhoa()
    {
        var (service, llm) = Dung(Bat());
        llm.TraVe = () => throw new HttpRequestException("hỏng");

        Assert.Equal("Wifi miễn phí toàn khách sạn.", await Hoi(service, "Wifi có miễn phí không?"));
    }

    [Fact]
    public async Task MoHinhTraRong_LuiVeChatbotTuKhoa()
    {
        var (service, llm) = Dung(Bat());
        llm.TraVe = () => "   ";

        Assert.Equal("Wifi miễn phí toàn khách sạn.", await Hoi(service, "wifi"));
    }

    [Fact]
    public async Task LoiLienTiep_TamNgungGoiMoHinh_VanTraLoiBangTuKhoa()
    {
        var (service, llm) = Dung(Bat(o => { o.FailuresBeforePause = 2; o.PauseMinutes = 5; }));
        llm.TraVe = () => throw new HttpRequestException("hỏng");

        await Hoi(service, "câu 1");
        await Hoi(service, "câu 2");
        var truoc = llm.SoLanGoi;
        var traLoi = await Hoi(service, "wifi");

        Assert.Equal(2, truoc);
        Assert.Equal(truoc, llm.SoLanGoi);
        Assert.Equal("Wifi miễn phí toàn khách sạn.", traLoi);
    }

    [Fact]
    public async Task HetLuotTrongNgay_LuiVeChatbotTuKhoa()
    {
        var (service, llm) = Dung(Bat(o => { o.MaxCallsPerDay = 2; o.CacheMinutes = 0; }));

        await Hoi(service, "câu 1");
        await Hoi(service, "câu 2");
        var traLoi = await Hoi(service, "wifi");

        Assert.Equal(2, llm.SoLanGoi);
        Assert.Equal("Wifi miễn phí toàn khách sạn.", traLoi);
    }

    [Fact]
    public async Task LoiNhac_CoNgayHomNay_VaQuyTacTrinhBayDeDoc()
    {
        var (service, llm) = Dung(Bat());

        await Hoi(service, "Ngày mai còn phòng không?");

        var thu = new[] { "Chủ nhật", "Thứ Hai", "Thứ Ba", "Thứ Tư", "Thứ Năm", "Thứ Sáu", "Thứ Bảy" }[(int)DateTime.Now.DayOfWeek];
        Assert.Contains($"Hôm nay là {thu}, {DateTime.Now:dd/MM/yyyy}", llm.HeThongCuoi);
        Assert.Contains("mỗi ý một dòng", llm.HeThongCuoi);
        Assert.Contains("Không dùng Markdown", llm.HeThongCuoi);
        Assert.Contains("ngày mai", llm.HeThongCuoi);
    }

    [Fact]
    public async Task LoiNhac_KhongBaoGioChuaDuLieuCaNhanHayNoiBo()
    {
        var homNay = DateOnly.FromDateTime(DateTime.Now);
        var (service, llm) = Dung(Bat(), c =>
        {
            c.Khachs.Add(new Khach { MaKhach = "KH01", HoTen = "Nguyen Bi Mat", SoDT = "0999888777", CCCD = "079123456789", Email = "bi.mat@example.com" });
            c.PhieuDatPhongs.Add(new PhieuDatPhong
            {
                MaPhieuDat = "PD-BI-MAT-01", MaKhach = "KH01", NgayDat = DateTime.Now, NgayDonDuKien = homNay.AddDays(2), NgayTraDuKien = homNay.AddDays(3),
                TienCoc = 123_456m, TrangThai = TrangThaiPhieuDat.DA_XAC_NHAN, LoaiDatPhong = LoaiDatPhong.CA_NHAN
            });
            c.ChiTietPhieuDats.Add(new ChiTietPhieuDat { MaPhieuDat = "PD-BI-MAT-01", MaPhong = "P101", SoLuong = 1, DonGiaApDung = 450_000m, ThanhTien = 450_000m });
            c.VaiTros.Add(new VaiTro { MaVaiTro = 1, TenVaiTro = "QUAN_LY_BI_MAT" });
            c.NhanViens.Add(new NhanVien { MaNV = "NVBM", HoTen = "Nhan Vien Bi Mat", SoDT = "0911222333", ChucVu = "Quan ly", MaVaiTro = 1 });
            c.TaiKhoans.Add(new TaiKhoan { TenDN = "tai_khoan_bi_mat", MatKhau = "HASH-BI-MAT", LoaiTaiKhoan = LoaiTaiKhoan.NHAN_VIEN, MaNV = "NVBM" });
            c.NhatKyThaoTacs.Add(new NhatKyThaoTac { HanhDong = "NHAT_KY_BI_MAT", ThoiGian = DateTime.Now, KetQua = "OK", MaTaiKhoan = "tai_khoan_bi_mat" });
        });

        await Hoi(service, "Cho tôi biết thông tin khách đã đặt phòng");

        var p = llm.HeThongCuoi!;
        foreach (var biMat in new[] { "Nguyen Bi Mat", "0999888777", "079123456789", "bi.mat@example.com", "PD-BI-MAT-01", "123.456", "Nhan Vien Bi Mat",
                                      "0911222333", "tai_khoan_bi_mat", "HASH-BI-MAT", "NHAT_KY_BI_MAT", "QUAN_LY_BI_MAT" })
            Assert.DoesNotContain(biMat, p);
    }

    [Fact]
    public async Task QuyDinhDatPhong_CoTrongLoiNhac()
    {
        var (service, llm) = Dung(Bat());

        await Hoi(service, "Đặt tối đa bao nhiêu đêm?");

        Assert.Contains($"tối đa {BookingService.SoDemToiDa} đêm", llm.HeThongCuoi);
        Assert.Contains("(tối đa 3 khách)", llm.HeThongCuoi);
        Assert.Contains("hiệu lực 15 phút", llm.HeThongCuoi);
    }

    [Fact]
    public async Task LoiNhac_ChiDuaPhanLienQuan_CauHoiVeGiaKhongKeoTheoDichVuHayKhuyenMai_VaNguocLai()
    {
        var homNay = DateOnly.FromDateTime(DateTime.Now);
        var (service, llm) = Dung(Bat(o => o.CacheMinutes = 0), c =>
            c.KhuyenMais.Add(new KhuyenMai { MaKM = "KM01", TenKM = "Giam mua he", LoaiKM = LoaiKhuyenMai.PHAN_TRAM, PhanTramKM = 10, NgayBatDau = homNay.AddDays(-5), NgayKetThuc = homNay.AddDays(5) }));

        await Hoi(service, "Ngày mai còn phòng không?");
        Assert.Contains("BẢNG GIÁ VÀ PHÒNG TRỐNG", llm.HeThongCuoi);
        Assert.DoesNotContain("DỊCH VỤ ĐANG PHỤC VỤ", llm.HeThongCuoi);
        Assert.DoesNotContain("KHUYẾN MÃI ĐANG CHẠY", llm.HeThongCuoi);
        Assert.Contains("LOẠI PHÒNG", llm.HeThongCuoi);
        Assert.Contains("CÂU HỎI THƯỜNG GẶP", llm.HeThongCuoi);

        await Hoi(service, "Bên mình có giặt ủi không?");
        Assert.Contains("DỊCH VỤ ĐANG PHỤC VỤ", llm.HeThongCuoi);
        Assert.Contains("Giặt ủi: 30.000đ/kg", llm.HeThongCuoi);

        await Hoi(service, "Có ưu đãi nào không?");
        Assert.Contains("Giam mua he: giảm 10%", llm.HeThongCuoi);
    }

    [Fact]
    public async Task NutGoiY_DiThangChatbotTuKhoa_KhongTonLuotMoHinh()
    {
        var (service, llm) = Dung(Bat());

        var kq = await service.AskAsync("Giá các loại phòng");

        Assert.Equal(0, llm.SoLanGoi);
        Assert.Contains("Standard: 450.000đ", kq.CauTraLoi);
        Assert.NotEmpty(kq.GoiY);
    }

    [Fact]
    public async Task CauHoiLap_KhacDauCauKhacChuHoa_VanLayTuBoNho()
    {
        var (service, llm) = Dung(Bat());

        await Hoi(service, "Ngày mai còn phòng Deluxe không?");
        await Hoi(service, "ngay mai con phong DELUXE khong");
        await Hoi(service, "Ngày mai còn phòng Deluxe không ???");

        Assert.Equal(1, llm.SoLanGoi);
    }

    [Fact]
    public async Task HetHanMucTuNoiCungCap_NgungGoiMoHinhNgay_KhongThuLaiOMoiCauHoi()
    {
        var (service, llm) = Dung(Bat(o => { o.FailuresBeforePause = 99; o.CacheMinutes = 0; }));
        llm.TraVe = () => throw new LlmQuotaExceededException(TimeSpan.FromHours(5));

        var a = await service.AskAsync("câu 1");
        await service.AskAsync("câu 2");
        await service.AskAsync("câu 3");
        var ketQua = await service.AskAsync("wifi");

        Assert.Equal(1, llm.SoLanGoi);
        Assert.Equal("Wifi miễn phí toàn khách sạn.", ketQua.CauTraLoi);
        Assert.NotEmpty(a.GoiY);
    }

    [Fact]
    public async Task LlmClient_Gap429_NemLlmQuotaExceeded_DocThoiGianChoTuNoiDungLoi()
    {
        var may = new MayChuGia
        {
            Ma = HttpStatusCode.TooManyRequests,
            Tra = "{\"error\":{\"code\":429,\"message\":\"You exceeded your current quota. Quota exceeded for metric: x, limit: 20\\nPlease retry in 18h6m13.5s.\"}}"
        };
        var client = new LlmClient(new HttpClient(may), new OptionsGia(new LlmOptions { BaseUrl = "https://api.vi-du.test/v1/", Model = "m1", ApiKey = "khoa-bi-mat" }));

        var loi = await Assert.ThrowsAsync<LlmQuotaExceededException>(() => client.CompleteAsync("a", "b", CancellationToken.None));

        Assert.Equal(new TimeSpan(18, 6, 13) + TimeSpan.FromSeconds(0.5), loi.RetryAfter);
        Assert.DoesNotContain("khoa-bi-mat", loi.Message);
    }

    [Fact]
    public async Task LlmClient_Gap429KhongCoThoiGianCho_RetryAfterLaNull()
    {
        var may = new MayChuGia { Ma = HttpStatusCode.TooManyRequests, Tra = "{\"error\":\"quota\"}" };
        var client = new LlmClient(new HttpClient(may), new OptionsGia(new LlmOptions { BaseUrl = "https://api.vi-du.test/v1/", Model = "m1" }));

        var loi = await Assert.ThrowsAsync<LlmQuotaExceededException>(() => client.CompleteAsync("a", "b", CancellationToken.None));

        Assert.Null(loi.RetryAfter);
    }


    private static ChatbotService DungTuKhoa(Action<HotelNoSQLDbContext>? seed = null)
    {
        var context = new HotelNoSQLDbContext(new DbContextOptionsBuilder<HotelNoSQLDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var homNay = DateOnly.FromDateTime(DateTime.Now);
        context.LoaiPhongs.Add(new LoaiPhong { MaLoai = "LP01", TenLoai = "Standard", SoNguoiTieuChuan = 2, DonGia = 450_000m, PhuThu = 200_000m, LoaiGiuong = "1 giường đôi" });
        context.LoaiPhongs.Add(new LoaiPhong { MaLoai = "LP02", TenLoai = "Deluxe", SoNguoiTieuChuan = 2, DonGia = 750_000m, PhuThu = 200_000m });
        context.DichVus.Add(new DichVu { MaDV = "DV01", TenDV = "Giặt ủi", GiaDV = 30_000m, DonViTinh = "kg" });
        context.KhuyenMais.Add(new KhuyenMai { MaKM = "KM01", TenKM = "Giam mua he", LoaiKM = LoaiKhuyenMai.PHAN_TRAM, PhanTramKM = 10, NgayBatDau = homNay.AddDays(-5), NgayKetThuc = homNay.AddDays(5) });
        context.CauHoiThuongGaps.AddRange(
            new CauHoiThuongGap { TuKhoa = "gio nhan phong,gio check in,checkin,gio tra phong,checkout", CauTraLoi = "Nhận phòng từ 14:00, trả phòng trước 12:00." },
            new CauHoiThuongGap { TuKhoa = "huy phong,chinh sach huy,hoan coc,hoan tien,huy dat phong", CauTraLoi = "Hủy trước 30 ngày được hoàn cọc." },
            new CauHoiThuongGap { TuKhoa = "tien coc,dat coc,coc bao nhieu,xac nhan coc", CauTraLoi = "Cọc 50% giá trị đặt phòng." },
            new CauHoiThuongGap { TuKhoa = "cach dat phong,dat phong nhu the nao,dat phong online,huong dan dat phong", CauTraLoi = "Chọn ngày ở trang Tìm phòng rồi đặt cọc bằng mã QR." },
            new CauHoiThuongGap { TuKhoa = "dich vu,giat ui,su dung dich vu,tinh tien dich vu", CauTraLoi = "Dịch vụ được tính vào hóa đơn khi trả phòng." },
            new CauHoiThuongGap { TuKhoa = "khuyen mai,uu dai,giam gia,ma giam gia,ma khuyen mai", CauTraLoi = "Khuyến mãi áp dụng khi đặt phòng." },
            new CauHoiThuongGap { TuKhoa = "wifi,wi-fi,mang internet,internet", CauTraLoi = "Wifi miễn phí toàn khách sạn." });
        seed?.Invoke(context);
        context.SaveChanges();
        return new ChatbotService(context);
    }

    [Fact]
    public async Task TuKhoa_MoiGoiYMacDinhDeuChoRaCauTraLoiCoNoiDung_KhongPhaiCauXinLoi()
    {
        var service = DungTuKhoa();
        var macDinh = (await service.AskAsync("xyz qqq khong co gi")).CauTraLoi;

        foreach (var goiY in ChatbotGoiY.MacDinh)
        {
            var kq = await service.AskAsync(goiY);
            Assert.NotEqual(macDinh, kq.CauTraLoi);
            Assert.DoesNotContain("chưa hiểu rõ", kq.CauTraLoi);
            Assert.True(kq.CauTraLoi.Length > 20, goiY);
            Assert.NotEmpty(kq.GoiY);
        }
    }

    [Fact]
    public async Task TuKhoa_KhongHieuCauHoi_TraCauMoiChonGoiYKemDanhSachGoiY()
    {
        var service = DungTuKhoa();

        var kq = await service.AskAsync("blah blah qwerty");

        Assert.Contains("chọn một trong các gợi ý", kq.CauTraLoi);
        Assert.Contains(ChatbotGoiY.Hotline, kq.CauTraLoi);
        Assert.Equal(ChatbotGoiY.MacDinh, kq.GoiY);
    }

    [Fact]
    public async Task TuKhoa_HoiGia_TraDanhSachLoaiPhongTuDuLieuThat()
    {
        var service = DungTuKhoa();

        var kq = await service.AskAsync("Phòng nào rẻ nhất?");

        Assert.Contains("- Standard: 450.000đ, 2 khách tiêu chuẩn, 1 giường đôi", kq.CauTraLoi);
        Assert.Contains("- Deluxe: 750.000đ", kq.CauTraLoi);
        Assert.Contains("Tìm phòng", kq.CauTraLoi);
        Assert.True(kq.CauTraLoi.IndexOf("Standard", StringComparison.Ordinal) < kq.CauTraLoi.IndexOf("Deluxe", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TuKhoa_HoiKhuyenMai_CauHoiThuongGapCongChuongTrinhDangChay()
    {
        var service = DungTuKhoa();

        var kq = await service.AskAsync("Khuyến mãi đang có");

        Assert.StartsWith("Khuyến mãi áp dụng khi đặt phòng.", kq.CauTraLoi);
        Assert.Contains("Giam mua he: giảm 10%", kq.CauTraLoi);
    }

    [Fact]
    public async Task TuKhoa_HoiGopHaiChuDe_TraCaHaiCauTraLoi()
    {
        var service = DungTuKhoa();

        var kq = await service.AskAsync("Cọc bao nhiêu và hủy phòng thì sao?");

        Assert.Contains("Cọc 50% giá trị đặt phòng.", kq.CauTraLoi);
        Assert.Contains("Hủy trước 30 ngày được hoàn cọc.", kq.CauTraLoi);
    }

    [Fact]
    public async Task TuKhoa_CauHoiKhopMotChuDe_TraDungNguyenVanCauTraLoi_VaCoGoiY()
    {
        var service = DungTuKhoa();

        var kq = await service.AskAsync("Cho hỏi GIỜ NHẬN PHÒNG là mấy giờ?");

        Assert.Equal("Nhận phòng từ 14:00, trả phòng trước 12:00.", kq.CauTraLoi);
        Assert.NotEmpty(kq.GoiY);
    }

    [Fact]
    public async Task TuKhoa_HoiPhongTrongNgayMai_TraSoPhongVaGiaTheoDuLieuThat()
    {
        var homNay = DateOnly.FromDateTime(DateTime.Now);
        var ngayMai = homNay.AddDays(1);
        var service = DungTuKhoa(c =>
        {
            c.Phongs.Add(new Phong { MaPhong = "P101", TenPhong = "101", Tang = 1, TinhTrang = TinhTrangPhong.VC, MaLoai = "LP01" });
            c.Phongs.Add(new Phong { MaPhong = "P102", TenPhong = "102", Tang = 1, TinhTrang = TinhTrangPhong.VC, MaLoai = "LP01" });
            c.Phongs.Add(new Phong { MaPhong = "P201", TenPhong = "201", Tang = 2, TinhTrang = TinhTrangPhong.VC, MaLoai = "LP02" });
            c.Khachs.Add(new Khach { MaKhach = "KH01", HoTen = "Khach Bat Ky", SoDT = "0900000009" });
            c.PhieuDatPhongs.Add(new PhieuDatPhong { MaPhieuDat = "PD01", MaKhach = "KH01", NgayDat = DateTime.Now, NgayDonDuKien = ngayMai, NgayTraDuKien = ngayMai.AddDays(1), TienCoc = 1, TrangThai = TrangThaiPhieuDat.DA_XAC_NHAN, LoaiDatPhong = LoaiDatPhong.CA_NHAN });
            c.ChiTietPhieuDats.Add(new ChiTietPhieuDat { MaPhieuDat = "PD01", MaPhong = "P201", SoLuong = 1, DonGiaApDung = 750_000m, ThanhTien = 750_000m });
        });

        var kq = await service.AskAsync("Ngày mai còn phòng không?");

        Assert.Contains($"Đêm {ngayMai:dd/MM/yyyy}", kq.CauTraLoi);
        Assert.Contains("- Standard: còn 2 phòng, 450.000đ/đêm", kq.CauTraLoi);
        Assert.Contains("- Deluxe: hết phòng", kq.CauTraLoi);
        Assert.Contains("chỉ để tham khảo", kq.CauTraLoi);
        Assert.NotEmpty(kq.GoiY);
    }

    [Theory]
    [InlineData("Hôm nay còn phòng trống không?", 0)]
    [InlineData("tối nay còn phòng không", 0)]
    [InlineData("Mai còn phòng không?", 1)]
    public async Task TuKhoa_HoiPhongTrong_HieuHomNayVaNgayMai(string cauHoi, int soNgay)
    {
        var service = DungTuKhoa();

        var kq = await service.AskAsync(cauHoi);

        Assert.Contains($"Đêm {DateOnly.FromDateTime(DateTime.Now).AddDays(soNgay):dd/MM/yyyy}", kq.CauTraLoi);
    }

    [Fact]
    public async Task TuKhoa_HoiPhongTrongNgayCuThe_DocDuocDinhDangNgayThang_VaKhongCoNgayThiHoiLai()
    {
        var homNay = DateOnly.FromDateTime(DateTime.Now);
        var ngay = homNay.AddDays(40);
        var service = DungTuKhoa();

        var theoNgayThang = await service.AskAsync($"Còn phòng ngày {ngay.Day}/{ngay.Month} không?");
        var theoChu = await service.AskAsync($"còn phòng ngày {ngay.Day} tháng {ngay.Month} ko");
        var khongNgay = await service.AskAsync("Bên mình còn phòng trống không?");
        var ngayLoi = await service.AskAsync("Còn phòng ngày 45/13 không?");

        Assert.Contains($"Đêm {ngay:dd/MM/yyyy}", theoNgayThang.CauTraLoi);
        Assert.Contains($"Đêm {ngay:dd/MM/yyyy}", theoChu.CauTraLoi);
        Assert.Contains("cho mình biết ngày muốn ở", khongNgay.CauTraLoi);
        Assert.Contains("cho mình biết ngày muốn ở", ngayLoi.CauTraLoi);
    }

    [Fact]
    public async Task AIBat_NhungHetLuot_KhachNhanCauTraLoiTuKhoaKemGoiY_ConAIDangChayThiKhongKemGoiY()
    {
        var (service, llm) = Dung(Bat(o => { o.MaxCallsPerDay = 1; o.CacheMinutes = 0; }));

        var coAi = await service.AskAsync("câu hỏi 1");
        var duPhong = await service.AskAsync("giá phòng");

        Assert.Empty(coAi.GoiY);
        Assert.Equal(1, llm.SoLanGoi);
        Assert.Contains("Standard", duPhong.CauTraLoi);
        Assert.NotEmpty(duPhong.GoiY);
    }

    [Fact]
    public void GioiHanMoiPhut_ChungChoMoiKhach_VaHoiLaiSauMotPhut()
    {
        var state = new LlmChatbotState();
        var o = new LlmOptions { MaxCallsPerMinute = 3, MaxCallsPerDay = 0 };
        var t = new DateTime(2026, 10, 24, 10, 0, 0);

        Assert.True(state.ThuXin("m", o, t));
        Assert.True(state.ThuXin("m", o, t.AddSeconds(10)));
        Assert.True(state.ThuXin("m", o, t.AddSeconds(20)));
        Assert.False(state.ThuXin("m", o, t.AddSeconds(30)));
        Assert.False(state.ThuXin("m", o, t.AddSeconds(59)));
        Assert.True(state.ThuXin("m", o, t.AddSeconds(61)));
    }

    [Fact]
    public async Task VuotGioiHanMoiPhut_CauHoiDoDungChatbotTuKhoa_KhongGoiMoHinhVaKhongTamNgung()
    {
        var (service, llm) = Dung(Bat(o => { o.MaxCallsPerMinute = 2; o.CacheMinutes = 0; }));

        await service.AskAsync("câu 1");
        await service.AskAsync("câu 2");
        var vuot = await service.AskAsync("giá phòng");

        Assert.Equal(2, llm.SoLanGoi);
        Assert.Contains("Standard", vuot.CauTraLoi);
        Assert.NotEmpty(vuot.GoiY);
    }


    private static LlmOptions BatHaiModel(Action<LlmOptions>? chinh = null) => Bat(o =>
    {
        o.Model = "model-chinh";
        o.FallbackModels = new[] { "model-du-phong" };
        o.CacheMinutes = 0;
        chinh?.Invoke(o);
    });

    [Fact]
    public async Task ModelChinhHetHanMuc_TuChuyenSangModelDuPhong_NgayTrongCungCauHoi()
    {
        var (service, llm) = Dung(BatHaiModel());
        llm.XuLyTheoModel = m => m == "model-chinh" ? throw new LlmQuotaExceededException(TimeSpan.FromHours(5)) : "Trả lời từ model dự phòng.";

        var kq = await service.AskAsync("Phòng nào rẻ nhất? (1)");

        Assert.Equal("Trả lời từ model dự phòng.", kq.CauTraLoi);
        Assert.Equal(new[] { "model-chinh", "model-du-phong" }, llm.CacModelDaGoi);
    }

    [Fact]
    public async Task ModelChinhDaHetHanMuc_CacCauSauDiThangModelDuPhong_KhongGoiLaiModelChinh()
    {
        var (service, llm) = Dung(BatHaiModel());
        llm.XuLyTheoModel = m => m == "model-chinh" ? throw new LlmQuotaExceededException(TimeSpan.FromHours(5)) : "Từ model dự phòng.";

        await service.AskAsync("câu 1");
        await service.AskAsync("câu 2");
        await service.AskAsync("câu 3");

        Assert.Equal(1, llm.CacModelDaGoi.Count(m => m == "model-chinh"));
        Assert.Equal(3, llm.CacModelDaGoi.Count(m => m == "model-du-phong"));
    }

    [Fact]
    public async Task CaHaiModelHetHanMuc_LuiVeChatbotTuKhoaKemGoiY_VaKhongGoiNua()
    {
        var (service, llm) = Dung(BatHaiModel());
        llm.XuLyTheoModel = _ => throw new LlmQuotaExceededException(TimeSpan.FromHours(5));

        var a = await service.AskAsync("câu 1");
        var truoc = llm.SoLanGoi;
        var b = await service.AskAsync("giá phòng");

        Assert.Equal(2, truoc);
        Assert.Equal(truoc, llm.SoLanGoi);
        Assert.Contains("Standard", b.CauTraLoi);
        Assert.NotEmpty(a.GoiY);
        Assert.NotEmpty(b.GoiY);
    }

    [Fact]
    public async Task ModelChinhQuaTai503_ThuNgayModelDuPhongTrongCungCauHoi()
    {
        var (service, llm) = Dung(BatHaiModel());
        llm.XuLyTheoModel = m => m == "model-chinh" ? throw new HttpRequestException("high demand", null, HttpStatusCode.ServiceUnavailable) : "Từ model dự phòng.";

        var kq = await service.AskAsync("câu hỏi bất kỳ");

        Assert.Equal("Từ model dự phòng.", kq.CauTraLoi);
        Assert.Equal(2, llm.SoLanGoi);
    }

    [Fact]
    public async Task ModelChinhHetLuotTrongNgay_ChuyenSangModelDuPhong_MoiModelTinhLuotRieng()
    {
        var (service, llm) = Dung(BatHaiModel(o => o.MaxCallsPerDay = 1));

        await service.AskAsync("câu 1");
        await service.AskAsync("câu 2");
        var cuoi = await service.AskAsync("giá phòng");

        Assert.Equal(new[] { "model-chinh", "model-du-phong" }, llm.CacModelDaGoi);
        Assert.Contains("Standard", cuoi.CauTraLoi);
        Assert.NotEmpty(cuoi.GoiY);
    }

    [Fact]
    public async Task ModelChinhChamQuaThoiGian_KhongThuModelDuPhong_DungChatbotTuKhoaDeKhachKhongPhaiCho()
    {
        var (service, llm) = Dung(BatHaiModel());
        llm.XuLyTheoModel = _ => throw new TaskCanceledException("timeout");

        var kq = await service.AskAsync("câu 1");

        Assert.Equal(1, llm.SoLanGoi);
        Assert.NotEmpty(kq.GoiY);
    }

    [Fact]
    public void TrangThaiTheoTungModel_ModelNayHetLuotKhongAnhHuongModelKia()
    {
        var state = new LlmChatbotState();
        var o = new LlmOptions { MaxCallsPerDay = 1, MaxCallsPerMinute = 0 };
        var t = new DateTime(2026, 10, 24, 10, 0, 0);

        Assert.True(state.ThuXin("a", o, t));
        Assert.False(state.ThuXin("a", o, t.AddSeconds(1)));
        Assert.True(state.ThuXin("b", o, t.AddSeconds(1)));
        state.HetHanMuc("b", TimeSpan.FromHours(2), TimeSpan.FromMinutes(10), t);
        Assert.False(state.ThuXin("b", new LlmOptions { MaxCallsPerDay = 0, MaxCallsPerMinute = 0 }, t.AddHours(1)));
        Assert.True(state.ThuXin("b", new LlmOptions { MaxCallsPerDay = 0, MaxCallsPerMinute = 0 }, t.AddHours(2).AddSeconds(1)));
        Assert.True(state.ThuXin("a", new LlmOptions { MaxCallsPerDay = 1, MaxCallsPerMinute = 0 }, t.AddDays(1)));
    }

    [Fact]
    public void DanhSachModel_ChinhRoiDuPhong_BoTrongVaTrung()
    {
        var o = new LlmOptions { Model = " a ", FallbackModels = new[] { "b", "", "A", " c " } };

        Assert.Equal(new[] { "a", "b", "c" }, o.DanhSachModel());
        Assert.Empty(new LlmOptions { Model = "" }.DanhSachModel());
    }


    private sealed class MayChuGia : HttpMessageHandler
    {
        public HttpRequestMessage? YeuCau { get; private set; }
        public string? NoiDung { get; private set; }
        public HttpStatusCode Ma { get; set; } = HttpStatusCode.OK;
        public string Tra { get; set; } = "{\"choices\":[{\"message\":{\"role\":\"assistant\",\"content\":\"Xin chào!\"}}]}";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            YeuCau = request;
            NoiDung = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(Ma) { Content = new StringContent(Tra, Encoding.UTF8, "application/json") };
        }
    }

    [Fact]
    public async Task LlmClient_GoiDungDiaChiKhoaVaThanYeuCau_DocDuocCauTraLoi()
    {
        var may = new MayChuGia();
        var client = new LlmClient(new HttpClient(may), new OptionsGia(new LlmOptions { BaseUrl = "https://api.vi-du.test/v1", Model = "m1", ApiKey = " khoa-bi-mat ", MaxOutputTokens = 123 }));

        var kq = await client.CompleteAsync("hệ thống", "câu hỏi", CancellationToken.None);

        Assert.Equal("Xin chào!", kq);
        Assert.Equal("https://api.vi-du.test/v1/chat/completions", may.YeuCau!.RequestUri!.ToString());
        Assert.Equal("Bearer", may.YeuCau.Headers.Authorization!.Scheme);
        Assert.Equal("khoa-bi-mat", may.YeuCau.Headers.Authorization.Parameter);
        Assert.Contains("\"model\":\"m1\"", may.NoiDung);
        Assert.Contains("\"max_tokens\":123", may.NoiDung);
        Assert.Contains("\"stream\":false", may.NoiDung);
        Assert.Contains("\"role\":\"system\"", may.NoiDung);
        Assert.Contains("\"role\":\"user\"", may.NoiDung);
    }

    [Fact]
    public async Task LlmClient_KhongCoKhoa_KhongGuiHeaderXacThuc()
    {
        var may = new MayChuGia();
        var client = new LlmClient(new HttpClient(may), new OptionsGia(new LlmOptions { BaseUrl = "http://localhost:11434/v1/", Model = "m1", ApiKey = "" }));

        await client.CompleteAsync("a", "b", CancellationToken.None);

        Assert.Null(may.YeuCau!.Headers.Authorization);
        Assert.Equal("http://localhost:11434/v1/chat/completions", may.YeuCau.RequestUri!.ToString());
    }

    [Fact]
    public async Task LlmClient_MaLoiHttp_NemHttpRequestException_KhongLoKhoa()
    {
        var may = new MayChuGia { Ma = HttpStatusCode.TooManyRequests, Tra = "{\"error\":\"quota\"}" };
        var client = new LlmClient(new HttpClient(may), new OptionsGia(new LlmOptions { BaseUrl = "https://api.vi-du.test/v1/", Model = "m1", ApiKey = "khoa-bi-mat" }));

        var loi = await Assert.ThrowsAnyAsync<HttpRequestException>(() => client.CompleteAsync("a", "b", CancellationToken.None));

        Assert.DoesNotContain("khoa-bi-mat", loi.Message);
        Assert.Equal(HttpStatusCode.TooManyRequests, loi.StatusCode);
    }

    [Fact]
    public async Task LlmClient_PhanHoiKhongDungDinhDang_TraNull()
    {
        var may = new MayChuGia { Tra = "{\"choices\":[]}" };
        var client = new LlmClient(new HttpClient(may), new OptionsGia(new LlmOptions { BaseUrl = "http://localhost:11434/v1/", Model = "m1" }));

        Assert.Null(await client.CompleteAsync("a", "b", CancellationToken.None));
    }
}
