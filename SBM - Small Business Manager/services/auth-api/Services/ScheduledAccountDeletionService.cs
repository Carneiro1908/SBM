using Microsoft.EntityFrameworkCore;
using SBM.AuthApi.Data;

namespace SBM.AuthApi.Services;

/// <summary>Completes account deletion after the recovery window without deleting company data.</summary>
public sealed class ScheduledAccountDeletionService(
    IServiceScopeFactory scopeFactory,
    ILogger<ScheduledAccountDeletionService> logger) : BackgroundService
{
    private static readonly TimeSpan SweepInterval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<AuthDbContext>();
                var dueUsers = await db.Users
                    .Where(user => user.DeletionScheduledAt <= DateTime.UtcNow)
                    .ExecuteDeleteAsync(stoppingToken);
                if (dueUsers > 0)
                    logger.LogInformation("Completed scheduled deletion for {UserCount} accounts; company data was preserved", dueUsers);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Could not complete scheduled account deletions");
            }

            await Task.Delay(SweepInterval, stoppingToken);
        }
    }
}
