using Cassandra;
using Elastic.Clients.Elasticsearch;
using Microsoft.Extensions.Options;
using HotelNoSQL.Api.NoSql.Cassandra;
using HotelNoSQL.Api.NoSql.Mongo;
using HotelNoSQL.Api.NoSql.Search;
using MongoDB.Driver;
using StackExchange.Redis;

namespace HotelNoSQL.Api.NoSql;

public static class NoSqlServiceCollectionExtensions
{
    // Timeout kết nối ngắn để DB tắt không làm treo request quá lâu.
    private const int ConnectTimeoutMs = 2000;

    /// <summary>
    /// Đăng ký 4 kho NoSQL dạng singleton. TẤT CẢ đều lười (factory chỉ chạy khi có người resolve) và
    /// không ném lỗi lúc khởi động → app vẫn chạy khi DB NoSQL tắt; SQL Server vẫn là nguồn dữ liệu chính.
    /// </summary>
    public static IServiceCollection AddNoSqlStores(this IServiceCollection services, IConfiguration config)
    {
        services.Configure<MongoOptions>(config.GetSection(MongoOptions.SectionName));
        services.Configure<RedisOptions>(config.GetSection(RedisOptions.SectionName));
        services.Configure<CassandraOptions>(config.GetSection(CassandraOptions.SectionName));
        services.Configure<ElasticOptions>(config.GetSection(ElasticOptions.SectionName));

        // MongoDB: MongoClient tự kết nối lười, chỉ cần giới hạn thời gian chọn server.
        services.AddSingleton<IMongoClient>(sp =>
        {
            var o = sp.GetRequiredService<IOptions<MongoOptions>>().Value;
            var settings = MongoClientSettings.FromConnectionString(o.ConnectionString);
            settings.ServerSelectionTimeout = TimeSpan.FromMilliseconds(ConnectTimeoutMs);
            settings.ConnectTimeout = TimeSpan.FromMilliseconds(ConnectTimeoutMs);
            return new MongoClient(settings);
        });
        services.AddSingleton<IMongoDatabase>(sp =>
            sp.GetRequiredService<IMongoClient>().GetDatabase(sp.GetRequiredService<IOptions<MongoOptions>>().Value.DatabaseName));

        // Redis: AbortOnConnectFail=false → Connect không ném lỗi khi Redis tắt, tự kết nối lại nền.
        services.AddSingleton<IConnectionMultiplexer>(sp =>
        {
            var o = sp.GetRequiredService<IOptions<RedisOptions>>().Value;
            var opt = new ConfigurationOptions
            {
                AbortOnConnectFail = false,
                ConnectTimeout = ConnectTimeoutMs,
                SyncTimeout = ConnectTimeoutMs,
                AsyncTimeout = ConnectTimeoutMs,
                Password = string.IsNullOrEmpty(o.Password) ? null : o.Password
            };
            opt.EndPoints.Add(o.Host, o.Port);
            return ConnectionMultiplexer.Connect(opt);
        });

        // Cassandra: ISession chỉ được tạo khi resolve lần đầu. Nếu Cassandra tắt, Connect ném lỗi tại thời điểm dùng
        // (không cache) → lần sau thử lại, không ảnh hưởng lúc khởi động.
        services.AddSingleton<global::Cassandra.ISession>(sp =>
        {
            var o = sp.GetRequiredService<IOptions<CassandraOptions>>().Value;
            var cluster = Cluster.Builder()
                .AddContactPoint(o.Host)
                .WithPort(o.Port)
                .WithSocketOptions(new SocketOptions().SetConnectTimeoutMillis(ConnectTimeoutMs).SetReadTimeoutMillis(ConnectTimeoutMs))
                .Build();
            try { return cluster.Connect(o.Keyspace); }
            catch { cluster.Shutdown(); throw; }
        });

        // Elasticsearch: client chỉ giữ cấu hình, chưa kết nối cho tới khi gọi API.
        services.AddSingleton(sp =>
        {
            var o = sp.GetRequiredService<IOptions<ElasticOptions>>().Value;
            // DisableAutomaticProxyDetection: bỏ dò proxy hệ thống (WPAD) ở lần gọi đầu — trên Windows có thể tốn >2s và gây "down" giả.
            return new ElasticsearchClient(new ElasticsearchClientSettings(new Uri(o.Uri))
                .RequestTimeout(TimeSpan.FromMilliseconds(ConnectTimeoutMs))
                .DisableAutomaticProxyDetection());
        });

        services.AddSingleton<INoSqlHealth, NoSqlHealthService>();
        services.AddSingleton<IHotelRedis, HotelRedis>();
        services.AddSingleton<RedisOverviewService>();
        services.AddScoped<AvailabilityCacheInfo>();
        services.AddScoped<RedisSyncInterceptor>(); // đồng bộ cache/hold sau SaveChanges (xem RedisSyncInterceptor)
        services.AddHostedService<HoldExpiryService>();

        // --- MongoDB nghiệp vụ (Bước 4) ---
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IReviewRepository, ReviewRepository>();
        services.AddSingleton<IProfileRepository, ProfileRepository>();
        services.AddSingleton<IFaqRepository, FaqRepository>();
        services.AddSingleton<IShiftLogRepository, ShiftLogRepository>();
        services.AddSingleton<MongoExecutor>();
        services.AddScoped<IReviewService, ReviewService>();
        services.AddScoped<IProfileService, ProfileService>();
        services.AddScoped<IFaqService, FaqService>();
        services.AddScoped<IShiftLogService, ShiftLogService>();
        services.AddHostedService<MongoIndexInitializer>();

        // --- Cassandra nhật ký (Bước 5): ghi bất đồng bộ qua Channel + worker ---
        services.AddSingleton<CassandraLogQueue>();
        services.AddSingleton<IHotelLog>(sp => sp.GetRequiredService<CassandraLogQueue>());
        services.AddSingleton<CassandraStatements>();
        services.AddSingleton<ILogSink, CassandraLogSink>();
        services.AddSingleton<CassandraExecutor>();
        services.AddHostedService<CassandraLogWorker>();
        services.AddScoped<LogSyncInterceptor>();
        services.AddScoped<ILogReader, LogReader>();

        // --- Elasticsearch tìm kiếm (Bước 6): outbox + worker đồng bộ, endpoint tìm kiếm có fallback SQL ---
        services.AddSingleton<SearchOutboxState>();
        services.AddScoped<SearchOutboxInterceptor>();
        services.AddSingleton<ISearchClient, ElasticSearchClient>();
        services.AddHostedService<SearchIndexWorker>();
        services.AddScoped<ISearchService, SearchService>(); // tạo chỉ mục nền, nuốt lỗi nếu Mongo tắt
        return services;
    }
}
