using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MusashiWms.Api.Common;
using MusashiWms.Api.Data;
using MusashiWms.Api.Dtos;
using MusashiWms.Api.Models;

namespace MusashiWms.Api.Controllers;

[ApiController]
[Route("api/asset-categories")]
[RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.WarehouseStaff)]
public class AssetCategoriesController : ControllerBase
{
    private readonly WmsDbContext _db;

    public AssetCategoriesController(WmsDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? search)
    {
        var q = _db.AssetCategories.AsQueryable();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(c => c.Name.ToLower().Contains(s));
        }
        var projected = q.OrderBy(c => c.Name).Select(c => new AssetCategoryDto
        {
            Id = c.Id,
            Name = c.Name,
            Description = c.Description,
            AssetCount = c.Assets.Count
        });
        return Ok(await PaginationHelper.PaginateAsync(projected, Request));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Retrieve(int id)
    {
        var c = await _db.AssetCategories.Include(x => x.Assets).FirstOrDefaultAsync(x => x.Id == id);
        if (c is null) return NotFound();
        return Ok(new AssetCategoryDto { Id = c.Id, Name = c.Name, Description = c.Description, AssetCount = c.Assets.Count });
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] AssetCategoryWriteRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Name))
            return BadRequest(new { name = new[] { "Nama kategori wajib diisi." } });
        if (await _db.AssetCategories.AnyAsync(c => c.Name == req.Name))
            return BadRequest(new { name = new[] { "Nama kategori sudah ada." } });

        var cat = new AssetCategory { Name = req.Name.Trim(), Description = req.Description ?? string.Empty };
        _db.AssetCategories.Add(cat);
        await _db.SaveChangesAsync();
        return StatusCode(StatusCodes.Status201Created, new AssetCategoryDto { Id = cat.Id, Name = cat.Name, Description = cat.Description, AssetCount = 0 });
    }

    [HttpPut("{id:int}")]
    [HttpPatch("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] AssetCategoryWriteRequest req)
    {
        var cat = await _db.AssetCategories.Include(c => c.Assets).FirstOrDefaultAsync(c => c.Id == id);
        if (cat is null) return NotFound();
        if (!string.IsNullOrWhiteSpace(req.Name) && req.Name != cat.Name)
        {
            if (await _db.AssetCategories.AnyAsync(c => c.Name == req.Name && c.Id != id))
                return BadRequest(new { name = new[] { "Nama kategori sudah ada." } });
            cat.Name = req.Name.Trim();
        }
        if (req.Description is not null) cat.Description = req.Description;
        await _db.SaveChangesAsync();
        return Ok(new AssetCategoryDto { Id = cat.Id, Name = cat.Name, Description = cat.Description, AssetCount = cat.Assets.Count });
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var cat = await _db.AssetCategories.FindAsync(id);
        if (cat is null) return NotFound();
        _db.AssetCategories.Remove(cat);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}

[ApiController]
[Route("api/assets")]
[RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.WarehouseStaff)]
public class AssetsController : ControllerBase
{
    private readonly WmsDbContext _db;
    private readonly IWebHostEnvironment _env;

    public AssetsController(WmsDbContext db, IWebHostEnvironment env)
    {
        _db = db;
        _env = env;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] string? status,
        [FromQuery] string? condition,
        [FromQuery] int? category,
        [FromQuery] int? warehouse,
        [FromQuery] int? zone,
        [FromQuery] string? search,
        [FromQuery] string? ordering)
    {
        var q = _db.Assets
            .Include(a => a.Category)
            .Include(a => a.Warehouse)
            .Include(a => a.Zone)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status)) q = q.Where(a => a.Status == status);
        if (!string.IsNullOrWhiteSpace(condition)) q = q.Where(a => a.Condition == condition);
        if (category.HasValue) q = q.Where(a => a.CategoryId == category.Value);
        if (warehouse.HasValue) q = q.Where(a => a.WarehouseId == warehouse.Value);
        if (zone.HasValue) q = q.Where(a => a.ZoneId == zone.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(a => a.AssetId.ToLower().Contains(s)
                || a.Name.ToLower().Contains(s)
                || a.SerialNumber.ToLower().Contains(s)
                || a.Description.ToLower().Contains(s));
        }

        q = ordering switch
        {
            "name" => q.OrderBy(a => a.Name),
            "-name" => q.OrderByDescending(a => a.Name),
            "purchase_date" => q.OrderBy(a => a.PurchaseDate),
            "-purchase_date" => q.OrderByDescending(a => a.PurchaseDate),
            "status" => q.OrderBy(a => a.Status),
            "-status" => q.OrderByDescending(a => a.Status),
            "created_at" => q.OrderBy(a => a.CreatedAt),
            "-created_at" => q.OrderByDescending(a => a.CreatedAt),
            "-asset_id" => q.OrderByDescending(a => a.AssetId),
            _ => q.OrderBy(a => a.AssetId)
        };

        var projected = q.Select(a => DtoMapper.ToDynamicAssetDict(a, Request));
        return Ok(await PaginationHelper.PaginateAsync(projected, Request));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Retrieve(int id)
    {
        var a = await _db.Assets.Include(x => x.Category).Include(x => x.Warehouse).Include(x => x.Zone).FirstOrDefaultAsync(x => x.Id == id);
        return a is null ? NotFound() : Ok(DtoMapper.ToDynamicAssetDict(a, Request));
    }

    private async Task<(Dictionary<string, string?> Fields, IFormFile? PhotoFile)> ParseBodyAsync()
    {
        var dict = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        IFormFile? photo = null;
        if (Request.HasFormContentType)
        {
            var form = await Request.ReadFormAsync();
            foreach (var kv in form) dict[kv.Key] = kv.Value.ToString();
            photo = form.Files.GetFile("photo");
        }
        else
        {
            using var doc = await JsonDocument.ParseAsync(Request.Body);
            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                dict[prop.Name] = prop.Value.ValueKind switch
                {
                    JsonValueKind.Null => null,
                    JsonValueKind.String => prop.Value.GetString(),
                    _ => prop.Value.GetRawText()
                };
            }
        }
        return (dict, photo);
    }

    private static int? ParseNullableInt(string? val) => int.TryParse(val, out var n) ? n : null;

    [HttpPost]
    public async Task<IActionResult> Create()
    {
        var (fields, photo) = await ParseBodyAsync();
        if (!fields.TryGetValue("name", out var name) || string.IsNullOrWhiteSpace(name))
            return BadRequest(new { name = new[] { "Nama aset wajib diisi." } });
        if (!fields.TryGetValue("warehouse", out var whRaw) || !int.TryParse(whRaw, out var whId))
            return BadRequest(new { warehouse = new[] { "Warehouse wajib diisi." } });

        var zoneId = fields.TryGetValue("zone", out var zRaw) ? ParseNullableInt(zRaw) : null;
        if (zoneId.HasValue)
        {
            var z = await _db.WarehouseZones.FindAsync(zoneId.Value);
            if (z is null || z.WarehouseId != whId)
                return BadRequest(new { zone = "Zona bukan bagian dari warehouse yang dipilih." });
        }

        var lastId = await _db.Assets.OrderByDescending(a => a.Id).Select(a => a.Id).FirstOrDefaultAsync();
        var num = lastId + 1;
        while (await _db.Assets.AnyAsync(a => a.AssetId == $"AST-{num:D4}")) num++;

        string? photoPath = null;
        if (photo is not null && photo.Length > 0)
            photoPath = await ControllerHelper.SaveMediaFileAsync(photo, "assets", _env);

        var asset = new Asset
        {
            AssetId = $"AST-{num:D4}",
            Name = name.Trim(),
            CategoryId = fields.TryGetValue("category", out var cRaw) ? ParseNullableInt(cRaw) : null,
            SerialNumber = fields.GetValueOrDefault("serial_number") ?? string.Empty,
            WarehouseId = whId,
            ZoneId = zoneId,
            LocationDetail = fields.GetValueOrDefault("location_detail") ?? string.Empty,
            PurchaseDate = fields.TryGetValue("purchase_date", out var pdRaw) && DateOnly.TryParse(pdRaw, out var pd) ? pd : null,
            Condition = fields.GetValueOrDefault("condition") is { Length: > 0 } cond ? cond : "good",
            Status = fields.GetValueOrDefault("status") is { Length: > 0 } st ? st : "operational",
            Description = fields.GetValueOrDefault("description") ?? string.Empty,
            Photo = photoPath,
            RawJson = JsonSerializer.Serialize(fields),
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        _db.Assets.Add(asset);
        await _db.SaveChangesAsync();
        await _db.Entry(asset).Reference(a => a.Category).LoadAsync();
        await _db.Entry(asset).Reference(a => a.Warehouse).LoadAsync();
        await _db.Entry(asset).Reference(a => a.Zone).LoadAsync();
        return StatusCode(StatusCodes.Status201Created, DtoMapper.ToDynamicAssetDict(asset, Request));
    }

    [HttpPut("{id:int}")]
    [HttpPatch("{id:int}")]
    public async Task<IActionResult> Update(int id)
    {
        var asset = await _db.Assets.Include(a => a.Category).Include(a => a.Warehouse).Include(a => a.Zone).FirstOrDefaultAsync(a => a.Id == id);
        if (asset is null) return NotFound();

        var (fields, photo) = await ParseBodyAsync();

        var whId = fields.TryGetValue("warehouse", out var whRaw) && int.TryParse(whRaw, out var parsedWh) ? parsedWh : asset.WarehouseId;
        var zoneId = fields.TryGetValue("zone", out var zRaw) ? ParseNullableInt(zRaw) : asset.ZoneId;
        if (zoneId.HasValue)
        {
            var z = await _db.WarehouseZones.FindAsync(zoneId.Value);
            if (z is null || z.WarehouseId != whId)
                return BadRequest(new { zone = "Zona bukan bagian dari warehouse yang dipilih." });
        }

        if (fields.TryGetValue("name", out var name) && !string.IsNullOrWhiteSpace(name)) asset.Name = name.Trim();
        if (fields.TryGetValue("category", out var cRaw)) asset.CategoryId = ParseNullableInt(cRaw);
        if (fields.TryGetValue("serial_number", out var sn)) asset.SerialNumber = sn ?? string.Empty;
        asset.WarehouseId = whId;
        asset.ZoneId = zoneId;
        if (fields.TryGetValue("location_detail", out var ld)) asset.LocationDetail = ld ?? string.Empty;
        if (fields.TryGetValue("purchase_date", out var pdRaw)) asset.PurchaseDate = DateOnly.TryParse(pdRaw, out var pd) ? pd : null;
        if (fields.TryGetValue("condition", out var cond) && !string.IsNullOrWhiteSpace(cond)) asset.Condition = cond;
        if (fields.TryGetValue("status", out var st) && !string.IsNullOrWhiteSpace(st)) asset.Status = st;
        if (fields.TryGetValue("description", out var desc)) asset.Description = desc ?? string.Empty;

        if (fields.Count > 0)
        {
            var rawFields = new Dictionary<string, JsonElement>(StringComparer.Ordinal);
            if (!string.IsNullOrWhiteSpace(asset.RawJson))
            {
                using var document = JsonDocument.Parse(asset.RawJson);
                if (document.RootElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (var property in document.RootElement.EnumerateObject())
                        rawFields[property.Name] = property.Value.Clone();
                }
            }
            foreach (var field in fields)
                rawFields[field.Key] = JsonSerializer.SerializeToElement(field.Value);
            asset.RawJson = JsonSerializer.Serialize(rawFields);
        }

        if (photo is not null && photo.Length > 0)
        {
            ControllerHelper.DeleteMediaFile(asset.Photo, _env);
            asset.Photo = await ControllerHelper.SaveMediaFileAsync(photo, "assets", _env);
        }

        asset.UpdatedAt = DateTime.UtcNow;
        await _db.SaveChangesAsync();
        await _db.Entry(asset).Reference(a => a.Category).LoadAsync();
        await _db.Entry(asset).Reference(a => a.Warehouse).LoadAsync();
        await _db.Entry(asset).Reference(a => a.Zone).LoadAsync();
        return Ok(DtoMapper.ToDynamicAssetDict(asset, Request));
    }

    [HttpDelete("{id:int}")]
    [RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin)]
    public async Task<IActionResult> Delete(int id)
    {
        var asset = await _db.Assets.FindAsync(id);
        if (asset is null) return NotFound();
        ControllerHelper.DeleteMediaFile(asset.Photo, _env);
        _db.Assets.Remove(asset);
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpGet("{id:int}/history")]
    public async Task<IActionResult> History(int id)
    {
        var asset = await _db.Assets.FindAsync(id);
        if (asset is null) return NotFound();

        var histories = await _db.MaintenanceHistories
            .Include(h => h.PerformedBy)
            .Include(h => h.WorkOrder)
            .Where(h => h.AssetId == id)
            .OrderByDescending(h => h.PerformedAt).ThenByDescending(h => h.Id)
            .Select(h => new
            {
                id = h.Id,
                date = h.PerformedAt,
                type = h.MaintenanceType,
                performed_by = h.PerformedBy != null ? h.PerformedBy.DisplayName : null,
                work_order = h.WorkOrder != null ? h.WorkOrder.WoNumber : null,
                notes = h.Notes
            })
            .ToListAsync();

        var orders = await _db.WorkOrders
            .Include(w => w.AssignedTo)
            .Where(w => w.AssetId == id)
            .OrderByDescending(w => w.CreatedAt)
            .Select(w => new
            {
                id = w.Id,
                wo_number = w.WoNumber,
                title = w.Title,
                status = w.Status,
                priority = w.Priority,
                due_date = w.DueDate,
                assigned_to = w.AssignedTo != null ? w.AssignedTo.DisplayName : null
            })
            .ToListAsync();

        return Ok(new { maintenance = histories, work_orders = orders });
    }
}