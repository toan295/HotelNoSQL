using HotelNoSQL.Api.DTOs.Media;

namespace HotelNoSQL.Api.Services;

public interface IRoomImageService
{
    List<RoomImageDto> GetAll();
    Task<RoomImageDto> SaveAsync(string slot, IFormFile? file);
    Task DeleteAsync(string slot);
}
