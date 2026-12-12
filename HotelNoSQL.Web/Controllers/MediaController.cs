using System.Text.RegularExpressions;
using HotelNoSQL.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace HotelNoSQL.Web.Controllers;

[Route("media/rooms")]
public class MediaController : Controller
{
    private static readonly Regex TenFileHopLe = new(@"^(?:hero|LP\d{2}(?:-[1-3])?)\.(?:jpg|jpeg|png|webp)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    private readonly ApiClient _apiClient;

    public MediaController(ApiClient apiClient)
    {
        _apiClient = apiClient;
    }

    [HttpGet("{file}")]
    public async Task<IActionResult> Room(string file)
    {
        if (!TenFileHopLe.IsMatch(file))
            return NotFound();

        var anh = await _apiClient.GetBinaryAsync($"media/rooms/{file}");
        if (anh is null)
            return NotFound();

        Response.Headers.CacheControl = Request.Query.ContainsKey("v") ? "public, max-age=604800" : "no-cache";
        return File(anh.Value.Data, anh.Value.ContentType);
    }
}
