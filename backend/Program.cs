using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using TecNM.Residency.Activities;
using TecNM.Residency.Admin;
using TecNM.Residency.Advisors;
using TecNM.Residency.Auth;
using TecNM.Residency.Common;
using TecNM.Residency.Common.EmailVerification;
using TecNM.Residency.Common.Notifications;
using TecNM.Residency.Common.Settings;
using TecNM.Residency.Companies;
using TecNM.Residency.Documents;
using TecNM.Residency.Evaluations;
using TecNM.Residency.Careers;
using TecNM.Residency.Projects;
using TecNM.Residency.Notifications;
using TecNM.Residency.Searches;
using TecNM.Residency.Students;
using TecNM.Residency.OfficialTemplates;

var builder = WebApplication.CreateBuilder(args);

// Configuración de límites de tamaño para subida de archivos (30MB de buffer para formatos y documentos)
builder.WebHost.ConfigureKestrel(serverOptions =>
{
    serverOptions.Limits.MaxRequestBodySize = 30 * 1024 * 1024;
});

builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(options =>
{
    options.MultipartBodyLengthLimit = 30 * 1024 * 1024;
    options.ValueLengthLimit = 30 * 1024 * 1024;
});

builder.Services.AddControllers();
builder.Services.AddMemoryCache();
builder.Services.AddHttpClient("LoginControl").ConfigurePrimaryHttpMessageHandler(() =>
{
    var pin = builder.Configuration["LoginControl:CertificateSha256"]?.Replace(":", "").Trim();
    var handler = new HttpClientHandler { AllowAutoRedirect = false };
    if (!string.IsNullOrEmpty(pin))
    {
        handler.ServerCertificateCustomValidationCallback = (_, certificate, _, errors) =>
            errors == System.Net.Security.SslPolicyErrors.None ||
            (certificate != null && pin.Length == 64 &&
             string.Equals(certificate.GetCertHashString(System.Security.Cryptography.HashAlgorithmName.SHA256), pin, StringComparison.OrdinalIgnoreCase) &&
             DateTime.UtcNow >= certificate.NotBefore.ToUniversalTime() && DateTime.UtcNow <= certificate.NotAfter.ToUniversalTime());
    }
    return handler;
});
builder.Services.AddSingleton<CentralSessionValidator>();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSignalR();

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? new[] { "http://localhost:5085", "http://localhost:8080", "http://residencias.tecnm-monclova.local" };

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.WithOrigins(allowedOrigins)
              .AllowAnyHeader()
              .AllowAnyMethod()
              .AllowCredentials();
    });
});

builder.Services.Configure<JwtSettings>(
    builder.Configuration.GetSection("Jwt"));

if (!JwtSecretPolicy.IsValid(builder.Configuration["Jwt:Secret"]))
    throw new InvalidOperationException("Configura una clave JWT propia de al menos 32 bytes; no se permiten valores de ejemplo.");

builder.Services.AddScoped<AuditSessionInterceptor>();
builder.Services.AddDbContext<AppDbContext>((sp, options) =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"))
           .AddInterceptors(sp.GetRequiredService<AuditSessionInterceptor>()));

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    var jwtSettings = builder.Configuration.GetSection("Jwt").Get<JwtSettings>()!;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        ValidIssuer = jwtSettings.Issuer,
        ValidAudience = jwtSettings.Audience,
        IssuerSigningKey = new SymmetricSecurityKey(
            Encoding.UTF8.GetBytes(jwtSettings.Secret)),
        ClockSkew = TimeSpan.Zero
    };
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async context =>
        {
            var validator = context.HttpContext.RequestServices.GetRequiredService<CentralSessionValidator>();
            if (context.Principal == null || !await validator.IsValidAsync(context.Principal, context.HttpContext.RequestAborted))
                context.Fail("La sesión central no está vigente o no está disponible.");
        },
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Query["access_token"];
            var path = context.HttpContext.Request.Path;
            if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
            {
                context.Token = accessToken;
            }
            return Task.CompletedTask;
        }
    };
});

builder.Services.AddAuthorization(options =>
    options.FallbackPolicy = new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICurrentUserService, CurrentUserService>();

builder.Services.AddScoped<IAuthRepository, AuthRepository>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IRoleRepository, RoleRepository>();
builder.Services.AddScoped<IRoleService, RoleService>();
builder.Services.AddScoped<IStudentRepository, StudentRepository>();
builder.Services.AddScoped<IStudentService, StudentService>();
builder.Services.AddScoped<IAdvisorRepository, AdvisorRepository>();
builder.Services.AddScoped<IAdvisorService, AdvisorService>();
builder.Services.AddScoped<IProjectRepository, ProjectRepository>();
builder.Services.AddScoped<IProjectService, ProjectService>();
builder.Services.AddScoped<IActivityRepository, ActivityRepository>();
builder.Services.AddScoped<IActivityService, ActivityService>();
builder.Services.AddScoped<IEvaluationRepository, EvaluationRepository>();
builder.Services.AddScoped<IEvaluationService, EvaluationService>();
builder.Services.AddScoped<IDashboardMetricsService, DashboardMetricsService>();
builder.Services.AddScoped<IReportGeneratorService, ReportGeneratorService>();
builder.Services.AddScoped<IDocumentRepository, DocumentRepository>();
builder.Services.AddScoped<IDocumentService, DocumentService>();
builder.Services.AddScoped<ICompanyRepository, CompanyRepository>();
builder.Services.AddScoped<ICompanyService, CompanyService>();
builder.Services.AddSingleton<SearchRegistry>();
builder.Services.AddScoped<ISearchService, SearchService>();
builder.Services.AddScoped<ICareerRepository, CareerRepository>();
builder.Services.AddScoped<ICareerService, CareerService>();
builder.Services.AddScoped<INotificationRepository, NotificationRepository>();
builder.Services.AddScoped<INotificationService, NotificationService>();
builder.Services.AddScoped<IOfficialTemplateRepository, OfficialTemplateRepository>();
builder.Services.AddScoped<IOfficialTemplateService, OfficialTemplateService>();

// Email Notification Services
builder.Services.Configure<SmtpOptions>(builder.Configuration.GetSection(SmtpOptions.SectionName));
builder.Services.AddSingleton<IEmailQueue, EmailQueue>();
builder.Services.AddSingleton<IEmailTemplateService, EmailTemplateService>();
builder.Services.AddScoped<ISystemSettingService, SystemSettingService>();
builder.Services.AddHostedService<EmailBackgroundWorker>();

// Institutional Email Verification & Options
builder.Services.Configure<InstitutionalEmailOptions>(builder.Configuration.GetSection(InstitutionalEmailOptions.SectionName));
var instEmailConfig = builder.Configuration.GetSection(InstitutionalEmailOptions.SectionName).Get<InstitutionalEmailOptions>();
if (instEmailConfig?.AllowedDomains != null && instEmailConfig.AllowedDomains.Count > 0)
{
    InstitutionalEmail.AllowedDomains = instEmailConfig.AllowedDomains;
}
builder.Services.AddScoped<IEmailVerificationService, EmailVerificationService>();

var app = builder.Build();

app.UseCors("AllowAll");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<NotificationHub>("/hubs/notifications", options => options.CloseOnAuthenticationExpiration = true);

// Endpoint OpenAPI 3.0 dinámico sin dependencias externas (IFF-1019)
app.MapGet("/api/v1/openapi.json", (Microsoft.AspNetCore.Mvc.ApiExplorer.IApiDescriptionGroupCollectionProvider apiExplorer) =>
{
    var paths = new Dictionary<string, Dictionary<string, object>>();
    foreach (var group in apiExplorer.ApiDescriptionGroups.Items)
    {
        foreach (var desc in group.Items)
        {
            var route = "/" + (desc.RelativePath ?? string.Empty).TrimStart('/');
            var method = (desc.HttpMethod ?? "GET").ToLowerInvariant();
            if (!paths.TryGetValue(route, out var methods))
            {
                methods = new Dictionary<string, object>();
                paths[route] = methods;
            }
            methods[method] = new
            {
                summary = desc.ActionDescriptor.DisplayName,
                tags = new[] { desc.ActionDescriptor.RouteValues.TryGetValue("controller", out var c) ? c : "API" },
                responses = new Dictionary<string, object>
                {
                    ["200"] = new { description = "OK" }
                }
            };
        }
    }

    return Results.Ok(new
    {
        openapi = "3.0.3",
        info = new
        {
            title = "TecNM Campus Monclova - API de Residencias Profesionales",
            version = "v2.0"
        },
        paths
    });
});

using (var scope = app.Services.CreateScope())
{
    var uploadsDir = Path.GetFullPath(Path.Combine(app.Environment.ContentRootPath, app.Configuration["Uploads:Path"] ?? "uploads", "documents"));
    if (!Directory.Exists(uploadsDir))
    {
        Directory.CreateDirectory(uploadsDir);
    }

    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    try
    {
        // Bootstrap de catálogos RBAC y admin inicial: corre SIEMPRE (producción incluida).
        await DbSeeder.BootstrapSystemAsync(dbContext);

        // Remediación idempotente de acreditaciones InnovaTec completadas indebidamente
        await AccreditationRemediation.RemediateAutocompletedAccreditationsAsync(dbContext, app.Logger);

        // Confirmar solicitudes para todos los estudiantes con anteproyecto activo enviado
        await SolicitudRemediation.RemediateActiveProjectSolicitudesAsync(dbContext, app.Logger);

        // Sincronizar perfil dual de Asesor para Jefes de Carrera
        await CareerHeadAdvisorRemediation.RemediateCareerHeadAdvisorsAsync(dbContext, app.Logger);

        // Generar/Asegurar plantillas Excel por defecto (Plantilla_Alumnos.xlsx y Plantilla_Empresas.xlsx)
        ExcelTemplateSeeder.EnsureTemplatesExist(app.Environment.ContentRootPath, app.Logger);

        // Datos demo (usuarios de prueba y anteproyecto con cronograma): solo desarrollo.
        var demoEnabled = app.Environment.IsDevelopment()
                          || app.Configuration.GetValue<bool>("Seed:Enabled");
        if (demoEnabled)
        {
            await DbSeeder.SeedDemoDataAsync(dbContext);
        }
    }
    catch (Exception ex)
    {
        Console.WriteLine($"[Database Warning] {ex.ToString()}");
    }
}

app.Lifetime.ApplicationStarted.Register(() =>
{
    var addresses = app.Services.GetService<Microsoft.AspNetCore.Hosting.Server.Features.IServerAddressesFeature>()?.Addresses;
    var primaryUrl = addresses?.FirstOrDefault() ?? "http://localhost:5185";

    Console.ForegroundColor = ConsoleColor.Cyan;
    Console.WriteLine("\n==================================================");
    Console.WriteLine(" 🚀 RTecNM V2 BACKEND (REST API) EN EJECUCIÓN");
    Console.WriteLine($" 📌 Servidor API iniciado en: {primaryUrl}");
    Console.WriteLine($" 🔗 Base Endpoint:             {primaryUrl}/api/v1");
    Console.WriteLine("==================================================\n");
    Console.ResetColor();
});

app.Run();
