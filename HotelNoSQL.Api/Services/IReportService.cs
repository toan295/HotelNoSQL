using HotelNoSQL.Api.DTOs.Reports;

namespace HotelNoSQL.Api.Services;

public interface IReportService
{
    Task<RevenueReportDto> RevenueAsync(DateOnly from, DateOnly to);
    Task<OccupancyReportDto> OccupancyAsync(DateOnly from, DateOnly to);
    Task<GuestReportDto> GuestsAsync(DateOnly from, DateOnly to);
}
