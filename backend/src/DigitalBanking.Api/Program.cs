using System.Text;
using System.Text.Json.Serialization;
using DigitalBanking.Api.Common;
using DigitalBanking.Api.Auth;
using DigitalBanking.Api.Data;
using DigitalBanking.Api.Entities;
using DigitalBanking.Api.Filters;
using DigitalBanking.Api.Middleware;
using DigitalBanking.Api.Services;
using FluentValidation;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// 1. Services (the DI container). Nothing runs yet; we only describe how to build things.
// ---------------------------------------------------------------------------

// Database: one AppDbContext per HTTP request (scoped lifetime).
var connectionString = builder.Configuration.GetConnectionString("Default");
if (string.IsNullOrWhiteSpace(connectionString))
    throw new InvalidOperationException("Connection string 'Default' is not configured.");

builder.Services.AddDbContext<AppDbContext>(options => options.UseNpgsql(connectionString));

// Strongly-typed settings, validated at startup so a missing secret fails fast.
builder.Services.AddOptions<JwtSettings>()
    .Bind(builder.Configuration.GetSection(JwtSettings.SectionName))
    .ValidateDataAnnotations()
    .ValidateOnStart();

builder.Services.AddOptions<BankingOptions>()
    .Bind(builder.Configuration.GetSection(BankingOptions.SectionName))
    .ValidateDataAnnotations()
    .Validate(o => TimeZoneInfo.TryFindSystemTimeZoneById(o.LimitTimeZone, out _), "Banking:LimitTimeZone is not a valid time zone id.")
    .ValidateOnStart();

var jwt = builder.Configuration.GetSection(JwtSettings.SectionName).Get<JwtSettings>()
          ?? throw new InvalidOperationException("Jwt settings missing.");

// Application services.
builder.Services.AddSingleton(TimeProvider.System);   // inject the clock -> deterministic tests later
builder.Services.AddSingleton<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddSingleton<ITokenService, JwtTokenService>();
builder.Services.AddHttpContextAccessor();            // lets AuditService read the caller's IP
builder.Services.AddScoped<IAuditService, AuditService>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IAccountService, AccountService>();
builder.Services.AddScoped<ILedgerService, LedgerService>();
builder.Services.AddScoped<IAdminService, AdminService>();

// Validation: register every AbstractValidator<T> in this assembly, run them via a global filter.
builder.Services.AddValidatorsFromAssemblyContaining<Program>();
builder.Services
    .AddControllers(options => options.Filters.Add<FluentValidationFilter>())
    // Enums travel as strings in JSON ("Savings", not 0): self-describing and safe to reorder.
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

// Errors: consistent RFC 7807 ProblemDetails for everything (exceptions, 401/403/404, validation).
builder.Services.AddProblemDetails(options =>
{
    options.CustomizeProblemDetails = ctx =>
    {
        ctx.ProblemDetails.Instance = $"{ctx.HttpContext.Request.Method} {ctx.HttpContext.Request.Path}";
        ctx.ProblemDetails.Extensions["traceId"] = ctx.HttpContext.TraceIdentifier;
    };
});
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// Authentication: validate incoming "Authorization: Bearer <jwt>" headers.
builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = false; // keep "sub"/"role" as-is (no legacy SOAP-style claim URIs)
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.SigningKey)),
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromSeconds(30),  // default is 5 minutes: too generous for a bank
            NameClaimType = AppClaims.Name,
            RoleClaimType = AppClaims.Role         // makes [Authorize(Roles = "Admin")] read our "role" claim
        };
    });

// Authorization: deny by default. Every endpoint needs a valid JWT unless marked [AllowAnonymous].
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new Microsoft.AspNetCore.Authorization.AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build())
    .AddPolicy(AuthPolicies.AdminOnly, p => p.RequireRole(nameof(UserRole.Admin)));

// CORS: only the Next.js app may call us from a browser.
const string FrontendCorsPolicy = "Frontend";
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddPolicy(FrontendCorsPolicy, policy => policy
    .WithOrigins(allowedOrigins)
    .AllowAnyHeader()          // includes Authorization and Idempotency-Key
    .AllowAnyMethod()
    .WithExposedHeaders("Idempotent-Replayed")));

// Swagger / OpenAPI with an "Authorize" button that accepts a JWT.
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo { Title = "Digital Banking API", Version = "v1" });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Paste the accessToken from /api/auth/login (without the 'Bearer ' prefix)."
    });
    options.UseAllOfToExtendReferenceSchemas();
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});

// The Next.js server calls this API on the user's behalf and passes the browser's IP in
// X-Forwarded-For. Only trusted proxies (loopback by default) are believed; add your
// reverse proxy / Next.js host in production via KnownProxies / KnownNetworks.
builder.Services.Configure<ForwardedHeadersOptions>(options =>
    options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto);

var app = builder.Build();

// ---------------------------------------------------------------------------
// 2. HTTP pipeline (middleware). ORDER MATTERS: each request flows top to bottom.
// ---------------------------------------------------------------------------

app.UseForwardedHeaders();     // first: fixes RemoteIpAddress before anything logs it
app.UseExceptionHandler();     // outermost: catches exceptions from everything below
app.UseStatusCodePages();      // empty 401/403/404/405 responses get a ProblemDetails body

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
    await DbSeeder.MigrateAndSeedAsync(app.Services);
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseCors(FrontendCorsPolicy);
app.UseAuthentication();       // who are you? (reads the JWT, builds HttpContext.User)
app.UseAuthorization();        // are you allowed? (checks [Authorize] / fallback policy)

app.MapControllers();
app.MapGet("/health", () => Results.Ok(new { status = "Healthy" })).AllowAnonymous();

app.Run();

// Makes the auto-generated Program class public so the xUnit project (Phase 7) can use
// WebApplicationFactory<Program> for integration tests.
public partial class Program;
