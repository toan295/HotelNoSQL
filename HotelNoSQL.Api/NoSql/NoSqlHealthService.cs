using System.Diagnostics;
using Cassandra;
using Elastic.Clients.Elasticsearch;
using Microsoft.Extensions.Options;
using MongoDB.Bson;
using MongoDB.Driver;
using StackExchange.Redis;

namespace HotelNoSQL.Api.NoSql;

public record NoSqlHealthItem(string Name, string Status, long LatencyMs, string? Detail);

public interface INoSqlHealth
{
    Task<IReadOnlyList<NoSqlHealthItem>> CheckAllAsync(CancellationToken ct = default);
}

public class NoSqlHealthService : INoSqlHealth
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(2);
    // Lần kiểm tra ĐẦU TIÊN của mỗi CSDL sau khi app chạy cần khởi tạo client/kết nối nên được chờ lâu hơn (tránh báo "down" giả).
    private static readonly TimeSpan TimeoutLanDau = TimeSpan.FromSeconds(6);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> DaChayLanDau = new();

    private readonly IServiceProvider _sp;
    private readonly MongoOptions _mongo;
    private readonly RedisOptions _redis;
    private readonly CassandraOptions _cassandra;
    private readonly ElasticOptions _elastic;

    public NoSqlHealthService(IServiceProvider sp, IOptions<MongoOptions> mongo, IOptions<RedisOptions> redis,
        IOptions<CassandraOptions> cassandra, IOptions<ElasticOptions> elastic)
    {
        _sp = sp;
        _mongo = mongo.Value;
        _redis = redis.Value;
        _cassandra = cassandra.Value;
        _elastic = elastic.Value;
    }

    public async Task<IReadOnlyList<NoSqlHealthItem>> CheckAllAsync(CancellationToken ct = default)
    {
        // 4 DB kiểm tra song song, mỗi DB tối đa 2 giây.
        var tasks = new[]
        {
            Check("mongo", _mongo.Enabled, async _ =>
            {
                var db = _sp.GetRequiredService<IMongoDatabase>();
                await db.RunCommandAsync<BsonDocument>(new BsonDocument("ping", 1));
                return "ping ok";
            }, ct),
            Check("redis", _redis.Enabled, async _ =>
            {
                var mux = _sp.GetRequiredService<IConnectionMultiplexer>();
                var rtt = await mux.GetDatabase().PingAsync();
                return $"PING ok ({rtt.TotalMilliseconds:0.#} ms)";
            }, ct),
            Check("cassandra", _cassandra.Enabled, async _ =>
            {
                var session = _sp.GetRequiredService<global::Cassandra.ISession>();
                var rows = await session.ExecuteAsync(new SimpleStatement("SELECT release_version FROM system.local"));
                return "release_version " + rows.First().GetValue<string>("release_version");
            }, ct),
            Check("elasticsearch", _elastic.Enabled, async token =>
            {
                var client = _sp.GetRequiredService<ElasticsearchClient>();
                var res = await client.PingAsync(token);
                return res.IsValidResponse ? "ping ok" : throw new InvalidOperationException("ping thất bại");
            }, ct)
        };
        return await Task.WhenAll(tasks);
    }

    // Chạy trong Task.Run để cả phần resolve/connect đồng bộ (Redis, Cassandra) cũng bị giới hạn timeout; không bao giờ ném lỗi.
    private static async Task<NoSqlHealthItem> Check(string name, bool enabled, Func<CancellationToken, Task<string>> probe, CancellationToken ct)
    {
        if (!enabled) return new(name, "disabled", 0, "Enabled=false");
        var gioiHan = DaChayLanDau.TryAdd(name, true) ? TimeoutLanDau : Timeout;
        var sw = Stopwatch.StartNew();
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(gioiHan);
        try
        {
            var work = Task.Run(() => probe(cts.Token), CancellationToken.None);
            if (await Task.WhenAny(work, Task.Delay(gioiHan, cts.Token)) != work)
            {
                _ = work.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted); // nuốt lỗi muộn
                return new(name, "down", sw.ElapsedMilliseconds, $"timeout {(int)gioiHan.TotalSeconds}s");
            }
            var detail = await work;
            return new(name, "up", sw.ElapsedMilliseconds, detail);
        }
        catch (Exception ex)
        {
            var msg = (ex.InnerException ?? ex).Message;
            return new(name, "down", sw.ElapsedMilliseconds, msg.Length > 200 ? msg[..200] : msg);
        }
    }
}
