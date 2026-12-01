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

    public int? PlantId { get; set; }
    public Plant? Plant { get; set; }

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<User> Users { get; set; } = [];
    public List<Asset> Assets { get; set; } = [];
    public List<InventoryItem> InventoryItems { get; set; } = [];
    public List<WorkOrder> WorkOrders { get; set; } = [];
    public List<MaintenancePlan> MaintenancePlans { get; set; } = [];
}

[Table("plants")]
public class Plant
{
    public int Id { get; set; }

    [Required, MaxLength(80)]
    public string Name { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    public string Code { get; set; } = string.Empty;

    public string Address { get; set; } = string.Empty;

    public List<Warehouse> Warehouses { get; set; } = [];
    public List<User> Users { get; set; } = [];
}
