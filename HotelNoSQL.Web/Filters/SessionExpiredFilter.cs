using HotelNoSQL.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace HotelNoSQL.Web.Filters;

public class SessionExpiredFilter : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is ApiSessionExpiredException)
        {
            var request = context.HttpContext.Request;
            var returnUrl = HttpMethods.IsGet(request.Method) ? request.Path.Value + request.QueryString.Value : null;
            context.Result = new RedirectToActionResult("Login", "Account", new { returnUrl });
            context.ExceptionHandled = true;
        }
    }
}
