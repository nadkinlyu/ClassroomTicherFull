using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;
using SmartUniversity.DocumentImport.Api.Configuration;
using SmartUniversity.DocumentImport.Api.Data;
using SmartUniversity.DocumentImport.Api.Services;
using SmartUniversity.DocumentImport.Api.Services.DocumentReaders;
using SmartUniversity.DocumentImport.Api.Services.Integration;
using SmartUniversity.DocumentImport.Api.Services.ScheduleParsers;

var builder = WebApplication.CreateBuilder(args);

builder.Services.Configure<JwtOptions>(builder.Configuration.GetSection(JwtOptions.SectionName));
builder.Services.Configure<DocumentImportOptions>(builder.Configuration.GetSection(DocumentImportOptions.SectionName));
var importOptions = builder.Configuration.GetSection(DocumentImportOptions.SectionName).Get<DocumentImportOptions>() ?? new DocumentImportOptions();

var jwtOptions = builder.Configuration.GetSection(JwtOptions.SectionName).Get<JwtOptions>() ?? new JwtOptions();
var validationKey = JwtKeyProvider.CreateValidationKey(jwtOptions, builder.Environment);
builder.Services.AddSingleton(validationKey);

var connectionString = builder.Configuration.GetConnectionString("DocumentImportDatabase")
    ?? throw new InvalidOperationException("Не задана строка подключения ConnectionStrings:DocumentImportDatabase.");

builder.Services.AddDbContext<DocumentImportDbContext>(options => options.UseNpgsql(connectionString));
builder.Services
    .AddAuthentication(options =>
    {
        options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
    })
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtOptions.Issuer,
            ValidateAudience = true,
            ValidAudience = jwtOptions.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = validationKey,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1)
        };
    });

builder.Services.AddAuthorization();
builder.Services.AddSingleton<DocumentStorage>();
builder.Services.AddSingleton<DocxDocumentReader>();
builder.Services.AddSingleton<XlsxDocumentReader>();
builder.Services.AddSingleton<IScheduleParser, FacultySessionScheduleParser>();
builder.Services.AddSingleton<ScheduleParserSet>();
builder.Services.AddSingleton<ImportProcessor>();
builder.Services.AddSingleton<ImportQueue>();

builder.Services.AddHttpClient<ITeacherProfileSource, HttpTeacherProfileSource>((serviceProvider, client) =>
{
    var settings = serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<DocumentImportOptions>>().Value;
    client.BaseAddress = new Uri(settings.IdentityBaseUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(15);
});
builder.Services.AddHttpClient<IScheduleGateway, HttpScheduleGateway>((serviceProvider, client) =>
{
    var settings = serviceProvider.GetRequiredService<Microsoft.Extensions.Options.IOptions<DocumentImportOptions>>().Value;
    client.BaseAddress = new Uri(settings.ScheduleBaseUrl.TrimEnd('/') + "/");
    client.Timeout = TimeSpan.FromSeconds(20);
});

if (importOptions.EnableWorker)
{
    builder.Services.AddHostedService<ImportJobWorker>();
}

builder.Services.AddControllers().AddJsonOptions(options =>
{
    options.JsonSerializerOptions.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;
});
builder.Services.AddProblemDetails();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Smart University Document Import API",
        Version = "v1",
        Description = "Распознавание расписания и передача подтверждённых занятий в Schedule."
    });
    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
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

var app = builder.Build();
app.UseExceptionHandler();
app.UseStatusCodePages();
if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseCors("MobileDev");
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

using (var scope = app.Services.CreateScope())
{
    var database = scope.ServiceProvider.GetRequiredService<DocumentImportDbContext>();
    if (database.Database.IsRelational())
    {
        await database.Database.MigrateAsync();
    }
    else
    {
        await database.Database.EnsureCreatedAsync();
    }
}

app.Run();

public partial class Program;
