using System.Diagnostics;
using AkilliDosyaDonusturucu.Core.Abstractions;
using AkilliDosyaDonusturucu.Core.Models;

namespace AkilliDosyaDonusturucu.Services;

/// <summary>
/// Ses dönüşümlerini ayrıştırılmış native IAudioTranscoderEngine katmanına yönlendiren modüler dönüştürücü.
/// </summary>
public sealed class AudioConverter : IAudioConverter
{
    private readonly IAudioTranscoderEngine _transcoderEngine;
    private readonly IFileFormatRegistry _formatRegistry;

    public FileCategory SupportedCategory => FileCategory.Audio;

    public AudioConverter(
        IAudioTranscoderEngine transcoderEngine,
        IFileFormatRegistry formatRegistry)
    {
        _transcoderEngine = transcoderEngine;
        _formatRegistry = formatRegistry;
    }

    public bool CanConvert(FileFormatId sourceFormat, FileFormatId targetFormat)
    {
        var source = _formatRegistry.GetDescriptor(sourceFormat);
        var target = _formatRegistry.GetDescriptor(targetFormat);
        return source is { Category: FileCategory.Audio, CanDecodeOnDevice: true }
            && target is { Category: FileCategory.Audio, CanEncodeOnDevice: true }
            && _transcoderEngine.SupportsTargetFormat(targetFormat);
    }

    public async Task<ConversionResult> ConvertAsync(
        DetectedFile sourceFile,
        ConversionOptions options,
        string outputDirectory,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var sw = Stopwatch.StartNew();
        var targetDesc = _formatRegistry.GetDescriptor(options.TargetFormat)
            ?? throw new NotSupportedException("Hedef ses formatı tanımlı değil.");

        Directory.CreateDirectory(outputDirectory);
        var baseName = Path.GetFileNameWithoutExtension(sourceFile.OriginalFileName);
        var safeBaseName = SanitizeFileName(string.IsNullOrWhiteSpace(baseName) ? "ses" : baseName);
        var outputFileName = $"{safeBaseName}_{DateTime.Now:HHmmss}{targetDesc.Extension}";
        var outputPath = Path.Combine(outputDirectory, outputFileName);

        try
        {
            await _transcoderEngine.TranscodeAsync(
                sourceFile.LocalCachePath,
                outputPath,
                sourceFile.Format,
                options,
                progress,
                cancellationToken);

            sw.Stop();
            var outputSize = new FileInfo(outputPath).Length;
            return ConversionResult.Ok(
                sourceFile.Id,
                outputPath,
                outputFileName,
                targetDesc.PrimaryMimeType,
                sourceFile.SizeBytes,
                outputSize,
                sw.Elapsed);
        }
        catch
        {
            if (File.Exists(outputPath))
            {
                try { File.Delete(outputPath); } catch { /* yoksay */ }
            }
            throw;
        }
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return string.Concat(name.Select(ch => invalid.Contains(ch) ? '_' : ch));
    }
}
