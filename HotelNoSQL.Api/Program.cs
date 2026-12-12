using HotelNoSQL.Api.NoSql;
using System.Text;
using System.Text.Json;
using HotelNoSQL.Api.Auditing;
using HotelNoSQL.Api.Controllers;
using HotelNoSQL.Api.DTOs.Common;
using HotelNoSQL.Api.Middlewares;
using HotelNoSQL.Api.Services;
using HotelNoSQL.Api.Services.Auth;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;
using HotelNoSQL.Api.Services.Payments;
using HotelNoSQL.Infrastructure;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;

Console.OutputEncoding = System.Text.Encoding.UTF8;
var builder = WebApplication.CreateBuilder(args);
if (!builder.Environment.IsEnvironment("IntegrationTest"))
    builder.Configuration.AddJsonFile("appsettings.Local.json", optional: true, reloadOnChange: true);

builder.Services.AddControllers()
    .ConfigureApiBehaviorOptions(options =>
    {
        options.InvalidModelStateResponseFactory = context =>
        {
            var cacLoi = context.ModelState
                .Where(kv => kv.Value?.Errors.Count > 0)
                .Select(kv => new { Key = kv.Key, Error = kv.Value!.Errors[0] })
                .ToList();

            var loi = cacLoi.FirstOrDefault(x => x.Key.StartsWith('$')) ?? cacLoi.FirstOrDefault();
            var tenThamSo = context.ActionDescriptor.Parameters.Select(p => p.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var field = loi is null || tenThamSo.Contains(loi.Key) ? null : ChuanHoaTenTruong(loi.Key);

            string message;
            if (loi is null)
                message = "Dữ liệu gửi lên không hợp lệ.";
            else if (loi.Key.StartsWith('$'))
                message = field is null
                    ? "Nội dung JSON sai cú pháp."
                    : $"Trường '{field}' không đúng kiểu dữ liệu hoặc định dạng.";
            else if (field is null)
                message = "Thiếu nội dung request (JSON body).";
            else if (loi.Error.ErrorMessage.EndsWith("field is required.", StringComparison.Ordinal))
                message = $"Trường '{field}' là bắt buộc.";
            else
                message = string.IsNullOrWhiteSpace(loi.Error.ErrorMessage)
                    ? loi.Error.Exception?.Message ?? "Dữ liệu gửi lên không hợp lệ."
                    : loi.Error.ErrorMessage;

            var body = ApiErrorResponse.Of("DU_LIEU_KHONG_HOP_LE", message, field);
            return new BadRequestObjectResult(body);
        };

        options.SuppressMapClientErrors = true;
    });

static string? ChuanHoaTenTruong(string key)
{
    var k = key.StartsWith("$.") ? key[2..] : key == "$" ? string.Empty : key;
    if (k.Length == 0) return null;
    return string.Join('.', k.Split('.').Select(seg =>
    {
        var ngoac = seg.IndexOf('[');
        var ten = ngoac < 0 ? seg : seg[..ngoac];
        return JsonNamingPolicy.CamelCase.ConvertName(ten) + (ngoac < 0 ? string.Empty : seg[ngoac..]);
    }));
}

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<AuditTrail>();
builder.Services.AddScoped<IAuditTrail>(sp => sp.GetRequiredService<AuditTrail>());
builder.Services.AddScoped<AuditSaveChangesInterceptor>();
builder.Services.AddDbContext<HotelNoSQLDbContext>((sp, options) =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"), sql => sql.CommandTimeout(120))
        .AddInterceptors(sp.GetRequiredService<AuditSaveChangesInterceptor>(), sp.GetRequiredService<RedisSyncInterceptor>(),
            sp.GetRequiredService<HotelNoSQL.Api.NoSql.Cassandra.LogSyncInterceptor>(),
            sp.GetRequiredService<HotelNoSQL.Api.NoSql.Search.SearchOutboxInterceptor>())); // LogSync PHẢI sau Audit để thấy NhatKyThaoTac/LichSuTinhTrangPhong vừa được thêm

builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IRoomTypeService, RoomTypeService>();
builder.Services.AddScoped<IRoomService, RoomService>();
builder.Services.AddScoped<IDichVuService, DichVuService>();
builder.Services.AddScoped<IPromotionService, PromotionService>();
builder.Services.AddScoped<IFacilityService, FacilityService>();
builder.Services.AddMemoryCache();
builder.Services.Configure<HotelNoSQL.Api.Services.Chatbot.LlmOptions>(builder.Configuration.GetSection(HotelNoSQL.Api.Services.Chatbot.LlmOptions.SectionName));
builder.Services.AddSingleton<HotelNoSQL.Api.Services.Chatbot.LlmChatbotState>();
builder.Services.AddHttpClient<HotelNoSQL.Api.Services.Chatbot.ILlmClient, HotelNoSQL.Api.Services.Chatbot.LlmClient>(c => c.Timeout = TimeSpan.FromSeconds(120));
builder.Services.AddScoped<ChatbotService>();
builder.Services.AddScoped<HotelNoSQL.Api.Services.Chatbot.ChatbotContextBuilder>();
builder.Services.AddScoped<IChatbotService, HotelNoSQL.Api.Services.Chatbot.LlmChatbotService>();
builder.Services.AddScoped<IGuestService, GuestService>();
builder.Services.AddScoped<IStayService, StayService>();
builder.Services.AddScoped<IBookingService, BookingService>();
builder.Services.AddScoped<ICheckInService, CheckInService>();
builder.Services.AddScoped<IInvoiceService, InvoiceService>();
builder.Services.AddScoped<IRoleService, RoleService>();
builder.Services.AddScoped<IBackupService, BackupService>();
builder.Services.AddScoped<IAuditLogService, AuditLogService>();
builder.Services.AddScoped<HotelNoSQL.Api.Middlewares.KhoangNgayBaoCaoFilter>();
builder.Services.AddScoped<IReportService, ReportService>();
builder.Services.AddScoped<IManagementReportService, ManagementReportService>();
builder.Services.AddScoped<HotelNoSQL.Api.Services.Finance.IManagementReportExporter, HotelNoSQL.Api.Services.Finance.ManagementReportExporter>();
builder.Services.AddHostedService<PhieuChoQuaHanService>();
builder.Services.Configure<HotelNoSQL.Api.Services.Finance.FinanceOptions>(builder.Configuration.GetSection(HotelNoSQL.Api.Services.Finance.FinanceOptions.SectionName));
builder.Services.AddScoped<IRoomImageService, RoomImageService>();

builder.Services.Configure<PaymentOptions>(builder.Configuration.GetSection(PaymentOptions.SectionName));
builder.Services.AddScoped<IPaymentService, PaymentService>();

builder.Services.AddNoSqlStores(builder.Configuration); // 4 CSDL NoSQL: kết nối lười, DB tắt không làm app sập
builder.Services.Configure<AuthOptions>(builder.Configuration.GetSection(AuthOptions.SectionName));
builder.Services.Configure<EmailOptions>(builder.Configuration.GetSection(EmailOptions.SectionName));
builder.Services.AddSingleton<IEmailSender, SmtpEmailSender>();
builder.Services.AddSingleton<ChannelEmailQueue>();
builder.Services.AddSingleton<IEmailQueue>(sp => sp.GetRequiredService<ChannelEmailQueue>());
builder.Services.AddHostedService<EmailDispatcher>();
builder.Services.AddScoped<IPasswordService, PasswordService>();

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor;
    options.ForwardLimit = 1;
    foreach (var ip in builder.Configuration.GetSection($"{AuthOptions.SectionName}:TrustedProxies").Get<string[]>() ?? [])
        if (System.Net.IPAddress.TryParse(ip, out var diaChi))
            options.KnownProxies.Add(diaChi);
});

builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy(PasswordController.RateLimitPolicy, httpContext =>
    {
        var cauHinh = httpContext.RequestServices.GetRequiredService<IOptions<AuthOptions>>().Value;
        return RateLimitPartition.GetFixedWindowLimiter(httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(1, cauHinh.ForgotPasswordMaxPerIp),
            Window = TimeSpan.FromMinutes(Math.Max(1, cauHinh.ForgotPasswordWindowMinutes)),
            QueueLimit = 0
        });
    });
    options.AddPolicy(AuthController.LoginRateLimitPolicy, httpContext =>
    {
        var cauHinh = httpContext.RequestServices.GetRequiredService<IOptions<AuthOptions>>().Value;
        return RateLimitPartition.GetFixedWindowLimiter("login:" + (httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(1, cauHinh.LoginMaxPerIp),
            Window = TimeSpan.FromMinutes(Math.Max(1, cauHinh.LoginWindowMinutes)),
            QueueLimit = 0
        });
    });
    options.AddPolicy(AuthController.RegisterRateLimitPolicy, httpContext =>
    {
        var cauHinh = httpContext.RequestServices.GetRequiredService<IOptions<AuthOptions>>().Value;
        return RateLimitPartition.GetFixedWindowLimiter("register:" + (httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown"), _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(1, cauHinh.RegisterMaxPerIp),
            Window = TimeSpan.FromMinutes(Math.Max(1, cauHinh.RegisterWindowMinutes)),
            QueueLimit = 0
        });
    });
    options.AddPolicy(ChatbotController.RateLimitPolicy, httpContext =>
    {
        var llm = httpContext.RequestServices.GetRequiredService<IOptionsMonitor<HotelNoSQL.Api.Services.Chatbot.LlmOptions>>().CurrentValue;
        if (!llm.Enabled) return RateLimitPartition.GetNoLimiter("chatbot-khong-gioi-han");
        return RateLimitPartition.GetFixedWindowLimiter(httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown", _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = Math.Max(1, llm.RatePerMinutePerIp),
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0
        });
    });
    options.OnRejected = async (rejected, cancellationToken) =>
    {
        var response = rejected.HttpContext.Response;
        if (rejected.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
            response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();
        response.ContentType = "application/json";
        await response.WriteAsync(JsonSerializer.Serialize(
            ApiErrorResponse.Of("QUA_NHIEU_YEU_CAU", "Bạn đã gửi quá nhiều yêu cầu. Vui lòng thử lại sau ít phút."),
            new JsonSerializerOptions(JsonSerializerDefaults.Web)), cancellationToken);
    };
});

const string CorsPolicyName = "WebClient";
var corsOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? Array.Empty<string>();
builder.Services.AddCors(options =>
{
    options.AddPolicy(CorsPolicyName, policy =>
    {
        if (corsOrigins.Length > 0)
            policy.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod();
    });
});

var jwtKey = builder.Configuration["Jwt:Key"]
    ?? throw new InvalidOperationException("Thiếu cấu hình Jwt:Key. Thiết lập qua User Secrets: dotnet user-secrets set \"Jwt:Key\" \"...\"");

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidateAudience = true,
            ValidAudience = builder.Configuration["Jwt:Audience"],
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddSingleton<IAuthorizationPolicyProvider, HotelNoSQL.Api.Authorization.PermissionPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, HotelNoSQL.Api.Authorization.PermissionHandler>();
builder.Services.AddScoped<IPermissionService, PermissionService>();
builder.Services.AddSingleton<IAuthorizationMiddlewareResultHandler, ApiAuthorizationMiddlewareResultHandler>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "Hotel Management API", Version = "v1" });

    var securityScheme = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Nhập access token dạng: Bearer {token}"
    };
    options.AddSecurityDefinition("Bearer", securityScheme);
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        { new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } }, Array.Empty<string>() }
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var context = scope.ServiceProvider.GetRequiredService<HotelNoSQLDbContext>();
    const string huongDan = "Hãy tạo cơ sở dữ liệu bằng các script trong thư mục Database/ (chạy Database/Tao-CoSoDuLieu.ps1) rồi khởi động lại API.";
    if (!await context.Database.CanConnectAsync())
        throw new InvalidOperationException("Không kết nối được cơ sở dữ liệu theo ConnectionStrings:DefaultConnection. " + huongDan);
    try { _ = await context.VaiTros.AnyAsync(); }
    catch (Microsoft.Data.SqlClient.SqlException e) when (e.Number == 208)
    {
        throw new InvalidOperationException("Cơ sở dữ liệu đã có nhưng chưa có bảng của hệ thống (thiếu bảng VaiTros). " + huongDan, e);
    }

    // Bảng outbox Elasticsearch (Database/05_NoSql_SearchOutbox.sql). Thiếu bảng → tắt outbox (cảnh báo) chứ KHÔNG làm hỏng nghiệp vụ/khởi động.
    try
    {
        if (context.Database.IsRelational()) _ = await context.SearchOutboxes.AnyAsync();
    }
    catch (Microsoft.Data.SqlClient.SqlException e) when (e.Number == 208)
    {
        scope.ServiceProvider.GetRequiredService<HotelNoSQL.Api.NoSql.Search.SearchOutboxState>().Available = false;
        app.Logger.LogWarning("Chưa có bảng SearchOutbox: bỏ qua đồng bộ Elasticsearch. Chạy Database/05_NoSql_SearchOutbox.sql rồi khởi động lại API.");
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseForwardedHeaders();

app.UseMiddleware<ExceptionHandlingMiddleware>();

app.UseStatusCodePages(async statusCodeContext =>
{
    var response = statusCodeContext.HttpContext.Response;
    var (code, message) = response.StatusCode switch
    {
        StatusCodes.Status404NotFound => ("KHONG_TIM_THAY_DUONG_DAN", "Không tìm thấy endpoint được yêu cầu."),
        StatusCodes.Status405MethodNotAllowed => ("PHUONG_THUC_KHONG_HO_TRO", "Endpoint không hỗ trợ phương thức HTTP này."),
        StatusCodes.Status415UnsupportedMediaType => ("KIEU_NOI_DUNG_KHONG_HO_TRO", "Chỉ chấp nhận nội dung JSON (Content-Type: application/json)."),
        _ => ($"LOI_HTTP_{response.StatusCode}", "Yêu cầu không thể xử lý.")
    };
    response.ContentType = "application/json";
    await response.WriteAsync(JsonSerializer.Serialize(ApiErrorResponse.Of(code, message), new JsonSerializerOptions(JsonSerializerDefaults.Web)));
});

app.UseHttpsRedirection();

var thuMucAnhPhong = RoomImageStorage.ResolveRoot(app.Configuration, app.Environment);
Directory.CreateDirectory(thuMucAnhPhong);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(thuMucAnhPhong),
    RequestPath = RoomImageStorage.RequestPath,
    OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl = "no-cache"
});

app.UseCors(CorsPolicyName);

app.UseRateLimiter();

app.UseMiddleware<AuditLoggingMiddleware>();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

if (!app.Environment.IsDevelopment() && app.Services.GetRequiredService<IOptions<PaymentOptions>>().Value.DemoMode && !app.Environment.IsEnvironment("IntegrationTest"))
    throw new InvalidOperationException("Payment:DemoMode đang bật ngoài môi trường Development: khách có thể tự xác nhận đã chuyển khoản mà không trả tiền. Hãy đặt Payment:DemoMode=false.");

{
    var po = app.Services.GetRequiredService<IOptions<PaymentOptions>>().Value;
    var eo = app.Services.GetRequiredService<IOptions<EmailOptions>>().Value;
    var soTk = po.Bank.AccountNumber ?? "";
    app.Logger.LogInformation("File cấu hình riêng appsettings.Local.json: {TrangThai}", File.Exists(Path.Combine(app.Environment.ContentRootPath, "appsettings.Local.json")) ? "đã nạp" : "KHÔNG thấy trong " + app.Environment.ContentRootPath);
    app.Logger.LogInformation("Cấu hình ngân hàng: {TrangThai}", po.BankDaCauHinh
        ? $"tài khoản THẬT {po.Bank.BankName} ****{(soTk.Length >= 4 ? soTk[^4..] : soTk)} ({po.Bank.AccountName})"
        : po.DemoMode ? "CHƯA đủ thông tin (cần BankName, BankBin, AccountNumber, AccountName) - đang dùng tài khoản MẪU (chế độ thử nghiệm)" : "CHƯA cấu hình - không tạo được mã QR");
    if (po.DemoMode && po.BankDaCauHinh)
        app.Logger.LogWarning("CẢNH BÁO: Payment:DemoMode đang BẬT cùng tài khoản ngân hàng THẬT - khách bấm \"Tôi đã chuyển khoản\" là được xác nhận cọc dù tiền chưa về. Chỉ dùng khi demo; tắt DemoMode trước khi nhận khách thật.");
    app.Logger.LogInformation("Cấu hình email: {TrangThai}", !string.IsNullOrWhiteSpace(eo.Smtp.Host) && !string.IsNullOrWhiteSpace(eo.Smtp.From)
        ? $"{eo.Smtp.Host}:{eo.Smtp.Port} (gửi từ {eo.Smtp.From})" : "CHƯA cấu hình (Email:Smtp:Host/From) - Quên mật khẩu sẽ báo lỗi");
}

app.Run();

public partial class Program { }
