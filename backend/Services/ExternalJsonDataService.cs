using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using MusashiWms.Api.Data;
using MusashiWms.Api.Models;

namespace MusashiWms.Api.Services;

public class ExternalJsonDataService
{
    private static readonly HashSet<string> EnvelopeNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "results", "data", "items", "records"
    };

    private readonly IConfiguration _config;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly ILogger<ExternalJsonDataService> _logger;
    private readonly ExternalApiDataStore _dataStore;

    public ExternalJsonDataService(
        IConfiguration config,
        IHttpClientFactory httpClientFactory,
        ILogger<ExternalJsonDataService> logger,
        ExternalApiDataStore dataStore)
    {
        _config = config;
        _httpClientFactory = httpClientFactory;
        _logger = logger;
        _dataStore = dataStore;
    }

    public async Task LoadExternalDataAsync(WmsDbContext db)
    {
        var url = _config["ExternalDatabaseApi:Url"] ?? "https://jsonconsole.com/api/large-5mb.json";
        var timeoutSeconds = Math.Clamp(_config.GetValue<int?>("ExternalDatabaseApi:TimeoutSeconds") ?? 300, 10, 600);
        _logger.LogInformation("Mengunduh data dari External Database API: {Url}...", url);

        List<ExternalApiCollection> collections;
        try
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(timeoutSeconds);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(timeoutSeconds));

            using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            response.EnsureSuccessStatusCode();

            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: timeout.Token);

            collections = ExtractCollections(doc.RootElement);
        }
        catch (OperationCanceledException ex)
        {
            _dataStore.SetFailed($"Unduhan External API melewati batas waktu {timeoutSeconds} detik. Coba muat ulang.");
            _logger.LogError(ex, "Timeout saat membaca External Database API ({Url}).", url);
            return;
        }
        catch (JsonException ex)
        {
            _dataStore.SetFailed("Respons External API bukan JSON yang valid.");
            _logger.LogError(ex, "Respons External Database API bukan JSON yang valid ({Url}).", url);
            return;
        }
        catch (Exception ex)
        {
            _dataStore.SetFailed("Gagal mengambil External API. Periksa URL dan koneksi backend.");
            _logger.LogError(ex, "Gagal memuat data dari External Database API ({Url}).", url);
            return;
        }

        _dataStore.SetLoaded(collections);
        _logger.LogInformation(
            "External API berhasil dimuat: {CollectionSummary}",
            string.Join(", ", collections.Select(collection => $"{collection.Name}={collection.Rows.Count}")));

        var productCollection = FindCollection(collections, "product", "products");
        if (productCollection is null) return;

        try
        {
            await ImportProductsAsync(db, productCollection.Rows);
        }
        catch (Exception ex)
        {
            _dataStore.SetImportFailed("Data API berhasil dibaca, tetapi produk belum berhasil disinkronkan ke Inventory.");
            _logger.LogError(ex, "Data API terbaca, tetapi import produk ke Inventory gagal.");
        }
    }

    private static async Task ImportProductsAsync(WmsDbContext db, IReadOnlyList<JsonElement> products)
    {
        if (products.Count == 0) return;

        var warehouse = await db.Warehouses
            .Where(item => item.IsActive)
            .OrderBy(item => item.Id)
            .FirstOrDefaultAsync();
        if (warehouse is null)
        {
            warehouse = new Warehouse
            {
                Name = "Main Warehouse",
                Code = "WH-MAIN",
                Address = "Main Warehouse",
                IsActive = true,
                CreatedAt = DateTime.UtcNow
            };
            db.Warehouses.Add(warehouse);
            await db.SaveChangesAsync();
        }

        var zone = await db.WarehouseZones
            .FirstOrDefaultAsync(item => item.WarehouseId == warehouse.Id && item.Code == "ZN-A");
        if (zone is null)
        {
            zone = new WarehouseZone
            {
                WarehouseId = warehouse.Id,
                Name = "Zone A",
                Code = "ZN-A",
                Description = "General Storage Zone"
            };
            db.WarehouseZones.Add(zone);
            await db.SaveChangesAsync();
        }

        var categories = await db.AssetCategories.ToDictionaryAsync(
            category => category.Name,
            StringComparer.OrdinalIgnoreCase);
        var productsByCategory = products
            .Select(product => (Product: product, Category: GetString(product, "category", "category_name", "type")?.Trim()))
            .ToList();

        foreach (var categoryName in productsByCategory
                     .Select(item => item.Category)
                     .Where(name => !string.IsNullOrWhiteSpace(name))
                     .Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (categories.ContainsKey(categoryName!)) continue;
            var category = new AssetCategory
            {
                Name = categoryName!,
                Description = $"Category for {categoryName}"
            };
            categories[categoryName!] = category;
            db.AssetCategories.Add(category);
        }
        await db.SaveChangesAsync();

        var existingSkus = new HashSet<string>(
            await db.InventoryItems.Select(item => item.Sku).ToListAsync(),
            StringComparer.OrdinalIgnoreCase);

        foreach (var (product, category) in productsByCategory)
        {
            var name = GetString(product, "name", "title", "label");
            var rawId = GetString(product, "id", "uuid");
            if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(rawId)) continue;

            var sku = (GetString(product, "sku", "code") ?? $"SKU-{rawId}").Trim();
            if (!existingSkus.Add(sku)) continue;

            var categoryId = !string.IsNullOrWhiteSpace(category) && categories.TryGetValue(category, out var existingCategory)
                ? existingCategory.Id
                : (int?)null;

            db.InventoryItems.Add(new InventoryItem
            {
                WarehouseId = warehouse.Id,
                ZoneId = zone.Id,
                Sku = sku,
                Name = name,
                Category = category ?? string.Empty,
                Quantity = Math.Max(0, GetInt(product, "stock", "quantity", "qty") ?? 0),
                Unit = GetString(product, "unit") ?? "pcs",
                MinStock = 0,
                MaxStock = 0,
                ReorderLevel = 0,
                ReorderQuantity = 0,
                Description = GetString(product, "description", "summary") ?? string.Empty,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            });
        }

        await db.SaveChangesAsync();
    }

    private static List<ExternalApiCollection> ExtractCollections(JsonElement root)
    {
        var rowsByCollection = new Dictionary<string, List<JsonElement>>(StringComparer.OrdinalIgnoreCase);
        var identitiesByCollection = new Dictionary<string, HashSet<string>>(StringComparer.OrdinalIgnoreCase);

        void Add(string name, IEnumerable<JsonElement> rows)
        {
            if (!rowsByCollection.TryGetValue(name, out var collectionRows))
            {
                collectionRows = [];
                rowsByCollection[name] = collectionRows;
                identitiesByCollection[name] = new HashSet<string>(StringComparer.Ordinal);
            }

            var identities = identitiesByCollection[name];
            foreach (var row in rows.Where(item => item.ValueKind == JsonValueKind.Object))
            {
                var identity = GetString(row, "id", "uuid", "sku", "code") ?? row.GetRawText();
                if (identities.Add(identity))
                    collectionRows.Add(row.Clone());
            }
        }

        void VisitObject(JsonElement obj)
        {
            foreach (var property in obj.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.Array)
                {
                    var values = property.Value.EnumerateArray()
                        .Where(item => item.ValueKind == JsonValueKind.Object)
                        .ToList();
                    if (values.Count == 0) continue;

                    if (EnvelopeNames.Contains(property.Name))
                    {
                        foreach (var value in values) VisitRow(value);
                    }
                    else
                    {
                        Add(property.Name, values);
                    }
                }
                else if (property.Value.ValueKind == JsonValueKind.Object)
                {
                    if (TryGetPropertyCaseInsensitive(property.Value, "id", out _)
                        || TryGetPropertyCaseInsensitive(property.Value, "uuid", out _))
                    {
                        Add(property.Name, [property.Value]);
                    }
                    else
                    {
                        VisitObject(property.Value);
                    }
                }
            }
        }

        void VisitRow(JsonElement row)
        {
            var nestedCollectionCount = 0;
            foreach (var property in row.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.Object
                    && (TryGetPropertyCaseInsensitive(property.Value, "id", out _)
                        || TryGetPropertyCaseInsensitive(property.Value, "uuid", out _)))
                {
                    Add(property.Name, [property.Value]);
                    nestedCollectionCount++;
                }
            }

            if (nestedCollectionCount == 0)
                Add("records", [row]);
        }

        if (root.ValueKind == JsonValueKind.Array)
        {
            foreach (var row in root.EnumerateArray().Where(item => item.ValueKind == JsonValueKind.Object))
                VisitRow(row);
        }
        else if (root.ValueKind == JsonValueKind.Object)
        {
            VisitObject(root);
            if (rowsByCollection.Count == 0
                && (TryGetPropertyCaseInsensitive(root, "id", out _) || TryGetPropertyCaseInsensitive(root, "uuid", out _)))
                Add("records", [root]);
        }

        return rowsByCollection.Select(pair => new ExternalApiCollection
        {
            Name = pair.Key,
            Columns = pair.Value
                .SelectMany(row => row.EnumerateObject().Select(property => property.Name))
                .Distinct(StringComparer.Ordinal)
                .ToList(),
            Rows = pair.Value
        }).ToList();
    }

    private static ExternalApiCollection? FindCollection(
        IEnumerable<ExternalApiCollection> collections,
        params string[] names) =>
        collections.FirstOrDefault(collection => names.Contains(collection.Name, StringComparer.OrdinalIgnoreCase));

    private static string? GetString(JsonElement obj, params string[] paths)
    {
        foreach (var path in paths)
        {
            if (!TryResolvePath(obj, path, out var element)) continue;
            if (element.ValueKind == JsonValueKind.String)
            {
                var value = element.GetString();
                if (!string.IsNullOrWhiteSpace(value)) return value;
            }
            else if (element.ValueKind is JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False)
            {
                return element.ToString();
            }
        }
        return null;
    }

    private static int? GetInt(JsonElement obj, params string[] paths)
    {
        foreach (var path in paths)
        {
            if (!TryResolvePath(obj, path, out var element)) continue;
            if (element.ValueKind == JsonValueKind.Number && element.TryGetInt32(out var value)) return value;
            if (element.ValueKind == JsonValueKind.String && int.TryParse(element.GetString(), out var parsed)) return parsed;
        }
        return null;
    }

    private static bool TryResolvePath(JsonElement current, string path, out JsonElement result)
    {
        result = current;
        foreach (var segment in path.Split('.'))
        {
            if (result.ValueKind != JsonValueKind.Object
                || !TryGetPropertyCaseInsensitive(result, segment, out var next))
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
            foreach (var property in obj.EnumerateObject())
            {
                if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = property.Value;
                    return true;
                }
            }
        }
        value = default;
        return false;
    }
}
