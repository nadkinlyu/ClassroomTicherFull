using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using SmartUniversity.Elibrary.Api.Configuration;
using SmartUniversity.Elibrary.Api.Data;
using SmartUniversity.Elibrary.Api.Services;
using SmartUniversity.Elibrary.Api.Services.Integration;
using SmartUniversity.Elibrary.Api.Services.Parsing;
using SmartUniversity.Elibrary.Api.Services.Providers;
using SmartUniversity.Elibrary.Api.Services.Security;
using SmartUniversity.Elibrary.Api.Services.Synchronization;
using SmartUniversity.Elibrary.Api.Workers;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
builder.Services.Configure<ElibraryOptions>(builder.Configuration.GetSection(ElibraryOptions.SectionName));
builder.Services.Configure<ScienceIntegrationOptions>(builder.Configuration.GetSection(ScienceIntegrationOptions.SectionName));

var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
var validationKey = JwtKeyProvider.CreateValidationKey(jwtOptions, builder.Environment);
builder.Services.AddSingleton(validationKey);

var connectionString = builder.Configuration.GetConnectionString("ElibraryDatabase")
    ?? throw new InvalidOperationException("Не задана строка подключения ConnectionStrings:ElibraryDatabase.");

builder.Services.AddDbContext<ElibraryDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddDataProtection()
    .PersistKeysToDbContext<ElibraryDbContext>()
    .SetApplicationName("SmartUniversity.Elibrary");

builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.MapInboundClaims = true;
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = validationKey,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = System.Security.Claims.ClaimTypes.NameIdentifier,
            RoleClaimType = System.Security.Claims.ClaimTypes.Role
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<PublicationNormalizer>();
builder.Services.AddScoped<ICredentialProtector, CredentialProtector>();
builder.Services.AddScoped<IElibraryProvider, MockElibraryProvider>();
builder.Services.AddScoped<IElibraryProvider, FileImportProvider>();
builder.Services.AddScoped<IElibraryProvider, BrowserElibraryProvider>();
builder.Services.AddScoped<IElibraryProvider, ApiElibraryProvider>();
builder.Services.AddScoped<IElibraryProviderFactory, ElibraryProviderFactory>();
builder.Services.AddScoped<SyncEngine>();
builder.Services.AddScoped<ElibraryAccountService>();
builder.Services.AddHttpClient<IScienceDeliveryClient, ScienceDeliveryClient>();
builder.Services.AddHostedService<ElibraryBackgroundWorker>();

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.Never;
    });
builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Smart University Elibrary API",
        Version = "v1",
        Description = "Интеграция с eLIBRARY.RU: Mock/File по умолчанию. Live browser отключён без явного разрешения."
    });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Example: \"Bearer {token}\"",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});
builder.Services.AddCors(options =>
{
    options.AddPolicy("MobileDev", policy => policy.AllowAnyHeader().AllowAnyMethod().AllowAnyOrigin());
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddFixedWindowLimiter("elibrary", limiter =>
    {
        limiter.Window = TimeSpan.FromMinutes(1);
        limiter.PermitLimit = 120;
        limiter.QueueLimit = 0;
    });
});

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("MobileDev");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers().RequireRateLimiting("elibrary");

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<ElibraryDbContext>();
    if (db.Database.IsRelational())
    {
        await db.Database.MigrateAsync();
    }
    else
    {
        await db.Database.EnsureCreatedAsync();
    }
}

app.Run();

public partial class Program;
