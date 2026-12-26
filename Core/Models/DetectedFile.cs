namespace AkilliDosyaDonusturucu.Core.Models;

/// <summary>
/// Seçilen veya Share Intent ile gelen ve önbelleğe alınan dosyanın algılanmış meta verileri.
/// </summary>
public sealed record DetectedFile(
    Guid Id,
    string OriginalFileName,
    string LocalCachePath,
    string? SourceUri,
    long SizeBytes,
    string DetectedMimeType,
    string Extension,
    FileCategory Category,
    FileFormatId Format,
    bool IsSupported,
    bool IsCorrupted = false,
    string? ValidationError = null)
{
    public string FormattedSize => FormatBytes(SizeBytes);
    public bool IsImage => Category == FileCategory.Image;
    public bool IsNotImage => Category != FileCategory.Image;
    public string? ThumbnailPath => IsImage ? LocalCachePath : null;
    public string CategoryShortBadge => Category switch
    {
        FileCategory.Audio => "SES",
        FileCategory.Video => "VİD",
        _ => "DOS"
    };

    public static string FormatBytes(long bytes)
    {
        if (bytes < 0) return "0 B";
        string[] units = ["B", "KB", "MB", "GB"];
        double value = bytes;
        int unitIndex = 0;
        while (value >= 1024 && unitIndex < units.Length - 1)
        {
            value /= 1024;
            unitIndex++;
        }

        return unitIndex == 0 ? $"{value:0} {units[unitIndex]}" : $"{value:0.##} {units[unitIndex]}";
    }
}
