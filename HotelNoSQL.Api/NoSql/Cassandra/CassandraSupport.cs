using System.Collections.Concurrent;
using Cassandra;
using ISession = Cassandra.ISession;
using HotelNoSQL.Api.Middlewares;

namespace HotelNoSQL.Api.NoSql.Cassandra;

/// <summary>Cassandra không kết nối/không phản hồi được (khác với lỗi dữ liệu): worker giữ lô và thử lại sau, đọc thì trả 503.</summary>
public class LogSinkUnavailableException : Exception
{
    public LogSinkUnavailableException(string message, Exception? inner = null) : base(message, inner) { }

    public static bool Is(Exception ex) => ex is NoHostAvailableException or OperationTimedOutException or ReadTimeoutException
        or WriteTimeoutException or UnavailableException or OverloadedException or TimeoutException or System.Net.Sockets.SocketException
        or LogSinkUnavailableException || ex is AggregateException a && a.InnerExceptions.Any(Is) || ex.InnerException is { } i && Is(i);
}

/// <summary>Lấy ISession (lười) + prepare câu lệnh một lần. Chung cho writer và reader.</summary>
public class CassandraStatements
{
    private readonly IServiceProvider _sp;
    private readonly ConcurrentDictionary<string, Task<PreparedStatement>> _cache = new();
    private ISession? _session;

    public CassandraStatements(IServiceProvider sp) => _sp = sp;

    /// <summary>Resolve ISession (có thể chặn đồng bộ lúc Connect) nên đẩy sang thread khác; lỗi kết nối → LogSinkUnavailableException.</summary>
    public async Task<ISession> SessionAsync()
    {
        try
        {
            var s = await Task.Run(() => _sp.GetRequiredService<ISession>());
            if (!ReferenceEquals(s, _session)) { _cache.Clear(); _session = s; }
            return s;
        }
        catch (Exception ex) when (LogSinkUnavailableException.Is(ex))
        {
            throw new LogSinkUnavailableException("Không kết nối được Cassandra: " + ex.Message, ex);
        }
    }

    public async Task<PreparedStatement> PrepareAsync(ISession session, string cql)
    {
        var task = _cache.GetOrAdd(cql, c => session.PrepareAsync(c));
        try { return await task; }
        catch { _cache.TryRemove(cql, out _); throw; }
    }
}

/// <summary>Chạy truy vấn ĐỌC Cassandra, đổi lỗi/timeout (~2s) thành 503 "CASSANDRA_KHONG_KHA_DUNG" (cùng kiểu MongoExecutor).</summary>
public class CassandraExecutor
{
    public const string MaLoi = "CASSANDRA_KHONG_KHA_DUNG";
    public const string ThongBao = "Kho nhật ký Cassandra tạm thời không khả dụng, vui lòng thử lại sau.";
    private static readonly TimeSpan GioiHan = TimeSpan.FromSeconds(2);

    private readonly CassandraStatements _stmts;
    private readonly CassandraOptions _options;
    private readonly ILogger<CassandraExecutor> _logger;

    public CassandraExecutor(CassandraStatements stmts, Microsoft.Extensions.Options.IOptions<CassandraOptions> options, ILogger<CassandraExecutor> logger)
    {
        _stmts = stmts;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<T> RunAsync<T>(Func<ISession, CassandraStatements, Task<T>> viec)
    {
        if (!_options.Enabled) throw new ApiException(StatusCodes.Status503ServiceUnavailable, MaLoi, ThongBao);
        try
        {
            var task = Task.Run(async () => await viec(await _stmts.SessionAsync(), _stmts));
            if (await Task.WhenAny(task, Task.Delay(GioiHan)) != task)
            {
                _ = task.ContinueWith(t => _ = t.Exception, TaskContinuationOptions.OnlyOnFaulted);
                throw new TimeoutException("Cassandra không phản hồi trong 2 giây");
            }
            return await task;
        }
        catch (Exception ex) when (ex is not ApiException && (LogSinkUnavailableException.Is(ex) || ex is DriverException))
        {
            _logger.LogWarning("Cassandra lỗi khi đọc: {Loi}", ex.Message);
            throw new ApiException(StatusCodes.Status503ServiceUnavailable, MaLoi, ThongBao);
        }
    }
}
