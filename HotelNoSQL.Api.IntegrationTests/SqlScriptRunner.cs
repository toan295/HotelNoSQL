using System;
using System.IO;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;

namespace HotelNoSQL.Api.IntegrationTests;

public static class SqlScriptRunner
{
    private const string TenCsdlTrongScript = "HotelNoSQL_QuanLyKhachSan";
    private static readonly string[] CacScript = { "01_TaoCoSoDuLieu.sql", "02_RangBuocBoSung.sql", "03_DuLieuDanhMuc.sql", "04_DuLieuMau.sql", "05_NoSql_SearchOutbox.sql" };

    public static string TimThuMucDatabase()
    {
        for (var d = new DirectoryInfo(AppContext.BaseDirectory); d is not null; d = d.Parent)
        {
            var p = Path.Combine(d.FullName, "Database");
            if (File.Exists(Path.Combine(p, CacScript[0]))) return p;
        }
        throw new DirectoryNotFoundException("Không tìm thấy thư mục Database/ (chứa 01_TaoCoSoDuLieu.sql) phía trên " + AppContext.BaseDirectory);
    }

    public static async Task TaoLaiAsync(string connectionString)
    {
        var builder = new SqlConnectionStringBuilder(connectionString);
        var tenCsdl = builder.InitialCatalog;
        var master = new SqlConnectionStringBuilder(connectionString) { InitialCatalog = "master" }.ConnectionString;

        await using (var conn = new SqlConnection(master))
        {
            await conn.OpenAsync();
            var xoa = $"IF DB_ID(N'{tenCsdl}') IS NOT NULL BEGIN ALTER DATABASE [{tenCsdl}] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [{tenCsdl}]; END";
            await using var cmd = new SqlCommand(xoa, conn);
            await cmd.ExecuteNonQueryAsync();
        }

        var thuMuc = TimThuMucDatabase();
        await using var kn = new SqlConnection(master);
        await kn.OpenAsync();
        foreach (var file in CacScript)
        {
            var noiDung = (await File.ReadAllTextAsync(Path.Combine(thuMuc, file))).Replace(TenCsdlTrongScript, tenCsdl);
            foreach (var batch in Regex.Split(noiDung, @"^\s*GO\s*$", RegexOptions.Multiline | RegexOptions.IgnoreCase))
            {
                if (string.IsNullOrWhiteSpace(batch)) continue;
                await using var cmd = new SqlCommand(batch, kn) { CommandTimeout = 120 };
                try { await cmd.ExecuteNonQueryAsync(); }
                catch (SqlException e) { throw new InvalidOperationException($"Lỗi khi chạy {file}: {e.Message}\n--- batch ---\n{(batch.Length > 400 ? batch[..400] : batch)}", e); }
            }
        }
    }
}
