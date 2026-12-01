using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MusashiWms.Api.Common;
using MusashiWms.Api.Data;
using MusashiWms.Api.Dtos;
using MusashiWms.Api.Models;

namespace MusashiWms.Api.Controllers;

[ApiController]
[Route("api/inventory/items")]
[RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.WarehouseStaff)]
public class InventoryItemsController : ControllerBase
{
    private readonly WmsDbContext _db;

    public InventoryItemsController(WmsDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] int? warehouse,
        [FromQuery] int? zone,
        [FromQuery] string? category,
        [FromQuery(Name = "low_stock")] bool? lowStock,
        [FromQuery] string? search,
        [FromQuery] string? ordering)
    {
        var q = _db.InventoryItems.Include(i => i.Warehouse).Include(i => i.Zone).AsQueryable();
        if (warehouse.HasValue) q = q.Where(i => i.WarehouseId == warehouse.Value);
        if (zone.HasValue) q = q.Where(i => i.ZoneId == zone.Value);
        if (!string.IsNullOrWhiteSpace(category)) q = q.Where(i => i.Category == category);
        if (lowStock == true) q = q.Where(i => i.Quantity <= i.ReorderLevel);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(i => i.Sku.ToLower().Contains(s) || i.Name.ToLower().Contains(s) || i.Category.ToLower().Contains(s));
        }

        q = ordering switch
        {
            "-name" => q.OrderByDescending(i => i.Name),
            "sku" => q.OrderBy(i => i.Sku),
            "-sku" => q.OrderByDescending(i => i.Sku),
            "quantity" => q.OrderBy(i => i.Quantity),
            "-quantity" => q.OrderByDescending(i => i.Quantity),
            "category" => q.OrderBy(i => i.Category),
            "-category" => q.OrderByDescending(i => i.Category),
            "updated_at" => q.OrderBy(i => i.UpdatedAt),
            "-updated_at" => q.OrderByDescending(i => i.UpdatedAt),
            _ => q.OrderBy(i => i.Name)
        };

        var projected = q.Select(i => DtoMapper.ToDto(i));
        return Ok(await PaginationHelper.PaginateAsync(projected, Request));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Retrieve(int id)
    {
        var item = await _db.InventoryItems.Include(i => i.Warehouse).Include(i => i.Zone).FirstOrDefaultAsync(i => i.Id == id);
        return item is null ? NotFound() : Ok(DtoMapper.ToDto(item));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] InventoryItemWriteRequest req)
    {
        if (string.IsNullOrWhiteSpace(req.Name) || !req.Warehouse.HasValue)
            return BadRequest(new { detail = "Nama dan warehouse wajib diisi." });

        var categoryRule = await CategoryStockRuleHelper.FindAsync(_db, req.Category);
        var minStock = categoryRule?.MinStock ?? req.MinStock ?? 0;
        var maxStock = categoryRule?.MaxStock ?? req.MaxStock ?? 0;
        var normalStock = categoryRule?.NormalStock ?? req.NormalStock ?? 0;
        var reorderLevel = req.ReorderLevel ?? 0;
        if (maxStock > 0 && maxStock < minStock)
            return BadRequest(new { max_stock = "Maximum stock tidak boleh lebih kecil dari minimum stock." });
        if (reorderLevel > 0 && reorderLevel < minStock)
            return BadRequest(new { reorder_level = "Re-order level tidak boleh di bawah minimum stock." });

        if (req.Zone.HasValue)
        {
            var z = await _db.WarehouseZones.FindAsync(req.Zone.Value);
            if (z is null || z.WarehouseId != req.Warehouse.Value)
                return BadRequest(new { zone = "Zona bukan bagian dari warehouse yang dipilih." });
        }

        var lastId = await _db.InventoryItems.OrderByDescending(i => i.Id).Select(i => i.Id).FirstOrDefaultAsync();
        var num = lastId + 1;
        while (await _db.InventoryItems.AnyAsync(i => i.Sku == $"SKU-{num:D4}")) num++;

        var item = new InventoryItem
        {
            Sku = $"SKU-{num:D4}",
            Name = req.Name.Trim(),
            Category = req.Category ?? string.Empty,
            Unit = string.IsNullOrWhiteSpace(req.Unit) ? "pcs" : req.Unit.Trim(),
            WarehouseId = req.Warehouse.Value,
            ZoneId = req.Zone,
            Quantity = req.Quantity ?? 0,
            StockRuleEnabled = req.StockRuleEnabled ?? true,
            MinStock = minStock,
            NormalStock = normalStock,
            MaxStock = maxStock,
            ReorderLevel = reorderLevel,
            ReorderQuantity = req.ReorderQuantity ?? 0,
            Description = req.Description ?? string.Empty,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };
        if (categoryRule is not null) CategoryStockRuleHelper.Apply(item, categoryRule);
        _db.InventoryItems.Add(item);
        await _db.SaveChangesAsync();
        await _db.Entry(item).Reference(i => i.Warehouse).LoadAsync();
        await _db.Entry(item).Reference(i => i.Zone).LoadAsync();
        return StatusCode(StatusCodes.Status201Created, DtoMapper.ToDto(item));
    }

    [HttpPut("{id:int}")]
    [HttpPatch("{id:int}")]
    public async Task<IActionResult> Update(int id, [FromBody] InventoryItemWriteRequest req)
    {
        var item = await _db.InventoryItems.Include(i => i.Warehouse).Include(i => i.Zone).FirstOrDefaultAsync(i => i.Id == id);
        if (item is null) return NotFound();

        var category = req.Category ?? item.Category;
        var categoryRule = await CategoryStockRuleHelper.FindAsync(_db, category);
        var minStock = categoryRule?.MinStock ?? req.MinStock ?? item.MinStock;
        var maxStock = categoryRule?.MaxStock ?? req.MaxStock ?? item.MaxStock;
        var normalStock = categoryRule?.NormalStock ?? req.NormalStock ?? item.NormalStock;
        var reorderLevel = req.ReorderLevel ?? item.ReorderLevel;
        if (maxStock > 0 && maxStock < minStock)
            return BadRequest(new { max_stock = "Maximum stock tidak boleh lebih kecil dari minimum stock." });
        if (reorderLevel > 0 && reorderLevel < minStock)
            return BadRequest(new { reorder_level = "Re-order level tidak boleh di bawah minimum stock." });

        var whId = req.Warehouse ?? item.WarehouseId;
        var zoneId = req.Zone.HasValue || HttpMethods.IsPut(Request.Method) ? req.Zone : item.ZoneId;
        if (zoneId.HasValue)
        {
            var z = await _db.WarehouseZones.FindAsync(zoneId.Value);
            if (z is null || z.WarehouseId != whId)
                return BadRequest(new { zone = "Zona bukan bagian dari warehouse yang dipilih." });
        }

        if (req.Name is not null) item.Name = req.Name.Trim();
        if (req.Category is not null) item.Category = req.Category;
        if (req.Unit is not null) item.Unit = req.Unit;
        item.WarehouseId = whId;
        item.ZoneId = zoneId;
        if (req.Quantity.HasValue) item.Quantity = req.Quantity.Value;
        if (req.StockRuleEnabled.HasValue) item.StockRuleEnabled = req.StockRuleEnabled.Value;
        item.MinStock = minStock;
        item.NormalStock = normalStock;
        item.MaxStock = maxStock;
        item.ReorderLevel = reorderLevel;
        if (req.ReorderQuantity.HasValue) item.ReorderQuantity = req.ReorderQuantity.Value;
        if (req.Description is not null) item.Description = req.Description;
        if (categoryRule is not null) CategoryStockRuleHelper.Apply(item, categoryRule);
        item.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        await _db.Entry(item).Reference(i => i.Warehouse).LoadAsync();
        await _db.Entry(item).Reference(i => i.Zone).LoadAsync();
        return Ok(DtoMapper.ToDto(item));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var item = await _db.InventoryItems.FindAsync(id);
        if (item is null) return NotFound();
        _db.InventoryItems.Remove(item);
        await _db.SaveChangesAsync();
        return NoContent();
    }
}

[ApiController]
[Route("api/inventory/movements")]
[RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.WarehouseStaff)]
public class StockMovementsController : ControllerBase
{
    private readonly WmsDbContext _db;

    public StockMovementsController(WmsDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery] int? item,
        [FromQuery(Name = "movement_type")] string? movementType,
        [FromQuery(Name = "item__warehouse")] int? itemWarehouse,
        [FromQuery] string? search,
        [FromQuery] string? ordering)
    {
        var q = _db.StockMovements.Include(m => m.Item).Include(m => m.CreatedBy).AsQueryable();
        if (item.HasValue) q = q.Where(m => m.ItemId == item.Value);
        if (!string.IsNullOrWhiteSpace(movementType)) q = q.Where(m => m.MovementType == movementType);
        if (itemWarehouse.HasValue) q = q.Where(m => m.Item.WarehouseId == itemWarehouse.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = search.Trim().ToLower();
            q = q.Where(m => m.Item.Name.ToLower().Contains(s)
                || m.Item.Sku.ToLower().Contains(s)
                || m.Reference.ToLower().Contains(s)
                || m.Notes.ToLower().Contains(s));
        }

        q = ordering switch
        {
            "created_at" => q.OrderBy(m => m.CreatedAt).ThenBy(m => m.Id),
            "quantity" => q.OrderBy(m => m.Quantity),
            "-quantity" => q.OrderByDescending(m => m.Quantity),
            _ => q.OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id)
        };

        var projected = q.Select(m => DtoMapper.ToDto(m));
        return Ok(await PaginationHelper.PaginateAsync(projected, Request));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Retrieve(int id)
    {
        var m = await _db.StockMovements.Include(x => x.Item).Include(x => x.CreatedBy).FirstOrDefaultAsync(x => x.Id == id);
        return m is null ? NotFound() : Ok(DtoMapper.ToDto(m));
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] StockMovementCreateRequest req)
    {
        if (req.Quantity < 0)
            return BadRequest(new { quantity = "Jumlah tidak boleh negatif." });
        if ((req.MovementType == "in" || req.MovementType == "out") && req.Quantity <= 0)
            return BadRequest(new { quantity = "Jumlah harus lebih dari 0." });

        await using var tx = await _db.Database.BeginTransactionAsync();
        var item = await _db.InventoryItems.FirstOrDefaultAsync(i => i.Id == req.Item);
        if (item is null) return BadRequest(new { item = "Item tidak ditemukan." });

        int change;
        if (req.MovementType == "in")
            change = req.Quantity;
        else if (req.MovementType == "out")
        {
            if (req.Quantity > item.Quantity)
                return BadRequest(new { quantity = $"Stok tidak cukup. Tersedia: {item.Quantity}." });
            change = -req.Quantity;
        }
        else
            change = req.Quantity - item.Quantity;

        item.Quantity += change;
        item.UpdatedAt = DateTime.UtcNow;

        var movement = new StockMovement
        {
            ItemId = item.Id,
            MovementType = req.MovementType,
            Quantity = req.Quantity,
            Change = change,
            BalanceAfter = item.Quantity,
            Reference = req.Reference ?? string.Empty,
            Notes = req.Notes ?? string.Empty,
            CreatedById = ControllerHelper.GetUserId(User),
            CreatedAt = DateTime.UtcNow
        };
        _db.StockMovements.Add(movement);
        await _db.SaveChangesAsync();
        await tx.CommitAsync();

        await _db.Entry(movement).Reference(m => m.Item).LoadAsync();
        await _db.Entry(movement).Reference(m => m.CreatedBy).LoadAsync();
        return StatusCode(StatusCodes.Status201Created, DtoMapper.ToDto(movement));
    }
}
