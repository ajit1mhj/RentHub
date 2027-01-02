using RentHub.Application.Common;
using RentHub.Application.Interfaces;

namespace RentHub.Api.BackgroundServices;

public class OverdueRentalBackgroundService
    : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;

    private readonly ILogger<OverdueRentalBackgroundService>
        _logger;

    private static readonly TimeSpan CheckInterval =
        TimeSpan.FromMinutes(5);

    public OverdueRentalBackgroundService(
        IServiceScopeFactory scopeFactory,
        ILogger<OverdueRentalBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(
        CancellationToken stoppingToken)
    {
        _logger.LogInformation(
            "Overdue rental background service started.");

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                // Create new dependency injection scope

                await using var scope =
                    _scopeFactory.CreateAsyncScope();

                // Resolve scoped business service

                var alertService =
                    scope.ServiceProvider
                        .GetRequiredService<
                            IOverdueRentalAlertService>();

                // Current business date in Nepal

                var today = ReservationRules.Today();

                // Generate overdue alerts

                var count = await alertService.RunAsync(
                    today,
                    stoppingToken);

                _logger.LogInformation(
                   "Scheduled reminder scan completed. " +
                   "{Count} notifications created.",
                    count);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "An error occurred during the " +
                    "overdue rental scan.");
            }

            try
            {
                await Task.Delay(
                    CheckInterval,
                    stoppingToken);
            }
            catch (OperationCanceledException)
                when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }

        _logger.LogInformation(
            "Overdue rental background service stopped.");
    }
}