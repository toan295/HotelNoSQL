using HotelNoSQL.Api.DTOs.Guests;
using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.NoSql;
using HotelNoSQL.Api.NoSql.Cassandra;
using HotelNoSQL.Api.NoSql.Search;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Domain;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HotelNoSQL.Api.Tests.Component;

// Test Elasticsearch (outbox, worker, fallback) bằng đối tượng giả — không cần Docker.
public class SearchTests
{
    private sealed class FakeSearchClient : ISearchClient
    {
        public Exception? Loi;                                   // ném cho mọi lệnh khi != null
        public Func<string, string?>? LoiItem;                   // id → lỗi của item
        public List<(string Index, BulkOp Op)> DaGui = new();
        public string? QNhanDuoc;
        public int? PageSizeNhanDuoc;
        public Func<EsHits<GuestDoc>>? Khach;
        public Func<EsHits<RoomTypeDoc>>? LoaiPhong;
        public Func<Task>? TruocKhiTraVe;                        // chạy sau khi nhận lô bulk, trước khi trả kết quả (giả lập request song song)

        public Task<bool> PingAsync(CancellationToken ct = default) => Task.FromResult(Loi is null);
        public Task WarmUpAsync() => Task.CompletedTask;
        public Task EnsureIndicesAsync(CancellationToken ct = default) => Loi is null ? Task.CompletedTask : throw Loi;
        public async Task<BulkOutcome> BulkAsync(string index, IReadOnlyList<BulkOp> ops, CancellationToken ct = default)
        {
            if (Loi is not null) throw Loi;
            var o = new BulkOutcome();
            foreach (var op in ops) { DaGui.Add((index, op)); o.Items[op.Id] = LoiItem?.Invoke(op.Id); }
            if (TruocKhiTraVe is not null) await TruocKhiTraVe();
            return o;
        }
        public Task<EsHits<GuestDoc>> SearchGuestsAsync(string q, int page, int pageSize, CancellationToken ct = default)
        {
            QNhanDuoc = q; PageSizeNhanDuoc = pageSize;
            if (Loi is not null) throw Loi;
            return Task.FromResult(Khach!());
        }
        public Task<EsHits<RoomTypeDoc>> SearchRoomTypesAsync(RoomTypeFilter f, int page, int pageSize, CancellationToken ct = default)
        {
            if (Loi is not null) throw Loi;
            return Task.FromResult(LoaiPhong!());
        }
        public Task<List<(string Id, string Label)>> SuggestAsync(string type, string q, int size, CancellationToken ct = default)
            => Loi is null ? Task.FromResult(new List<(string, string)> { ("LP03", "Deluxe") }) : throw Loi;
        public Task<long?> CountAsync(string index, CancellationToken ct = default) => Task.FromResult<long?>(null);
    }

    private sealed class FakeGuestService : IGuestService
    {
        public Task<(List<GuestDto> Items, int TotalItems)> SearchAsync(string? q, int page, int pageSize, string? loc = null, string? sapXep = null)
            => Task.FromResult((new List<GuestDto> { new() { MaKhach = "KH01", HoTen = "Nguyễn Văn An", SoDT = "0912345678", CCCD = "********5678" } }, 1));
        public Task<GuestDetailDto> GetDetailAsync(string maKhach) => throw new NotImplementedException();
        public Task<List<GuestDuplicateDto>> TimNghiTrungAsync(GuestRequest request, string? loaiTru) => throw new NotImplementedException();
        public Task<GuestDto> CreateAsync(GuestRequest request) => throw new NotImplementedException();
        public Task<GuestDto> UpdateAsync(string maKhach, GuestRequest request) => throw new NotImplementedException();
        public Task<GuestDto> GetMeAsync(string? maKhach) => throw new NotImplementedException();
        public Task<GuestDto> UpdateMeAsync(string? maKhach, UpdateProfileRequest request) => throw new NotImplementedException();
    }

    private sealed class FakeLog : IHotelLog
    {
        public List<SearchLogEvent> Searches = new();
        public bool EnqueueAudit(AuditEvent e) => true;
        public bool EnqueueRoomStatus(RoomStatusEvent e) => true;
        public bool EnqueueStayLog(StayLogEvent e) => true;
        public bool EnqueueSearch(SearchLogEvent e) { Searches.Add(e); return true; }
    }

    private static HotelNoSQLDbContext TaoContext(string? db = null, bool enabled = true, SearchOutboxState? state = null)
        => new(new DbContextOptionsBuilder<HotelNoSQLDbContext>().UseInMemoryDatabase(db ?? Guid.NewGuid().ToString())
            .AddInterceptors(new SearchOutboxInterceptor(Options.Create(new ElasticOptions { Enabled = enabled }), state ?? new SearchOutboxState())).Options);

    private static Khach K(string ma = "KH01", string ten = "Nguyễn Đức Thắng") => new() { MaKhach = ma, HoTen = ten, SoDT = "0912345678", CCCD = "079012345678", Email = "a@x.vn" };
    private static LoaiPhong L(string ma = "LP02") => new()
    {
        MaLoai = ma, TenLoai = "Superior", SoNguoiTieuChuan = 2, DonGia = 650000.99m, PhuThu = 100000, LoaiGiuong = "1 giường đôi",
        TienNghi = "Wifi, Điều hòa ;TV,, Ban công ,wifi", MoTa = "Phòng có ban công hướng vườn."
    };

    // ---------- ánh xạ ----------
    [Fact]
    public void AnhXa_Khach()
    {
        var d = SearchMapper.ToDoc(K());
        Assert.Equal(("KH01", "Nguyễn Đức Thắng", "0912345678", "079012345678", "a@x.vn"), (d.RefId, d.FullName, d.Phone, d.IdNumber, d.Email));
    }

    [Fact]
    public void AnhXa_LoaiPhong_TachTienNghi_GhepMoTa_CatGiaVeLong()
    {
        var d = SearchMapper.ToDoc(L());
        Assert.Equal("roomtype", d.Kind);
        Assert.Equal(["Wifi", "Điều hòa", "TV", "Ban công"], d.Amenities); // Trim, bỏ rỗng, bỏ trùng (wifi/Wifi)
        Assert.Equal(650000, d.PricePerNight);
        Assert.Equal(2, d.Capacity);
        Assert.Equal("Phòng có ban công hướng vườn. 1 giường đôi", d.Description);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    public void TachTienNghi_Rong(string? s) => Assert.Empty(SearchMapper.TachTienNghi(s));

    [Fact]
    public void BoDau_XuLyDvaDauTiengViet() => Assert.Equal("nguyen duc thang", SearchService.BoDau("Nguyễn Đức Thắng"));

    // ---------- tham số ----------
    [Fact]
    public void GioiHan_Q_Page_PageSize()
    {
        Assert.Equal(100, SearchLimits.ChuanHoaQ(new string('a', 500))!.Length);
        Assert.Null(SearchLimits.ChuanHoaQ("   "));
        Assert.Equal((1, 20), SearchLimits.PhanTrang(0, 0));
        Assert.Equal((3, 100), SearchLimits.PhanTrang(3, 5000));
        Assert.Equal(20, SearchLimits.KichThuocGoiY(999));
    }

    [Fact]
    public void BoLocLoaiPhong_ChuanHoa()
    {
        var f = RoomTypeFilter.Tao(" ban cong ", ["Ban công, TV", "tv", " "], 900000, 300000, 0);
        Assert.Equal("ban cong", f.Q);
        Assert.Equal(["Ban công", "TV"], f.Amenities);
        Assert.Equal((300000L, 900000L), (f.MinPrice, f.MaxPrice)); // đảo khi nhập ngược
        Assert.Null(f.Guests);
    }

    // ---------- Interceptor outbox ----------
    [Fact]
    public async Task Outbox_MoiLanSaveChangesThem1Dong_WorkerXuLyTatCaDongCuCuaCungEntityBang1LanBulk()
    {
        await using var ctx = TaoContext();
        ctx.Khachs.Add(K());
        await ctx.SaveChangesAsync();
        var k = await ctx.Khachs.FirstAsync();
        k.HoTen = "Tên mới"; await ctx.SaveChangesAsync();
        k.Email = "b@x.vn"; await ctx.SaveChangesAsync();

        var dong = await ctx.SearchOutboxes.ToListAsync();
        Assert.Equal(3, dong.Count); // thêm + sửa + sửa: mỗi lần lưu một dòng
        Assert.All(dong, d => Assert.Equal((SearchOutbox.Guest, "KH01", SearchOutbox.Upsert, null), (d.EntityType, d.EntityId, d.Operation, d.ProcessedAt)));

        var es = new FakeSearchClient();
        await SearchIndexWorker.XuLyMotLoAsync(ctx, es);

        var gui = Assert.Single(es.DaGui); // 1 lần bulk cho cả 3 dòng
        Assert.Equal("Tên mới", ((GuestDoc)gui.Op.Doc!).FullName);
        Assert.All(await ctx.SearchOutboxes.ToListAsync(), d => Assert.NotNull(d.ProcessedAt));
    }

    [Fact]
    public async Task Outbox_SuaSauKhiWorkerDaNapLo_DongMoiVanChuaXuLyChoLanSau()
    {
        var db = Guid.NewGuid().ToString();
        await using var ctx = TaoContext(db);
        ctx.Khachs.Add(K());
        await ctx.SaveChangesAsync();

        // ES giả: trong lúc worker đang bulk (đã nạp bản cũ), một request khác sửa khách ở context riêng → dòng outbox thứ 2.
        var es = new FakeSearchClient();
        es.TruocKhiTraVe = async () =>
        {
            await using var khac = TaoContext(db);
            (await khac.Khachs.FirstAsync()).HoTen = "Sửa giữa chừng";
            await khac.SaveChangesAsync();
        };
        await SearchIndexWorker.XuLyMotLoAsync(ctx, es);

        var dong = await ctx.SearchOutboxes.OrderBy(x => x.Id).ToListAsync();
        Assert.Equal(2, dong.Count);
        Assert.NotNull(dong[0].ProcessedAt);
        Assert.Null(dong[1].ProcessedAt); // không bị "nuốt" vào dòng cũ

        es.TruocKhiTraVe = null;
        await SearchIndexWorker.XuLyMotLoAsync(ctx, es);
        Assert.Equal("Sửa giữa chừng", ((GuestDoc)es.DaGui.Last().Op.Doc!).FullName); // lần chạy sau gửi bản mới
        Assert.All(await ctx.SearchOutboxes.ToListAsync(), d => Assert.NotNull(d.ProcessedAt));
    }

    [Fact]
    public async Task Outbox_SauKhiXuLy_SuaLaiThiThemDongMoi_VaXoaThanhDelete()
    {
        await using var ctx = TaoContext();
        ctx.Khachs.Add(K());
        await ctx.SaveChangesAsync();
        (await ctx.SearchOutboxes.FirstAsync()).ProcessedAt = DateTime.Now;
        await ctx.SaveChangesAsync();

        var k = await ctx.Khachs.FirstAsync();
        k.HoTen = "Sửa";
        await ctx.SaveChangesAsync();
        Assert.Equal(2, await ctx.SearchOutboxes.CountAsync());

        ctx.Khachs.Remove(k);
        await ctx.SaveChangesAsync();
        Assert.Contains(await ctx.SearchOutboxes.ToListAsync(), x => x.Operation == SearchOutbox.Delete && x.EntityId == "KH01");
    }

    [Fact]
    public async Task Outbox_LoaiPhongVaKhongBatChinSearchOutbox()
    {
        await using var ctx = TaoContext();
        ctx.LoaiPhongs.Add(L());
        await ctx.SaveChangesAsync();
        Assert.Equal(SearchOutbox.RoomType, (await ctx.SearchOutboxes.SingleAsync()).EntityType);

        ctx.SearchOutboxes.Add(new SearchOutbox { EntityType = "GUEST", EntityId = "X", Operation = "UPSERT", CreatedAt = DateTime.Now });
        await ctx.SaveChangesAsync();
        Assert.Equal(2, await ctx.SearchOutboxes.CountAsync()); // không sinh thêm dòng cho chính SearchOutbox
    }

    [Fact]
    public async Task Outbox_TatKhiElasticTatHoacBangChuaCo()
    {
        await using var tat = TaoContext(enabled: false);
        tat.Khachs.Add(K()); await tat.SaveChangesAsync();
        Assert.Empty(tat.SearchOutboxes);

        await using var chuaCoBang = TaoContext(state: new SearchOutboxState { Available = false });
        chuaCoBang.Khachs.Add(K()); await chuaCoBang.SaveChangesAsync();
        Assert.Empty(chuaCoBang.SearchOutboxes);
    }

    // ---------- Worker ----------
    private static async Task<HotelNoSQLDbContext> SeedAsync()
    {
        var ctx = TaoContext();
        ctx.Khachs.Add(K("KH01")); ctx.Khachs.Add(K("KH02", "Trần Thị Bé")); ctx.LoaiPhongs.Add(L());
        await ctx.SaveChangesAsync();
        return ctx;
    }

    [Fact]
    public async Task Worker_ThanhCong_DanhDauProcessedAt_VaGuiDocDung()
    {
        await using var ctx = await SeedAsync();
        var es = new FakeSearchClient();

        Assert.Equal(OutboxResult.DaXuLy, await SearchIndexWorker.XuLyMotLoAsync(ctx, es));

        Assert.All(ctx.SearchOutboxes, x => Assert.NotNull(x.ProcessedAt));
        Assert.Equal(3, es.DaGui.Count);
        Assert.Contains(es.DaGui, x => x.Index == "guests_idx" && x.Op.Id == "KH02" && ((GuestDoc)x.Op.Doc!).FullName == "Trần Thị Bé");
        Assert.Contains(es.DaGui, x => x.Index == "roomtypes_idx" && x.Op.Id == "LP02");
        Assert.Equal(OutboxResult.NhanRoi, await SearchIndexWorker.XuLyMotLoAsync(ctx, es)); // hết việc
    }

    [Fact]
    public async Task Worker_EsTat_NemUnavailable_KhongTangAttempts()
    {
        await using var ctx = await SeedAsync();
        var es = new FakeSearchClient { Loi = new SearchUnavailableException("tắt") };

        await Assert.ThrowsAsync<SearchUnavailableException>(() => SearchIndexWorker.XuLyMotLoAsync(ctx, es));

        Assert.All(ctx.SearchOutboxes, x => { Assert.Equal(0, x.Attempts); Assert.Null(x.ProcessedAt); });
    }

    [Fact]
    public async Task Worker_LoiTungItem_TangAttempts_DenToiDaThiNgungThu()
    {
        await using var ctx = await SeedAsync();
        var es = new FakeSearchClient { LoiItem = id => id == "KH02" ? "mapping sai" : null };

        for (var i = 0; i < SearchOutbox.SoLanThuToiDa + 2; i++) await SearchIndexWorker.XuLyMotLoAsync(ctx, es);

        var hong = await ctx.SearchOutboxes.SingleAsync(x => x.EntityId == "KH02");
        Assert.Equal(SearchOutbox.SoLanThuToiDa, hong.Attempts);
        Assert.Null(hong.ProcessedAt);
        Assert.Equal("mapping sai", hong.LastError);
        Assert.NotNull((await ctx.SearchOutboxes.SingleAsync(x => x.EntityId == "KH01")).ProcessedAt); // item khác vẫn thành công
    }

    [Fact]
    public async Task Worker_EntityDaMat_ChuyenThanhDelete()
    {
        await using var ctx = TaoContext();
        ctx.SearchOutboxes.Add(new SearchOutbox { EntityType = "GUEST", EntityId = "KH99", Operation = "UPSERT", CreatedAt = DateTime.Now });
        await ctx.SaveChangesAsync();
        var es = new FakeSearchClient();

        await SearchIndexWorker.XuLyMotLoAsync(ctx, es);

        var g = Assert.Single(es.DaGui);
        Assert.Null(g.Op.Doc); // DELETE
    }

    // ---------- Service / fallback ----------
    private static SearchService TaoService(FakeSearchClient es, HotelNoSQLDbContext ctx, FakeLog? log = null)
        => new(es, new FakeGuestService(), ctx, NullLogger<SearchService>.Instance, log);

    [Fact]
    public async Task TimKhach_Es_Ok_CheCccd()
    {
        await using var ctx = TaoContext();
        var es = new FakeSearchClient { Khach = () => new EsHits<GuestDoc>(1, 3, [(SearchMapper.ToDoc(K()), 4.2)]) };

        var kq = await TaoService(es, ctx).SearchGuestsAsync("nguyen", 1, 20);

        Assert.Equal("elasticsearch", kq.Engine);
        Assert.Equal("********5678", kq.Items[0].Cccd);
        Assert.Equal(3, kq.Took);
    }

    [Fact]
    public async Task TimKhach_EsLoi_FallbackSql_VanRaKetQua()
    {
        await using var ctx = TaoContext();
        var es = new FakeSearchClient { Loi = new SearchUnavailableException("tắt") };

        var kq = await TaoService(es, ctx).SearchGuestsAsync("nguyen", 1, 20);

        Assert.Equal("sql-fallback", kq.Engine);
        Assert.Equal("KH01", Assert.Single(kq.Items).MaKhach);
    }

    [Fact]
    public async Task TimKhach_GioiHanQ_PageSize_VaThieuTuKhoa400()
    {
        await using var ctx = TaoContext();
        var es = new FakeSearchClient { Khach = () => new EsHits<GuestDoc>(0, 1, []) };
        var svc = TaoService(es, ctx);

        await svc.SearchGuestsAsync(new string('x', 1000), 1, 9999);
        Assert.Equal(100, es.QNhanDuoc!.Length);
        Assert.Equal(100, es.PageSizeNhanDuoc);
        var ex = await Assert.ThrowsAsync<ApiException>(() => svc.SearchGuestsAsync("  ", 1, 20));
        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task TimLoaiPhong_EsLoi_FallbackKhongDau_LocGiaVaGhiNhatKyTimKiem()
    {
        await using var ctx = TaoContext();
        ctx.LoaiPhongs.Add(L("LP02"));
        ctx.LoaiPhongs.Add(new LoaiPhong { MaLoai = "LP01", TenLoai = "Standard", SoNguoiTieuChuan = 2, DonGia = 450000, PhuThu = 0, TienNghi = "Wifi, Tivi", MoTa = "Phòng gọn" });
        await ctx.SaveChangesAsync();
        var es = new FakeSearchClient { Loi = new InvalidOperationException("ES chết") };
        var log = new FakeLog();
        var svc = TaoService(es, ctx, log);

        var kq = await svc.SearchRoomTypesAsync(RoomTypeFilter.Tao("phong ban cong", ["ban cong"], null, 700000, 2), 1, 20);

        Assert.Equal("sql-fallback", kq.Engine);
        Assert.Equal("LP02", Assert.Single(kq.Items).MaLoai); // "ban cong" (không dấu) khớp "Ban công"
        var ev = Assert.Single(log.Searches);
        Assert.Equal("phong ban cong", ev.Keyword);
        Assert.Equal(1, ev.ResultCount);
        Assert.Null(ev.Checkin);

        // q rỗng → không ghi nhật ký tìm kiếm, sắp theo giá tăng
        var tatCa = await svc.SearchRoomTypesAsync(RoomTypeFilter.Tao(null, null, null, null, null), 1, 20);
        Assert.Equal(["LP01", "LP02"], tatCa.Items.Select(x => x.MaLoai));
        Assert.Single(log.Searches);
    }

    [Fact]
    public async Task GoiY_EsLoi_Fallback()
    {
        await using var ctx = TaoContext();
        ctx.LoaiPhongs.Add(L("LP03"));
        await ctx.SaveChangesAsync();
        var es = new FakeSearchClient { Loi = new SearchUnavailableException("tắt") };
        var kq = await TaoService(es, ctx).SuggestAsync("roomtypes", "supe", 8);
        Assert.Equal("sql-fallback", kq.Engine);
        Assert.Equal("LP03", Assert.Single(kq.Items).Id);
    }
}
