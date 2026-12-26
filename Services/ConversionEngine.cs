using AkilliDosyaDonusturucu.Core.Abstractions;
using AkilliDosyaDonusturucu.Core.Models;

namespace AkilliDosyaDonusturucu.Services;

/// <summary>
/// Kategoriye uygun IFileConverter modülünü seçen ve tüm hata durumlarını (OOM, codec, bozuk dosya, iptal)
/// standart ConversionResult nesnesine dönüştüren merkezi orkestratör.
/// </summary>
public sealed class ConversionEngine : IConversionEngine
{
    private readonly IReadOnlyDictionary<FileCategory, IFileConverter> _converters;
    private readonly IFileStorageService _storageService;

    public ConversionEngine(
        IEnumerable<IFileConverter> converters,
        IFileStorageService storageService)
    {
        _converters = converters.ToDictionary(c => c.SupportedCategory);
        _storageService = storageService;
    }

    public async Task<ConversionResult> ConvertAsync(
        DetectedFile sourceFile,
        ConversionOptions options,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        if (sourceFile.IsCorrupted)
        {
            return ConversionResult.Fail(
                sourceFile.Id,
                ConversionErrorCode.CorruptedFile,
                sourceFile.ValidationError ?? "Kaynak dosya bozuk.",
                sourceFile.SizeBytes);
        }

        if (!File.Exists(sourceFile.LocalCachePath))
        {
            return ConversionResult.Fail(
                sourceFile.Id,
                ConversionErrorCode.FileNotFound,
                "Kaynak dosya önbellekte bulunamadı.",
                sourceFile.SizeBytes);
        }

        if (!_converters.TryGetValue(sourceFile.Category, out var converter))
        {
            return ConversionResult.Fail(
                sourceFile.Id,
                ConversionErrorCode.UnsupportedFormat,
                $"{sourceFile.Category} kategorisi için kayıtlı bir dönüştürücü bulunamadı.",
                sourceFile.SizeBytes);
        }

        if (!converter.CanConvert(sourceFile.Format, options.TargetFormat))
        {
            return ConversionResult.Fail(
                sourceFile.Id,
                ConversionErrorCode.UnsupportedCodec,
                $"{sourceFile.Format} -> {options.TargetFormat} dönüşümü bu cihazda desteklenmiyor.",
                sourceFile.SizeBytes);
        }

        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var outputDir = _storageService.GetWorkingOutputDirectory();
            return await converter.ConvertAsync(sourceFile, options, outputDir, progress, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return ConversionResult.Fail(
                sourceFile.Id,
                ConversionErrorCode.Cancelled,
                "Dönüşüm kullanıcı tarafından iptal edildi.",
                sourceFile.SizeBytes);
        }
        catch (OutOfMemoryException)
        {
            GC.Collect();
            return ConversionResult.Fail(
                sourceFile.Id,
                ConversionErrorCode.OutOfMemory,
                "Cihaz belleği yetersiz. Görsel çözünürlüğünü düşürerek tekrar deneyin.",
                sourceFile.SizeBytes);
        }
        catch (NotSupportedException ex)
        {
            return ConversionResult.Fail(
                sourceFile.Id,
                ConversionErrorCode.UnsupportedCodec,
                ex.Message,
                sourceFile.SizeBytes);
        }
        catch (IOException ex)
        {
            var isDiskFull = ex.HResult is unchecked((int)0x80070070) or unchecked((int)0x80070027);
            return ConversionResult.Fail(
                sourceFile.Id,
                isDiskFull ? ConversionErrorCode.InsufficientStorage : ConversionErrorCode.UnknownError,
                isDiskFull ? "Cihazda yeterli depolama alanı yok." : $"Dosya okuma/yazma hatası: {ex.Message}",
                sourceFile.SizeBytes);
        }
        catch (Exception ex)
        {
            return ConversionResult.Fail(
                sourceFile.Id,
                ConversionErrorCode.UnknownError,
                $"Beklenmeyen dönüşüm hatası: {ex.Message}",
                sourceFile.SizeBytes);
        }
    }
}
