using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.Services;

internal static class PhieuNhanLock
{
    private const int DoDaiMaToiDa = 15;

    public static async Task<bool> KhoaAsync(HotelNoSQLDbContext context, string maPhieuNhan)
    {
        if (string.IsNullOrEmpty(maPhieuNhan) || maPhieuNhan.Length > DoDaiMaToiDa)
            return false;
        var ma = await context.Database
            .SqlQuery<string>($"SELECT MaPhieuNhan AS Value FROM PhieuNhanPhongs WITH (UPDLOCK, HOLDLOCK, INDEX(PK_PhieuNhanPhongs)) WHERE MaPhieuNhan = CAST({maPhieuNhan} AS varchar(15))")
            .ToListAsync();
        return ma.Count > 0;
    }
}
