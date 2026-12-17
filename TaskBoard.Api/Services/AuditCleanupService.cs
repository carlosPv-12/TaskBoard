using Microsoft.EntityFrameworkCore;
using TaskBoard.Api.Data;

namespace TaskBoard.Api.Services;

/// <summary>El registro de uso se conserva 90 días.</summary>
public class AuditCleanupService(IServiceScopeFactory scopes, ILogger<AuditCleanupService> logger) : BackgroundService
{
    public const int RetentionDays = 90;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromDays(1));
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                var limit = DateTime.UtcNow.AddDays(-RetentionDays);
                await context.ApiAuditLogs.Where(a => a.At < limit).ExecuteDeleteAsync(stoppingToken);
                await context.SecurityEvents.Where(e => e.At < limit).ExecuteDeleteAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "No se pudo limpiar el registro de uso");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
