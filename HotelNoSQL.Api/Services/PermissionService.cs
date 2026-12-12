using HotelNoSQL.Api.DTOs.Roles;
using HotelNoSQL.Domain.Enums;
using HotelNoSQL.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.Services;

public interface IPermissionService
{
    Task<MyPermissionsDto> GetForRoleAsync(string vaiTro);

    Task<MyPermissionsDto> GetForAccountAsync(string tenDN);

    Task<bool> CoQuyenAsync(string tenDN, params string[] quyen);
}

public class PermissionService : IPermissionService
{
    private readonly HotelNoSQLDbContext _context;

    public PermissionService(HotelNoSQLDbContext context) => _context = context;

    public async Task<MyPermissionsDto> GetForRoleAsync(string vaiTro)
    {
        var quyen = vaiTro == "KHACH_HANG"
            ? new List<string>()
            : await _context.VaiTroQuyens.AsNoTracking()
                .Where(x => x.VaiTro.TenVaiTro == vaiTro)
                .Select(x => x.Quyen.TenQuyen)
                .OrderBy(x => x)
                .ToListAsync();

        return new MyPermissionsDto { VaiTro = vaiTro, Quyen = quyen };
    }

    public async Task<MyPermissionsDto> GetForAccountAsync(string tenDN)
    {
        var taiKhoan = await _context.TaiKhoans.AsNoTracking()
            .Where(x => x.TenDN == tenDN)
            .Select(x => new { x.LoaiTaiKhoan, x.TrangThai, VaiTro = x.NhanVien == null ? null : x.NhanVien.VaiTro.TenVaiTro })
            .FirstOrDefaultAsync();
        if (taiKhoan is null || taiKhoan.TrangThai != TrangThaiTaiKhoan.HOAT_DONG)
            return new MyPermissionsDto { VaiTro = string.Empty };

        return await GetForRoleAsync(taiKhoan.LoaiTaiKhoan == LoaiTaiKhoan.KHACH_HANG ? "KHACH_HANG" : taiKhoan.VaiTro ?? string.Empty);
    }

    public async Task<bool> CoQuyenAsync(string tenDN, params string[] quyen)
        => (await GetForAccountAsync(tenDN)).Quyen.Intersect(quyen).Any();
}
