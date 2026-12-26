using AkilliDosyaDonusturucu.Core.Abstractions;
using AkilliDosyaDonusturucu.Core.Models;

namespace AkilliDosyaDonusturucu.Services;

/// <summary>
/// Toplu (batch) dönüştürme kuyruğu.
/// Mobil cihazlarda bellek (OOM) ve ısınma kontrolü için dosyaları sıralı işler,
/// her adımda ilerleme bildirir ve anlık iptal (CancellationToken) destekler.
/// </summary>
public sealed class ConversionQueueService : IConversionQueueService
{
    private readonly IConversionEngine _conversionEngine;
    private readonly object _lock = new();
    private CancellationTokenSource? _activeCts;

    public bool IsRunning { get; private set; }

    public ConversionQueueService(IConversionEngine conversionEngine)
    {
        _conversionEngine = conversionEngine;
    }

    public async Task<IReadOnlyList<ConversionResult>> RunBatchAsync(
        IReadOnlyList<BatchConversionItem> items,
        IProgress<BatchConversionProgress>? progress = null,
        CancellationToken externalCancellationToken = default)
    {
        if (items.Count == 0)
            return [];

        CancellationTokenSource linkedCts;
        lock (_lock)
        {
            if (IsRunning)
                throw new InvalidOperationException("Halihazırda çalışan bir toplu dönüşüm kuyruğu var.");

            IsRunning = true;
            _activeCts = CancellationTokenSource.CreateLinkedTokenSource(externalCancellationToken);
            linkedCts = _activeCts;
        }

        var results = new List<ConversionResult>(items.Count);
        int completedCount = 0;
        int failedCount = 0;
        bool cancelled = false;

        try
        {
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];

                if (linkedCts.Token.IsCancellationRequested)
                {
                    cancelled = true;
                    item.Status = BatchItemStatus.Cancelled;
                    var cancelResult = ConversionResult.Fail(
                        item.SourceFile.Id,
                        ConversionErrorCode.Cancelled,
                        "Toplu işlem iptal edildi.",
                        item.SourceFile.SizeBytes);
                    item.Result = cancelResult;
                    results.Add(cancelResult);
                    continue;
                }

                item.Status = BatchItemStatus.Processing;
                item.Progress = 0;

                int currentIndex = i;
                var itemProgress = new Progress<double>(p =>
                {
                    var clamped = Math.Clamp(p, 0.0, 1.0);
                    item.Progress = clamped;
                    var overall = (currentIndex + clamped) / items.Count;
                    progress?.Report(new BatchConversionProgress(
                        TotalItems: items.Count,
                        CompletedItems: completedCount,
                        FailedItems: failedCount,
                        CurrentItemIndex: currentIndex + 1,
                        CurrentFileName: item.SourceFile.OriginalFileName,
                        CurrentItemProgress: clamped,
                        OverallProgress: overall,
                        IsCancelled: false,
                        IsFinished: false));
                });

                var result = await _conversionEngine.ConvertAsync(
                    item.SourceFile,
                    item.Options,
                    itemProgress,
                    linkedCts.Token);

                item.Result = result;
                results.Add(result);

                if (result.Success)
                {
                    item.Status = BatchItemStatus.Completed;
                    item.Progress = 1.0;
                    completedCount++;
                }
                else if (result.ErrorCode == ConversionErrorCode.Cancelled)
                {
                    item.Status = BatchItemStatus.Cancelled;
                    cancelled = true;
                }
                else
                {
                    item.Status = BatchItemStatus.Failed;
                    failedCount++;
                }

                progress?.Report(new BatchConversionProgress(
                    TotalItems: items.Count,
                    CompletedItems: completedCount,
                    FailedItems: failedCount,
                    CurrentItemIndex: i + 1,
                    CurrentFileName: item.SourceFile.OriginalFileName,
                    CurrentItemProgress: 1.0,
                    OverallProgress: (double)(i + 1) / items.Count,
                    IsCancelled: cancelled,
                    IsFinished: false));
            }
        }
        finally
        {
            lock (_lock)
            {
                IsRunning = false;
                _activeCts?.Dispose();
                _activeCts = null;
            }

            progress?.Report(new BatchConversionProgress(
                TotalItems: items.Count,
                CompletedItems: completedCount,
                FailedItems: failedCount,
                CurrentItemIndex: items.Count,
                CurrentFileName: string.Empty,
                CurrentItemProgress: 1.0,
                OverallProgress: cancelled ? (double)completedCount / items.Count : 1.0,
                IsCancelled: cancelled,
                IsFinished: true));
        }

        return results;
    }

    public void CancelCurrentBatch()
    {
        lock (_lock)
        {
            _activeCts?.Cancel();
        }
    }
}
