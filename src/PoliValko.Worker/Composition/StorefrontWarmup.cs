namespace PoliValko.Worker.Composition;

public sealed class StorefrontWarmup(IHttpClientFactory clients, ILogger<StorefrontWarmup> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var needsRender = true;
        var unavailable = false;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var client = clients.CreateClient("storefront");
                // Render once on rollout or recovery. The liveness route skips the database and CDN.
                using var response = await client.GetAsync(needsRender ? "" : "health/live", stoppingToken);
                response.EnsureSuccessStatusCode();
                if (needsRender)
                    logger.LogInformation("Storefront responded to warmup");
                needsRender = false;
                unavailable = false;
            }
            catch (Exception error) when (!stoppingToken.IsCancellationRequested &&
                                         error is HttpRequestException or OperationCanceledException)
            {
                if (!unavailable)
                    logger.LogWarning("Storefront warmup failed ({FailureType}); retrying", error.GetType().Name);
                unavailable = true;
                needsRender = true;
            }

            await Task.Delay(TimeSpan.FromSeconds(20), stoppingToken);
        }
    }
}
