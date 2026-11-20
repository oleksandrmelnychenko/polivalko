using PoliValko.Worker.Composition;
using PoliValko.Infrastructure.Security.DataProtection;

var builder = Host.CreateApplicationBuilder(args);
builder.Services.AddProtectedKeyRing(builder.Configuration, builder.Environment);
builder.Services.AddPoliValkoWorker(builder.Configuration);
if (Uri.TryCreate(builder.Configuration["STOREFRONT_SERVICE_URL"], UriKind.Absolute, out var storefront))
{
    builder.Services.AddHttpClient("storefront", client =>
    {
        client.BaseAddress = storefront;
        client.Timeout = TimeSpan.FromSeconds(25);
    })
        .RemoveAllLoggers()
        .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
    builder.Services.AddHostedService<StorefrontWarmup>();
}
if (Uri.TryCreate(builder.Configuration["BUSINESS_ANALYTICS_URL"], UriKind.Absolute, out var analytics))
{
    builder.Services.AddHttpClient("business-analytics", client =>
    {
        client.BaseAddress = analytics;
        client.Timeout = TimeSpan.FromSeconds(120);
    }).RemoveAllLoggers().ConfigurePrimaryHttpMessageHandler(() =>
        new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false });
    builder.Services.AddHostedService<AnnualInvoiceCheck>();
}
await builder.Build().RunAsync();
