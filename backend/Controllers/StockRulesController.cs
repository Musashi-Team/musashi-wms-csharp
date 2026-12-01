using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MusashiWms.Api.Common;
using MusashiWms.Api.Data;
using MusashiWms.Api.Dtos;
using MusashiWms.Api.Models;

namespace MusashiWms.Api.Controllers;

[ApiController]
[Route("api/stock-rules")]
[RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.WarehouseStaff)]
public class StockRulesController(WmsDbContext db) : ControllerBase
{
    [HttpGet("categories")]
    public async Task<IActionResult> ListCategories()
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        if (user.Role != Roles.SuperAdmin) return Forbid();

        var itemCategories = await db.InventoryItems.AsNoTracking()
            .Where(i => i.Category.Trim() != string.Empty)
            .GroupBy(i => i.Category.Trim().ToUpper())
            .Select(group => new
            {
                CategoryKey = group.Key ?? string.Empty,
                Category = group.Min(i => i.Category) ?? string.Empty,
                ItemCount = group.Count()
            })
            .OrderBy(category => category.Category)
            .ToListAsync();
        var configuredRules = await db.CategoryStockRules.AsNoTracking().ToDictionaryAsync(r => r.CategoryKey);
        return Ok(itemCategories.Select(category =>
        {
            configuredRules.TryGetValue(category.CategoryKey, out var rule);
            return new CategoryStockRuleDto
            {
                Category = category.Category,
                ItemCount = category.ItemCount,
                MinStock = rule?.MinStock,
                NormalStock = rule?.NormalStock,
                MaxStock = rule?.MaxStock,
                ReorderLevel = rule?.ReorderLevel,
                ReorderQuantity = rule?.ReorderQuantity
            };
        }));
    }

    [HttpPost("categories/preview")]
    public async Task<IActionResult> PreviewCategories([FromBody] CategoryStockRulePreviewRequest body)
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        if (user.Role != Roles.SuperAdmin) return Forbid();

        var selected = NormalizeCategories(body.Categories);
        if (selected.Error is not null)
            return BadRequest(new { categories = selected.Error });

        var groups = await db.InventoryItems.AsNoTracking()
            .Where(i => selected.Keys.Contains(i.Category.Trim().ToUpper()))
            .GroupBy(i => i.Category.Trim().ToUpper())
            .Select(group => new
            {
                CategoryKey = group.Key,
                Category = group.Min(i => i.Category),
                ItemCount = group.Count()
            })
            .ToListAsync();
        if (groups.Count != selected.Keys.Count)
            return NotFound(new { categories = "Satu atau lebih kategori tidak memiliki barang." });

        var ordered = groups.OrderBy(group => group.Category).ToList();
        return Ok(new
        {
            categories = ordered.Select(group => new
            {
                category = group.Category,
                item_count = group.ItemCount
            }),
            category_count = ordered.Count,
            item_count = ordered.Sum(group => group.ItemCount)
        });
    }

    [HttpPut("categories")]
    public async Task<IActionResult> UpdateCategory([FromBody] CategoryStockRuleUpdateRequest body)
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        if (user.Role != Roles.SuperAdmin) return Forbid();

        IEnumerable<string> requested = body.Categories ?? [];
        if (!requested.Any() && !string.IsNullOrWhiteSpace(body.Category))
            requested = [body.Category];
        var selected = NormalizeCategories(requested);
        if (selected.Error is not null)
            return BadRequest(new { categories = selected.Error });
        if (body.MinStock < 0 || body.NormalStock < 0 || body.MaxStock < 0
            || body.ReorderLevel < 0 || body.ReorderQuantity < 0
            || body.MinStock > body.NormalStock || body.NormalStock > body.MaxStock
            || body.ReorderLevel < body.MinStock)
            return BadRequest(new { stock_rules = "Aturan harus memenuhi 0 <= Minimum Stock <= Reorder Level dan Minimum Stock <= Normal Stock <= Maximum Stock." });

        await using var tx = await db.Database.BeginTransactionAsync();
        var items = await db.InventoryItems
            .Where(i => selected.Keys.Contains(i.Category.Trim().ToUpper()))
            .OrderBy(i => i.Id)
            .ToListAsync();
        var itemsByCategory = items.GroupBy(item => CategoryStockRule.NormalizeCategory(item.Category))
            .ToDictionary(group => group.Key, group => group.ToList());
        if (selected.Keys.Any(key => !itemsByCategory.ContainsKey(key)))
            return NotFound(new { categories = "Satu atau lebih kategori tidak memiliki barang." });

        var now = DateTime.UtcNow;
        var batchId = Guid.NewGuid();
        foreach (var categoryKey in selected.Keys)
        {
            var categoryItems = itemsByCategory[categoryKey];
            var policy = await db.CategoryStockRules.FindAsync(categoryKey);
            if (policy is null)
            {
                policy = new CategoryStockRule
                {
                    CategoryKey = categoryKey,
                    Category = categoryItems[0].Category.Trim(),
                    CreatedAt = now
                };
                db.CategoryStockRules.Add(policy);
            }
            policy.Category = categoryItems[0].Category.Trim();
            policy.MinStock = body.MinStock;
            policy.NormalStock = body.NormalStock;
            policy.MaxStock = body.MaxStock;
            policy.ReorderLevel = body.ReorderLevel;
            policy.ReorderQuantity = body.ReorderQuantity;
            policy.UpdatedAt = now;
            policy.UpdatedById = user.Id;

            foreach (var item in categoryItems)
            {
                db.StockRuleAudits.Add(new StockRuleAudit
                {
                    BatchId = batchId,
                    ItemId = item.Id,
                    ItemName = item.Name,
                    ItemSku = item.Sku,
                    WarehouseId = item.WarehouseId,
                    UserId = user.Id,
                    OldEnabled = item.StockRuleEnabled,
                    OldMinStock = item.MinStock,
                    OldNormalStock = item.NormalStock,
                    OldMaxStock = item.MaxStock,
                    OldReorderLevel = item.ReorderLevel,
                    OldReorderQuantity = item.ReorderQuantity,
                    NewEnabled = true,
                    NewMinStock = body.MinStock,
                    NewNormalStock = body.NormalStock,
                    NewMaxStock = body.MaxStock,
                    NewReorderLevel = body.ReorderLevel,
                    NewReorderQuantity = body.ReorderQuantity,
                    CreatedAt = now
                });
                CategoryStockRuleHelper.Apply(item, policy);
                item.UpdatedAt = now;
            }
        }

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Ok(new
        {
            detail = "Aturan stok kategori berhasil diperbarui.",
            batch_id = batchId,
            categories = selected.Keys.Select(key => itemsByCategory[key][0].Category.Trim()),
            category_count = selected.Keys.Count,
            updated_count = items.Count
        });
    }

    private static (List<string> Keys, string? Error) NormalizeCategories(IEnumerable<string>? categories)
    {
        var values = (categories ?? [])
            .Select(CategoryStockRule.NormalizeCategory)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (values.Count == 0)
            return ([], "Pilih minimal satu kategori.");
        if (values.Any(value => value.Length > 80))
            return ([], "Satu atau lebih kategori tidak valid.");
        return (values, null);
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] int? warehouse)
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        if (user.Role is Roles.WarehouseAdmin or Roles.WarehouseStaff)
        {
            if (!user.WarehouseId.HasValue) return Forbid();
            if (warehouse.HasValue && warehouse.Value != user.WarehouseId.Value) return Forbid();
            warehouse = user.WarehouseId;
        }
        else if (user.Role != Roles.SuperAdmin)
            return Forbid();

        var query = db.InventoryItems.Include(i => i.Warehouse).ThenInclude(w => w.Plant).AsQueryable();
        if (warehouse.HasValue) query = query.Where(i => i.WarehouseId == warehouse.Value);
        return Ok(await PaginationHelper.PaginateAsync(
            query.OrderBy(i => i.Name).Select(i => DtoMapper.ToDto(i)), Request));
    }

    [HttpPut("bulk")]
    public async Task<IActionResult> BulkUpdate([FromBody] StockRuleBulkUpdateRequest body)
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        if (user.Role != Roles.SuperAdmin) return Forbid();
        if (body.Rules.Count == 0 || body.Rules.Count > 1000)
            return BadRequest(new { rules = "Pilih antara 1 dan 1000 barang." });
        if (body.Rules.Select(r => r.Item).Distinct().Count() != body.Rules.Count)
            return BadRequest(new { rules = "Daftar barang tidak boleh berisi duplikat." });

        foreach (var rule in body.Rules)
        {
            if (rule.Item <= 0 || rule.MinStock < 0 || rule.NormalStock < 0
                || rule.MaxStock < 0 || rule.ReorderLevel < 0 || rule.ReorderQuantity < 0)
                return BadRequest(new { rules = "Nilai stock rule tidak boleh negatif." });
            if (rule.MinStock > rule.NormalStock || rule.NormalStock > rule.MaxStock)
                return BadRequest(new { rules = "Stock rule harus memenuhi Min Stock <= Normal Stock <= Max Stock." });
        }

        var itemIds = body.Rules.Select(r => r.Item).ToArray();
        var items = await db.InventoryItems.Where(i => itemIds.Contains(i.Id))
            .OrderBy(i => i.Id).ToListAsync();
        if (items.Count != itemIds.Length)
            return BadRequest(new { rules = "Satu atau lebih barang tidak ditemukan." });
        var managedCategoryKeys = await db.CategoryStockRules.Select(r => r.CategoryKey).ToListAsync();
        if (items.Any(item => managedCategoryKeys.Contains(CategoryStockRule.NormalizeCategory(item.Category))))
            return Conflict(new { rules = "Barang dalam kategori terkelola hanya dapat diubah melalui aturan kategori." });
        if (body.Warehouse.HasValue && items.Any(i => i.WarehouseId != body.Warehouse.Value))
            return BadRequest(new { warehouse = "Semua barang harus berasal dari warehouse yang dipilih." });

        var rulesByItem = body.Rules.ToDictionary(r => r.Item);
        var batchId = Guid.NewGuid();
        var now = DateTime.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync();
        foreach (var item in items)
        {
            var rule = rulesByItem[item.Id];
            db.StockRuleAudits.Add(new StockRuleAudit
            {
                BatchId = batchId,
                ItemId = item.Id,
                ItemName = item.Name,
                ItemSku = item.Sku,
                WarehouseId = item.WarehouseId,
                UserId = user.Id,
                OldEnabled = item.StockRuleEnabled,
                OldMinStock = item.MinStock,
                OldNormalStock = item.NormalStock,
                OldMaxStock = item.MaxStock,
                OldReorderLevel = item.ReorderLevel,
                OldReorderQuantity = item.ReorderQuantity,
                NewEnabled = rule.Enabled,
                NewMinStock = rule.MinStock,
                NewNormalStock = rule.NormalStock,
                NewMaxStock = rule.MaxStock,
                NewReorderLevel = rule.ReorderLevel,
                NewReorderQuantity = rule.ReorderQuantity,
                CreatedAt = now
            });
            item.StockRuleEnabled = rule.Enabled;
            item.MinStock = rule.MinStock;
            item.NormalStock = rule.NormalStock;
            item.MaxStock = rule.MaxStock;
            item.ReorderLevel = rule.ReorderLevel;
            item.ReorderQuantity = rule.ReorderQuantity;
            item.UpdatedAt = now;
        }

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return Ok(new { detail = "Stock rules berhasil diperbarui.", batch_id = batchId, updated_count = items.Count });
    }

    [HttpGet("audits")]
    public async Task<IActionResult> ListAudits([FromQuery] int? warehouse, [FromQuery] Guid? batchId)
    {
        var user = await CurrentUserAsync();
        if (user is null) return Unauthorized();
        var query = db.StockRuleAudits.Include(a => a.Item).Include(a => a.User).AsQueryable();
        if (user.Role == Roles.WarehouseAdmin)
        {
            if (!user.WarehouseId.HasValue) return Forbid();
            query = query.Where(a => a.WarehouseId == user.WarehouseId.Value);
        }
        else if (user.Role != Roles.SuperAdmin)
            return Forbid();
        if (warehouse.HasValue) query = query.Where(a => a.WarehouseId == warehouse.Value);
        if (batchId.HasValue) query = query.Where(a => a.BatchId == batchId.Value);

        var projected = query.OrderByDescending(a => a.CreatedAt).Select(a => new
        {
            a.Id,
            a.BatchId,
            a.ItemId,
            ItemName = a.Item == null ? a.ItemName : a.Item.Name,
            ItemSku = a.ItemSku,
            a.WarehouseId,
            a.UserId,
            UserName = a.User.DisplayName,
            OldEnabled = a.OldEnabled,
            OldMinStock = a.OldMinStock,
            OldNormalStock = a.OldNormalStock,
            OldMaxStock = a.OldMaxStock,
            OldReorderLevel = a.OldReorderLevel,
            OldReorderQuantity = a.OldReorderQuantity,
            NewEnabled = a.NewEnabled,
            NewMinStock = a.NewMinStock,
            NewNormalStock = a.NewNormalStock,
            NewMaxStock = a.NewMaxStock,
            NewReorderLevel = a.NewReorderLevel,
            NewReorderQuantity = a.NewReorderQuantity,
            a.CreatedAt
        });
        return Ok(await PaginationHelper.PaginateAsync(projected, Request));
    }

    private Task<User?> CurrentUserAsync() =>
        db.Users.FirstOrDefaultAsync(u => u.Id == ControllerHelper.GetUserId(User) && u.IsActive);
}
