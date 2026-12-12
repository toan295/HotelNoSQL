using Microsoft.Extensions.DependencyInjection;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Data.SqlClient;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class SchemaKhopCsdlTests
{
    private readonly IntegrationTestFixture _fixture;
    public SchemaKhopCsdlTests(IntegrationTestFixture fixture) => _fixture = fixture;

    private sealed record Cot(string Bang, string Ten, bool Null, int? DoDai);

    [Fact]
    public async Task MoHinhEfKhopCauTrucCoSoDuLieu()
    {
        using var scope = _fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HotelNoSQLDbContext>();
        var thucTe = new List<Cot>();
        await using (var conn = new SqlConnection(db.Database.GetConnectionString()))
        {
            await conn.OpenAsync();
            await using var cmd = new SqlCommand("SELECT TABLE_NAME, COLUMN_NAME, CASE WHEN IS_NULLABLE='YES' THEN 1 ELSE 0 END, CHARACTER_MAXIMUM_LENGTH FROM INFORMATION_SCHEMA.COLUMNS", conn);
            await using var rd = await cmd.ExecuteReaderAsync();
            while (await rd.ReadAsync())
                thucTe.Add(new Cot(rd.GetString(0), rd.GetString(1), rd.GetInt32(2) == 1, rd.IsDBNull(3) ? null : rd.GetInt32(3)));
        }

        var loi = new List<string>();
        foreach (var kieu in db.Model.GetEntityTypes().Where(x => x.GetTableName() is not null))
        {
            var bang = kieu.GetTableName()!;
            var cotCuaBang = thucTe.Where(x => x.Bang == bang).ToList();
            if (cotCuaBang.Count == 0) { loi.Add($"Thiếu bảng {bang} trong CSDL"); continue; }
            foreach (var p in kieu.GetProperties())
            {
                var ten = p.GetColumnName();
                var c = cotCuaBang.FirstOrDefault(x => x.Ten == ten);
                if (c is null) { loi.Add($"Bảng {bang}: thiếu cột {ten}"); continue; }
                if (p.IsNullable != c.Null && !p.IsPrimaryKey()) loi.Add($"Bảng {bang}.{ten}: mô hình nullable={p.IsNullable}, CSDL nullable={c.Null}");
                var max = p.GetMaxLength();
                if (max is not null && c.DoDai is not null && c.DoDai != -1 && c.DoDai < max) loi.Add($"Bảng {bang}.{ten}: mô hình cho phép {max} ký tự, CSDL chỉ {c.DoDai}");
            }
        }
        var bangMoHinh = db.Model.GetEntityTypes().Select(x => x.GetTableName()).Where(x => x is not null).ToHashSet();
        foreach (var b in thucTe.Select(x => x.Bang).Distinct().Where(b => !bangMoHinh.Contains(b)))
            loi.Add($"CSDL có bảng {b} nhưng mô hình EF không ánh xạ");
        Assert.True(loi.Count == 0, string.Join("\n", loi));
    }

    [Fact]
    public async Task CoSoDuLieuCoDuLieuDanhMucVaTaiKhoanMau()
    {
        using var scope = _fixture.Factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<HotelNoSQLDbContext>();
        Assert.True(await db.VaiTros.CountAsync() >= 4);
        var vaiTros = await db.VaiTros.Select(x => x.TenVaiTro).ToListAsync();
        foreach (var ten in new[] { "KHACH_HANG", "LE_TAN", "QUAN_LY" }) Assert.Contains(ten, vaiTros);
        Assert.DoesNotContain("BUONG_PHONG", vaiTros);
        Assert.True(await db.Phongs.CountAsync() >= 12);
        Assert.True(await db.TaiKhoans.AnyAsync(x => x.TenDN == "quanly"));
        Assert.False(await db.TaiKhoans.AnyAsync(x => x.TenDN.StartsWith("buongphong")));
    }
}
