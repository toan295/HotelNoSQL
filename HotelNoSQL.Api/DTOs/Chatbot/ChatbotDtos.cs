namespace HotelNoSQL.Api.DTOs.Chatbot;

public class ChatbotAskRequest
{
    [global::System.ComponentModel.DataAnnotations.StringLength(1000)]
    public string CauHoi { get; set; } = null!;
}

public class ChatbotAskResponse
{
    public string CauTraLoi { get; set; } = null!;

    public List<string> GoiY { get; set; } = new();
}
