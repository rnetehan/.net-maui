using AkilliDosyaDonusturucu.Core.Models;

namespace AkilliDosyaDonusturucu.Core.Abstractions;

public interface IFileFormatRegistry
{
    IReadOnlyList<FormatDescriptor> GetAllFormats();
    FormatDescriptor? GetDescriptor(FileFormatId formatId);
    FormatDescriptor? FindByMimeType(string? mimeType);
    FormatDescriptor? FindByExtension(string? extension);

    /// <summary>
    /// Verilen kaynak kategori ve format için uyumlu hedef formatları döner.
    /// Popüler formatlar en üstte sıralanır; kaynak formatın kendisi isteğe bağlı hariç tutulabilir.
    /// </summary>
    IReadOnlyList<FormatDescriptor> GetCompatibleTargetFormats(
        FileCategory sourceCategory,
        FileFormatId? sourceFormat = null,
        bool includeSameFormatForRecompression = true);
}
