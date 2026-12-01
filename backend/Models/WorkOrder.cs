using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MusashiWms.Api.Models;

[Table("work_orders")]
public class WorkOrder
{
    public static readonly string[] ActiveStatuses = ["open", "scheduled", "in_progress", "overdue"];

    public int Id { get; set; }

    [MaxLength(20)]
    public string WoNumber { get; set; } = string.Empty;

    [NotMapped]
    public string PoNumber =>
        InventoryItemId.HasValue && WoNumber.StartsWith("WO-", StringComparison.OrdinalIgnoreCase)
            ? $"PO-{WoNumber[3..]}"
            : WoNumber;

    [Required, MaxLength(200)]
    public string Title { get; set; } = string.Empty;

    public string Description { get; set; } = string.Empty;

    public int? AssetId { get; set; }
    public Asset? Asset { get; set; }

    public int? InventoryItemId { get; set; }
    public InventoryItem? InventoryItem { get; set; }

    public int QuantityRequested { get; set; } = 1;
    [MaxLength(20)]
    public string ProductSku { get; set; } = string.Empty;
    [MaxLength(160)]
    public string ProductName { get; set; } = string.Empty;
    [Required, EmailAddress, MaxLength(254)]
    public string SupplierEmail { get; set; } = string.Empty;
    public DateOnly OrderDate { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow);
    public bool IsUrgent { get; set; }
    public int SupplierProcessingDays { get; set; } = 3;
    public int ShippingDays { get; set; } = 3;
    public int InboundDays { get; set; } = 2;
    public DateTime? SupplierEmailSentAt { get; set; }

    [NotMapped]
    public int LeadTimeDays => 1 + SupplierProcessingDays + ShippingDays + InboundDays;

    [NotMapped]
    public DateOnly ExpectedArrivalDate => OrderDate.AddDays(LeadTimeDays);

    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;

    public int? ZoneId { get; set; }
    public WarehouseZone? Zone { get; set; }

    [Required, MaxLength(12)]
    public string WoType { get; set; } = "corrective";

    [Required, MaxLength(8)]
    public string Priority { get; set; } = "medium";

    [Required, MaxLength(20)]
    public string Status { get; set; } = "open";

    public DateOnly DueDate { get; set; }

    public int? AssignedToId { get; set; }
    public User? AssignedTo { get; set; }

    public int? CreatedById { get; set; }
    public User? CreatedBy { get; set; }

    public string Notes { get; set; } = string.Empty;
    public DateTime? CompletedAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public List<WorkOrderAttachment> Attachments { get; set; } = [];
    public List<WorkOrderLog> Logs { get; set; } = [];
    public List<MaintenanceHistory> MaintenanceHistories { get; set; } = [];

    public static string GetStatusDisplay(string s) => s switch
    {
        "open" => "Open",
        "pending_approval" => "Menunggu Persetujuan",
        "approved" => "Disetujui",
        "sending_to_supplier" => "Mengirim ke Supplier",
        "scheduled" => "Scheduled",
        "in_progress" => "In Progress",
        "completed" => "Completed",
        "overdue" => "Overdue",
        "cancelled" => "Cancelled",
        _ => s
    };

    public static string GetPriorityDisplay(string p) => p switch
    {
        "high" => "High",
        "medium" => "Medium",
        "low" => "Low",
        _ => p
    };

    public static string GetWoTypeDisplay(string t) => t switch
    {
        "preventive" => "Preventive",
        "corrective" => "Corrective",
        _ => t
    };
}

[Table("work_order_attachments")]
public class WorkOrderAttachment
{
    public int Id { get; set; }
    public int WorkOrderId { get; set; }
    public WorkOrder WorkOrder { get; set; } = null!;

    [Required]
    public string File { get; set; } = string.Empty;

    [MaxLength(200)]
    public string Description { get; set; } = string.Empty;

    public int? UploadedById { get; set; }
    public User? UploadedBy { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

[Table("work_order_logs")]
public class WorkOrderLog
{
    public int Id { get; set; }
    public int WorkOrderId { get; set; }
    public WorkOrder WorkOrder { get; set; } = null!;

    public int? UserId { get; set; }
    public User? User { get; set; }

    [Required, MaxLength(40)]
    public string Action { get; set; } = string.Empty;

    public string Detail { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
