using HotelNoSQL.Api.NoSql;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace HotelNoSQL.Api.Tests.Services;

public class NoSqlHealthServiceTests
{
    private static INoSqlHealth Build(bool enabled)
    {
        var e = enabled.ToString();
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Mongo:Enabled"] = e, ["Mongo:ConnectionString"] = "mongodb://localhost:1",
            ["Redis:Enabled"] = e, ["Redis:Port"] = "1",
            ["Cassandra:Enabled"] = e, ["Cassandra:Port"] = "1",
            ["Elastic:Enabled"] = e, ["Elastic:Uri"] = "http://localhost:1",
        }).Build();
        var sp = new ServiceCollection().AddNoSqlStores(config).BuildServiceProvider();
        return sp.GetRequiredService<INoSqlHealth>();
    }

    [Fact]
    public async Task Disabled_TraVeDisabled()
    {
        var kq = await Build(false).CheckAllAsync();
        Assert.Equal(4, kq.Count);
        Assert.All(kq, x => Assert.Equal("disabled", x.Status));
    }

    [Fact]
    public async Task KhongKetNoiDuoc_TraVeDown_KhongNemLoi()
    {
        var kq = await Build(true).CheckAllAsync();
        Assert.Equal(4, kq.Count);
        Assert.All(kq, x => Assert.Equal("down", x.Status));
    }
}
