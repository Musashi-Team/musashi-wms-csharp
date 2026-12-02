using System.Text.Json.Serialization;

namespace MusashiWms.Api.Dtos;

// ---- Auth & Accounts ----
public record LoginRequest(string Username, string Password);
public record RefreshRequest(string Refresh);
public record LogoutRequest(string? Refresh);
public record ChangePasswordRequest(string OldPassword, string NewPassword);

public class ProfileUpdateRequest
{
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Email { get; set; }
    public string? Phone { get; set; }
}

public class UserDto
{
    public int Id { get; set; }
    public string Username { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
    public string RoleDisplay { get; set; } = string.Empty;
    public string Phone { get; set; } = string.Empty;
    public int? Warehouse { get; set; }
    public string? WarehouseName { get; set; }
    public int? Plant { get; set; }
    public string? PlantName { get; set; }
    public bool IsActive { get; set; }
    public DateTime DateJoined { get; set; }
}

public class UserWriteRequest
{
    public string? Username { get; set; }
    public string? Email { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }
    public string? Role { get; set; }
    public string? Phone { get; set; }
    public int? Warehouse { get; set; }
    public int? Plant { get; set; }
    public bool? IsActive { get; set; }
    public string? Password { get; set; }
}

public class NotificationDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;
    public string Level { get; set; } = string.Empty;
    public bool IsRead { get; set; }
    public bool CanDelete { get; set; }
    public DateTime CreatedAt { get; set; }
    public int? Warehouse { get; set; }
    public string? RelatedEntityType { get; set; }
    public int? RelatedEntityId { get; set; }
    public string? TargetUrl { get; set; }
}

// ---- Plants & Warehouses ----
public class PlantDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
}

public class PlantWriteRequest
{
    public string? Name { get; set; }
    public string? Code { get; set; }
    public string? Address { get; set; }
}

public class WarehouseDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public int? Plant { get; set; }
    public string? PlantName { get; set; }
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class WarehouseWriteRequest
{
    public string? Name { get; set; }
    public string? Code { get; set; }
    public int? Plant { get; set; }
    public bool? IsActive { get; set; }
}

// ---- Assets ----
public class AssetCategoryDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int AssetCount { get; set; }
}

public class AssetCategoryWriteRequest
{
    public string? Name { get; set; }
    public string? Description { get; set; }
}

public class AssetDto
{
    public int Id { get; set; }
    public string AssetId { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int? Category { get; set; }
    public string? CategoryName { get; set; }
    public string SerialNumber { get; set; } = string.Empty;
    public int Warehouse { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public int? Plant { get; set; }
    public string? PlantName { get; set; }
    public string LocationDetail { get; set; } = string.Empty;
    public DateOnly? PurchaseDate { get; set; }
    public string Condition { get; set; } = string.Empty;
    public string ConditionDisplay { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string StatusDisplay { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? Photo { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

// ---- Inventory ----
public class InventoryItemDto
{
    public int Id { get; set; }
    public string Sku { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public int Warehouse { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public int? Plant { get; set; }
    public string? PlantName { get; set; }
    public int Quantity { get; set; }
    public bool StockRuleEnabled { get; set; }
    public int MinStock { get; set; }
    public int NormalStock { get; set; }
    public int MaxStock { get; set; }
    public int ReorderLevel { get; set; }
    public int ReorderQuantity { get; set; }
    public string StockStatus { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public DateTime UpdatedAt { get; set; }
}

public class InventoryItemWriteRequest
{
    public string? Name { get; set; }
    public string? Category { get; set; }
    public string? Unit { get; set; }
    public int? Warehouse { get; set; }
    public int? Quantity { get; set; }
    public bool? StockRuleEnabled { get; set; }
    public int? MinStock { get; set; }
    public int? NormalStock { get; set; }
    public int? MaxStock { get; set; }
    public int? ReorderLevel { get; set; }
    public int? ReorderQuantity { get; set; }
    public string? Description { get; set; }
}

public class StockMovementDto
{
    public int Id { get; set; }
    public int Item { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public string ItemSku { get; set; } = string.Empty;
    public string MovementType { get; set; } = string.Empty;
    public string MovementDisplay { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public int Change { get; set; }
    public int BalanceAfter { get; set; }
    public string Reference { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public string? CreatedByName { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class StockMovementCreateRequest
{
    public int Item { get; set; }
    public string MovementType { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public string? Reference { get; set; }
    public string? Notes { get; set; }
}

// ---- Maintenance ----
public class MaintenancePlanDto
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string MachineNumber { get; set; } = string.Empty;
    public string MachineName { get; set; } = string.Empty;
    public string Factory { get; set; } = string.Empty;
    public string ExecutionStatus { get; set; } = "scheduled";
    public string ExecutionStatusDisplay { get; set; } = "Scheduled";
    public string PlanType { get; set; } = string.Empty;
    public string PlanTypeDisplay { get; set; } = string.Empty;
    public int? Asset { get; set; }
    public string? AssetName { get; set; }
    public string? AssetCode { get; set; }
    public int Warehouse { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public string Frequency { get; set; } = string.Empty;
    public string FrequencyDisplay { get; set; } = string.Empty;
    public DateOnly NextDate { get; set; }
    public DateOnly? LastDate { get; set; }
    public string Priority { get; set; } = string.Empty;
    public int? AssignedTo { get; set; }
    public string? AssignedToName { get; set; }
    public int ReminderDays { get; set; }
    public DateTime? ScheduledAt { get; set; }
    public string Description { get; set; } = string.Empty;
    public List<MaintenancePlanMaterialDto> Materials { get; set; } = [];
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? DaysLeft { get; set; }
}

public class MaintenancePlanWriteRequest
{
    public string? Title { get; set; }
    public string? MachineNumber { get; set; }
    public string? MachineName { get; set; }
    public string? Factory { get; set; }
    public string? ExecutionStatus { get; set; }
    public string? PlanType { get; set; }
    public int? Asset { get; set; }
    public int? Warehouse { get; set; }
    public string? Frequency { get; set; }
    public DateOnly? NextDate { get; set; }
    public string? Priority { get; set; }
    public int? AssignedTo { get; set; }
    public int? ReminderDays { get; set; }
    public DateTime? ScheduledAt { get; set; }
    public string? Description { get; set; }
    public bool? IsActive { get; set; }
    public List<MaintenancePlanMaterialRequest>? Materials { get; set; }
}

public class MaintenancePlanMaterialDto
{
    public int Id { get; set; }
    public int InventoryItem { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public string ItemSku { get; set; } = string.Empty;
    public string Unit { get; set; } = "pcs";
    public int AvailableQuantity { get; set; }
    public int QuantityRequired { get; set; }
    public int AllocatedQuantity { get; set; }
    public int ReceivedQuantity { get; set; }
    public int ShortageQuantity { get; set; }
    public string MaterialStatus { get; set; } = "pending_allocation";
    public int? PurchaseRequest { get; set; }
    public string? PurchaseRequestNumber { get; set; }
    public string? PurchaseRequestStatus { get; set; }
    public string? PurchaseOrderNumber { get; set; }
}

public class MaintenancePlanMaterialRequest
{
    public int InventoryItem { get; set; }
    public int QuantityRequired { get; set; }
}

public class MaintenanceStatusRequest
{
    public string Status { get; set; } = "scheduled";
}

public class MaintenancePrRequestRequest
{
    public string? Reason { get; set; }
}

public class MaintenanceHistoryDto
{
    public int Id { get; set; }
    public int Asset { get; set; }
    public string AssetName { get; set; } = string.Empty;
    public string AssetCode { get; set; } = string.Empty;
    public int? Plan { get; set; }
    public int? WorkOrder { get; set; }
    public string? WoNumber { get; set; }
    public string MaintenanceType { get; set; } = string.Empty;
    public int? PerformedBy { get; set; }
    public string? PerformedByName { get; set; }
    public DateOnly PerformedAt { get; set; }
    public string Notes { get; set; } = string.Empty;
}

public class MaintenanceHistoryCreateRequest
{
    public int Asset { get; set; }
    public int? Plan { get; set; }
    public int? WorkOrder { get; set; }
    public string? MaintenanceType { get; set; }
    public int? PerformedBy { get; set; }
    public DateOnly? PerformedAt { get; set; }
    public string? Notes { get; set; }
}

// ---- Pre-orders ----
public class PreOrderAttachmentDto
{
    public int Id { get; set; }
    public string File { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? UploadedByName { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class PreOrderLogDto
{
    public int Id { get; set; }
    public string Action { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public string? UserName { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class PreOrderDto
{
    public int Id { get; set; }
    public string WoNumber { get; set; } = string.Empty;
    public string PoNumber { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int? Asset { get; set; }
    public string? AssetName { get; set; }
    public string? AssetCode { get; set; }
    public int? InventoryItem { get; set; }
    public string? InventoryItemName { get; set; }
    public string? InventoryItemSku { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public string ProductSku { get; set; } = string.Empty;
    public string SupplierEmail { get; set; } = string.Empty;
    public int Quantity { get; set; }
    public DateOnly OrderDate { get; set; }
    public bool IsUrgent { get; set; }
    public int SupplierProcessingDays { get; set; }
    public int ShippingDays { get; set; }
    public int InboundDays { get; set; }
    public int LeadTimeDays { get; set; }
    public DateOnly ExpectedArrivalDate { get; set; }
    public DateTime? SupplierEmailSentAt { get; set; }
    public int Warehouse { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public int? Plant { get; set; }
    public string? PlantName { get; set; }
    public string WoType { get; set; } = string.Empty;
    public string Priority { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateOnly DueDate { get; set; }
    public int? AssignedTo { get; set; }
    public string? AssignedToName { get; set; }
    public string? CreatedByName { get; set; }
    public string Notes { get; set; } = string.Empty;
    public DateTime? CompletedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<PreOrderAttachmentDto> Attachments { get; set; } = [];
}

public class PreOrderWriteRequest
{
    public string? Title { get; set; }
    public string? Description { get; set; }
    public int? Asset { get; set; }
    public int? InventoryItem { get; set; }
    public int? Quantity { get; set; }
    public string? SupplierEmail { get; set; }
    public DateOnly? OrderDate { get; set; }
    public bool? IsUrgent { get; set; }
    public int? SupplierProcessingDays { get; set; }
    public int? ShippingDays { get; set; }
    public int? InboundDays { get; set; }
    public int? Warehouse { get; set; }
    public string? WoType { get; set; }
    public string? Priority { get; set; }
    public string? Status { get; set; }
    public DateOnly? DueDate { get; set; }
    public int? AssignedTo { get; set; }
    public string? Notes { get; set; }
}

// ---- Stock request and purchasing workflow ----
public class StockRequestCreateRequest
{
    public int Item { get; set; }
    public int Quantity { get; set; }
    public List<StockRequestItemCreateRequest>? Items { get; set; }
    public string? DepartmentOrLocation { get; set; }
    public string? Reason { get; set; }
    public string? Notes { get; set; }
}

public class StockRequestItemCreateRequest
{
    public int Item { get; set; }
    public int Quantity { get; set; }
}

public class StockRequestDto
{
    public int Id { get; set; }
    public string RequestNumber { get; set; } = string.Empty;
    public int Requester { get; set; }
    public string RequesterName { get; set; } = string.Empty;
    public int Warehouse { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public string DepartmentOrLocation { get; set; } = string.Empty;
    public int? Item { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public string ItemSku { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public int RequestedQuantity { get; set; }
    public int HandedOverQuantity { get; set; }
    public int ReadyQuantity { get; set; }
    public int? AvailableQuantity { get; set; }
    public int? ShortageQuantity { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int? ProcessedBy { get; set; }
    public string? ProcessedByName { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? CheckedAt { get; set; }
    public DateTime? ReadyAt { get; set; }
    public DateTime? CompletedAt { get; set; }
    public List<StockRequestItemDto> Items { get; set; } = [];
    public List<StockRequestLogDto> Logs { get; set; } = [];
}

public class StockRequestItemDto
{
    public int Id { get; set; }
    public int? Item { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public string ItemSku { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public int RequestedQuantity { get; set; }
    public int HandedOverQuantity { get; set; }
    public int ReadyQuantity { get; set; }
    public int? AvailableQuantity { get; set; }
    public int? ShortageQuantity { get; set; }
    public string Status { get; set; } = string.Empty;
    public DateTime? CheckedAt { get; set; }
    public DateTime? ReadyAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}

public class StockRequestLogDto
{
    public int Id { get; set; }
    public string Action { get; set; } = string.Empty;
    public string FromStatus { get; set; } = string.Empty;
    public string ToStatus { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public string? UserName { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class PurchaseRequestCreateRequest
{
    public string? SupplierName { get; set; }
    public string? SupplierEmail { get; set; }
    public decimal? EstimatedPrice { get; set; }
    public string? Reason { get; set; }
    public string? Notes { get; set; }
}

public class PurchaseRequestReorderCreateRequest
{
    public string? SupplierName { get; set; }
    public string? SupplierEmail { get; set; }
    public string? Reason { get; set; }
    public string? Notes { get; set; }
    public List<PurchaseRequestReorderItemCreateRequest> Items { get; set; } = [];
}

public class PurchaseRequestReorderItemCreateRequest
{
    public int Item { get; set; }
    public int RequestedQuantity { get; set; }
    public decimal? EstimatedUnitPrice { get; set; }
}

public class PurchaseDecisionRequest
{
    public string? Reason { get; set; }
}

public class PurchaseRequestDto
{
    public int Id { get; set; }
    public string RequestNumber { get; set; } = string.Empty;
    public int? StockRequest { get; set; }
    public int? StockRequestItem { get; set; }
    public string StockRequestNumber { get; set; } = string.Empty;
    public string RequestType { get; set; } = "spb_based";
    public int RequestedBy { get; set; }
    public string RequestedByName { get; set; } = string.Empty;
    public int Warehouse { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public int? Item { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public string ItemSku { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public int RequestedQuantity { get; set; }
    public int AvailableQuantity { get; set; }
    public int ShortageQuantity { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public string SupplierEmail { get; set; } = string.Empty;
    public decimal? EstimatedPrice { get; set; }
    public int ItemCount { get; set; }
    public decimal? TotalEstimatedAmount { get; set; }
    public DateTime RequestDate { get; set; }
    public string Reason { get; set; } = string.Empty;
    public string Notes { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public int? Approver { get; set; }
    public string? ApproverName { get; set; }
    public string DecisionReason { get; set; } = string.Empty;
    public string EmailStatus { get; set; } = string.Empty;
    public string EmailError { get; set; } = string.Empty;
    public string ApprovedByName { get; set; } = string.Empty;
    public string ApprovalStatus { get; set; } = string.Empty;
    public bool PurchaseOrderDocumentAvailable { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime? RejectedAt { get; set; }
    public DateTime? EmailSentAt { get; set; }
    public DateTime? ReceivedAt { get; set; }
    public List<PurchaseApprovalDto> Approvals { get; set; } = [];
    public List<PurchaseRequestLineDto> Items { get; set; } = [];
    public List<PurchaseRequestLogDto> Logs { get; set; } = [];
    public List<SupplierEmailLogDto> EmailLogs { get; set; } = [];
}

public class PurchaseRequestLineDto
{
    public int Id { get; set; }
    public int? Item { get; set; }
    public string ItemName { get; set; } = string.Empty;
    public string ItemSku { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Unit { get; set; } = string.Empty;
    public int CurrentStock { get; set; }
    public int MinStock { get; set; }
    public int NormalStock { get; set; }
    public int MaxStock { get; set; }
    public int ReorderLevel { get; set; }
    public int ReorderQuantity { get; set; }
    public int RequestedQuantity { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public string SupplierEmail { get; set; } = string.Empty;
    public decimal? EstimatedUnitPrice { get; set; }
}

public class ReorderCandidateDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Sku { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public int CurrentStock { get; set; }
    public int MinStock { get; set; }
    public int NormalStock { get; set; }
    public int MaxStock { get; set; }
    public int ReorderLevel { get; set; }
    public int ReorderQuantity { get; set; }
    public int RecommendedQuantity { get; set; }
    public string Unit { get; set; } = string.Empty;
}

public class StockRuleBulkUpdateRequest
{
    public List<StockRuleBulkUpdateEntry> Rules { get; set; } = [];
    public int? Warehouse { get; set; }
}

public class StockRuleBulkUpdateEntry
{
    public int Item { get; set; }
    public bool Enabled { get; set; } = true;
    public int MinStock { get; set; }
    public int NormalStock { get; set; }
    public int MaxStock { get; set; }
    public int ReorderLevel { get; set; }
    public int ReorderQuantity { get; set; }
}

public class CategoryStockRuleUpdateRequest
{
    public string? Category { get; set; }
    public List<string> Categories { get; set; } = [];
    public int MinStock { get; set; }
    public int NormalStock { get; set; }
    public int MaxStock { get; set; }
    public int ReorderLevel { get; set; }
    public int ReorderQuantity { get; set; }
}

public class CategoryStockRulePreviewRequest
{
    public List<string> Categories { get; set; } = [];
}

public class CategoryStockRuleDto
{
    public string Category { get; set; } = string.Empty;
    public int ItemCount { get; set; }
    public int? MinStock { get; set; }
    public int? NormalStock { get; set; }
    public int? MaxStock { get; set; }
    public int? ReorderLevel { get; set; }
    public int? ReorderQuantity { get; set; }
}

public class PurchaseOrderDocumentVerificationDto
{
    public string DocumentType { get; set; } = "Purchase Order";
    public string RequestNumber { get; set; } = string.Empty;
    public string SupplierName { get; set; } = string.Empty;
    public string ApprovedBy { get; set; } = string.Empty;
    public DateTime? ApprovalDate { get; set; }
    public string ApprovalStatus { get; set; } = string.Empty;
    public string DocumentIntegrityStatus { get; set; } = string.Empty;
    public bool DocumentIntegrityVerified { get; set; }
    public string? DocumentSha256 { get; set; }
    public string? SuppliedDocumentStatus { get; set; }
}

public class PurchaseApprovalDto
{
    public int Id { get; set; }
    public string Decision { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string? ApproverName { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class PurchaseRequestLogDto
{
    public int Id { get; set; }
    public string Action { get; set; } = string.Empty;
    public string FromStatus { get; set; } = string.Empty;
    public string ToStatus { get; set; } = string.Empty;
    public string Detail { get; set; } = string.Empty;
    public string? UserName { get; set; }
    public DateTime CreatedAt { get; set; }
}

public class SupplierEmailLogDto
{
    public int Id { get; set; }
    public string Recipient { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
    public DateTime AttemptedAt { get; set; }
    public DateTime? SentAt { get; set; }
}
