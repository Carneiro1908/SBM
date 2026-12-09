namespace SBM.BprApi.Services;

/// <summary>Permanently removes businesses after their 30-day recovery window.</summary>
public sealed class ScheduledBusinessDeletionService(
    IServiceScopeFactory scopeFactory,
    ILogger<ScheduledBusinessDeletionService> logger) : BackgroundService
{
    private static readonly TimeSpan SweepInterval = TimeSpan.FromHours(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var bakeryService = scope.ServiceProvider.GetRequiredService<IBakeryService>();
                var deletedCount = await bakeryService.DeleteScheduledBusinessesAsync(stoppingToken);
                if (deletedCount > 0)
                    logger.LogInformation("Permanently deleted {BusinessCount} businesses after their 30-day recovery window", deletedCount);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Could not complete scheduled business deletions");
            }

            await Task.Delay(SweepInterval, stoppingToken);
        }
    }
}
