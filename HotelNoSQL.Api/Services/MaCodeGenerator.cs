using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.Services;

public static class MaCodeGenerator
{
    public static string GenerateNext(IEnumerable<string> existingCodes, string prefix, int padWidth)
    {
        var soLon = existingCodes
            .Where(ma => ma.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            .Select(ma => int.TryParse(ma[prefix.Length..], out var so) ? so : 0)
            .DefaultIfEmpty(0)
            .Max();

        return $"{prefix}{(soLon + 1).ToString().PadLeft(padWidth, '0')}";
    }

    public static async Task<string> GenerateNextAsync(DbContext context, IQueryable<string> maHienCo, string prefix, int padWidth)
    {
        await KhoaTienToAsync(context, prefix);
        return GenerateNext(await maHienCo.ToListAsync(), prefix, padWidth);
    }

    public static async Task KhoaTienToAsync(DbContext context, string prefix)
    {
        if (!context.Database.IsRelational())
            return;
        if (context.Database.CurrentTransaction is null)
            throw new InvalidOperationException("Sinh mã tuần tự an toàn phải chạy trong transaction (khóa được giữ tới khi commit/rollback).");

        var resource = $"HotelNoSQL:MaCode:{prefix}";
        await context.Database.ExecuteSqlInterpolatedAsync($@"
DECLARE @ketQua int;
EXEC @ketQua = sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000;
IF @ketQua < 0 THROW 51000, N'Hết thời gian chờ khóa sinh mã, vui lòng thử lại.', 1;");
    }
}
