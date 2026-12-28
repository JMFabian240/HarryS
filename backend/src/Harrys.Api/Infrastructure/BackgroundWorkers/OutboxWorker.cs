using Harrys.Api.Common.Email;
using Harrys.Api.Modules.Notifications.Services;
using Microsoft.Extensions.Options;

namespace Harrys.Api.Infrastructure.BackgroundWorkers;

public sealed partial class OutboxWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<SmtpOptions> smtpOptions,
    TimeProvider timeProvider,
    ILogger<OutboxWorker> logger) : BackgroundService
{
    private static readonly TimeSpan RetentionPurgeInterval = TimeSpan.FromHours(1);

    [LoggerMessage(Level = LogLevel.Information, Message = "OutboxWorker processed batch: claimed={Claimed} sent={Sent} deferred={Deferred} failed={Failed} expired={Expired}")]
    private partial void LogBatchProcessed(int claimed, int sent, int deferred, int failed, int expired);

    [LoggerMessage(Level = LogLevel.Information, Message = "OutboxWorker purged {Count} expired retention rows")]
    private partial void LogRetentionPurged(int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "OutboxWorker iteration failed")]
    private partial void LogIterationFailed(Exception exception);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var intervalSeconds = Math.Max(1, smtpOptions.Value.OutboxPollIntervalSeconds);
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(intervalSeconds), timeProvider);
        var nextPurgeAt = timeProvider.GetUtcNow();

        do
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var processor = scope.ServiceProvider.GetRequiredService<IOutboxProcessor>();

                var nowUtc = timeProvider.GetUtcNow();
                if (nowUtc >= nextPurgeAt)
                {
                    var purged = await processor.PurgeExpiredRetentionAsync(stoppingToken);
                    if (purged > 0)
                    {
                        LogRetentionPurged(purged);
                    }

                    nextPurgeAt = nowUtc.Add(RetentionPurgeInterval);
                }

                var summary = await processor.ProcessPendingBatchAsync(stoppingToken);
                if (summary.Claimed > 0)
                {
                    LogBatchProcessed(summary.Claimed, summary.Sent, summary.Deferred, summary.Failed, summary.Expired);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                LogIterationFailed(ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
