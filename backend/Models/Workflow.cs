using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace MusashiWms.Api.Models;

public static class WorkflowStatuses
{
    public const string PendingWarehouseAdmin = "pending_warehouse_admin";
    public const string CheckingStock = "checking_stock";
    public const string ReadyForCollection = "ready_for_collection";
    public const string PartiallyAvailable = "partially_available";
    public const string PurchaseRequired = "purchase_required";
    public const string PendingSuperAdminApproval = "pending_super_admin_approval";
    public const string SupplierEmailFailed = "supplier_email_failed";
    public const string WaitingForDelivery = "waiting_for_delivery";
    public const string StockReceived = "stock_received";
    public const string PartiallyHandedOver = "partially_handed_over";
    public const string HandingOver = "handing_over";
    public const string Approving = "approving";
    public const string Receiving = "receiving";
    public const string Completed = "completed";
    public const string PendingApproval = "pending_approval";
    public const string Approved = "approved";
    public const string Rejected = "rejected";
    public const string Received = "received";
}

[Table("stock_requests")]
public class StockRequest
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string RequestNumber { get; set; } = string.Empty;

    public int RequesterId { get; set; }
    public User Requester { get; set; } = null!;

    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;

    [Required, MaxLength(160)]
    public string DepartmentOrLocation { get; set; } = string.Empty;

    public int? ItemId { get; set; }
    public InventoryItem? Item { get; set; }

    [Required, MaxLength(160)]
    public string ItemName { get; set; } = string.Empty;

    [MaxLength(20)]
    public string ItemSku { get; set; } = string.Empty;

    [MaxLength(20)]
    public string Unit { get; set; } = "pcs";

    public int RequestedQuantity { get; set; }
    public int HandedOverQuantity { get; set; }
    public int ReadyQuantity { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;

    [Required, MaxLength(40)]
    public string Status { get; set; } = WorkflowStatuses.PendingWarehouseAdmin;

    public int? AvailableQuantity { get; set; }
    public int? ShortageQuantity { get; set; }

    public int? ProcessedById { get; set; }
    public User? ProcessedBy { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CheckedAt { get; set; }
    public DateTime? ReadyAt { get; set; }
    public DateTime? CompletedAt { get; set; }

    public List<StockRequestLog> Logs { get; set; } = [];
    public List<StockRequestItem> Items { get; set; } = [];
    public List<PurchaseRequest> PurchaseRequests { get; set; } = [];
}

[Table("stock_request_items")]
public class StockRequestItem
{
    public int Id { get; set; }
    public int StockRequestId { get; set; }
    public StockRequest StockRequest { get; set; } = null!;
    public int? ItemId { get; set; }
    public InventoryItem? Item { get; set; }

    [Required, MaxLength(160)]
    public string ItemName { get; set; } = string.Empty;
    [MaxLength(20)]
    public string ItemSku { get; set; } = string.Empty;
    [MaxLength(20)]
    public string Unit { get; set; } = "pcs";
    public int RequestedQuantity { get; set; }
    public int HandedOverQuantity { get; set; }
    public int ReadyQuantity { get; set; }
    public int? AvailableQuantity { get; set; }
    public int? ShortageQuantity { get; set; }
    [Required, MaxLength(40)]
    public string Status { get; set; } = WorkflowStatuses.PendingWarehouseAdmin;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? CheckedAt { get; set; }
    public DateTime? ReadyAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public List<PurchaseRequest> PurchaseRequests { get; set; } = [];
}

[Table("stock_request_logs")]
public class StockRequestLog
{
    public int Id { get; set; }
    public int StockRequestId { get; set; }
    public StockRequest StockRequest { get; set; } = null!;
    public int? StockRequestItemId { get; set; }
    public StockRequestItem? StockRequestItem { get; set; }
    public int? UserId { get; set; }
    public User? User { get; set; }

    [Required, MaxLength(40)]
    public string Action { get; set; } = string.Empty;

    [MaxLength(40)]
    public string FromStatus { get; set; } = string.Empty;

    [MaxLength(40)]
    public string ToStatus { get; set; } = string.Empty;

    public string Detail { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

[Table("purchase_requests")]
public class PurchaseRequest
{
    public int Id { get; set; }

    [Required, MaxLength(40)]
    public string RequestNumber { get; set; } = string.Empty;

    public int? StockRequestId { get; set; }
    public StockRequest? StockRequest { get; set; }
    public int? StockRequestItemId { get; set; }
    public StockRequestItem? StockRequestItem { get; set; }
    public int? MaintenancePlanId { get; set; }
    public MaintenancePlan? MaintenancePlan { get; set; }
    public int? MaintenancePlanMaterialId { get; set; }
    public MaintenancePlanMaterial? MaintenancePlanMaterial { get; set; }
    [Required, MaxLength(20)]
    public string RequestType { get; set; } = "spb_based";

    public int RequestedById { get; set; }
    public User RequestedBy { get; set; } = null!;

    public int WarehouseId { get; set; }
    public Warehouse Warehouse { get; set; } = null!;

    public int? ItemId { get; set; }
    public InventoryItem? Item { get; set; }

    [Required, MaxLength(160)]
    public string ItemName { get; set; } = string.Empty;

    [MaxLength(20)]
    public string ItemSku { get; set; } = string.Empty;

    [MaxLength(20)]
    public string Unit { get; set; } = "pcs";

    public int RequestedQuantity { get; set; }
    public int AvailableQuantity { get; set; }
    public int ShortageQuantity { get; set; }

    [Required, MaxLength(160)]
    public string SupplierName { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(254)]
    public string SupplierEmail { get; set; } = string.Empty;

    [Column(TypeName = "decimal(18,2)")]
    public decimal? EstimatedPrice { get; set; }

    public string Reason { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;

    [Required, MaxLength(40)]
    public string Status { get; set; } = WorkflowStatuses.PendingApproval;

    public int? ApproverId { get; set; }
    public User? Approver { get; set; }
    [MaxLength(160)]
    public string ApprovedByName { get; set; } = string.Empty;
    [Required, MaxLength(20)]
    public string ApprovalStatus { get; set; } = "not_approved";
    [MaxLength(64)]
    public string? VerificationToken { get; set; }
    [MaxLength(64)]
    public string? DocumentSha256 { get; set; }
    public byte[]? PurchaseOrderPdf { get; set; }
    public string DecisionReason { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    public string EmailStatus { get; set; } = "not_sent";

    public string EmailError { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? ApprovedAt { get; set; }
    public DateTime? RejectedAt { get; set; }
    public DateTime? EmailSentAt { get; set; }
    public DateTime? ReceivedAt { get; set; }

    public List<PurchaseRequestLine> Lines { get; set; } = [];
    public List<PurchaseApproval> Approvals { get; set; } = [];
    public List<PurchaseRequestLog> Logs { get; set; } = [];
    public List<SupplierEmailLog> EmailLogs { get; set; } = [];
}

[Table("purchase_request_lines")]
public class PurchaseRequestLine
{
    public int Id { get; set; }
    public int PurchaseRequestId { get; set; }
    public PurchaseRequest PurchaseRequest { get; set; } = null!;
    public int? ItemId { get; set; }
    public InventoryItem? Item { get; set; }

    [Required, MaxLength(160)]
    public string ItemName { get; set; } = string.Empty;
    [MaxLength(20)]
    public string ItemSku { get; set; } = string.Empty;
    [MaxLength(80)]
    public string Category { get; set; } = string.Empty;
    [MaxLength(20)]
    public string Unit { get; set; } = "pcs";
    public int CurrentStock { get; set; }
    public int MinStock { get; set; }
    public int NormalStock { get; set; }
    public int MaxStock { get; set; }
    public int ReorderLevel { get; set; }
    public int ReorderQuantity { get; set; }
    public int RequestedQuantity { get; set; }
    [MaxLength(160)]
    public string SupplierName { get; set; } = string.Empty;
    [MaxLength(254)]
    public string SupplierEmail { get; set; } = string.Empty;
    [Column(TypeName = "decimal(18,2)")]
    public decimal? EstimatedUnitPrice { get; set; }
    public int? ActiveReorderItemKey { get; set; }
}

[Table("purchase_approvals")]
public class PurchaseApproval
{
    public int Id { get; set; }
    public int PurchaseRequestId { get; set; }
    public PurchaseRequest PurchaseRequest { get; set; } = null!;
    public int ApproverId { get; set; }
    public User Approver { get; set; } = null!;

    [Required, MaxLength(20)]
    public string Decision { get; set; } = string.Empty;

    public string Reason { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

[Table("purchase_request_logs")]
public class PurchaseRequestLog
{
    public int Id { get; set; }
    public int PurchaseRequestId { get; set; }
    public PurchaseRequest PurchaseRequest { get; set; } = null!;
    public int? UserId { get; set; }
    public User? User { get; set; }

    [Required, MaxLength(40)]
    public string Action { get; set; } = string.Empty;

    [MaxLength(40)]
    public string FromStatus { get; set; } = string.Empty;

    [MaxLength(40)]
    public string ToStatus { get; set; } = string.Empty;

    public string Detail { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

[Table("supplier_email_logs")]
public class SupplierEmailLog
{
    public int Id { get; set; }
    public int PurchaseRequestId { get; set; }
    public PurchaseRequest PurchaseRequest { get; set; } = null!;

    [Required, MaxLength(254)]
    public string Recipient { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    public string Status { get; set; } = string.Empty;

    public string ErrorMessage { get; set; } = string.Empty;
    public DateTime AttemptedAt { get; set; } = DateTime.UtcNow;
    public DateTime? SentAt { get; set; }
}
