using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.NoSql;
using HotelNoSQL.Api.NoSql.Mongo;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Domain;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace HotelNoSQL.Api.Tests.Component;

public class MongoContentTests
{
    private static MongoExecutor Mongo() => new(Options.Create(new MongoOptions()), NullLogger<MongoExecutor>.Instance);

    private sealed class FakeShiftRepo : IShiftLogRepository
    {
        public List<ShiftLogDoc> Docs = new();
        public Task InsertAsync(ShiftLogDoc d) { d.Id = (Docs.Count + 1).ToString("x24"); Docs.Add(d); return Task.CompletedTask; }
        public Task<ShiftLogDoc?> GetByIdAsync(string id) => Task.FromResult(Docs.FirstOrDefault(x => x.Id == id));
        public Task<(List<ShiftLogDoc> Items, long Total)> ListAsync(ShiftLogQuery q) => Task.FromResult((Docs, (long)Docs.Count));
        public Task ReplaceAsync(ShiftLogDoc d) => Task.CompletedTask;
        public Task<bool> DeleteAsync(string id) => Task.FromResult(Docs.RemoveAll(x => x.Id == id) > 0);
        public Task<ShiftLogStats> StatsAsync(string? f, string? t) => throw new NotImplementedException();
    }

    private sealed class FakeFaqRepo : IFaqRepository
    {
        public List<FaqDoc> Docs = new();
        public Task<(List<FaqDoc> Items, long Total)> ListAdminAsync(FaqAdminQuery q)
        {
            var ds = Docs.Where(x => (q.IncludeInactive || x.IsActive) && (string.IsNullOrWhiteSpace(q.Category) || x.Category == q.Category)).ToList();
            return Task.FromResult((ds.Skip((q.Page - 1) * q.PageSize).Take(q.PageSize).ToList(), (long)ds.Count));
        }
        public Task<List<FaqDoc>> SearchTextAsync(string q, int limit) => Task.FromResult(Docs);
        public Task<List<FaqDoc>> ListByCategoryAsync() => Task.FromResult(Docs);
        public Task<FaqDoc?> GetByIdAsync(string id) => Task.FromResult<FaqDoc?>(null);
        public Task InsertAsync(FaqDoc f) { Docs.Add(f); return Task.CompletedTask; }
        public Task ReplaceAsync(FaqDoc f) => Task.CompletedTask;
        public Task<bool> DeleteAsync(string id) => Task.FromResult(false);
        public Task<HashSet<string>> ExistingQuestionsAsync() => Task.FromResult(Docs.Select(x => x.Question).ToHashSet(StringComparer.OrdinalIgnoreCase));
        public Task InsertManyAsync(IEnumerable<FaqDoc> f) { Docs.AddRange(f); return Task.CompletedTask; }
    }

    [Fact]
    public async Task NhatKyCa_GhiTacGiaTuNguoiDangNhap_VaKiemTraDuLieu()
    {
        var repo = new FakeShiftRepo();
        var svc = new ShiftLogService(repo, Mongo());
        var dto = await svc.CreateAsync(new ShiftLogRequest { Date = "2026-11-19", Shift = "sang", Summary = "Ổn định", Issues = [new ShiftIssue { Room = "101", Description = "Hỏng đèn" }] },
            new CurrentUser("letan2", "NV02", null, false));
        Assert.Equal("letan2", dto.AuthorUserName);
        Assert.Equal("SANG", dto.Shift);

        await Assert.ThrowsAsync<ApiException>(() => svc.CreateAsync(new ShiftLogRequest { Date = "19/11/2026", Shift = "SANG", Summary = "x" }, new("a", null, null, false)));
        await Assert.ThrowsAsync<ApiException>(() => svc.CreateAsync(new ShiftLogRequest { Date = "2026-11-19", Shift = "KHUYA", Summary = "x" }, new("a", null, null, false)));
        await Assert.ThrowsAsync<ApiException>(() => svc.CreateAsync(new ShiftLogRequest { Date = "2026-11-19", Shift = "DEM", Summary = " " }, new("a", null, null, false)));
    }

    [Fact]
    public async Task FaqAdmin_ThayCaFaqDangAn_CongKhaiThiKhong()
    {
        var ctx = new HotelNoSQLDbContext(new DbContextOptionsBuilder<HotelNoSQLDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var repo = new FakeFaqRepo { Docs = { new FaqDoc { Question = "A", IsActive = true, Category = "x" }, new FaqDoc { Question = "B", IsActive = false, Category = "x" } } };
        var svc = new FaqService(ctx, repo, Mongo());
        Assert.Equal(1, (await svc.ListAdminAsync(null, null, false, 1, 20)).Total);
        var admin = await svc.ListAdminAsync("x", null, true, 1, 20);
        Assert.Equal(2, admin.Total);
        Assert.Contains(admin.Items, x => !x.IsActive);
        Assert.Equal(100, (await svc.ListAdminAsync(null, null, true, 1, 999)).PageSize);
    }

    [Fact]
    public async Task ImportFaqTuSql_BoQuaCauDaCo()
    {
        var ctx = new HotelNoSQLDbContext(new DbContextOptionsBuilder<HotelNoSQLDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        ctx.CauHoiThuongGaps.Add(new CauHoiThuongGap { MaCauHoi = 1, TuKhoa = "huy phong,hoan coc", CauTraLoi = "A" });
        ctx.CauHoiThuongGaps.Add(new CauHoiThuongGap { MaCauHoi = 2, TuKhoa = "wifi,internet", CauTraLoi = "B" });
        await ctx.SaveChangesAsync();
        var repo = new FakeFaqRepo { Docs = { new FaqDoc { Question = "wifi" } } };
        var svc = new FaqService(ctx, repo, Mongo());

        var kq = await svc.ImportFromSqlAsync();
        Assert.Equal(1, kq.Imported);
        Assert.Equal(1, kq.Skipped);
        Assert.Contains(repo.Docs, x => x.Question == "huy phong" && x.Keywords.Contains("hoan coc"));

        var lan2 = await svc.ImportFromSqlAsync(); // idempotent
        Assert.Equal(0, lan2.Imported);
    }
}
