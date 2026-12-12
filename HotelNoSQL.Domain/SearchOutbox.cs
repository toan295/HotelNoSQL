namespace HotelNoSQL.Domain;

/// <summary>
/// Hộp thư đi (outbox) đồng bộ sang Elasticsearch: được ghi CÙNG GIAO DỊCH với thay đổi Khach/LoaiPhong
/// (xem SearchOutboxInterceptor) và được SearchIndexWorker đọc để đánh chỉ mục bất đồng bộ.
/// </summary>
public class SearchOutbox
{
    public const string Guest = "GUEST";
    public const string RoomType = "ROOMTYPE";
    public const string Upsert = "UPSERT";
    public const string Delete = "DELETE";
    public const int SoLanThuToiDa = 10;

    public long Id { get; set; }
    public string EntityType { get; set; } = null!;
    public string EntityId { get; set; } = null!;
    public string Operation { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public DateTime? ProcessedAt { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }
}
