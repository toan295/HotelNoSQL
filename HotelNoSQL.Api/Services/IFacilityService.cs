using HotelNoSQL.Api.DTOs.Facilities;

namespace HotelNoSQL.Api.Services;

public interface IFacilityService
{
    Task<List<FacilityDto>> GetByRoomAsync(string maPhong);
    Task<FacilityDto> CreateForRoomAsync(string maPhong, FacilityRequest request);
    Task<FacilityDto> CreateAsync(FacilityRequest request);
    Task<FacilityDto> UpdateAsync(string maSo, FacilityRequest request);
    Task DeleteAsync(string maSo, string? lyDo = null);
    Task<FacilityDto> TransferAsync(string maSo, FacilityTransferRequest request);
    Task<FacilityOverviewDto> GetOverviewAsync();
    Task<List<FacilityHistoryEntryDto>> GetHistoryAsync(string maSo);
}
