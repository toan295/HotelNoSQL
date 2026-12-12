using System.Text.Json;
using HotelNoSQL.Api.DTOs.Common;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Authorization.Policy;

namespace HotelNoSQL.Api.Middlewares;

public class ApiAuthorizationMiddlewareResultHandler : IAuthorizationMiddlewareResultHandler
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly AuthorizationMiddlewareResultHandler _defaultHandler = new();

    public async Task HandleAsync(RequestDelegate next, HttpContext context, AuthorizationPolicy policy, PolicyAuthorizationResult authorizeResult)
    {
        if (authorizeResult.Challenged)
        {
            await GhiLoiAsync(context, StatusCodes.Status401Unauthorized, "CHUA_DANG_NHAP", "Bạn cần đăng nhập để thực hiện thao tác này.");
            return;
        }

        if (authorizeResult.Forbidden)
        {
            await GhiLoiAsync(context, StatusCodes.Status403Forbidden, "KHONG_CO_QUYEN", "Bạn không có quyền thực hiện thao tác này.");
            return;
        }

        await _defaultHandler.HandleAsync(next, context, policy, authorizeResult);
    }

    private static async Task GhiLoiAsync(HttpContext context, int statusCode, string code, string message)
    {
        context.Items["MaLoiApi"] = code;
        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/json";
        var body = ApiErrorResponse.Of(code, message);
        await context.Response.WriteAsync(JsonSerializer.Serialize(body, JsonOptions));
    }
}
