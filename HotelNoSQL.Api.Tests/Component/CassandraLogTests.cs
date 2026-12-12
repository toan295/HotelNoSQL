using System.Security.Claims;
using HotelNoSQL.Api.Auditing;
using HotelNoSQL.Api.NoSql;
using HotelNoSQL.Api.NoSql.Cassandra;
using HotelNoSQL.Domain;
using HotelNoSQL.Domain.Enums;
using HotelNoSQL.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HotelNoSQL.Api.Tests.Component;

// Test nhật ký Cassandra: logic thuần + worker/queue/interceptor bằng đối tượng giả (không cần Docker).
public class CassandraLogTests
{
    private sealed class FakeLog : IHotelLog
    {
        public List<AuditEvent> Audit = new();
        public List<RoomStatusEvent> Rooms = new();
        public List<StayLogEvent> Stays = new();
        public List<SearchLogEvent> Searches = new();
        public bool EnqueueAudit(AuditEvent e) { Audit.Add(e); return true; }
        public bool EnqueueRoomStatus(RoomStatusEvent e) { Rooms.Add(e); return true; }
        public bool EnqueueStayLog(StayLogEvent e) { Stays.Add(e); return true; }
        public bool EnqueueSearch(SearchLogEvent e) { Searches.Add(e); return true; }
    }

    private sealed class FakeSink : ILogSink
    {
        public Func<int, Exception?> LoiTheoLan = _ => null;
        public int Lan;
        public List<ILogEvent> DaGhi = new();
        public Task WriteAsync(IReadOnlyList<ILogEvent> events, CancellationToken ct = default)
        {
            var loi = LoiTheoLan(++Lan);
            if (loi is not null) throw loi;
            DaGhi.AddRange(events);
            return Task.CompletedTask;
        }
    }

    private static IOptions<CassandraOptions> Opt(Action<CassandraOptions>? f = null)
    {
        var o = new CassandraOptions { RetryDelaysSeconds = [0.01, 0.01, 0.01], ReconnectDelaySeconds = 0.05 };
        f?.Invoke(o);
        return Options.Create(o);
    }

    private static NhatKyThaoTac NhatKy(long id = 1, string? doiTuong = "Phong:P101", string? chiTiet = "x") => new()
    {
        MaNhatKy = id, MaTaiKhoan = "letan2", HanhDong = "DOI_TINH_TRANG", DoiTuongTacDong = doiTuong,
        ThoiGian = new DateTime(2026, 11, 19, 21, 30, 5, 123, DateTimeKind.Local).AddTicks(4567), ChiTiet = chiTiet, DiaChiIP = "127.0.0.1", KetQua = "THANH_CONG"
    };

    // ---------- ánh xạ ----------
    [Fact]
    public void AnhXa_NhatKy_MonthDay_TachEntity_CatDetail()
    {
        var e = LogMapper.FromNhatKy(NhatKy(7, "Phong:P101", new string('a', 5000)));
        Assert.Equal("2026-11", e.Month);
        Assert.Equal(new DateOnly(2026, 11, 19), e.Day);
        Assert.Equal("Phong", e.EntityType);
        Assert.Equal("P101", e.EntityId);
        Assert.Equal(LogMapper.DoDaiChiTietToiDa, e.Detail!.Length);
        Assert.Equal("letan2", e.UserId);
        Assert.Equal(0, e.EventTime.Ticks % TimeSpan.TicksPerMillisecond); // cắt về mili-giây
    }

    [Theory]
    [InlineData("BK123", "BK123", null)]
    [InlineData("Loai:Ma", "Loai", "Ma")]
    [InlineData(null, null, null)]
    [InlineData("KetThuc:", "KetThuc:", null)]
    public void TachDoiTuong(string? vao, string? type, string? id) => Assert.Equal((type, id), LogMapper.TachDoiTuong(vao));

    [Fact]
    public void EventId_XacDinh_CungDauVaoCungKhoa_KhacMaNhatKyKhacKhoa()
    {
        var a1 = LogMapper.FromNhatKy(NhatKy(5));
        var a2 = LogMapper.FromNhatKy(NhatKy(5));
        var b = LogMapper.FromNhatKy(NhatKy(6));
        Assert.Equal(a1.EventId, a2.EventId); // backfill chạy lại ra cùng khóa → không trùng dòng
        Assert.NotEqual(a1.EventId, b.EventId);
    }

    [Fact]
    public void AnhXa_LichSuPhong()
    {
        var e = LogMapper.FromLichSu(new LichSuTinhTrangPhong { MaPhong = "P101", TuTinhTrang = TinhTrangPhong.VC, DenTinhTrang = TinhTrangPhong.OC, ThoiGian = new DateTime(2026, 11, 19, 8, 0, 0, DateTimeKind.Local), MaTaiKhoan = "letan2", LyDo = "Nhận phòng" });
        Assert.Equal(("P101", "2026-11", "VC", "OC", "letan2", "Nhận phòng"), (e.RoomId, e.Month, e.OldStatus, e.NewStatus, e.ChangedBy, e.Note));
    }

    [Theory]
    [InlineData("079012345678", "*********678")]
    [InlineData("12345", "**345")]
    [InlineData("12", "**")]
    [InlineData(null, null)]
    public void CheIdNumber(string? vao, string? ra) => Assert.Equal(ra, LogMapper.MaskIdNumber(vao));

    [Fact]
    public void TongHopSearchLog()
    {
        var d = new DateOnly(2026, 11, 19);
        DateTimeOffset T(int h) => new(new DateTime(2026, 11, 19, h, 0, 0, DateTimeKind.Local));
        var rows = new[]
        {
            new SearchLogRow(T(9), Guid.NewGuid(), null, d.AddDays(5), d.AddDays(7), 2, 3),
            new SearchLogRow(T(9), Guid.NewGuid(), null, d.AddDays(5), d.AddDays(7), 2, 0),
            new SearchLogRow(T(14), Guid.NewGuid(), null, d.AddDays(5), d.AddDays(7), 2, 2),
            new SearchLogRow(T(14), Guid.NewGuid(), null, d.AddDays(9), d.AddDays(10), 1, 0),
        };
        var s = SearchLogAggregator.Summarize(d, rows);
        Assert.Equal(4, s.TotalSearches);
        Assert.Equal(2, s.NoResultSearches);
        Assert.Equal(3, s.TopPatterns[0].Count);
        Assert.Equal(2, s.ByHour[9]);
        Assert.Equal(2, s.ByHour[14]);
        Assert.Equal(24, s.ByHour.Count);
    }

    // ---------- Queue ----------
    [Fact]
    public void QueueDay_BoSuKienMoi_KhongNemLoi()
    {
        var q = new CassandraLogQueue(Opt(o => o.QueueCapacity = 2), NullLogger<CassandraLogQueue>.Instance);
        var e = LogMapper.FromNhatKy(NhatKy());
        Assert.True(q.EnqueueAudit(e));
        Assert.True(q.EnqueueAudit(e));
        Assert.False(q.EnqueueAudit(e)); // đầy: bỏ, không ném
        Assert.False(q.EnqueueSearch(new SearchLogEvent(new DateOnly(2026, 1, 1), DateTimeOffset.Now, Guid.NewGuid(), null, null, null, null, 0)));
        Assert.Equal(2, q.DaBo);
    }

    [Fact]
    public void QueueTat_KhongNhanSuKien()
    {
        var q = new CassandraLogQueue(Opt(o => o.Enabled = false), NullLogger<CassandraLogQueue>.Instance);
        Assert.False(q.EnqueueAudit(LogMapper.FromNhatKy(NhatKy())));
    }

    // ---------- Worker ----------
    [Fact]
    public async Task Worker_LoiThuong_ThuLaiRoiBoLo_KhongCrash()
    {
        var sink = new FakeSink { LoiTheoLan = _ => new InvalidOperationException("dữ liệu sai") };
        var q = new CassandraLogQueue(Opt(), NullLogger<CassandraLogQueue>.Instance);
        var w = new CassandraLogWorker(q, sink, Opt(), NullLogger<CassandraLogWorker>.Instance);

        await w.XuLyLoAsync([LogMapper.FromNhatKy(NhatKy())], CancellationToken.None);

        Assert.Equal(4, sink.Lan);        // 1 lần đầu + 3 lần thử lại
        Assert.Empty(sink.DaGhi);
        Assert.Equal(1, w.DaBo);
    }

    [Fact]
    public async Task Worker_CassandraTatRoiBatLai_GiuLoVaGhiSauKhiKetNoiLai()
    {
        // 4 lần đầu (hết chuỗi thử lại) báo "không kết nối" → worker ngủ rồi thử lại; lần sau thành công.
        var sink = new FakeSink { LoiTheoLan = n => n <= 4 ? new LogSinkUnavailableException("tắt") : null };
        var q = new CassandraLogQueue(Opt(), NullLogger<CassandraLogQueue>.Instance);
        var w = new CassandraLogWorker(q, sink, Opt(), NullLogger<CassandraLogWorker>.Instance);

        await w.XuLyLoAsync([LogMapper.FromNhatKy(NhatKy())], CancellationToken.None);

        Assert.Single(sink.DaGhi);   // không mất sự kiện
        Assert.Equal(0, w.DaBo);
    }

    [Fact]
    public async Task Worker_ChayDayDu_DocQueueVaGhi()
    {
        var sink = new FakeSink();
        var q = new CassandraLogQueue(Opt(), NullLogger<CassandraLogQueue>.Instance);
        var w = new CassandraLogWorker(q, sink, Opt(), NullLogger<CassandraLogWorker>.Instance);
        await w.StartAsync(CancellationToken.None);
        for (var i = 1; i <= 5; i++) q.EnqueueAudit(LogMapper.FromNhatKy(NhatKy(i)));
        for (var i = 0; i < 100 && sink.DaGhi.Count < 5; i++) await Task.Delay(20);
        await w.StopAsync(CancellationToken.None);
        Assert.Equal(5, sink.DaGhi.Count);
    }

    // ---------- Interceptor ----------
    private static (HotelNoSQLDbContext Ctx, AuditTrail Audit) TaoContext(IHotelLog log)
    {
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "letan2")], "t")) } };
        var audit = new AuditTrail(http);
        var opts = new DbContextOptionsBuilder<HotelNoSQLDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString())
            .AddInterceptors(new AuditSaveChangesInterceptor(audit, new ConfigurationBuilder().Build()), new LogSyncInterceptor(log)) // Audit TRƯỚC, LogSync SAU
            .Options;
        return (new HotelNoSQLDbContext(opts), audit);
    }

    [Fact]
    public async Task Interceptor_ThuNhatKyVaLichSuPhong_SauAudit()
    {
        var log = new FakeLog();
        var (ctx, audit) = TaoContext(log);
        ctx.LoaiPhongs.Add(new LoaiPhong { MaLoai = "LP01", TenLoai = "S", SoNguoiTieuChuan = 2, DonGia = 1, PhuThu = 0 });
        ctx.Phongs.Add(new Phong { MaPhong = "P101", TenPhong = "101", Tang = 1, MaLoai = "LP01", TinhTrang = TinhTrangPhong.VC });
        ctx.TaiKhoans.Add(new TaiKhoan { TenDN = "letan2", MatKhau = "x", LoaiTaiKhoan = LoaiTaiKhoan.NHAN_VIEN });
        await ctx.SaveChangesAsync();
        log.Audit.Clear();
        log.Rooms.Clear();

        var phong = await ctx.Phongs.FirstAsync();
        phong.TinhTrang = TinhTrangPhong.OC;
        audit.LyDoTinhTrangPhong = "Nhận phòng";
        audit.Ghi("DOI_TINH_TRANG", "Phong:P101", "VC->OC");
        await ctx.SaveChangesAsync();

        var a = Assert.Single(log.Audit);
        Assert.Equal("DOI_TINH_TRANG", a.ActionType);
        Assert.Equal("P101", a.EntityId);
        var r = Assert.Single(log.Rooms);
        Assert.Equal(("P101", "VC", "OC", "letan2", "Nhận phòng"), (r.RoomId, r.OldStatus, r.NewStatus, r.ChangedBy, r.Note));
    }

    [Fact]
    public async Task NghiepVuVanThanhCong_KhiHangDoiDay()
    {
        // Queue thật dung lượng 1: sự kiện thừa bị bỏ nhưng SaveChanges vẫn thành công.
        var q = new CassandraLogQueue(Opt(o => o.QueueCapacity = 1), NullLogger<CassandraLogQueue>.Instance);
        var (ctx, audit) = TaoContext(q);
        ctx.TaiKhoans.Add(new TaiKhoan { TenDN = "letan2", MatKhau = "x", LoaiTaiKhoan = LoaiTaiKhoan.NHAN_VIEN });
        for (var i = 0; i < 5; i++) audit.Ghi("HANH_DONG_" + i);

        var n = await ctx.SaveChangesAsync();

        Assert.True(n >= 5);
        Assert.Equal(4, q.DaBo);
    }
}
