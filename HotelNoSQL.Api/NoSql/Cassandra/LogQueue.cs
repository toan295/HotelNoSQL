using System.Threading.Channels;
using Microsoft.Extensions.Options;

namespace HotelNoSQL.Api.NoSql.Cassandra;

/// <summary>
/// Cửa vào ghi nhật ký Cassandra cho nghiệp vụ. QUY ƯỚC: Enqueue* KHÔNG BAO GIỜ ném lỗi và KHÔNG chờ I/O —
/// chỉ TryWrite vào Channel có giới hạn; đầy thì bỏ sự kiện mới (trả false) và log Warning (tối đa 1 lần/phút).
/// </summary>
public interface IHotelLog
{
    bool EnqueueAudit(AuditEvent e);
    bool EnqueueRoomStatus(RoomStatusEvent e);
    bool EnqueueStayLog(StayLogEvent e);
    bool EnqueueSearch(SearchLogEvent e);
}

public sealed class NullHotelLog : IHotelLog
{
    public static readonly NullHotelLog Instance = new();
    public bool EnqueueAudit(AuditEvent e) => false;
    public bool EnqueueRoomStatus(RoomStatusEvent e) => false;
    public bool EnqueueStayLog(StayLogEvent e) => false;
    public bool EnqueueSearch(SearchLogEvent e) => false;
}

/// <summary>Giới hạn tần suất log: tối đa 1 lần / khoảng thời gian.</summary>
public sealed class ThrottledLog
{
    private readonly TimeSpan _khoang;
    private long _lanCuoiTicks;

    public ThrottledLog(TimeSpan? khoang = null) => _khoang = khoang ?? TimeSpan.FromMinutes(1);

    public bool ChoPhep()
    {
        var now = Environment.TickCount64;
        var last = Interlocked.Read(ref _lanCuoiTicks);
        if (last != 0 && now - last < (long)_khoang.TotalMilliseconds) return false;
        return Interlocked.CompareExchange(ref _lanCuoiTicks, now == 0 ? 1 : now, last) == last;
    }
}

public sealed class CassandraLogQueue : IHotelLog
{
    private readonly Channel<ILogEvent> _channel;
    private readonly bool _enabled;
    private readonly ILogger<CassandraLogQueue> _logger;
    private readonly ThrottledLog _canhBao = new();
    private long _daBo;

    public CassandraLogQueue(IOptions<CassandraOptions> options, ILogger<CassandraLogQueue> logger)
    {
        _enabled = options.Value.Enabled;
        _logger = logger;
        // DropWrite + TryWrite: đầy thì trả false ngay, không chặn.
        _channel = Channel.CreateBounded<ILogEvent>(new BoundedChannelOptions(Math.Max(1, options.Value.QueueCapacity))
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false
        });
    }

    public ChannelReader<ILogEvent> Reader => _channel.Reader;
    public long DaBo => Interlocked.Read(ref _daBo);

    private bool Enqueue(ILogEvent e)
    {
        if (!_enabled) return false;
        try
        {
            if (_channel.Writer.TryWrite(e)) return true;
            Interlocked.Increment(ref _daBo);
            if (_canhBao.ChoPhep())
                _logger.LogWarning("Hàng đợi nhật ký Cassandra đã đầy; bỏ sự kiện mới (đã bỏ {SoLuong} sự kiện). Dùng backfill để bù sau.", DaBo);
            return false;
        }
        catch
        {
            return false;
        }
    }

    public bool EnqueueAudit(AuditEvent e) => Enqueue(e);
    public bool EnqueueRoomStatus(RoomStatusEvent e) => Enqueue(e);
    public bool EnqueueStayLog(StayLogEvent e) => Enqueue(e);
    public bool EnqueueSearch(SearchLogEvent e) => Enqueue(e);
}
