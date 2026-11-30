using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MusashiWms.Api.Models;

[Table("asset_categories")]
public class AssetCategory
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string Name { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Description { get; set; } = string.Empty;

    public List<Asset> Assets { get; set; } = [];
}

[Table("assets")]
public class Asset
{
    public int Id { get; set; }

    [MaxLength(20)]
    public string AssetId { get; set; } = string.Empty;

    [Required, MaxLength(160)]
    public string Name { get; set; } = string.Empty;

    public int? CategoryId { get; set; }
    public AssetCategory? Category { get; set; }

    [MaxLength(80)]
    public string SerialNumber { get; set; } = string.Empty;

    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;

    public int? ZoneId { get; set; }
    public WarehouseZone? Zone { get; set; }

    [MaxLength(120)]
    public string LocationDetail { get; set; } = string.Empty;

    public DateOnly? PurchaseDate { get; set; }

    [Required, MaxLength(12)]
    public string Condition { get; set; } = "good";

    [Required, MaxLength(12)]
    public string Status { get; set; } = "operational";

    public string Description { get; set; } = string.Empty;
    public string? Photo { get; set; }
    public string? RawJson { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public List<WorkOrder> WorkOrders { get; set; } = [];
    public List<MaintenancePlan> MaintenancePlans { get; set; } = [];
    public List<MaintenanceHistory> MaintenanceHistories { get; set; } = [];

    public static string GetConditionDisplay(string c) => c switch
    {
        "excellent" => "Excellent",
        "good" => "Good",
        "fair" => "Fair",
        "poor" => "Poor",
        _ => c
    };

    public static string GetStatusDisplay(string s) => s switch
    {
        "operational" => "Operational",
        "maintenance" => "Maintenance",
        "offline" => "Offline",
        _ => s
    };
}