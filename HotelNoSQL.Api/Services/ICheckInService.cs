using HotelNoSQL.Api.DTOs.Bookings;

namespace HotelNoSQL.Api.Services;

public interface ICheckInService
{
    Task<CheckInResultDto> CheckInBookingAsync(string maPhieuDat, BookingCheckInRequest request);
    Task<CheckInInfoDto> LayThongTinNhanPhongAsync(string maPhieuDat);
    Task<CheckInResultDto> WalkInAsync(WalkInCheckInRequest request);
}
