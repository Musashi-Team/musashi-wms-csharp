using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MusashiWms.Api.Common;
using MusashiWms.Api.Data;

namespace MusashiWms.Api.Controllers;

[ApiController]
[Route("api/notifications")]
[RolePermission(Roles.SuperAdmin, Roles.WarehouseAdmin, Roles.WarehouseStaff)]
public class NotificationsController : ControllerBase
{
    private readonly WmsDbContext _db;

    public NotificationsController(WmsDbContext db) => _db = db;

    private IQueryable<Models.Notification> BaseQuery(int? warehouse)
    {
        var userId = ControllerHelper.GetUserId(User);
        var q = _db.Notifications.Where(n => !n.IsDeleted && (n.UserId == userId || n.UserId == null));
        if (warehouse.HasValue)
            q = q.Where(n => n.WarehouseId == warehouse.Value || n.WarehouseId == null);
        return q;
    }

    [HttpGet]
    public async Task<IActionResult> List(
        [FromQuery(Name = "is_read")] bool? isRead,
        [FromQuery] string? level,
        [FromQuery] int? warehouse)
    {
        var q = BaseQuery(warehouse);
        if (isRead.HasValue) q = q.Where(n => n.IsRead == isRead.Value);
        if (!string.IsNullOrWhiteSpace(level)) q = q.Where(n => n.Level == level);

        var projected = q.OrderByDescending(n => n.CreatedAt).Select(n => DtoMapper.ToDto(n));
        return Ok(await PaginationHelper.PaginateAsync(projected, Request));
    }

    [HttpGet("{id:int}")]
    public async Task<IActionResult> Retrieve(int id)
    {
        var n = await BaseQuery(null).FirstOrDefaultAsync(x => x.Id == id);
        return n is null ? NotFound() : Ok(DtoMapper.ToDto(n));
    }

    [HttpPost("{id:int}/read")]
    public async Task<IActionResult> MarkRead(int id)
    {
        var n = await BaseQuery(null).FirstOrDefaultAsync(x => x.Id == id);
        if (n is null) return NotFound();
        n.IsRead = true;
        await _db.SaveChangesAsync();
        return Ok(DtoMapper.ToDto(n));
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> MarkAllRead([FromQuery] int? warehouse)
    {
        var unread = await BaseQuery(warehouse).Where(n => !n.IsRead).ToListAsync();
        foreach (var n in unread) n.IsRead = true;
        await _db.SaveChangesAsync();
        return Ok(new { detail = "ok" });
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id)
    {
        var userId = ControllerHelper.GetUserId(User);
        var notification = await _db.Notifications
            .FirstOrDefaultAsync(n => n.Id == id && !n.IsDeleted
                && (n.UserId == userId || n.UserId == null));
        if (notification is null) return NotFound();
        notification.IsDeleted = true;
        notification.IsDismissed = true;
        await _db.SaveChangesAsync();
        return NoContent();
    }

    [HttpDelete("clear-all")]
    public async Task<IActionResult> ClearAll()
    {
        var userId = ControllerHelper.GetUserId(User);
        var ownedNotifications = _db.Notifications.Where(n => !n.IsDeleted
            && (n.UserId == userId || n.UserId == null));
        var unreadDeletedCount = await ownedNotifications.CountAsync(n => !n.IsRead);
        var notifications = await ownedNotifications.ToListAsync();
        foreach (var notification in notifications)
        {
            notification.IsDeleted = true;
            notification.IsDismissed = true;
        }
        await _db.SaveChangesAsync();
        var deletedCount = notifications.Count;
        return Ok(new { deleted_count = deletedCount, unread_deleted_count = unreadDeletedCount });
    }
}
