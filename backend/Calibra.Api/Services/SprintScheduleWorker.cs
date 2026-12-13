namespace Calibra.Api.Services;

public sealed class SprintScheduleWorker(IServiceScopeFactory scopes, ILogger<SprintScheduleWorker> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(5));
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<SprintService>().AdvanceScheduleAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                logger.LogError(ex, "Nu s-au putut actualiza stările sprinturilor.");
            }
        } while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
