using System.Security.Cryptography;
using System.Text;
using HotelNoSQL.Api.DTOs.Auth;
using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Domain;
using HotelNoSQL.Domain.Enums;
using HotelNoSQL.Api.NoSql;
using HotelNoSQL.Infrastructure;
using Microsoft.Extensions.Options;
using Microsoft.EntityFrameworkCore;

namespace HotelNoSQL.Api.Services;

public class AuthService : IAuthService
{
    private const int SoLanDangNhapSaiToiDa = 5;
    private const int DoDaiMatKhauToiThieu = 8;

    private readonly HotelNoSQLDbContext _context;
    private readonly ITokenService _tokenService;
    private readonly ILogger<AuthService> _logger;

    private readonly IHotelRedis _redis;
    private readonly RedisOptions _redisOptions;

    // redis/redisOptions tùy chọn để test cũ (tạo thủ công) vẫn chạy: không có Redis = hành vi như trước.
    public AuthService(HotelNoSQLDbContext context, ITokenService tokenService, ILogger<AuthService> logger,
        IHotelRedis? redis = null, IOptions<RedisOptions>? redisOptions = null)
    {
        _context = context;
        _tokenService = tokenService;
        _logger = logger;
        _redis = redis ?? NullHotelRedis.Instance;
        _redisOptions = redisOptions?.Value ?? new RedisOptions();
    }

    // Lớp khóa đăng nhập tạm bằng Redis (chồng lên cơ chế khóa vĩnh viễn trong DB).
    private async Task KiemTraKhoaTamAsync(string tenDN)
    {
        var (soLan, ttl) = await _redis.GetLoginFailAsync(tenDN);
        if (soLan < _redisOptions.LoginMaxFails) return;
        var phut = (int)Math.Ceiling((ttl ?? TimeSpan.FromMinutes(_redisOptions.LoginLockMinutes)).TotalMinutes);
        throw new ApiException(StatusCodes.Status429TooManyRequests, "DANG_NHAP_TAM_KHOA",
            $"Đăng nhập sai quá {_redisOptions.LoginMaxFails} lần. Vui lòng thử lại sau {Math.Max(1, phut)} phút.");
    }

    private Task GhiSaiAsync(string tenDN) => _redis.IncrementLoginFailAsync(tenDN, TimeSpan.FromMinutes(_redisOptions.LoginLockMinutes));

    public async Task<RegisterResultDto> RegisterAsync(RegisterRequest request)
    {
        if (string.IsNullOrEmpty(request.MatKhau) || request.MatKhau.Length < DoDaiMatKhauToiThieu)
            throw new ApiException(StatusCodes.Status400BadRequest, "MAT_KHAU_QUA_NGAN", $"Mật khẩu phải có ít nhất {DoDaiMatKhauToiThieu} ký tự.", nameof(request.MatKhau));
        if (request.MatKhau.Length > PasswordService.DoDaiToiDa)
            throw new ApiException(StatusCodes.Status400BadRequest, "MAT_KHAU_QUA_DAI", $"Mật khẩu tối đa {PasswordService.DoDaiToiDa} ký tự.", nameof(request.MatKhau));

        GuestService.KiemTraHoTen(request.HoTen);
        request.HoTen = request.HoTen.Trim();

        request.SoDT = ContactValidator.KiemTraSoDT(request.SoDT, nameof(request.SoDT));
        if (string.IsNullOrWhiteSpace(request.Email))
            throw new ApiException(StatusCodes.Status400BadRequest, "THIEU_EMAIL", "Email là bắt buộc (dùng để khôi phục mật khẩu khi bạn quên).", nameof(request.Email));
        ContactValidator.KiemTraEmail(request.Email, nameof(request.Email));
        request.Email = request.Email.Trim();

        await using var transaction = await _context.Database.BeginTransactionAsync();

        await MaCodeGenerator.KhoaTienToAsync(_context, "KH");

        var daTonTai = await _context.Khachs.AnyAsync(x => x.SoDT == request.SoDT)
            || await _context.TaiKhoans.AnyAsync(x => x.TenDN == request.SoDT);
        if (daTonTai)
            throw new ApiException(StatusCodes.Status409Conflict, "SDT_DA_TON_TAI", "Số điện thoại đã được đăng ký.", nameof(request.SoDT));

        if (!string.IsNullOrWhiteSpace(request.Email) && await EmailThuocTaiKhoanKhacAsync(request.Email, null))
            throw new ApiException(StatusCodes.Status409Conflict, "EMAIL_DA_TON_TAI", "Email đã được dùng cho một tài khoản khác.", nameof(request.Email));

        var maKhach = await SinhMaKhachMoiAsync();

        var khach = new Khach
        {
            MaKhach = maKhach,
            HoTen = request.HoTen,
            SoDT = request.SoDT,
            Email = request.Email
        };
        _context.Khachs.Add(khach);

        var taiKhoan = new TaiKhoan
        {
            TenDN = request.SoDT,
            MatKhau = BCrypt.Net.BCrypt.HashPassword(request.MatKhau),
            LoaiTaiKhoan = LoaiTaiKhoan.KHACH_HANG,
            MaKhach = maKhach,
            TrangThai = TrangThaiTaiKhoan.HOAT_DONG
        };
        _context.TaiKhoans.Add(taiKhoan);

        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            throw new ApiException(StatusCodes.Status409Conflict, "SDT_DA_TON_TAI", "Số điện thoại đã được đăng ký.", nameof(request.SoDT));
        }

        await transaction.CommitAsync();

        await GhiNhatKyAsync(taiKhoan.TenDN, "DANG_KY_TAI_KHOAN", $"MaKhach={maKhach}");

        return new RegisterResultDto { MaKhach = maKhach, TenDangNhap = taiKhoan.TenDN };
    }

    public async Task<LoginResultDto> LoginAsync(LoginRequest request)
    {
        await KiemTraKhoaTamAsync(request.TenDangNhap); // bị khóa tạm thì từ chối ngay, không verify mật khẩu
        var taiKhoan = await _context.TaiKhoans
            .Include(x => x.NhanVien).ThenInclude(nv => nv!.VaiTro)
            .FirstOrDefaultAsync(x => x.TenDN == request.TenDangNhap);

        if (taiKhoan is null && request.TenDangNhap.Contains('@'))
        {
            taiKhoan = await _context.TaiKhoans
                .Include(x => x.NhanVien).ThenInclude(nv => nv!.VaiTro)
                .FirstOrDefaultAsync(x => x.LoaiTaiKhoan == LoaiTaiKhoan.KHACH_HANG && x.Khach != null && x.Khach.Email == request.TenDangNhap);
        }

        if (taiKhoan is null && !request.TenDangNhap.Contains('@'))
        {
            taiKhoan = await _context.TaiKhoans
                .Include(x => x.NhanVien).ThenInclude(nv => nv!.VaiTro)
                .FirstOrDefaultAsync(x => x.LoaiTaiKhoan == LoaiTaiKhoan.KHACH_HANG && x.Khach != null && x.Khach.SoDT == request.TenDangNhap);
        }

        if (taiKhoan is null)
        {
            await GhiSaiAsync(request.TenDangNhap); // vẫn đếm theo tên nhập, thông báo giữ nguyên (không lộ tài khoản có tồn tại hay không)
            throw new ApiException(StatusCodes.Status401Unauthorized, "SAI_TAI_KHOAN_MAT_KHAU", "Sai tài khoản hoặc mật khẩu.");
        }

        if (taiKhoan.TrangThai == TrangThaiTaiKhoan.DA_XOA)
        {
            await GhiSaiAsync(request.TenDangNhap);
            throw new ApiException(StatusCodes.Status401Unauthorized, "SAI_TAI_KHOAN_MAT_KHAU", "Sai tài khoản hoặc mật khẩu.");
        }

        if (taiKhoan.TrangThai == TrangThaiTaiKhoan.BI_KHOA)
            throw new ApiException(StatusCodes.Status423Locked, "TAI_KHOAN_BI_KHOA", "Tài khoản đã bị khóa do đăng nhập sai quá số lần cho phép."); 
        var matKhauDung = BCrypt.Net.BCrypt.Verify(request.MatKhau, taiKhoan.MatKhau);
        if (!matKhauDung)
        {
            await GhiSaiAsync(request.TenDangNhap);
            taiKhoan.SoLanDangNhapSai++;
            if (taiKhoan.SoLanDangNhapSai >= SoLanDangNhapSaiToiDa)
            {
                taiKhoan.TrangThai = TrangThaiTaiKhoan.BI_KHOA;
                await _context.SaveChangesAsync();
                await GhiNhatKyAsync(taiKhoan.TenDN, "TAI_KHOAN_BI_KHOA_TU_DONG", $"Sai mat khau {SoLanDangNhapSaiToiDa} lan lien tiep");
                throw new ApiException(StatusCodes.Status423Locked, "TAI_KHOAN_BI_KHOA", "Tài khoản đã bị khóa do đăng nhập sai quá số lần cho phép.");
            }

            await _context.SaveChangesAsync();
            await GhiNhatKyAsync(taiKhoan.TenDN, "DANG_NHAP_THAT_BAI", $"Lan sai thu {taiKhoan.SoLanDangNhapSai}");
            throw new ApiException(StatusCodes.Status401Unauthorized, "SAI_TAI_KHOAN_MAT_KHAU", "Sai tài khoản hoặc mật khẩu.");
        }

        taiKhoan.SoLanDangNhapSai = 0;
        taiKhoan.LanDangNhapCuoi = DateTime.Now;
        await _redis.ResetLoginFailAsync(request.TenDangNhap); // đăng nhập đúng → xóa bộ đếm Redis

        var vaiTro = taiKhoan.LoaiTaiKhoan == LoaiTaiKhoan.KHACH_HANG
            ? "KHACH_HANG"
            : taiKhoan.NhanVien?.VaiTro.TenVaiTro
                ?? throw new ApiException(StatusCodes.Status401Unauthorized, "TAI_KHOAN_KHONG_HOP_LE", "Tài khoản nhân viên chưa được gán vai trò.");

        var accessToken = _tokenService.GenerateAccessToken(taiKhoan, vaiTro);
        var refreshToken = _tokenService.GenerateRefreshToken();

        taiKhoan.RefreshToken = HashToken(refreshToken);
        taiKhoan.RefreshTokenExpiry = DateTime.UtcNow.AddDays(_tokenService.RefreshTokenExpiryDays);

        await _context.SaveChangesAsync();
        await GhiNhatKyAsync(taiKhoan.TenDN, "DANG_NHAP_THANH_CONG");

        return new LoginResultDto
        {
            AccessToken = accessToken,
            RefreshToken = refreshToken,
            ExpiresInMinutes = _tokenService.AccessTokenExpiryMinutes
        };
    }

    public async Task<RefreshResultDto> RefreshAsync(RefreshRequest request)
    {
        var hash = HashToken(request.RefreshToken);
        var taiKhoan = await _context.TaiKhoans
            .Include(x => x.NhanVien).ThenInclude(nv => nv!.VaiTro)
            .FirstOrDefaultAsync(x => x.RefreshToken == hash);

        if (taiKhoan is null || taiKhoan.RefreshTokenExpiry is null || taiKhoan.RefreshTokenExpiry < DateTime.UtcNow)
            throw new ApiException(StatusCodes.Status401Unauthorized, "REFRESH_TOKEN_KHONG_HOP_LE", "Refresh token không hợp lệ hoặc đã hết hạn.");

        if (taiKhoan.TrangThai != TrangThaiTaiKhoan.HOAT_DONG)
            throw new ApiException(StatusCodes.Status423Locked, "TAI_KHOAN_BI_KHOA", "Tài khoản đã bị khóa.");

        var vaiTro = taiKhoan.LoaiTaiKhoan == LoaiTaiKhoan.KHACH_HANG
            ? "KHACH_HANG"
            : taiKhoan.NhanVien?.VaiTro.TenVaiTro
                ?? throw new ApiException(StatusCodes.Status401Unauthorized, "TAI_KHOAN_KHONG_HOP_LE", "Tài khoản nhân viên chưa được gán vai trò.");

        var accessToken = _tokenService.GenerateAccessToken(taiKhoan, vaiTro);

        return new RefreshResultDto
        {
            AccessToken = accessToken,
            ExpiresInMinutes = _tokenService.AccessTokenExpiryMinutes
        };
    }

    public async Task LogoutAsync(string tenDangNhap)
    {
        var taiKhoan = await _context.TaiKhoans.FirstOrDefaultAsync(x => x.TenDN == tenDangNhap);
        if (taiKhoan is null) return;

        taiKhoan.RefreshToken = null;
        taiKhoan.RefreshTokenExpiry = null;
        await _context.SaveChangesAsync();
        await GhiNhatKyAsync(taiKhoan.TenDN, "DANG_XUAT");
    }

    private static string HashToken(string rawToken)
        => Convert.ToBase64String(SHA256.HashData(Encoding.UTF8.GetBytes(rawToken)));

    private async Task GhiNhatKyAsync(string maTaiKhoan, string hanhDong, string? chiTiet = null)
    {
        try
        {
            _context.NhatKyThaoTacs.Add(new NhatKyThaoTac
            {
                MaTaiKhoan = maTaiKhoan,
                HanhDong = hanhDong,
                ThoiGian = DateTime.Now,
                ChiTiet = chiTiet
            });
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
        }
    }

    internal static Task<bool> EmailThuocTaiKhoanKhacAsync(HotelNoSQLDbContext context, string email, string? maKhachHienTai)
        => context.TaiKhoans.AnyAsync(x => x.LoaiTaiKhoan == LoaiTaiKhoan.KHACH_HANG && x.Khach != null
            && x.Khach.Email == email.Trim() && x.MaKhach != maKhachHienTai);

    private Task<bool> EmailThuocTaiKhoanKhacAsync(string email, string? maKhachHienTai)
        => EmailThuocTaiKhoanKhacAsync(_context, email, maKhachHienTai);

    private async Task<string> SinhMaKhachMoiAsync()
    {
        var maKhachs = await _context.Khachs.Select(x => x.MaKhach).ToListAsync();
        var soLon = maKhachs
            .Select(ma => int.TryParse(ma.Replace("KH", string.Empty), out var so) ? so : 0)
            .DefaultIfEmpty(0)
            .Max();

        return $"KH{soLon + 1:D2}";
    }
}
