namespace HotelNoSQL.Web.Models.Common;

public class ApiEnvelope<T>
{
    public bool Success { get; set; }
    public T? Data { get; set; }
    public object? Meta { get; set; }
}

public class ApiErrorEnvelope
{
    public bool Success { get; set; }
    public ApiErrorBody? Error { get; set; }
}

public class ApiErrorBody
{
    public string Code { get; set; } = null!;
    public string Message { get; set; } = null!;
    public string? Field { get; set; }
}

public class ApiResult<T>
{
    public bool Success { get; set; }
    public int StatusCode { get; set; }
    public T? Data { get; set; }
    public string? ErrorMessage { get; set; }
    public string? ErrorCode { get; set; }
    public string? ErrorField { get; set; }

    public const string MaLoiKhongKetNoi = "API_KHONG_PHAN_HOI";

    public bool KhongKetNoi => ErrorCode == MaLoiKhongKetNoi;
}
