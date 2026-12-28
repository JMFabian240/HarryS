using Harrys.Api.Modules.Notifications.Models;

namespace Harrys.Api.Modules.Notifications.Services;

public interface IOutboxProcessor
{
    Task<OutboxBatchSummary> ProcessPendingBatchAsync(CancellationToken ct = default);

    Task<int> PurgeExpiredRetentionAsync(CancellationToken ct = default);
}
