using Microsoft.EntityFrameworkCore;
using TEAMLY.Web.Data;

namespace TEAMLY.Web.Services;

public sealed class RequestExpiryWorker(IServiceScopeFactory scopeFactory, ILogger<RequestExpiryWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var workflow = scope.ServiceProvider.GetRequiredService<ProjectWorkflowService>();
                var count = await workflow.ExpireDueRequestsAsync(stoppingToken);
                if (count > 0) logger.LogInformation("Expired {Count} provider requests past their 48-hour response window.", count);
                await ProviderPlans.ProcessRenewals(scope.ServiceProvider.GetRequiredService<TeamlyDbContext>(), stoppingToken);
                await ClientTeam.RemoveOldGuests(scope.ServiceProvider.GetRequiredService<TeamlyDbContext>(), stoppingToken);
                await scope.ServiceProvider.GetRequiredService<WorkflowNotices>().Process(stoppingToken);
                await timer.WaitForNextTickAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception exception)
            {
                logger.LogError(exception, "Request expiration processing failed.");
                try { await timer.WaitForNextTickAsync(stoppingToken); }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            }
        }
    }
}
