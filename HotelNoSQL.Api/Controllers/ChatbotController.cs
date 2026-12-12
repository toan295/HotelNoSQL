using HotelNoSQL.Api.DTOs.Chatbot;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Api.Services.Chatbot;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace HotelNoSQL.Api.Controllers;

[ApiController]
[Route("api/v1/chatbot")]
public class ChatbotController : ControllerBase
{
    public const string RateLimitPolicy = "chatbot";

    private readonly IChatbotService _chatbotService;

    public ChatbotController(IChatbotService chatbotService)
    {
        _chatbotService = chatbotService;
    }

    [HttpPost("ask")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicy)]
    public async Task<IActionResult> Ask([FromBody] ChatbotAskRequest request)
    {
        var ketQua = await _chatbotService.AskAsync(request.CauHoi);
        return Ok(ApiResponse<ChatbotAskResponse>.Ok(new ChatbotAskResponse { CauTraLoi = ketQua.CauTraLoi, GoiY = ketQua.GoiY.ToList() }));
    }

    [HttpGet("suggestions")]
    [AllowAnonymous]
    public IActionResult Suggestions()
        => Ok(ApiResponse<List<string>>.Ok(ChatbotGoiY.MacDinh.ToList()));
}
