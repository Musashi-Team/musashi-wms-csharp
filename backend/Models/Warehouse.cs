using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MusashiWms.Api.Models;

[Table("warehouses")]
public class Warehouse
{
    public int Id { get; set; }

    [Required, MaxLength(120)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    public string Code { get; set; } = string.Empty;

    public string Address { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<WarehouseZone> Zones { get; set; } = [];
    public List<User> Users { get; set; } = [];
    public List<Asset> Assets { get; set; } = [];
    public List<InventoryItem> InventoryItems { get; set; } = [];
    public List<WorkOrder> WorkOrders { get; set; } = [];
    public List<MaintenancePlan> MaintenancePlans { get; set; } = [];
}

[Table("warehouse_zones")]
public class WarehouseZone
{
    public int Id { get; set; }
    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;

    [Required, MaxLength(80)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    public string Code { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Description { get; set; } = string.Empty;

    public List<Asset> Assets { get; set; } = [];
    public List<InventoryItem> InventoryItems { get; set; } = [];
}
