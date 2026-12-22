using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using soft.square.net.WebApi.Contracts.Tenancy;
using ModularBlazor.Module.ERP.EInvoicing.UseCases;
using ModularBlazor.Module.ERP.EInvoicing.UseCases.Submissions;

namespace ModularBlazor.Module.ERP.EInvoicing.Infrastructure.Eta;

/// <summary>
/// The queue: every few seconds, for every active tenant, works the documents whose time has come (see <see cref="SubmissionProcessor"/>).
/// A tenant whose database is not ready yet, or that fails, is skipped this round; nothing here stops the others.
/// </summary>
public sealed class SubmissionWorker(IServiceProvider services, ITenantDirectory directory, IOptions<EInvoicingOptions> options, ILogger<SubmissionWorker> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(Math.Clamp(options.Value.PollSeconds, 5, 3600)));
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
                foreach (var tenant in directory.All.Where(t => t.IsActive))
                    await PassAsync(tenant, stoppingToken);
        }
        catch (OperationCanceledException) { }
    }

    /// <summary>One pass over one tenant's queue.</summary>
    public async Task PassAsync(TenantInfo tenant, CancellationToken ct)
    {
        try
        {
            await using var scope = services.CreateTenantScope(tenant);
            var summary = await scope.ServiceProvider.GetRequiredService<SubmissionProcessor>().RunAsync(null, Math.Clamp(options.Value.BatchSize, 1, 200), ct);
            if (summary.Sent + summary.Decided + summary.Rejected > 0)
                log.LogInformation("E-invoicing for tenant {Tenant}: {Sent} sent, {Decided} decided, {Rejected} rejected, {Waiting} waiting", tenant.Id, summary.Sent, summary.Decided, summary.Rejected, summary.Waiting);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogDebug(e, "E-invoicing pass for tenant {Tenant} failed", tenant.Id);
        }
    }
}
