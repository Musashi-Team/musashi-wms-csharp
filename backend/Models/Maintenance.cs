using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MusashiWms.Api.Models;

[Table("maintenance_plans")]
public class MaintenancePlan
{
    public int Id { get; set; }

    [Required, MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    [MaxLength(50)]
    public string MachineNumber { get; set; } = string.Empty;
    [MaxLength(160)]
    public string MachineName { get; set; } = string.Empty;
    [MaxLength(20)]
    public string Factory { get; set; } = string.Empty;
    [MaxLength(20)]
    public string ExecutionStatus { get; set; } = "scheduled";

    [Required, MaxLength(12)]
    public string PlanType { get; set; } = "preventive";

    public int? AssetId { get; set; }
    public Asset? Asset { get; set; }

    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;

    [Required, MaxLength(12)]
    public string Frequency { get; set; } = "monthly";

    public DateOnly NextDate { get; set; }
    public DateOnly? LastDate { get; set; }

    [Required, MaxLength(8)]
    public string Priority { get; set; } = "medium";

    public int? AssignedToId { get; set; }
    public User? AssignedTo { get; set; }

    public int ReminderDays { get; set; } = 3;
    public DateTime? ScheduledAt { get; set; }
    public string Description { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public List<MaintenanceHistory> Histories { get; set; } = [];
    public List<MaintenancePlanMaterial> Materials { get; set; } = [];

    public static DateOnly? AdvanceDate(DateOnly value, string frequency) => frequency switch
    {
        "daily" => value.AddDays(1),
        "weekly" => value.AddDays(7),
        "biweekly" => value.AddDays(14),
        "monthly" => value.AddMonths(1),
        "quarterly" => value.AddMonths(3),
        "semiannual" => value.AddMonths(6),
        "yearly" => value.AddYears(1),
        _ => null
    };

    public static string GetFrequencyDisplay(string f) => f switch
    {
        "once" => "Once",
        "daily" => "Daily",
        "weekly" => "Weekly",
        "biweekly" => "Every 2 weeks",
        "monthly" => "Monthly",
        "quarterly" => "Quarterly",
        "semiannual" => "Every 6 months",
        "yearly" => "Yearly",
        _ => f
    };

    public static string GetPlanTypeDisplay(string t) => t switch
    {
        "preventive" => "Preventive",
        "corrective" => "Corrective",
        _ => t
    };
}

[Table("maintenance_plan_materials")]
public class MaintenancePlanMaterial
{
    public int Id { get; set; }
    public int PlanId { get; set; }
    public MaintenancePlan Plan { get; set; } = null!;
    public int InventoryItemId { get; set; }
    public InventoryItem InventoryItem { get; set; } = null!;
    public int QuantityRequired { get; set; }
    public int AllocatedQuantity { get; set; }
    public int ReceivedQuantity { get; set; }
    [MaxLength(30)]
    public string MaterialStatus { get; set; } = "pending_allocation";
    public bool IsAllocated { get; set; }
    public List<PurchaseRequest> PurchaseRequests { get; set; } = [];
}

[Table("maintenance_histories")]
public class MaintenanceHistory
{
    public int Id { get; set; }
    public int AssetId { get; set; }
    public Asset Asset { get; set; } = null!;

    public int? PlanId { get; set; }
    public MaintenancePlan? Plan { get; set; }

    public int? WorkOrderId { get; set; }
    public WorkOrder? WorkOrder { get; set; }

    [MaxLength(12)]
    public string MaintenanceType { get; set; } = "preventive";

    public int? PerformedById { get; set; }
    public User? PerformedBy { get; set; }

    public DateOnly PerformedAt { get; set; }
    public string Notes { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
