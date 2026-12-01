using Microsoft.EntityFrameworkCore;
using MusashiWms.Api.Data;
using MusashiWms.Api.Models;

namespace MusashiWms.Api.Common;

public static class CategoryStockRuleHelper
{
    public static async Task<CategoryStockRule?> FindAsync(WmsDbContext db, string? category)
    {
        var key = CategoryStockRule.NormalizeCategory(category);
        return key.Length == 0 ? null : await db.CategoryStockRules.FindAsync(key);
    }

    public static void Apply(InventoryItem item, CategoryStockRule rule)
    {
        item.StockRuleEnabled = true;
        item.MinStock = rule.MinStock;
        item.NormalStock = rule.NormalStock;
        item.MaxStock = rule.MaxStock;
        item.ReorderLevel = rule.ReorderLevel;
        item.ReorderQuantity = rule.ReorderQuantity;
    }
}
