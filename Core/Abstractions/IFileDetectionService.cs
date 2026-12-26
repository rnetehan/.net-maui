using AkilliDosyaDonusturucu.Core.Models;

namespace AkilliDosyaDonusturucu.Core.Abstractions;

public interface IFileDetectionService
{
    /// <summary>
    /// Önbelleğe alınmış dosyanın magic bytes (dosya başlığı), MIME tipi ve uzantısını analiz eder.
    /// </summary>
    Task<DetectedFile> DetectAsync(
        string localCachePath,
        string originalFileName,
        string? hintedMimeType = null,
        string? sourceUri = null,
        CancellationToken cancellationToken = default);
}
