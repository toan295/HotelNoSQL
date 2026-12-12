namespace HotelNoSQL.Api.Middlewares;

public class ApiException : Exception
{
    public int StatusCode { get; }
    public string Code { get; }
    public string? Field { get; }

    public ApiException(int statusCode, string code, string message, string? field = null) : base(message)
    {
        StatusCode = statusCode;
        Code = code;
        Field = field;
    }
}
