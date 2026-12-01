using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MusashiWms.Api.Models;

[Table("inventory_items")]
public class InventoryItem
{
    public int Id { get; set; }

    [MaxLength(20)]
    public string Sku { get; set; } = string.Empty;

    [Required, MaxLength(160)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(80)]
    public string Category { get; set; } = string.Empty;

    [MaxLength(20)]
    public string Unit { get; set; } = "pcs";

    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;

    public int Quantity { get; set; } = 0;
    public bool StockRuleEnabled { get; set; } = true;
    public int MinStock { get; set; } = 0;
    public int NormalStock { get; set; } = 0;
    public int MaxStock { get; set; } = 0;
    public int ReorderLevel { get; set; } = 0;
    public int ReorderQuantity { get; set; } = 0;
    public string Description { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public List<StockMovement> Movements { get; set; } = [];

    [NotMapped]
    public string StockStatus
    {
        get
        {
            if (Quantity == 0) return "out";
            if (Quantity <= MinStock) return "critical";
            if (Quantity <= ReorderLevel) return "reorder";
            if (MaxStock > 0 && Quantity > MaxStock) return "over";
            return "ok";
        }
    }
}

[Table("category_stock_rules")]
public class CategoryStockRule
{
    [Key, MaxLength(80)]
    public string CategoryKey { get; set; } = string.Empty;

    [Required, MaxLength(80)]
    public string Category { get; set; } = string.Empty;

    public int MinStock { get; set; }
    public int NormalStock { get; set; }
    public int MaxStock { get; set; }
    public int ReorderLevel { get; set; }
    public int ReorderQuantity { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public int? UpdatedById { get; set; }
    public User? UpdatedBy { get; set; }

    public static string NormalizeCategory(string? category) =>
        (category ?? string.Empty).Trim().ToUpperInvariant();
}

[Table("stock_rule_audits")]
public class StockRuleAudit
{
    public int Id { get; set; }
    public Guid BatchId { get; set; }
    public int? ItemId { get; set; }
    public InventoryItem? Item { get; set; }
    [MaxLength(160)]
    public string ItemName { get; set; } = string.Empty;
    [MaxLength(20)]
    public string ItemSku { get; set; } = string.Empty;
    public int WarehouseId { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public int OldMinStock { get; set; }
    public bool OldEnabled { get; set; }
    public int OldNormalStock { get; set; }
    public int OldMaxStock { get; set; }
    public int OldReorderLevel { get; set; }
    public int OldReorderQuantity { get; set; }
    public int NewMinStock { get; set; }
    public bool NewEnabled { get; set; }
    public int NewNormalStock { get; set; }
    public int NewMaxStock { get; set; }
    public int NewReorderLevel { get; set; }
    public int NewReorderQuantity { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

[Table("stock_movements")]
public class StockMovement
{
    public int Id { get; set; }
    public int ItemId { get; set; }
    public InventoryItem Item { get; set; } = null!;

    [Required, MaxLength(12)]
    public string MovementType { get; set; } = "in";

    public int Quantity { get; set; }
    public int Change { get; set; } = 0;
    public int BalanceAfter { get; set; } = 0;

    [MaxLength(80)]
    public string Reference { get; set; } = string.Empty;

    public string Notes { get; set; } = string.Empty;

    public int? CreatedById { get; set; }
    public User? CreatedBy { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public static string GetMovementDisplay(string t) => t switch
    {
        "in" => "Stock In",
        "out" => "Stock Out",
        "adjustment" => "Adjustment",
        _ => t
    };
}
