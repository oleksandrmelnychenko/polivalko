using System.Net.Http.Json;

namespace PoliValko.Worker.Composition;

public sealed class AnnualInvoiceCheck(IHttpClientFactory clients, ILogger<AnnualInvoiceCheck> logger) : BackgroundService
{
    private sealed record Check(int Year, string Status);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var client = clients.CreateClient("business-analytics");
        for (int attempt = 0; attempt < 3; attempt++)
        {
            try
            {
                var check = await client.GetFromJsonAsync<Check>("checks/last-closed-year", stoppingToken);
                if (check?.Status is "matched" or "differences" or "empty")
                {
                    logger.LogInformation("Annual invoice check for {Year}: {Status}", check.Year, check.Status);
                    return;
                }
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested &&
                                         error is HttpRequestException or OperationCanceledException or System.Text.Json.JsonException)
            {
                logger.LogWarning("Annual invoice check unavailable ({FailureType})", error.GetType().Name);
            }
            if (attempt < 2) await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken);
        }
    }
}
