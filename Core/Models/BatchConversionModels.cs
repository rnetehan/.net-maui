namespace AkilliDosyaDonusturucu.Core.Models;

public enum BatchItemStatus
{
    Queued = 0,
    Processing = 1,
    Completed = 2,
    Failed = 3,
    Cancelled = 4
}

public sealed class BatchConversionItem
{
    public required DetectedFile SourceFile { get; init; }
    public required ConversionOptions Options { get; init; }
    public BatchItemStatus Status { get; set; } = BatchItemStatus.Queued;
    public double Progress { get; set; } // 0.0 - 1.0
    public ConversionResult? Result { get; set; }
}

public sealed record BatchConversionProgress(
    int TotalItems,
    int CompletedItems,
    int FailedItems,
    int CurrentItemIndex,
    string CurrentFileName,
    double CurrentItemProgress,
    double OverallProgress,
    bool IsCancelled,
    bool IsFinished);
