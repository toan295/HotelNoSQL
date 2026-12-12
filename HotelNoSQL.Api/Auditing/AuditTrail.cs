using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using HotelNoSQL.Domain;
using HotelNoSQL.Domain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Security.Cryptography;
using System.Text;

namespace HotelNoSQL.Api.Auditing;

public interface IAuditTrail
{
    string? TenDN { get; }
    string? DiaChiIP { get; }

    bool DaGhi { get; }

    string? LyDoTinhTrangPhong { get; set; }

    void Ghi(string hanhDong, string? doiTuong = null, string? chiTiet = null);
}

public sealed class AuditTrail : IAuditTrail
{
    private readonly IHttpContextAccessor _http;
    private readonly List<NhatKyThaoTac> _choGhi = new();

    public AuditTrail(IHttpContextAccessor http) => _http = http;

    public string? TenDN
    {
        get
        {
            var user = _http.HttpContext?.User;
            return user?.FindFirstValue(JwtRegisteredClaimNames.Sub) ?? user?.FindFirstValue(ClaimTypes.NameIdentifier);
        }
    }

    public string? DiaChiIP => _http.HttpContext?.Connection.RemoteIpAddress?.ToString();

    public bool DaGhi { get; private set; }

    public string? LyDoTinhTrangPhong { get; set; }

    public void Ghi(string hanhDong, string? doiTuong = null, string? chiTiet = null)
    {
        var tenDN = TenDN;
        if (string.IsNullOrEmpty(tenDN)) return;
        _choGhi.Add(new NhatKyThaoTac
        {
            MaTaiKhoan = tenDN,
            HanhDong = hanhDong.Length > 100 ? hanhDong[..100] : hanhDong,
            DoiTuongTacDong = doiTuong is { Length: > 100 } ? doiTuong[..100] : doiTuong,
            ThoiGian = DateTime.Now,
            DiaChiIP = DiaChiIP,
            ChiTiet = chiTiet
        });
        DaGhi = true;
    }

    internal List<NhatKyThaoTac> LayHangCho()
    {
        var ds = _choGhi.ToList();
        _choGhi.Clear();
        return ds;
    }

    internal void DanhDauDaGhi() => DaGhi = true;
}

public sealed class AuditSaveChangesInterceptor : SaveChangesInterceptor
{
    private readonly AuditTrail _audit;
    private readonly byte[] _khoaKy;
    private bool _chatbotCanDocLai;

    public AuditSaveChangesInterceptor(AuditTrail audit, IConfiguration configuration)
    {
        _audit = audit;
        _khoaKy = KhoaKy(configuration);
    }

    internal static byte[] KhoaKy(IConfiguration configuration)
        => Encoding.UTF8.GetBytes(configuration["Audit:SigningKey"] ?? configuration["Jwt:Key"] ?? "HotelNoSQL-audit-khong-co-khoa");

    internal static string NoiDungKy(NhatKyThaoTac x)
        => string.Join("|", x.MaTaiKhoan, x.HanhDong, x.DoiTuongTacDong ?? "", x.ThoiGian.ToString("yyyy-MM-ddTHH:mm:ss.fffffff", System.Globalization.CultureInfo.InvariantCulture),
            x.DiaChiIP ?? "", x.ChiTiet ?? "", x.KetQua, x.MaLoi ?? "");

    internal static string TinhChuKy(byte[] khoa, NhatKyThaoTac x)
        => Convert.ToHexString(HMACSHA256.HashData(khoa, Encoding.UTF8.GetBytes(NoiDungKy(x))));

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        XuLy(eventData.Context);
        return result;
    }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        XuLy(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override int SavedChanges(SaveChangesCompletedEventData eventData, int result)
    {
        BaoChatbotNeuCan();
        return result;
    }

    public override ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        BaoChatbotNeuCan();
        return ValueTask.FromResult(result);
    }

    public override void SaveChangesFailed(DbContextErrorEventData eventData) => _chatbotCanDocLai = false;

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData, CancellationToken cancellationToken = default)
    {
        _chatbotCanDocLai = false;
        return Task.CompletedTask;
    }

    private void BaoChatbotNeuCan()
    {
        if (!_chatbotCanDocLai) return;
        _chatbotCanDocLai = false;
        HotelNoSQL.Api.Services.Chatbot.ChatbotDuLieu.DaThayDoi();
    }

    private void XuLy(DbContext? context)
    {
        if (context is null) return;

        _chatbotCanDocLai = context.ChangeTracker.Entries()
            .Any(x => x.State is EntityState.Added or EntityState.Modified or EntityState.Deleted && HotelNoSQL.Api.Services.Chatbot.ChatbotDuLieu.LienQuan(x.Entity));

        foreach (var nhatKy in _audit.LayHangCho())
            context.Set<NhatKyThaoTac>().Add(nhatKy);

        foreach (var entry in context.ChangeTracker.Entries<NhatKyThaoTac>().Where(x => x.State == EntityState.Added))
        {
            var nk = entry.Entity;
            if (string.IsNullOrEmpty(nk.KetQua)) nk.KetQua = "THANH_CONG";
            nk.ChuKy = TinhChuKy(_khoaKy, nk);
        }

        var bayGio = DateTime.Now;
        foreach (var entry in context.ChangeTracker.Entries<Phong>().Where(x => x.State == EntityState.Modified).ToList())
        {
            var tinhTrang = entry.Property(x => x.TinhTrang);
            if (!tinhTrang.IsModified || tinhTrang.OriginalValue == tinhTrang.CurrentValue) continue;

            context.Set<LichSuTinhTrangPhong>().Add(new LichSuTinhTrangPhong
            {
                MaPhong = entry.Entity.MaPhong,
                TuTinhTrang = tinhTrang.OriginalValue,
                DenTinhTrang = tinhTrang.CurrentValue,
                ThoiGian = bayGio,
                MaTaiKhoan = _audit.TenDN,
                LyDo = _audit.LyDoTinhTrangPhong is { Length: > 255 } lyDo ? lyDo[..255] : _audit.LyDoTinhTrangPhong
            });
        }

        if (context.ChangeTracker.Entries<NhatKyThaoTac>().Any(x => x.State == EntityState.Added))
            _audit.DanhDauDaGhi();
    }
}
