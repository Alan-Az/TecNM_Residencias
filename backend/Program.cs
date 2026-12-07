using System.Net;
using System.Text;
using Microsoft.AspNetCore.HttpOverrides;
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
    ?? new[] { "http://localhost:5085", "http://localhost:8080", "https://localhost:8443", "http://residencias.tecnm-monclova.local", "https://residencias.tecnm-monclova.local", "https://residencias.tecnm-monclova.local:8443" };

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

var readReplicaConn = builder.Configuration.GetConnectionString("ReadReplicaConnection");
builder.Services.AddDbContext<AppReadDbContext>(options =>
    options.UseNpgsql(
        !string.IsNullOrWhiteSpace(readReplicaConn)
            ? readReplicaConn
            : builder.Configuration.GetConnectionString("DefaultConnection")));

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
builder.Services.AddScoped<LoginControlCompletionStore>();
builder.Services.AddScoped<IRoleRepository, RoleRepository>();
builder.Services.AddScoped<IRoleService, RoleService>();
builder.Services.AddHttpClient("ExternalModules", client =>
{
    client.Timeout = TimeSpan.FromSeconds(5);
});
builder.Services.AddScoped<IStudentRepository, StudentRepository>();
builder.Services.AddScoped<IStudentService, StudentService>();
builder.Services.AddScoped<IExternalRequirementsService, ExternalRequirementsService>();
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
var trustedProxy = app.Configuration["ForwardedHeaders:KnownProxy"];
if (!string.IsNullOrWhiteSpace(trustedProxy))
{
    var forwarded = new ForwardedHeadersOptions
    {
        ForwardedHeaders = ForwardedHeaders.XForwardedProto
    };
    forwarded.KnownIPNetworks.Clear();
    forwarded.KnownProxies.Clear();
    forwarded.KnownProxies.Add(IPAddress.Parse(trustedProxy));
    app.UseForwardedHeaders(forwarded);
}


app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHub<NotificationHub>("/hubs/notifications", options => options.CloseOnAuthenticationExpiration = true);

// Healthcheck anónimo para Docker Compose y balanceador Nginx (IFE-1014 / IFH-1002)
app.MapGet("/api/v1/health", async (AppDbContext db, AppReadDbContext readDb, CancellationToken ct) =>
{
    var primaryOk = false;
    var replicaOk = false;
    try { primaryOk = await db.Database.CanConnectAsync(ct); } catch { }
    try { replicaOk = await readDb.Database.CanConnectAsync(ct); } catch { }

    var payload = new
    {
        status = primaryOk ? "healthy" : "unhealthy",
        instance = Environment.MachineName,
        primaryDb = primaryOk,
        readReplica = replicaOk,
        timestamp = DateTimeOffset.UtcNow
    };

    return primaryOk ? Results.Ok(payload) : Results.Json(payload, statusCode: 503);
}).AllowAnonymous();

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

            var parameters = desc.ParameterDescriptions
                .Where(p => p.Source == Microsoft.AspNetCore.Mvc.ModelBinding.BindingSource.Path ||
                            p.Source == Microsoft.AspNetCore.Mvc.ModelBinding.BindingSource.Query)
                .Select(p => new
                {
                    name = p.Name,
                    @in = p.Source == Microsoft.AspNetCore.Mvc.ModelBinding.BindingSource.Path ? "path" : "query",
                    required = p.Source == Microsoft.AspNetCore.Mvc.ModelBinding.BindingSource.Path || p.IsRequired,
                    schema = new { type = p.Type?.Name.ToLowerInvariant() ?? "string" }
                })
                .ToList();

            var bodyParam = desc.ParameterDescriptions
                .FirstOrDefault(p => p.Source == Microsoft.AspNetCore.Mvc.ModelBinding.BindingSource.Body);

            var op = new Dictionary<string, object>
            {
                ["summary"] = desc.ActionDescriptor.DisplayName ?? route,
                ["tags"] = new[] { desc.ActionDescriptor.RouteValues.TryGetValue("controller", out var c) ? c : "API" },
                ["parameters"] = parameters,
                ["responses"] = new Dictionary<string, object>
                {
                    ["200"] = new { description = "OK" },
                    ["401"] = new { description = "No autenticado" },
                    ["403"] = new { description = "Sin permisos" }
                }
            };

            if (bodyParam != null)
            {
                var props = bodyParam.Type?
                    .GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance)
                    .ToDictionary(
                        prop => char.ToLowerInvariant(prop.Name[0]) + prop.Name[1..],
                        prop => (object)new { type = prop.PropertyType.Name.ToLowerInvariant() })
                    ?? new Dictionary<string, object>();

                op["requestBody"] = new
                {
                    required = true,
                    content = new Dictionary<string, object>
                    {
                        ["application/json"] = new
                        {
                            schema = new { type = "object", properties = props }
                        }
                    }
                };
            }

            methods[method] = op;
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
        components = new
        {
            securitySchemes = new Dictionary<string, object>
            {
                ["Bearer"] = new { type = "http", scheme = "bearer", bearerFormat = "JWT" }
            }
        },
        security = new[] { new Dictionary<string, string[]> { ["Bearer"] = Array.Empty<string>() } },
        paths
    });
}).AllowAnonymous();

app.MapGet("/api/docs", () => Results.Content("""
<!doctype html>
<html lang="es">
<head>
  <meta charset="utf-8" />
  <title>TecNM Residencias - Documentación OpenAPI</title>
  <style>
    body { font-family: system-ui, sans-serif; margin: 0; background: #0f172a; color: #e2e8f0; }
    header { background: #1B396A; padding: 16px 24px; display: flex; justify-content: space-between; align-items: center; border-bottom: 3px solid #C5A059; }
    main { max-width: 1100px; margin: 24px auto; padding: 0 16px; }
    .toolbar { display: flex; gap: 12px; margin-bottom: 16px; }
    input { flex: 1; padding: 10px; border-radius: 6px; border: 1px solid #334155; background: #1e293b; color: #f8fafc; }
    .card { background: #1e293b; border: 1px solid #334155; border-radius: 8px; padding: 12px 16px; margin-bottom: 10px; }
    .badge { display: inline-block; padding: 2px 8px; border-radius: 4px; font-weight: 700; font-size: 12px; text-transform: uppercase; margin-right: 8px; background: #244B88; }
    code { color: #93c5fd; }
    pre { background: #0b1220; padding: 10px; border-radius: 6px; overflow-x: auto; font-size: 12px; }
  </style>
</head>
<body>
  <header>
    <div><strong>TecNM Campus Monclova</strong> — API Residencias Profesionales (OpenAPI 3.0)</div>
    <a href="/api/v1/openapi.json" style="color:#C5A059">openapi.json</a>
  </header>
  <main>
    <div class="toolbar">
      <input id="filter" placeholder="Filtrar rutas o controladores..." />
      <input id="token" placeholder="Bearer JWT (opcional para probar GET)" />
    </div>
    <div id="list">Cargando especificación OpenAPI...</div>
  </main>
  <script>
    let spec = null;
    async function load() {
      const res = await fetch('/api/v1/openapi.json');
      spec = await res.json();
      render();
    }
    function render() {
      const q = document.getElementById('filter').value.toLowerCase();
      const out = [];
      for (const [path, methods] of Object.entries(spec.paths || {})) {
        for (const [method, op] of Object.entries(methods)) {
          const tag = (op.tags || ['API'])[0];
          if (q && !path.toLowerCase().includes(q) && !tag.toLowerCase().includes(q)) continue;
          out.push(`<div class="card"><div><span class="badge">${method}</span><code>${path}</code> <small>(${tag})</small></div></div>`);
        }
      }
      document.getElementById('list').innerHTML = out.join('') || '<p>Sin coincidencias.</p>';
    }
    document.getElementById('filter').addEventListener('input', render);
    load();
  </script>
</body>
</html>
""", "text/html; charset=utf-8")).AllowAnonymous();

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
