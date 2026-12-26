using AkilliDosyaDonusturucu.Core.Models;

namespace AkilliDosyaDonusturucu.Core.Abstractions;

/// <summary>
/// Play Store uyumlu dosya erişimi: MANAGE_EXTERNAL_STORAGE olmadan
/// SAF / Photo Picker, uygulama önbelleği, MediaStore kaydetme ve tek dokunuşla paylaşım.
/// </summary>
public interface IFileStorageService
{
    /// <summary>
    /// Modern sistem dosya seçicisi (SAF / Photo Picker) ile tek veya çoklu dosya seçer ve uygulama önbelleğine kopyalar.
    /// </summary>
    Task<IReadOnlyList<PickedFilePayload>> PickFilesAsync(
        bool allowMultiple = true,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Android SAF (ACTION_OPEN_DOCUMENT_TREE) ile izin istemeden klasör seçer ve içindeki medya dosyalarını önbelleğe kopyalar.
    /// </summary>
    Task<IReadOnlyList<PickedFilePayload>> PickFolderAsync(
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Dönüştürülen dosyaların geçici olarak yazılacağı uygulama içi güvenli çıktı klasörü.
    /// </summary>
    string GetWorkingOutputDirectory();

    /// <summary>
    /// Dönüştürülen dosyayı kullanıcının seçtiği konuma (SAF / FileSavePicker) kaydeder.
    /// </summary>
    Task<SaveFileResult> SaveToDeviceAsync(
        string sourceFilePath,
        string targetFileName,
        string mimeType,
        FileCategory category,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Dönüştürülen tüm dosyaları kullanıcının seçtiği klasöre toplu kaydeder.
    /// groupByCategory = true ise her dosya türü için ayrı alt klasör oluşturur.
    /// </summary>
    Task<BatchSaveResult> SaveAllToFolderAsync(
        IReadOnlyList<BatchSaveItem> items,
        bool groupByCategory,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Dönüştürülen dosyayı Android FileProvider üzerinden tek dokunuşla başka uygulamalara paylaşır.
    /// </summary>
    Task ShareFileAsync(
        string filePath,
        string title,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Eski önbellek ve geçici çıktı dosyalarını temizler.
    /// </summary>
    void CleanupTempFiles(TimeSpan maxAge);
}

public sealed record PickedFilePayload(
    string LocalCachePath,
    string OriginalFileName,
    string? ContentType,
    string? SourceUri);

public sealed record SaveFileResult(
    bool Success,
    string? DisplayLocation,
    string? ErrorMessage = null);

public sealed record BatchSaveItem(
    string SourceFilePath,
    string TargetFileName,
    string MimeType,
    FileCategory Category,
    string SubfolderName);

public sealed record BatchSaveResult(
    bool Cancelled,
    int SavedCount,
    int FailedCount,
    string? DisplayLocation,
    string? ErrorMessage = null);
