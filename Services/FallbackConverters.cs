using AkilliDosyaDonusturucu.Core.Abstractions;
using AkilliDosyaDonusturucu.Core.Models;

namespace AkilliDosyaDonusturucu.Services;

#if !ANDROID
/// <summary>
/// Android dışı platformlarda DI ve derleme uyumluluğu için yer tutucu görsel dönüştürücü.
/// </summary>
public sealed class FallbackImageConverter : IImageConverter
{
    public FileCategory SupportedCategory => FileCategory.Image;
    public bool CanConvert(FileFormatId sourceFormat, FileFormatId targetFormat) => false;

    public Task<ConversionResult> ConvertAsync(
        DetectedFile sourceFile,
        ConversionOptions options,
        string outputDirectory,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(ConversionResult.Fail(
            sourceFile.Id,
            ConversionErrorCode.UnsupportedFormat,
            "Yerel görsel dönüştürme motoru Android platformu için yapılandırılmıştır.",
            sourceFile.SizeBytes));
}

/// <summary>
/// Android dışı platformlarda DI ve derleme uyumluluğu için yer tutucu ses motoru.
/// </summary>
public sealed class FallbackAudioTranscoderEngine : IAudioTranscoderEngine
{
    public bool SupportsTargetFormat(FileFormatId targetFormat) => false;

    public Task TranscodeAsync(
        string inputPath,
        string outputPath,
        FileFormatId sourceFormat,
        ConversionOptions options,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("Yerel ses dönüştürme motoru Android platformu için yapılandırılmıştır.");
}

/// <summary>
/// Android dışı platformlarda DI ve derleme uyumluluğu için yer tutucu video dönüştürücü.
/// </summary>
public sealed class FallbackVideoConverter : IVideoConverter
{
    public FileCategory SupportedCategory => FileCategory.Video;
    public bool CanConvert(FileFormatId sourceFormat, FileFormatId targetFormat) => false;

    public Task<ConversionResult> ConvertAsync(
        DetectedFile sourceFile,
        ConversionOptions options,
        string outputDirectory,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(ConversionResult.Fail(
            sourceFile.Id,
            ConversionErrorCode.UnsupportedFormat,
            "Yerel video dönüştürme motoru Android platformu için yapılandırılmıştır.",
            sourceFile.SizeBytes));
}
#endif
