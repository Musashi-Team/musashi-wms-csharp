using System.Text.Json;
using MusashiWms.Api.Dtos;
using MusashiWms.Api.Models;

namespace MusashiWms.Api.Common;

public static class DtoMapper
{
    public static UserDto ToDto(User u) => new()
    {
        Id = u.Id,
        Username = u.Username,
        Email = u.Email,
        FirstName = u.FirstName,
        LastName = u.LastName,
        FullName = u.DisplayName,
        Role = u.Role,
        RoleDisplay = User.GetRoleDisplay(u.Role),
        Phone = u.Phone,
        Warehouse = u.WarehouseId,
        WarehouseName = u.Warehouse?.Name,
        IsActive = u.IsActive,
        DateJoined = u.DateJoined
    };

    public static NotificationDto ToDto(Notification n) => new()
    {
        Id = n.Id,
        Title = n.Title,
        Message = n.Message,
        Level = n.Level,
        IsRead = n.IsRead,
        CanDelete = n.UserId.HasValue,
        CreatedAt = n.CreatedAt,
        Warehouse = n.WarehouseId,
        RelatedEntityType = n.RelatedEntityType,
        RelatedEntityId = n.RelatedEntityId,
        TargetUrl = n.TargetUrl
    };

    public static ZoneDto ToDto(WarehouseZone z) => new()
    {
        Id = z.Id,
        Warehouse = z.WarehouseId,
        WarehouseName = z.Warehouse?.Name ?? string.Empty,
        Name = z.Name,
        Code = z.Code,
        Description = z.Description
    };

    public static WarehouseDto ToDto(Warehouse w) => new()
    {
        Id = w.Id,
        Name = w.Name,
        Code = w.Code,
        Address = w.Address,
        IsActive = w.IsActive,
        Zones = w.Zones.OrderBy(z => z.Name).Select(z => new ZoneDto
        {
            Id = z.Id,
            Warehouse = z.WarehouseId,
            WarehouseName = w.Name,
            Name = z.Name,
            Code = z.Code,
            Description = z.Description
        }).ToList(),
        CreatedAt = w.CreatedAt
    };

    public static AssetDto ToDto(Asset a, HttpRequest req) => new()
    {
        Id = a.Id,
        AssetId = a.AssetId,
        Name = a.Name,
        Category = a.CategoryId,
        CategoryName = a.Category?.Name,
        SerialNumber = a.SerialNumber,
        Warehouse = a.WarehouseId,
        WarehouseName = a.Warehouse?.Name ?? string.Empty,
        Zone = a.ZoneId,
        ZoneName = a.Zone?.Name,
        LocationDetail = a.LocationDetail,
        PurchaseDate = a.PurchaseDate,
        Condition = a.Condition,
        ConditionDisplay = Asset.GetConditionDisplay(a.Condition),
        Status = a.Status,
        StatusDisplay = Asset.GetStatusDisplay(a.Status),
        Description = a.Description,
        Photo = string.IsNullOrEmpty(a.Photo) ? null : $"{req.Scheme}://{req.Host}/media/{a.Photo.TrimStart('/')}",
        CreatedAt = a.CreatedAt,
        UpdatedAt = a.UpdatedAt
    };

    public static Dictionary<string, object?> ToDynamicAssetDict(Asset a, HttpRequest req)
    {
        var dict = new Dictionary<string, object?>(StringComparer.Ordinal);

        if (!string.IsNullOrWhiteSpace(a.RawJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(a.RawJson);
                if (doc.RootElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (var prop in doc.RootElement.EnumerateObject())
                    {
                        dict[prop.Name] = prop.Value.ValueKind switch
                        {
                            JsonValueKind.String => prop.Value.GetString(),
                            JsonValueKind.Number => prop.Value.TryGetInt64(out var l) ? l : prop.Value.GetDouble(),
                            JsonValueKind.True => true,
                            JsonValueKind.False => false,
                            JsonValueKind.Null => null,
                            _ => prop.Value.GetRawText()
                        };
                    }
                    // Gunakan data kanonik aplikasi agar dropdown dan aksi tetap konsisten
                    // meskipun RawJson eksternal tidak memiliki field aset bawaan.
                    dict["id"] = a.Id;
                    dict["asset_id"] = a.AssetId;
                    dict["name"] = a.Name;
                    dict["warehouse"] = a.WarehouseId;
                    dict["warehouse_name"] = a.Warehouse?.Name ?? string.Empty;
                    dict["zone"] = a.ZoneId;
                    dict["zone_name"] = a.Zone?.Name;
                    return dict;
                }
            }
            catch
            {
                // Fallback ke DTO standar bila RawJson gagal di-parse
            }
        }

        var dto = ToDto(a, req);
        dict["id"] = dto.Id;
        dict["asset_id"] = dto.AssetId;
        dict["name"] = dto.Name;
        dict["category"] = dto.Category;
        dict["category_name"] = dto.CategoryName;
        dict["serial_number"] = dto.SerialNumber;
        dict["warehouse"] = dto.Warehouse;
        dict["warehouse_name"] = dto.WarehouseName;
        dict["zone"] = dto.Zone;
        dict["zone_name"] = dto.ZoneName;
        dict["location_detail"] = dto.LocationDetail;
        dict["purchase_date"] = dto.PurchaseDate;
        dict["condition"] = dto.Condition;
        dict["condition_display"] = dto.ConditionDisplay;
        dict["status"] = dto.Status;
        dict["status_display"] = dto.StatusDisplay;
        dict["description"] = dto.Description;
        dict["photo"] = dto.Photo;
        dict["created_at"] = dto.CreatedAt;
        dict["updated_at"] = dto.UpdatedAt;
        return dict;
    }

    public static InventoryItemDto ToDto(InventoryItem i) => new()
    {
        Id = i.Id,
        Sku = i.Sku,
        Name = i.Name,
        Category = i.Category,
        Unit = i.Unit,
        Warehouse = i.WarehouseId,
        WarehouseName = i.Warehouse?.Name ?? string.Empty,
        Zone = i.ZoneId,
        ZoneName = i.Zone?.Name,
        Quantity = i.Quantity,
        StockRuleEnabled = i.StockRuleEnabled,
        MinStock = i.MinStock,
        NormalStock = i.NormalStock,
        MaxStock = i.MaxStock,
        ReorderLevel = i.ReorderLevel,
        ReorderQuantity = i.ReorderQuantity,
        StockStatus = i.StockStatus,
        Description = i.Description,
        UpdatedAt = i.UpdatedAt
    };

    public static StockMovementDto ToDto(StockMovement m) => new()
    {
        Id = m.Id,
        Item = m.ItemId,
        ItemName = m.Item?.Name ?? string.Empty,
        ItemSku = m.Item?.Sku ?? string.Empty,
        MovementType = m.MovementType,
        MovementDisplay = StockMovement.GetMovementDisplay(m.MovementType),
        Quantity = m.Quantity,
        Change = m.Change,
        BalanceAfter = m.BalanceAfter,
        Reference = m.Reference,
        Notes = m.Notes,
        CreatedByName = m.CreatedBy?.DisplayName,
        CreatedAt = m.CreatedAt
    };

    public static MaintenancePlanDto ToDto(MaintenancePlan p, int? daysLeft = null) => new()
    {
        Id = p.Id,
        Title = p.Title,
        PlanType = p.PlanType,
        PlanTypeDisplay = MaintenancePlan.GetPlanTypeDisplay(p.PlanType),
        Asset = p.AssetId,
        AssetName = p.Asset?.Name,
        AssetCode = p.Asset?.AssetId,
        Warehouse = p.WarehouseId,
        WarehouseName = p.Warehouse?.Name ?? string.Empty,
        Frequency = p.Frequency,
        FrequencyDisplay = MaintenancePlan.GetFrequencyDisplay(p.Frequency),
        NextDate = p.NextDate,
        LastDate = p.LastDate,
        Priority = p.Priority,
        AssignedTo = p.AssignedToId,
        AssignedToName = p.AssignedTo?.DisplayName,
        ReminderDays = p.ReminderDays,
        Description = p.Description,
        IsActive = p.IsActive,
        CreatedAt = p.CreatedAt,
        DaysLeft = daysLeft
    };

    public static MaintenanceHistoryDto ToDto(MaintenanceHistory h) => new()
    {
        Id = h.Id,
        Asset = h.AssetId,
        AssetName = h.Asset?.Name ?? string.Empty,
        AssetCode = h.Asset?.AssetId ?? string.Empty,
        Plan = h.PlanId,
        WorkOrder = h.WorkOrderId,
        WoNumber = h.WorkOrder?.WoNumber,
        MaintenanceType = h.MaintenanceType,
        PerformedBy = h.PerformedById,
        PerformedByName = h.PerformedBy?.DisplayName,
        PerformedAt = h.PerformedAt,
        Notes = h.Notes
    };

    public static PreOrderAttachmentDto ToDto(WorkOrderAttachment a, HttpRequest req) => new()
    {
        Id = a.Id,
        File = $"{req.Scheme}://{req.Host}/media/{a.File.TrimStart('/')}",
        Description = a.Description,
        UploadedByName = a.UploadedBy?.DisplayName,
        CreatedAt = a.CreatedAt
    };

    public static PreOrderDto ToDto(WorkOrder w, HttpRequest req) => new()
    {
        Id = w.Id,
        WoNumber = w.WoNumber,
        PoNumber = w.PoNumber,
        Title = w.Title,
        Description = w.Description,
        Asset = w.AssetId,
        AssetName = w.Asset?.Name,
        AssetCode = w.Asset?.AssetId,
        InventoryItem = w.InventoryItemId,
        InventoryItemName = w.ProductName,
        InventoryItemSku = w.ProductSku,
        ProductName = w.ProductName,
        ProductSku = w.ProductSku,
        SupplierEmail = w.SupplierEmail,
        Quantity = w.QuantityRequested,
        OrderDate = w.OrderDate,
        IsUrgent = w.IsUrgent,
        SupplierProcessingDays = w.SupplierProcessingDays,
        ShippingDays = w.ShippingDays,
        InboundDays = w.InboundDays,
        LeadTimeDays = w.LeadTimeDays,
        ExpectedArrivalDate = w.ExpectedArrivalDate,
        SupplierEmailSentAt = w.SupplierEmailSentAt,
        Warehouse = w.WarehouseId,
        WarehouseName = w.Warehouse?.Name ?? string.Empty,
        Zone = w.ZoneId,
        ZoneName = w.Zone?.Name,
        WoType = w.WoType,
        Priority = w.Priority,
        Status = w.Status,
        DueDate = w.DueDate,
        AssignedTo = w.AssignedToId,
        AssignedToName = w.AssignedTo?.DisplayName,
        CreatedByName = w.CreatedBy?.DisplayName,
        Notes = w.Notes,
        CompletedAt = w.CompletedAt,
        CreatedAt = w.CreatedAt,
        Attachments = w.Attachments.OrderByDescending(a => a.CreatedAt).Select(a => ToDto(a, req)).ToList()
    };
}