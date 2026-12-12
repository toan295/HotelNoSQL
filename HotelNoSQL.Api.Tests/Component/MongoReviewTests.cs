using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.NoSql;
using HotelNoSQL.Api.NoSql.Mongo;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Domain;
using HotelNoSQL.Domain.Enums;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HotelNoSQL.Api.Tests.Component;

// Test logic đánh giá bằng repository giả (không cần Docker/Mongo).
public class MongoReviewTests
{
    private sealed class FakeReviewRepository : IReviewRepository
    {
        public List<ReviewDoc> Docs = new();
        public bool Fail;
        private int _seq;

        private void Kiem() { if (Fail) throw new TimeoutException("Mongo tắt"); }

        public Task InsertAsync(ReviewDoc r)
        {
            Kiem();
            if (Docs.Any(x => x.BookingRoomId == r.BookingRoomId)) throw new DuplicateKeyException("dup");
            r.Id = (++_seq).ToString("x24");
            Docs.Add(r);
            return Task.CompletedTask;
        }
        public Task<ReviewDoc?> GetByIdAsync(string id) { Kiem(); return Task.FromResult(Docs.FirstOrDefault(x => x.Id == id)); }
        public Task<(List<ReviewDoc> Items, long Total)> ListVisibleAsync(ReviewListQuery q)
        {
            Kiem();
            var ds = Docs.Where(x => x.RoomTypeId == q.RoomTypeId && x.Status == "visible" && (q.MinRating is null || x.Rating >= q.MinRating)).ToList();
            return Task.FromResult((ds.Skip((q.Page - 1) * q.PageSize).Take(q.PageSize).ToList(), (long)ds.Count));
        }
        public Task<(List<ReviewDoc> Items, long Total)> ListAdminAsync(ReviewAdminQuery q)
        {
            Kiem();
            var ds = Docs.Where(x => (q.Status is null || x.Status == q.Status) && (q.RoomTypeId is null || x.RoomTypeId == q.RoomTypeId)
                && (q.MinRating is null || x.Rating >= q.MinRating) && (q.MaxRating is null || x.Rating <= q.MaxRating)
                && (string.IsNullOrWhiteSpace(q.Q) || (x.Comment ?? "").Contains(q.Q.Trim(), StringComparison.OrdinalIgnoreCase) || x.GuestName.Contains(q.Q.Trim(), StringComparison.OrdinalIgnoreCase))).ToList();
            return Task.FromResult((ds.Skip((q.Page - 1) * q.PageSize).Take(q.PageSize).ToList(), (long)ds.Count));
        }
        public Task<List<ReviewDoc>> ListByGuestAsync(string g) { Kiem(); return Task.FromResult(Docs.Where(x => x.GuestId == g).ToList()); }
        public Task<ReviewStatsResult> StatsAsync(string r) => throw new NotImplementedException();
        public Task<List<RoomTypeRatingRow>> OverviewAsync() => throw new NotImplementedException();
        public Task ReplaceAsync(ReviewDoc r) { Kiem(); return Task.CompletedTask; }
        public Task<bool> DeleteAsync(string id) { Kiem(); return Task.FromResult(Docs.RemoveAll(x => x.Id == id) > 0); }
    }

    private sealed class FakeClock : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 11, 19, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private static readonly CurrentUser Khach1 = new("0900000001", null, "KH01", true);
    private static readonly CurrentUser Khach2 = new("0900000002", null, "KH02", true);
    private static readonly CurrentUser NhanVien = new("letan", "NV01", null, false);

    private static async Task<(ReviewService Svc, FakeReviewRepository Repo, FakeClock Clock)> TaoAsync(TrangThaiPhieuDat tt = TrangThaiPhieuDat.DA_TRA_PHONG)
    {
        var ctx = new HotelNoSQLDbContext(new DbContextOptionsBuilder<HotelNoSQLDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        ctx.LoaiPhongs.Add(new LoaiPhong { MaLoai = "LP02", TenLoai = "Superior", SoNguoiTieuChuan = 2, DonGia = 1, PhuThu = 0 });
        ctx.Phongs.Add(new Phong { MaPhong = "P201", TenPhong = "201", Tang = 2, MaLoai = "LP02" });
        ctx.Khachs.Add(new Khach { MaKhach = "KH01", HoTen = "Nguyễn A", SoDT = "0900000001" });
        ctx.Khachs.Add(new Khach { MaKhach = "KH02", HoTen = "Trần B", SoDT = "0900000002" });
        ctx.PhieuDatPhongs.Add(new PhieuDatPhong
        {
            MaPhieuDat = "BK1", MaKhach = "KH01", NgayDat = DateTime.Now, NgayDonDuKien = new(2026, 11, 1), NgayTraDuKien = new(2026, 11, 3), TrangThai = tt,
            ChiTietPhieuDats = { new ChiTietPhieuDat { MaPhieuDat = "BK1", MaPhong = "P201" } }
        });
        await ctx.SaveChangesAsync();
        var repo = new FakeReviewRepository();
        var clock = new FakeClock();
        var mongo = new MongoExecutor(Options.Create(new MongoOptions()), NullLogger<MongoExecutor>.Instance);
        return (new ReviewService(ctx, repo, mongo, clock), repo, clock);
    }

    private static CreateReviewRequest Req(int? rating = 5, string? comment = "Tốt") => new() { MaPhieuDat = "BK1", MaPhong = "P201", Rating = rating, Comment = comment };

    [Fact]
    public async Task TaoDanhGiaHopLe_LayLoaiPhongTuPhong_VaTenKhachTuSql()
    {
        var (svc, repo, _) = await TaoAsync();
        var dto = await svc.CreateAsync(Req(), Khach1);
        Assert.Equal("BK1:P201", dto.BookingRoomId);
        Assert.Equal("LP02", dto.RoomTypeId);
        Assert.Equal("Nguyễn A", dto.GuestName);
        Assert.Equal("visible", dto.Status);
        Assert.Single(repo.Docs);
    }

    [Fact]
    public async Task PhieuChuaTraPhong_BiTuChoi409()
    {
        var (svc, _, _) = await TaoAsync(TrangThaiPhieuDat.DA_NHAN_PHONG);
        var ex = await Assert.ThrowsAsync<ApiException>(() => svc.CreateAsync(Req(), Khach1));
        Assert.Equal(409, ex.StatusCode);
    }

    [Fact]
    public async Task KhachKhac_BiTuChoi403()
    {
        var (svc, _, _) = await TaoAsync();
        var ex = await Assert.ThrowsAsync<ApiException>(() => svc.CreateAsync(Req(), Khach2));
        Assert.Equal(403, ex.StatusCode);
    }

    [Fact]
    public async Task NhanVienKhongTaoDuocDanhGia()
    {
        var (svc, _, _) = await TaoAsync();
        var ex = await Assert.ThrowsAsync<ApiException>(() => svc.CreateAsync(Req(), NhanVien));
        Assert.Equal(403, ex.StatusCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    [InlineData(null)]
    public async Task RatingNgoaiKhoang_400(int? rating)
    {
        var (svc, _, _) = await TaoAsync();
        var ex = await Assert.ThrowsAsync<ApiException>(() => svc.CreateAsync(Req(rating), Khach1));
        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task CommentQua1000KyTu_400()
    {
        var (svc, _, _) = await TaoAsync();
        var ex = await Assert.ThrowsAsync<ApiException>(() => svc.CreateAsync(Req(5, new string('a', 1001)), Khach1));
        Assert.Equal(400, ex.StatusCode);
    }

    [Fact]
    public async Task TrungBookingRoomId_409()
    {
        var (svc, _, _) = await TaoAsync();
        await svc.CreateAsync(Req(), Khach1);
        var ex = await Assert.ThrowsAsync<ApiException>(() => svc.CreateAsync(Req(4), Khach1));
        Assert.Equal(409, ex.StatusCode);
        Assert.Equal("DANH_GIA_DA_TON_TAI", ex.Code);
    }

    [Fact]
    public async Task MongoLoi_Tra503()
    {
        var (svc, repo, _) = await TaoAsync();
        repo.Fail = true;
        var ex = await Assert.ThrowsAsync<ApiException>(() => svc.CreateAsync(Req(), Khach1));
        Assert.Equal(503, ex.StatusCode);
        Assert.Equal(MongoExecutor.MaLoi, ex.Code);
        var ex2 = await Assert.ThrowsAsync<ApiException>(() => svc.ListByRoomTypeAsync("LP02", null, null, 1, 10));
        Assert.Equal(503, ex2.StatusCode);
    }

    [Fact]
    public async Task MongoTatTrongCauHinh_Tra503()
    {
        var (_, repo, _) = await TaoAsync();
        var ctx = new HotelNoSQLDbContext(new DbContextOptionsBuilder<HotelNoSQLDbContext>().UseInMemoryDatabase("x").Options);
        var svc = new ReviewService(ctx, repo, new MongoExecutor(Options.Create(new MongoOptions { Enabled = false }), NullLogger<MongoExecutor>.Instance));
        var ex = await Assert.ThrowsAsync<ApiException>(() => svc.MineAsync(Khach1));
        Assert.Equal(503, ex.StatusCode);
    }

    [Fact]
    public async Task SuaTrong7Ngay_DuocNhungQua7Ngay_BiTuChoi()
    {
        var (svc, repo, clock) = await TaoAsync();
        var dto = await svc.CreateAsync(Req(), Khach1);
        repo.Docs[0].CreatedAt = clock.Now.UtcDateTime; // vừa tạo

        clock.Now = clock.Now.AddDays(6);
        var sua = await svc.UpdateAsync(dto.Id, new UpdateReviewRequest { Rating = 3, Comment = "Sửa" }, Khach1);
        Assert.Equal(3, sua.Rating);

        clock.Now = clock.Now.AddDays(2); // tổng 8 ngày
        var ex = await Assert.ThrowsAsync<ApiException>(() => svc.UpdateAsync(dto.Id, new UpdateReviewRequest { Rating = 2 }, Khach1));
        Assert.Equal("HET_HAN_SUA_DANH_GIA", ex.Code);
    }

    [Fact]
    public async Task KhachKhacKhongSuaHoacXoaDuocDanhGiaNguoiKhac()
    {
        var (svc, _, _) = await TaoAsync();
        var dto = await svc.CreateAsync(Req(), Khach1);
        Assert.Equal(403, (await Assert.ThrowsAsync<ApiException>(() => svc.UpdateAsync(dto.Id, new UpdateReviewRequest { Rating = 1 }, Khach2))).StatusCode);
        Assert.Equal(403, (await Assert.ThrowsAsync<ApiException>(() => svc.DeleteAsync(dto.Id, Khach2))).StatusCode);
        await svc.DeleteAsync(dto.Id, NhanVien); // nhân viên (đã qua kiểm quyền ở controller) xóa được
    }

    [Fact]
    public async Task AnDanhGia_ThiKhongXuatHienOListCongKhai_VaCanLyDo()
    {
        var (svc, _, _) = await TaoAsync();
        var dto = await svc.CreateAsync(Req(), Khach1);
        Assert.Single((await svc.ListByRoomTypeAsync("LP02", null, null, 1, 10)).Items);

        var thieuLyDo = await Assert.ThrowsAsync<ApiException>(() => svc.SetStatusAsync(dto.Id, new ReviewStatusRequest { Status = "hidden" }, NhanVien));
        Assert.Equal(400, thieuLyDo.StatusCode);

        await svc.SetStatusAsync(dto.Id, new ReviewStatusRequest { Status = "hidden", LyDo = "Spam" }, NhanVien);
        var sau = await svc.ListByRoomTypeAsync("LP02", null, null, 1, 10);
        Assert.Empty(sau.Items);
        Assert.Equal(0, sau.Total);

        await svc.SetStatusAsync(dto.Id, new ReviewStatusRequest { Status = "visible" }, NhanVien);
        Assert.Single((await svc.ListByRoomTypeAsync("LP02", null, null, 1, 10)).Items);
    }

    [Fact]
    public async Task ListAdmin_ThayCaDanhGiaDaAn_VaLocTheoTrangThaiVaTuKhoa()
    {
        var (svc, repo, _) = await TaoAsync();
        var dto = await svc.CreateAsync(Req(4, "Phòng sạch sẽ"), Khach1);
        await svc.SetStatusAsync(dto.Id, new ReviewStatusRequest { Status = "hidden", LyDo = "Spam" }, NhanVien);
        repo.Docs.Add(new ReviewDoc { Id = "b".PadLeft(24, '0'), BookingRoomId = "X:1", RoomTypeId = "LP02", GuestId = "KH02", GuestName = "Trần B", Rating = 2, Comment = "Ồn", Status = "visible", IsSeed = true });

        Assert.Empty((await svc.ListByRoomTypeAsync("LP02", null, null, 1, 10)).Items.Where(x => x.Id == dto.Id)); // công khai không thấy
        var tatCa = await svc.ListAdminAsync(null, null, null, null, null, null, 1, 20);
        Assert.Equal(2, tatCa.Total);
        var an = await svc.ListAdminAsync("hidden", null, null, null, null, null, 1, 20);
        Assert.Single(an.Items);
        Assert.Equal("Spam", an.Items[0].StatusReason);
        Assert.Equal("letan", an.Items[0].StatusChangedBy);
        Assert.Single((await svc.ListAdminAsync(null, null, null, null, "SẠCH", null, 1, 20)).Items);
        Assert.True((await svc.ListAdminAsync("visible", null, null, null, null, null, 1, 20)).Items[0].IsSeed);
        Assert.Equal(100, (await svc.ListAdminAsync(null, null, null, null, null, null, 1, 5000)).PageSize); // trần 100
    }

    [Fact]
    public async Task ListAdmin_ThamSoSai_400_VaMongoTat_503()
    {
        var (svc, repo, _) = await TaoAsync();
        Assert.Equal(400, (await Assert.ThrowsAsync<ApiException>(() => svc.ListAdminAsync("xyz", null, null, null, null, null, 1, 20))).StatusCode);
        Assert.Equal(400, (await Assert.ThrowsAsync<ApiException>(() => svc.ListAdminAsync(null, null, 9, null, null, null, 1, 20))).StatusCode);
        repo.Fail = true;
        Assert.Equal(503, (await Assert.ThrowsAsync<ApiException>(() => svc.ListAdminAsync(null, null, null, null, null, null, 1, 20))).StatusCode);
    }

    // ---- Logic thuần ----
    [Fact]
    public void QuyTac7Ngay()
    {
        var t = new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.True(ReviewRules.CoTheSua(t, t.AddDays(7)));
        Assert.False(ReviewRules.CoTheSua(t, t.AddDays(7).AddSeconds(1)));
    }

    [Theory]
    [InlineData(null, "createdAt", false)]
    [InlineData("newest", "createdAt", false)]
    [InlineData("oldest", "createdAt", true)]
    [InlineData("highest", "rating", false)]
    [InlineData("lowest", "rating", true)]
    public void SapXep(string? sort, string field, bool asc)
    {
        var k = ReviewRules.KeySapXep(sort)[0];
        Assert.Equal(field, k.Field);
        Assert.Equal(asc, k.Asc);
    }

    [Theory]
    [InlineData(0, 0, 1, 10)]
    [InlineData(-3, 500, 1, 50)]
    [InlineData(4, 20, 4, 20)]
    public void PhanTrang(int page, int size, int ePage, int eSize) => Assert.Equal((ePage, eSize), Paging.Normalize(page, size));
}
