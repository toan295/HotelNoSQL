using HotelNoSQL.Api.Services.Chatbot;

namespace HotelNoSQL.Api.Services;

public interface IChatbotService
{
    Task<ChatbotAnswer> AskAsync(string cauHoi);
}
