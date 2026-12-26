using AkilliDosyaDonusturucu.Core.Models;

namespace AkilliDosyaDonusturucu.Core.Abstractions;

/// <summary>
/// Tüm dosya dönüştürücülerinin temel modüler sözleşmesi.
/// Yeni kategoriler (Video, Document vb.) yalnızca bu arayüzü uygulayıp DI'a kayıt edilerek eklenir.
/// </summary>
public interface IFileConverter
{
    FileCategory SupportedCategory { get; }

    bool CanConvert(FileFormatId sourceFormat, FileFormatId targetFormat);

    Task<ConversionResult> ConvertAsync(
        DetectedFile sourceFile,
        ConversionOptions options,
        string outputDirectory,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default);
}

/// <summary>
/// Görsel, ses ve gelecekteki video modülleri için medya dönüştürücü işaretleme arayüzü.
/// </summary>
public interface IMediaConverter : IFileConverter
{
}

public interface IImageConverter : IMediaConverter
{
}

public interface IAudioConverter : IMediaConverter
{
}

public interface IVideoConverter : IMediaConverter
{
}

/// <summary>
/// İleride PDF / DOCX / TXT / XLSX dönüşümleri eklendiğinde uygulanacak belge dönüştürücü arayüzü.
/// </summary>
public interface IDocumentConverter : IFileConverter
{
}
