namespace AkilliDosyaDonusturucu.Core.Models;

public enum ConversionErrorCode
{
    None = 0,
    FileNotFound = 1,
    CorruptedFile = 2,
    UnsupportedFormat = 3,
    UnsupportedCodec = 4,
    OutOfMemory = 5,
    InsufficientStorage = 6,
    Cancelled = 7,
    PermissionDenied = 8,
    UnknownError = 99
}

public sealed record ConversionResult
{
    public bool Success { get; init; }
    public Guid SourceFileId { get; init; }
    public string? OutputPath { get; init; }
    public string? OutputFileName { get; init; }
    public string? OutputMimeType { get; init; }
    public long OriginalSizeBytes { get; init; }
    public long OutputSizeBytes { get; init; }
    public TimeSpan Duration { get; init; }
    public ConversionErrorCode ErrorCode { get; init; }
    public string? ErrorMessage { get; init; }

    public long SizeDeltaBytes => OutputSizeBytes - OriginalSizeBytes;

    public double SizeDeltaPercent =>
        OriginalSizeBytes > 0
            ? Math.Round((double)(OutputSizeBytes - OriginalSizeBytes) / OriginalSizeBytes * 100.0, 1)
            : 0;

    public bool IsSizeReduced => Success && OriginalSizeBytes > 0 && OutputSizeBytes < OriginalSizeBytes;

    public bool HasSizeBadge => Success && OriginalSizeBytes > 0;

    public string SavingsBadgeText
    {
        get
        {
            if (!Success || OriginalSizeBytes <= 0)
                return string.Empty;

            if (SizeDeltaPercent < 0)
                return $"%{Math.Abs(SizeDeltaPercent):0.#} boyut tasarrufu";

            if (SizeDeltaPercent == 0)
                return "Boyut değişmedi";

            return $"+%{SizeDeltaPercent:0.#} boyut artışı";
        }
    }

    public string SizeComparisonText
    {
        get
        {
            var before = DetectedFile.FormatBytes(OriginalSizeBytes);
            var after = DetectedFile.FormatBytes(OutputSizeBytes);
            var sign = SizeDeltaPercent > 0 ? "+" : string.Empty;
            return $"{before} -> {after} ({sign}{SizeDeltaPercent:0.#}%)";
        }
    }

    public static ConversionResult Ok(
        Guid sourceFileId,
        string outputPath,
        string outputFileName,
        string outputMimeType,
        long originalSizeBytes,
        long outputSizeBytes,
        TimeSpan duration) => new()
        {
            Success = true,
            SourceFileId = sourceFileId,
            OutputPath = outputPath,
            OutputFileName = outputFileName,
            OutputMimeType = outputMimeType,
            OriginalSizeBytes = originalSizeBytes,
            OutputSizeBytes = outputSizeBytes,
            Duration = duration,
            ErrorCode = ConversionErrorCode.None
        };

    public static ConversionResult Fail(
        Guid sourceFileId,
        ConversionErrorCode errorCode,
        string errorMessage,
        long originalSizeBytes = 0) => new()
        {
            Success = false,
            SourceFileId = sourceFileId,
            OriginalSizeBytes = originalSizeBytes,
            ErrorCode = errorCode,
            ErrorMessage = errorMessage
        };
}
