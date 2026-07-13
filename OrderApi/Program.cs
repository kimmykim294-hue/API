using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Microsoft.Extensions.Options;
using FluentValidation;
using System.Security.Claims;
using OrderApi.Authorization;
using OrderApi.Data;
using OrderApi.Data.Interceptors;
using OrderApi.Endpoints;
using OrderApi.ExceptionHandling;
using OrderApi.Services.External.Tms;
using OrderApi.Middleware;
using OrderApi.Models;
using OrderApi.Services.External.Warehouse;
using OrderApi.Services.Implementations;
using OrderApi.Services.Interfaces;
using OrderApi.Dtos;
using OrderApi.Validators;
using OrderApi.Realtime;

var builder = WebApplication.CreateBuilder(args);

var publicKeyPath = Path.Combine(builder.Environment.ContentRootPath, "Key", "public.key");
if (!File.Exists(publicKeyPath))
{
    throw new FileNotFoundException($"JWT public key file not found: {publicKeyPath}");
}

var publicKeyPem = File.ReadAllText(publicKeyPath);
var rsa = RSA.Create();
rsa.ImportFromPem(publicKeyPem);
var signingKey = new RsaSecurityKey(rsa);
var jwtConfig = builder.Configuration.GetSection("Jwt");
var validateIssuer = jwtConfig.GetValue("ValidateIssuer", true);
var validateAudience = jwtConfig.GetValue("ValidateAudience", true);
var validateLifetime = jwtConfig.GetValue("ValidateLifetime", true);
var validIssuers = jwtConfig.GetSection("ValidIssuers").Get<string[]>() ?? Array.Empty<string>();
var validAudiences = jwtConfig.GetSection("ValidAudiences").Get<string[]>() ?? Array.Empty<string>();
var configuredUrls = builder.Configuration["ASPNETCORE_URLS"] ?? string.Empty;
var hasHttpsEndpoint = configuredUrls
    .Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
    .Any(url => url.StartsWith("https://", StringComparison.OrdinalIgnoreCase));

// Register DbContext
builder.Services.AddSingleton<UpdatedAtSaveChangesInterceptor>();
builder.Services.AddDbContext<AppDbContext>((sp, options) =>
    options
        .UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection"))
        .ConfigureWarnings(w => w.Ignore(RelationalEventId.PendingModelChangesWarning))
        .AddInterceptors(sp.GetRequiredService<UpdatedAtSaveChangesInterceptor>()));

builder.Services.AddScoped<IOrderService, OrderService>();
builder.Services.AddScoped<IReturnOrderService, ReturnOrderService>();
builder.Services.AddScoped<IOrderSubOrderService, OrderSubOrderService>();
builder.Services.AddScoped<IOrderTimelineSnapshotService, OrderTimelineSnapshotService>();
builder.Services.AddScoped<IOrderReadModelRefreshService, OrderReadModelRefreshService>();
builder.Services.AddScoped<IOrderReadModelDirtyQueueService, OrderReadModelDirtyQueueService>();
builder.Services.AddScoped<IOrderLotStateSyncService, OrderLotStateSyncService>();
builder.Services.AddScoped<IOrderItemShipmentService, OrderItemShipmentService>();
builder.Services.AddScoped<IOrderDailyOverviewRefreshService, OrderDailyOverviewRefreshService>();
builder.Services.AddScoped<IOrderDailyOverviewDirtyQueueService, OrderDailyOverviewDirtyQueueService>();
builder.Services.AddScoped<IUserWorkDashboardRefreshService, UserWorkDashboardRefreshService>();
builder.Services.AddScoped<IOrderIntegrationRequestProcessorService, OrderIntegrationRequestProcessorService>();
builder.Services.AddScoped<IWarehouseAssignmentService, WarehouseAssignmentService>();
builder.Services.AddScoped<ITmsDispatchWorkflow, TmsDispatchWorkflow>();
builder.Services.AddScoped<IProductionPlanImportService, ProductionPlanImportService>();
builder.Services.AddScoped<IOrderNotificationService, OrderNotificationService>();
builder.Services.AddScoped<IUserActivityService, UserActivityService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<IRealtimeAudienceResolver, RealtimeAudienceResolver>();
builder.Services.AddScoped<IRealtimePublisher, RealtimePublisher>();
builder.Services.AddSignalR();
builder.Services
    .AddOptions<TmsDeliveryApiOptions>()
    .Bind(builder.Configuration.GetSection("TmsDeliveryApi"));
builder.Services.AddHttpClient<ITmsDispatchClient, TmsDeliveryOrderClient>((sp, client) =>
{
    var options = sp.GetRequiredService<IOptions<TmsDeliveryApiOptions>>().Value;
    if (!string.IsNullOrWhiteSpace(options.BaseUrl))
    {
        client.BaseAddress = new Uri(options.BaseUrl);
    }

    client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
});
builder.Services.AddScoped<IWarehouseStockService, WarehouseStockService>();
builder.Services.AddHttpContextAccessor();
builder.Services
    .AddOptions<WarehouseApiOptions>()
    .Bind(builder.Configuration.GetSection("WarehouseApi"));
builder.Services.AddHttpClient<IWarehouseApiClient, WarehouseApiClient>((sp, client) =>
{
    var options = sp.GetRequiredService<IOptions<WarehouseApiOptions>>().Value;
    if (!string.IsNullOrWhiteSpace(options.BaseUrl))
    {
        client.BaseAddress = new Uri(options.BaseUrl);
    }

    client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
}).ConfigurePrimaryHttpMessageHandler(sp =>
{
    var options = sp.GetRequiredService<IOptions<WarehouseApiOptions>>().Value;

    var handler = new HttpClientHandler();
    if (options.IgnoreSslErrors)
    {
        handler.ServerCertificateCustomValidationCallback = HttpClientHandler.DangerousAcceptAnyServerCertificateValidator;
    }

    return handler;
});
builder.Services.AddScoped<IOrderItemService, OrderItemService>();
builder.Services.AddScoped<IOrderStepLogService, OrderStepLogService>();
builder.Services.AddScoped<IUserLineScopeService, UserLineScopeService>();
builder.Services.AddScoped<ICurrentUserPermissionService, CurrentUserPermissionService>();
builder.Services.AddScoped<IPermissionProfileService, PermissionProfileService>();
builder.Services.AddScoped<IScopeRequestNotificationService, ScopeRequestNotificationService>();
builder.Services.AddScoped<IPermissionScopeRequestService, PermissionScopeRequestService>();
builder.Services.AddScoped<IAccessPolicyService, AccessPolicyService>();
builder.Services
    .AddOptions<EmailSettings>()
    .Bind(builder.Configuration.GetSection("EmailSettings"))
    .Validate(x => !string.IsNullOrWhiteSpace(x.Host), "EmailSettings:Host is required")
    .Validate(x => x.Port > 0, "EmailSettings:Port must be greater than zero")
    .ValidateOnStart();
builder.Services
    .AddOptions<DashboardEmailSettings>()
    .Bind(builder.Configuration.GetSection("DashboardEmail"))
    .Validate(
        x => !x.Enabled || x.SendToSupervisors || !string.IsNullOrWhiteSpace(x.ToEmails),
        "DashboardEmail:ToEmails is required when enabled unless DashboardEmail:SendToSupervisors is true")
    .Validate(x => x.SendHour is >= 0 and <= 23, "DashboardEmail:SendHour must be between 0 and 23")
    .Validate(x => x.SendMinute is >= 0 and <= 59, "DashboardEmail:SendMinute must be between 0 and 59")
    .ValidateOnStart();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<IDashboardEmailDeliveryService, DashboardEmailDeliveryService>();
builder.Services.AddMemoryCache();
builder.Services.AddHostedService<OrderReadModelRefreshHostedService>();
builder.Services.AddHostedService<OrderDailyOverviewRefreshHostedService>();
builder.Services.AddHostedService<OrderIntegrationRequestProcessorHostedService>();
builder.Services.AddHostedService<FleetShipmentAutoArriveHostedService>();
builder.Services.AddHostedService<DashboardEmailHostedService>();
builder.Services.AddHostedService<SubOrderAutoCancelHostedService>();
builder.Services.AddHostedService<OrderDeadlineAlertHostedService>();
builder.Services.AddScoped<IValidator<CreateOrderDto>, CreateOrderDtoValidator>();
builder.Services.AddScoped<IValidator<CreateReturnOrderDto>, CreateReturnOrderDtoValidator>();
builder.Services.AddScoped<IValidator<CreateOrderItemByOrderIdDto>, CreateOrderItemByOrderIdDtoValidator>();
builder.Services.AddScoped<IValidator<ConfirmPreparingDto>, ConfirmPreparingDtoValidator>();
builder.Services.AddScoped<IValidator<SubmitPreparingDto>, SubmitPreparingDtoValidator>();
builder.Services.AddScoped<IValidator<SubmitSubOrderPreparingDto>, SubmitSubOrderPreparingDtoValidator>();
builder.Services.AddScoped<IValidator<CancelOrderDto>, CancelOrderDtoValidator>();
builder.Services.AddScoped<IValidator<RejectOrderDto>, RejectOrderDtoValidator>();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.Events = new JwtBearerEvents
        {
            OnMessageReceived = context =>
            {
                var authorizationHeader = NormalizeBearerToken(context.Request.Headers.Authorization.ToString());
                if (!string.IsNullOrWhiteSpace(authorizationHeader))
                {
                    context.Token = authorizationHeader;
                    return Task.CompletedTask;
                }

                var accessToken = NormalizeBearerToken(context.Request.Query["access_token"]);
                var path = context.HttpContext.Request.Path;

                if (!string.IsNullOrWhiteSpace(accessToken) &&
                    path.StartsWithSegments("/hubs/order", StringComparison.OrdinalIgnoreCase))
                {
                    context.Token = accessToken;
                }

                return Task.CompletedTask;
            },
            OnAuthenticationFailed = context =>
            {
                var logger = context.HttpContext.RequestServices
                    .GetRequiredService<ILoggerFactory>()
                    .CreateLogger("JwtBearer");
                logger.LogWarning(context.Exception, "JWT auth failed: {Message}", context.Exception.Message);
                return Task.CompletedTask;
            },
            OnChallenge = context =>
            {
                if (!string.IsNullOrWhiteSpace(context.ErrorDescription))
                {
                    var logger = context.HttpContext.RequestServices
                        .GetRequiredService<ILoggerFactory>()
                        .CreateLogger("JwtBearer");
                    logger.LogWarning("JWT challenge: {Error} - {Description}", context.Error, context.ErrorDescription);
                }

                return Task.CompletedTask;
            }
        };

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,
            ValidateIssuer = validateIssuer,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidIssuers = validIssuers.Length > 0 ? validIssuers : null,
            ValidateAudience = validateAudience,
            ValidAudience = builder.Configuration["Jwt:Audience"],
            ValidAudiences = validAudiences.Length > 0 ? validAudiences : null,
            ValidateLifetime = validateLifetime,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("Admin", policy =>
    {
        policy.RequireAssertion(context =>
            context.User.IsInRole(AccessRoles.Admin) ||
            context.User.IsInRole(AccessRoles.SuperAdmin) ||
            context.User.IsInRole(AccessRoles.SystemAdmin) ||
            context.User.Claims.Any(claim =>
                (claim.Type == ClaimTypes.Role ||
                 string.Equals(claim.Type, "role", StringComparison.OrdinalIgnoreCase) ||
                 string.Equals(claim.Type, "roles", StringComparison.OrdinalIgnoreCase)) &&
                AccessRoles.IsAdmin(claim.Value)));
    });

    foreach (var definition in PermissionCatalog.Definitions)
    {
        options.AddPolicy(definition.Key, policy =>
        {
            policy.RequireAssertion(context =>
                PermissionClaims.HasPermission(context.User, definition.Key));
        });
    }
});
builder.Services.AddCors(options =>
{
    options.AddPolicy("FrontendCors", policy =>
    {
        policy
            .AllowAnyOrigin()
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

// Swagger
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Paste the JWT only. Swagger will add the Bearer prefix automatically."
    });

    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var runDatabaseMaintenanceOnStartup = app.Configuration.GetValue("DatabaseMaintenance:RunOnStartup", app.Environment.IsDevelopment());
    if (runDatabaseMaintenanceOnStartup)
    {
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await StartupDatabaseMaintenance.RunAsync(db);
    }
    else
    {
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        logger.LogInformation("Startup database maintenance is disabled. Apply migrations and seed data during deployment.");
    }
}

if (app.Environment.IsDevelopment())
{
}

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
     app.UseSwagger();
    app.UseSwaggerUI();
}

if (!app.Environment.IsDevelopment() && hasHttpsEndpoint)
{
    app.UseHttpsRedirection();
}
app.UseExceptionHandler();
app.UseRouting();
app.UseCors("FrontendCors");
app.UseMiddleware<RejectUnmatchedApiRequestsMiddleware>();
app.UseAuthentication();
app.UseMiddleware<InactivityTimeoutMiddleware>();
app.UseAuthorization();

app.MapOrderItemsEndpoints();
app.MapOrdersEndpoints();
app.MapReturnOrdersEndpoints();
app.MapProductionPlansEndpoints();
app.MapShipmentsEndpoints();
app.MapSubOrdersEndpoints();
app.MapOrderNotificationsEndpoints();
app.MapScopeRequestNotificationsEndpoints();
app.MapPermissionsEndpoints();
app.MapPickupLocationMappingsEndpoints();
app.MapDashboardEndpoints();
app.MapHub<OrderHub>("/hubs/order").RequireAuthorization();

app.Run();

static string? NormalizeBearerToken(string? value)
{
    if (string.IsNullOrWhiteSpace(value))
    {
        return null;
    }

    var token = value.Trim().Trim('"');

    token = ExtractTokenValue(token) ?? token;

    while (token.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
    {
        token = token["Bearer ".Length..].Trim().Trim('"');
        token = ExtractTokenValue(token) ?? token;
    }

    return string.IsNullOrWhiteSpace(token) ? null : token;
}

static string? ExtractTokenValue(string value)
{
    if (string.IsNullOrWhiteSpace(value))
    {
        return null;
    }

    var trimmed = value.Trim();
    if (!trimmed.StartsWith('{'))
    {
        return null;
    }

    try
    {
        using var document = System.Text.Json.JsonDocument.Parse(trimmed);
        var root = document.RootElement;
        if (root.ValueKind != System.Text.Json.JsonValueKind.Object)
        {
            return null;
        }

        foreach (var propertyName in new[]
                 {
                     "token",
                     "accessToken",
                     "access_token",
                     "jwt",
                     "bearerToken",
                     "AuthorizationToken",
                     "mesToken"
                 })
        {
            if (!root.TryGetProperty(propertyName, out var property))
            {
                continue;
            }

            if (property.ValueKind == System.Text.Json.JsonValueKind.String)
            {
                var token = property.GetString()?.Trim();
                if (!string.IsNullOrWhiteSpace(token))
                {
                    return token;
                }
            }
        }
    }
    catch
    {
        return null;
    }

    return null;
}
