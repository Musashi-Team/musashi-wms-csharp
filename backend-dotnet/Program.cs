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

// Database: SQLite by default, PostgreSQL when Database:Engine == "postgres" (or DB_ENGINE=postgres)
var dbEngine = Environment.GetEnvironmentVariable("DB_ENGINE")
    ?? builder.Configuration["Database:Engine"]
    ?? "sqlite";

if (dbEngine.Equals("postgres", StringComparison.OrdinalIgnoreCase))
{
    var pgConn = builder.Configuration["Database:ConnectionStrings:Postgres"]
        ?? throw new InvalidOperationException("Postgres connection string missing.");
    builder.Services.AddDbContext<WmsDbContext>(opt => opt.UseNpgsql(pgConn));
}
else
{
    var sqliteConn = builder.Configuration["Database:ConnectionStrings:Sqlite"] ?? "Data Source=musashi_wms.db";
    builder.Services.AddDbContext<WmsDbContext>(opt => opt.UseSqlite(sqliteConn));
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

// Services
builder.Services.AddScoped<IPasswordHasher<User>, PasswordHasher<User>>();
builder.Services.AddScoped<JwtService>();
builder.Services.AddScoped<WmsBusinessService>();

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

// Ensure DB & Seed on startup (or --seed / --seed-reset)
var resetSeed = args.Contains("--seed-reset");
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<WmsDbContext>();
    var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<User>>();
    await db.Database.EnsureCreatedAsync();
    await SeedData.SeedAsync(db, hasher, reset: resetSeed);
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
