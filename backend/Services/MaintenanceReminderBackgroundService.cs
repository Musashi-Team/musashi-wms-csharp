using Microsoft.EntityFrameworkCore;
using MusashiWms.Api.Common;
using MusashiWms.Api.Data;
using MusashiWms.Api.Models;

namespace MusashiWms.Api.Services;

public class MaintenanceReminderBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<MaintenanceReminderBackgroundService> _logger;

    public MaintenanceReminderBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<MaintenanceReminderBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        do
        {
            await ProcessAsync(stoppingToken);
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    private async Task ProcessAsync(CancellationToken cancellationToken)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<WmsDbContext>();
            var now = TimeHelper.LocalNow();
            var today = DateOnly.FromDateTime(now);
            var plans = await db.MaintenancePlans
                .Where(p => p.IsActive
                    && p.ExecutionStatus != "completed"
                    && p.ExecutionStatus != "cancelled")
                .ToListAsync(cancellationToken);

            foreach (var plan in plans)
            {
                var scheduled = plan.ScheduledAt.HasValue
                    ? TimeHelper.ToLocal(plan.ScheduledAt.Value)
                    : plan.NextDate.ToDateTime(TimeOnly.MinValue);
                var reminderDate = DateOnly.FromDateTime(scheduled).AddDays(-plan.ReminderDays);

                if (today >= reminderDate && today <= DateOnly.FromDateTime(scheduled))
                    await AddOnceAsync(db, plan, "maintenance_reminder",
                        "Maintenance Reminder",
                        $"Mesin: {plan.MachineName}\nNo. Mesin: {plan.MachineNumber}\nFactory: {plan.Factory}\nJudul: {plan.Title}\nStatus: {(plan.Priority == "high" ? "Urgent" : "Tidak Urgent")}",
                        "info", cancellationToken);

                if (DateOnly.FromDateTime(scheduled) == today.AddDays(1))
                    await AddOnceAsync(db, plan, "maintenance_soon",
                        "Maintenance akan segera dilaksanakan",
                        $"{plan.Title} dijadwalkan besok pada {scheduled:dd MMM yyyy HH:mm}.",
                        "warning", cancellationToken);

                if (scheduled < now && plan.ExecutionStatus != "completed")
                    await AddOnceAsync(db, plan, "maintenance_overdue",
                        "Maintenance terlewat",
                        $"{plan.Title} telah melewati jadwal {scheduled:dd MMM yyyy HH:mm} dan belum selesai.",
                        "danger", cancellationToken);
            }
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Maintenance reminder processing failed.");
        }
    }

    private async Task AddOnceAsync(
        WmsDbContext db,
        MaintenancePlan plan,
        string eventType,
        string title,
        string message,
        string level,
        CancellationToken cancellationToken)
    {
        var key = $"{eventType}:{plan.Id}:{plan.ScheduledAt?.Ticks ?? plan.NextDate.DayNumber}";
        if (await db.Notifications.AnyAsync(n => n.DedupKey == key && !n.IsDeleted, cancellationToken))
            return;
        db.Notifications.Add(new Notification
        {
            WarehouseId = plan.WarehouseId,
            Title = title,
            Message = message,
            Level = level,
            RelatedEntityType = "maintenance_plan",
            RelatedEntityId = plan.Id,
            TargetUrl = "/maintenance",
            DedupKey = key,
            CreatedAt = DateTime.UtcNow
        });
    }
}
