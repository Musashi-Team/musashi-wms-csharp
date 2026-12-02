using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using MusashiWms.Api.Data;
using MusashiWms.Api.Models;
using MusashiWms.Api.Services;

var builder = WebApplication.CreateBuilder(args);

var databaseEngine = builder.Configuration["Database:Engine"]?.Trim().ToLowerInvariant() ?? "sqlite";
if (databaseEngine == "sqlite")
{
    var connectionString = builder.Configuration["Database:ConnectionStrings:Sqlite"]
        ?? "Data Source=musashi_wms_app.db";
    var sqliteConnection = new Microsoft.Data.Sqlite.SqliteConnectionStringBuilder(connectionString);
    if (sqliteConnection.DataSource != ":memory:" && !Path.IsPathRooted(sqliteConnection.DataSource))
        sqliteConnection.DataSource = Path.Combine(builder.Environment.ContentRootPath, sqliteConnection.DataSource);

    builder.Services.AddDbContext<WmsDbContext>(opt => opt.UseSqlite(sqliteConnection.ToString()));
}
else if (databaseEngine is "postgres" or "postgresql")
{
    var connectionString = builder.Configuration["Database:ConnectionStrings:Postgres"]
        ?? throw new InvalidOperationException("Database:ConnectionStrings:Postgres is required.");
    builder.Services.AddDbContext<WmsDbContext>(opt => opt.UseNpgsql(connectionString));
}
else
{
    throw new InvalidOperationException($"Unsupported database engine '{databaseEngine}'. Use 'sqlite' or 'postgres'.");
}

// Controllers + SnakeCase JSON matching DRF
builder.Services.AddControllers()
    .AddJsonOptions(opt =>
    {
        opt.JsonSerializerOptions.PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower;
        opt.JsonSerializerOptions.DictionaryKeyPolicy = JsonNamingPolicy.SnakeCaseLower;
    });

// JWT Authentication
var jwtSecret = builder.Configuration["Jwt:SecretKey"] ?? throw new InvalidOperationException("Jwt:SecretKey missing");
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opt =>
    {
        opt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSecret)),
            ClockSkew = TimeSpan.FromSeconds(10)
        };
    });

builder.Services.AddAuthorization();

// CORS
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? ["http://localhost:5173", "http://127.0.0.1:5173"];
builder.Services.AddCors(opt =>
{
    opt.AddDefaultPolicy(policy =>
        policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod());
});

// Services & HttpClient
builder.Services.AddHttpClient();
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<JwtService>();
builder.Services.AddScoped<WmsBusinessService>();
builder.Services.AddScoped<ExternalJsonDataService>();
builder.Services.AddScoped<SupplierEmailService>();
builder.Services.AddScoped<PurchaseOrderDocumentService>();
builder.Services.AddSingleton<ExternalApiDataStore>();
builder.Services.AddHostedService<MaintenanceReminderBackgroundService>();

// Swagger / OpenAPI at /api/docs/ and /api/schema/
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "MUSASHI WMS API",
        Description = "REST API Warehouse Management System MUSASHI (.NET)",
        Version = "1.0.0"
    });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

var app = builder.Build();

// Initialize the persistent WMS database and load the external API data.
var resetSeed = args.Contains("--seed-reset");
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<WmsDbContext>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
    await db.Database.EnsureCreatedAsync();
    await PreOrderSchemaMigration.MigrateAsync(db);
    await PlantSchemaMigration.MigrateAsync(db);
    await PlantHierarchyMigration.MigrateAsync(db);
    await WorkflowSchemaMigration.ApplyAsync(db);
    await MaintenanceSchemaMigration.ApplyAsync(db);
    await SeedData.SeedAsync(db, hasher, reset: resetSeed);

    var externalDataStore = scope.ServiceProvider.GetRequiredService<ExternalApiDataStore>();
    if (builder.Configuration.GetValue<bool>("ExternalDatabaseApi:Enabled", true))
    {
        var externalService = scope.ServiceProvider.GetRequiredService<ExternalJsonDataService>();
        await externalService.LoadExternalDataAsync(db);
    }
    else
    {
        externalDataStore.SetDisabled();
    }

}

if (args.Contains("--seed-only") || resetSeed)
{
    Console.WriteLine("Seed selesai. Login: admin / Admin123!");
    return;
}

// Serve /media files
var mediaPath = Path.Combine(app.Environment.ContentRootPath, "media");
Directory.CreateDirectory(mediaPath);
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(mediaPath),
    RequestPath = "/media"
});

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.UseSwagger(c => c.RouteTemplate = "api/schema/{documentName}.json");
app.UseSwaggerUI(c =>
{
    c.RoutePrefix = "api/docs";
    c.SwaggerEndpoint("/api/schema/v1.json", "MUSASHI WMS API v1");
});

app.MapControllers();

app.Run();
