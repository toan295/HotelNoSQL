using System.Net;
using HotelNoSQL.Api.DTOs.System;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Domain.Enums;
using HotelNoSQL.Infrastructure;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;

namespace HotelNoSQL.Api.IntegrationTests.SystemTesting;

[Collection(IntegrationTestCollection.Name)]
public class ManagerBackupTests : ManagerTestBase
{
    public ManagerBackupTests(IntegrationTestFixture fixture) : base(fixture)
    {
    }

    private static string ThuMucTam()
    {
        var thuMuc = Path.Combine(Path.GetTempPath(), "hotelnosql-backup-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(thuMuc);
        return thuMuc;
    }

    private static void XoaThuMuc(string thuMuc)
    {
        try { Directory.Delete(thuMuc, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }



}
