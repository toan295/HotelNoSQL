using HotelNoSQL.Api.DTOs.Services;

namespace HotelNoSQL.Api.Services;

public interface IDichVuService
{
    Task<List<ServiceDto>> GetAllAsync(bool gomNgungPhucVu = false);
    Task<ServiceDto> CreateAsync(ServiceRequest request);
    Task<ServiceDto> UpdateAsync(string maDV, ServiceRequest request);
    Task DeleteAsync(string maDV);

    Task<ServiceCatalogDto> GetCatalogAsync();
    Task<List<ServiceHistoryEntryDto>> GetHistoryAsync(string ma);

    Task<List<ServiceDetailDto>> GetDetailsAsync(string maDV);
    Task<ServiceDetailDto> CreateDetailAsync(string maDV, ServiceDetailRequest request);
    Task<ServiceDetailDto> UpdateDetailAsync(string maDV, string maCTDV, ServiceDetailRequest request);
    Task DeleteDetailAsync(string maDV, string maCTDV);
}
