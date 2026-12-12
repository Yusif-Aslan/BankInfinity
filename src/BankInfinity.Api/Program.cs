// src/BankInfinity.Api/Program.cs
using System.Text;
using BankInfinity.Api.Authentication;
using BankInfinity.Api.Filters;
using BankInfinity.Api.HealthChecks;
using BankInfinity.Api.Middleware;
using BankInfinity.Api.RateLimiting;
using BankInfinity.Application;
using BankInfinity.Infrastructure;
using BankInfinity.Infrastructure.Identity;
using BankInfinity.Infrastructure.Messaging.RabbitMq;
using HealthChecks.RabbitMQ;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using RabbitMQ.Client;
using Serilog;

var builder = WebApplication.CreateBuilder(args);

builder.Host.UseSerilog((context, services, configuration) => configuration
    .ReadFrom.Configuration(context.Configuration)
    .ReadFrom.Services(services)
    .Enrich.FromLogContext()
    .WriteTo.Console(formatProvider: System.Globalization.CultureInfo.InvariantCulture));

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration);

builder.Services.AddHttpContextAccessor();

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>()
            ?? throw new InvalidOperationException("Missing 'Jwt' configuration section.");

        // Without this, the JWT handler's legacy inbound claim mapping silently renames the
        // "sub" claim to ClaimTypes.NameIdentifier after validation, so every
        // User.FindFirstValue(JwtRegisteredClaimNames.Sub) lookup in CurrentUserService (used
        // for every resource-ownership check) returns null and gets treated as unauthenticated.
        options.MapInboundClaims = false;

        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30)
        };

        // Read the JWT from the httpOnly cookie instead of the Authorization header.
        options.Events = new JwtBearerEvents { OnMessageReceived = CookieTokenExtractor.ExtractFromCookie };
    });

builder.Services.AddAuthorization();

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "bi_csrf";
    options.Cookie.HttpOnly = true;
    // SameAsRequest, not Always: this app expects to run behind a TLS-terminating reverse
    // proxy (Kestrel itself sees plain HTTP), and honours that via UseForwardedHeaders() below
    // — Always would throw on every request whose forwarded scheme resolves to HTTP even
    // though the original client connection was HTTPS end to end.
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.Cookie.SameSite = SameSiteMode.Strict;
});

builder.Services.AddScoped<AntiforgeryActionFilter>();

builder.Services
    .AddControllers(options => options.Filters.Add<AntiforgeryActionFilter>())
    .AddJsonOptions(options =>
        options.JsonSerializerOptions.PropertyNamingPolicy = System.Text.Json.JsonNamingPolicy.CamelCase);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new Microsoft.OpenApi.OpenApiInfo
    {
        Title = "BankInfinity API",
        Version = "v1"
    });
});

builder.Services.AddExceptionHandler<GlobalExceptionHandler>();
builder.Services.AddProblemDetails();

// NpgsqlDataSource and RabbitMqConnectionProvider are both already registered as singletons
// by AddInfrastructure above — the health checks reuse those same instances.
builder.Services
    .AddHealthChecks()
    .AddNpgSql(sp => sp.GetRequiredService<NpgsqlDataSource>(), name: "postgres", tags: ["ready"])
    .AddRabbitMQ(
        sp => sp.GetRequiredService<RabbitMqConnectionProvider>().GetConnectionAsync(),
        name: "rabbitmq",
        tags: ["ready"])
    .AddCheck<DatabaseInitializationHealthCheck>("database-initialization", tags: ["ready"]);

builder.Services.AddOptions<ForwardedHeadersOptions>()
    .Configure(options =>
    {
        options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

        // The Container Apps ingress is the only proxy in front of the app and has no fixed
        // address, so it cannot be allow-listed. Clearing the lists trusts the headers; a limit of
        // one reads only the entry the ingress appended, so addresses a client writes into
        // X-Forwarded-For itself are never taken as its own.
        options.ForwardLimit = builder.Configuration.GetValue("ForwardedHeaders:ForwardLimit", 1);
        options.KnownIPNetworks.Clear();
        options.KnownProxies.Clear();
    })
    .Validate(options => options.ForwardLimit is >= 1, "ForwardedHeaders:ForwardLimit must be at least 1.")
    .ValidateOnStart();

builder.Services.AddApiRateLimiting(builder.Configuration);

var app = builder.Build();

app.UseForwardedHeaders();
app.UseExceptionHandler();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseSerilogRequestLogging();
app.UseMiddleware<CorrelationIdMiddleware>();

app.UseHttpsRedirection();

// The Angular build is published into wwwroot: the SPA and the API share one origin.
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

// After authentication: the per-user policies partition by the caller's "sub" claim.
app.UseRateLimiter();

// Unknown API and health paths become a 404 ProblemDetails; any other unmatched GET is a
// client-side route and gets the SPA's index.html.
app.UseMiddleware<UnmatchedRouteMiddleware>();

app.MapControllers();

app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).DisableRateLimiting();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = check => check.Tags.Contains("ready") }).DisableRateLimiting();

app.Run();

// Exposed for WebApplicationFactory-based integration tests (Phase 8).
public partial class Program;
