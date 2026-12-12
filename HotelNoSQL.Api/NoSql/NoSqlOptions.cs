namespace HotelNoSQL.Api.NoSql;

// Cấu hình kết nối 4 CSDL NoSQL (đọc từ appsettings.json / appsettings.Local.json).
// Enabled = false → bỏ qua hoàn toàn DB đó (health trả "disabled"). Mật khẩu để trong appsettings.Local.json (đã .gitignore).
public class MongoOptions
{
    public const string SectionName = "Mongo";
    public bool Enabled { get; set; } = true;
    public string ConnectionString { get; set; } = "mongodb://localhost:27018";
    public string DatabaseName { get; set; } = "hotel_nosql";
}

public class RedisOptions
{
    public const string SectionName = "Redis";
    public bool Enabled { get; set; } = true;
    // Dùng 127.0.0.1 (không dùng "localhost"): Docker chỉ bind IPv4, "localhost" có thể phân giải sang ::1 và bị treo timeout.
    public string Host { get; set; } = "127.0.0.1";
    public int Port { get; set; } = 6379;
    public string? Password { get; set; }

    // --- Nghiệp vụ dùng Redis (Bước 3) ---
    // Giữ phòng: phiếu CHO_XAC_NHAN chưa đặt cọc quá HoldMinutes phút thì tự hủy.
    public bool HoldEnabled { get; set; } = true;
    public int HoldMinutes { get; set; } = 30;
    // Cache tồn phòng (cache-aside).
    public int AvailabilityCacheSeconds { get; set; } = 60;
    // Khóa đăng nhập tạm: sai >= LoginMaxFails lần thì khóa LoginLockMinutes phút.
    public int LoginMaxFails { get; set; } = 5;
    public int LoginLockMinutes { get; set; } = 15;
}

public class CassandraOptions
{
    public const string SectionName = "Cassandra";
    public bool Enabled { get; set; } = true;
    public string Host { get; set; } = "localhost";
    public int Port { get; set; } = 9042;
    public string Keyspace { get; set; } = "hotel_log";

    // --- Ghi nhật ký bất đồng bộ (Bước 5) ---
    public int QueueCapacity { get; set; } = 10000;               // hàng đợi đầy thì bỏ sự kiện mới
    public int BatchSize { get; set; } = 50;                      // số sự kiện gom mỗi lượt ghi
    public double[] RetryDelaysSeconds { get; set; } = [1, 5, 15]; // lùi dần giữa các lần thử lại
    public double ReconnectDelaySeconds { get; set; } = 30;       // Cassandra tắt: ngủ rồi thử kết nối lại
}

public class ElasticOptions
{
    public const string SectionName = "Elastic";
    public bool Enabled { get; set; } = true;
    public string Uri { get; set; } = "http://localhost:9200";
}
