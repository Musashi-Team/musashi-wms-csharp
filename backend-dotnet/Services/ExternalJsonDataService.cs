using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MusashiWms.Api.Common;
using MusashiWms.Api.Data;
using MusashiWms.Api.Models;

namespace MusashiWms.Api.Services;

public class ExternalJsonDataService
{
    private readonly IConfiguration _config;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<ExternalJsonDataService> _logger;

    public ExternalJsonDataService(
        IConfiguration config,
        IHttpClientFactory httpClientFactory,
        ILogger<ExternalJsonDataService> logger)
    {
        _config = config;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
    }

    public async Task LoadExternalDataAsync(WmsDbContext db, IPasswordHasher<User> hasher)
    {
        var url = _config["ExternalDatabaseApi:Url"] ?? "https://jsonconsole.com/api/large-5mb.json";
        _logger.LogInformation("Mengunduh data dari External Database API: {Url}...", url);

        try
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(30);

            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();

            await using var stream = await response.Content.ReadAsStreamAsync();
            using var doc = await JsonDocument.ParseAsync(stream);

            var rows = ExtractRows(doc.RootElement);
            if (rows.Count == 0)
            {
                _logger.LogWarning("Data dari external API kosong atau bukan array/list.");
                return;
            }

            _logger.LogInformation("Berhasil membaca {Count} baris data dari External API.", rows.Count);

            var wh = await db.Warehouses.FirstOrDefaultAsync(w => w.Code == "WH-EXT");
            if (wh is null)
            {
                wh = new Warehouse
                {
                    Name = "Main Warehouse (External API)",
                    Code = "WH-EXT",
                    Address = "External API Data Store",
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };
                db.Warehouses.Add(wh);
                await db.SaveChangesAsync();
            }

            var zone = await db.WarehouseZones.FirstOrDefaultAsync(z => z.WarehouseId == wh.Id && z.Code == "ZN-A");
            if (zone is null)
            {
                zone = new WarehouseZone
                {
                    WarehouseId = wh.Id,
                    Name = "Zone A",
                    Code = "ZN-A",
                    Description = "General Storage Zone"
                };
                db.WarehouseZones.Add(zone);
                await db.SaveChangesAsync();
            }

            var categories = await db.AssetCategories.ToDictionaryAsync(c => c.Name, StringComparer.OrdinalIgnoreCase);
            var distinctCategories = rows
                .Select(r => GetString(r, "product.category", "category", "category_name", "type", "group"))
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .Select(c => c!.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            foreach (var catName in distinctCategories)
            {
                if (!categories.ContainsKey(catName))
                {
                    var cat = new AssetCategory { Name = catName, Description = $"Category for {catName}" };
                    categories[catName] = cat;
                    db.AssetCategories.Add(cat);
                }
            }
            await db.SaveChangesAsync();

            var existingSkus = new HashSet<string>(
                await db.InventoryItems.Select(i => i.Sku).ToListAsync(),
                StringComparer.OrdinalIgnoreCase);
            var existingAssetIds = new HashSet<string>(
                await db.Assets.Select(a => a.AssetId).ToListAsync(),
                StringComparer.OrdinalIgnoreCase);

            var index = 0;
            foreach (var row in rows)
            {
                index++;
                var productObj = GetObject(row, "product", "item", "asset");
                var src = productObj ?? row;

                var rawId = GetString(src, "id", "uuid") ?? GetString(row, "id", "uuid") ?? index.ToString();
                var name = GetString(src, "name", "title", "label")
                    ?? GetString(row, "name", "title", "username", "email")
                    ?? $"Record {rawId}";
                var category = GetString(src, "category", "category_name", "type")
                    ?? GetString(row, "category", "category_name", "type")
                    ?? string.Empty;
                var sku = (GetString(src, "sku", "code") ?? $"SKU-{rawId}").Trim();
                var qty = GetInt(src, "stock", "quantity", "qty") ?? GetInt(row, "quantity", "qty") ?? 0;
                var createdAt = GetDateTime(row, "created_at", "createdAt", "date") ?? DateTime.UtcNow;
                var updatedAt = GetDateTime(row, "updated_at", "updatedAt") ?? createdAt;
                var description = GetString(src, "description", "summary")
                    ?? GetString(row, "description", "summary")
                    ?? string.Empty;
                var serialNumber = GetString(src, "serial_number", "serialNumber", "uuid")
                    ?? GetString(row, "serial_number", "serialNumber", "uuid")
                    ?? string.Empty;
                var locationDetail = GetString(src, "location_detail", "locationDetail", "address")
                    ?? GetString(row, "location_detail", "locationDetail", "address")
                    ?? string.Empty;
                var purchaseDate = GetDateOnly(src, "purchase_date", "purchaseDate")
                    ?? GetDateOnly(row, "purchase_date", "purchaseDate");
                var photo = GetString(src, "photo", "avatar", "image", "logo")
                    ?? GetString(row, "photo", "avatar", "image", "logo");
                var status = NormalizeStatus(GetString(src, "status") ?? GetString(row, "status"));
                var condition = NormalizeCondition(GetString(src, "condition") ?? GetString(row, "condition"));
                var rawJson = src.GetRawText();

                if (existingSkus.Add(sku))
                {
                    db.InventoryItems.Add(new InventoryItem
                    {
                        WarehouseId = wh.Id,
                        ZoneId = zone.Id,
                        Sku = sku,
                        Name = name,
                        Category = category,
                        Quantity = qty >= 0 ? qty : 0,
                        Unit = GetString(src, "unit") ?? "pcs",
                        MinStock = 0,
                        MaxStock = 0,
                        ReorderLevel = 0,
                        ReorderQuantity = 0,
                        Description = description,
                        CreatedAt = createdAt,
                        UpdatedAt = updatedAt
                    });
                }

                var assetCode = GetString(src, "asset_id", "assetId")
                    ?? GetString(row, "asset_id", "assetId")
                    ?? $"AST-{index:D4}";

                if (existingAssetIds.Add(assetCode))
                {
                    int? catId = !string.IsNullOrWhiteSpace(category) && categories.TryGetValue(category, out var c)
                        ? c.Id
                        : null;

                    db.Assets.Add(new Asset
                    {
                        AssetId = assetCode,
                        Name = name,
                        CategoryId = catId,
                        WarehouseId = wh.Id,
                        ZoneId = zone.Id,
                        LocationDetail = locationDetail,
                        PurchaseDate = purchaseDate,
                        Status = status,
                        Condition = condition,
                        Description = description,
                        Photo = photo,
                        SerialNumber = serialNumber,
                        RawJson = rawJson,
                        CreatedAt = createdAt,
                        UpdatedAt = updatedAt
                    });
                }
            }
            await db.SaveChangesAsync();

            var existingUsernames = new HashSet<string>(
                await db.Users.Select(u => u.Username).ToListAsync(),
                StringComparer.OrdinalIgnoreCase) { "admin" };

            foreach (var row in rows)
            {
                var userObj = GetObject(row, "user", "owner", "created_by") ?? row;
                var username = GetString(userObj, "username", "user_name", "email")?.Trim();
                if (string.IsNullOrWhiteSpace(username) || !existingUsernames.Add(username)) continue;

                var roleRaw = (GetString(userObj, "role") ?? "").ToLowerInvariant();
                var role = roleRaw switch
                {
                    "admin" or "superadmin" or "super_admin" => Roles.SuperAdmin,
                    "editor" or "manager" or "warehouse_admin" => Roles.WarehouseAdmin,
                    _ => Roles.WarehouseStaff
                };

                var user = new User
                {
                    Username = username,
                    FirstName = GetString(userObj, "first_name", "firstName", "name") ?? "User",
                    LastName = GetString(userObj, "last_name", "lastName") ?? "",
                    Email = GetString(userObj, "email") ?? $"{username}@external.api",
                    Role = role,
                    IsSuperuser = role == Roles.SuperAdmin,
                    IsStaff = true,
                    IsActive = GetBool(userObj, "is_active", "isActive") ?? true,
                    WarehouseId = wh.Id,
                    DateJoined = DateTime.UtcNow
                };
                user.PasswordHash = hasher.HashPassword(user, "Admin123!");
                db.Users.Add(user);
            }

            await db.SaveChangesAsync();
            _logger.LogInformation("Sinkronisasi External API dinamis selesai!");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Gagal memuat data dari External Database API ({Url}).", url);
        }
    }

    private static string NormalizeStatus(string? raw)
    {
        return (raw ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "operational" or "active" or "online" => "operational",
            "maintenance" or "repair" => "maintenance",
            "offline" or "inactive" => "offline",
            _ => "operational"
        };
    }

    private static string NormalizeCondition(string? raw)
    {
        return (raw ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "excellent" => "excellent",
            "good" => "good",
            "fair" => "fair",
            "poor" => "poor",
            _ => "good"
        };
    }

    private static List<JsonElement> ExtractRows(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array)
            return root.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object).ToList();

        if (root.ValueKind == JsonValueKind.Object)
        {
            foreach (var propName in new[] { "results", "data", "items", "records" })
            {
                if (TryGetPropertyCaseInsensitive(root, propName, out var el) && el.ValueKind == JsonValueKind.Array)
                    return el.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.Object).ToList();
            }
        }
        return [];
    }

    private static JsonElement? GetObject(JsonElement obj, params string[] paths)
    {
        foreach (var path in paths)
        {
            if (TryResolvePath(obj, path, out var el) && el.ValueKind == JsonValueKind.Object)
                return el;
        }
        return null;
    }

    private static string? GetString(JsonElement obj, params string[] paths)
    {
        foreach (var path in paths)
        {
            if (!TryResolvePath(obj, path, out var el)) continue;
            switch (el.ValueKind)
            {
                case JsonValueKind.String:
                    var s = el.GetString();
                    if (!string.IsNullOrWhiteSpace(s)) return s;
                    break;
                case JsonValueKind.Number:
                case JsonValueKind.True:
                case JsonValueKind.False:
                    return el.ToString();
            }
        }
        return null;
    }

    private static int? GetInt(JsonElement obj, params string[] paths)
    {
        foreach (var path in paths)
        {
            if (!TryResolvePath(obj, path, out var el)) continue;
            if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out var n)) return n;
            if (el.ValueKind == JsonValueKind.String && int.TryParse(el.GetString(), out var parsed)) return parsed;
        }
        return null;
    }

    private static bool? GetBool(JsonElement obj, params string[] paths)
    {
        foreach (var path in paths)
        {
            if (!TryResolvePath(obj, path, out var el)) continue;
            if (el.ValueKind == JsonValueKind.True) return true;
            if (el.ValueKind == JsonValueKind.False) return false;
            if (el.ValueKind == JsonValueKind.String && bool.TryParse(el.GetString(), out var b)) return b;
        }
        return null;
    }

    private static DateTime? GetDateTime(JsonElement obj, params string[] paths)
    {
        foreach (var path in paths)
        {
            if (!TryResolvePath(obj, path, out var el) || el.ValueKind != JsonValueKind.String) continue;
            if (DateTime.TryParse(el.GetString(), out var dt)) return dt.ToUniversalTime();
        }
        return null;
    }

    private static DateOnly? GetDateOnly(JsonElement obj, params string[] paths)
    {
        foreach (var path in paths)
        {
            if (!TryResolvePath(obj, path, out var el) || el.ValueKind != JsonValueKind.String) continue;
            if (DateOnly.TryParse(el.GetString(), out var d)) return d;
        }
        return null;
    }

    private static bool TryResolvePath(JsonElement current, string path, out JsonElement result)
    {
        result = current;
        foreach (var segment in path.Split('.'))
        {
            if (result.ValueKind != JsonValueKind.Object || !TryGetPropertyCaseInsensitive(result, segment, out var next))
            {
                result = default;
                return false;
            }
            result = next;
        }
        return true;
    }

    private static bool TryGetPropertyCaseInsensitive(JsonElement obj, string name, out JsonElement value)
    {
        if (obj.ValueKind == JsonValueKind.Object)
        {
            if (obj.TryGetProperty(name, out value)) return true;
            foreach (var prop in obj.EnumerateObject())
            {
                if (string.Equals(prop.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = prop.Value;
                    return true;
                }
            }
        }
        value = default;
        return false;
    }
}