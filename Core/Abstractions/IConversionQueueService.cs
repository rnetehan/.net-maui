using AkilliDosyaDonusturucu.Core.Models;

namespace AkilliDosyaDonusturucu.Core.Abstractions;

public interface IConversionQueueService
{
    bool IsRunning { get; }

    Task<IReadOnlyList<ConversionResult>> RunBatchAsync(
        IReadOnlyList<BatchConversionItem> items,
        IProgress<BatchConversionProgress>? progress = null,
        CancellationToken externalCancellationToken = default);

    void CancelCurrentBatch();
}
