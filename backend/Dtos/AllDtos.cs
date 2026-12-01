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
    public DateTime CreatedAt { get; set; }
    public int? Warehouse { get; set; }
}

// ---- Warehouses ----
public class ZoneDto
{
    public int Id { get; set; }
    public int Warehouse { get; set; }
    public string WarehouseName { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

public class ZoneWriteRequest
{
    public int? Warehouse { get; set; }
    public string? Name { get; set; }
    public string? Code { get; set; }
    public string? Description { get; set; }
}

public class WarehouseDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public List<ZoneDto> Zones { get; set; } = [];
    public DateTime CreatedAt { get; set; }
}

public class WarehouseWriteRequest
{
    public string? Name { get; set; }
    public string? Code { get; set; }
    public string? Address { get; set; }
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
    public int? Zone { get; set; }
    public string? ZoneName { get; set; }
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
    public int? Zone { get; set; }
    public string? ZoneName { get; set; }
    public int Quantity { get; set; }
    public int MinStock { get; set; }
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
    public int? Zone { get; set; }
    public int? Quantity { get; set; }
    public int? MinStock { get; set; }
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
    public string Description { get; set; } = string.Empty;
    public bool IsActive { get; set; }
    public DateTime CreatedAt { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? DaysLeft { get; set; }
}

public class MaintenancePlanWriteRequest
{
    public string? Title { get; set; }
    public string? PlanType { get; set; }
    public int? Asset { get; set; }
    public int? Warehouse { get; set; }
    public string? Frequency { get; set; }
    public DateOnly? NextDate { get; set; }
    public string? Priority { get; set; }
    public int? AssignedTo { get; set; }
    public int? ReminderDays { get; set; }
    public string? Description { get; set; }
    public bool? IsActive { get; set; }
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
    public int? Zone { get; set; }
    public string? ZoneName { get; set; }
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
    public int? Zone { get; set; }
    public string? WoType { get; set; }
    public string? Priority { get; set; }
    public string? Status { get; set; }
    public DateOnly? DueDate { get; set; }
    public int? AssignedTo { get; set; }
    public string? Notes { get; set; }
}
