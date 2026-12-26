using System.Diagnostics;
using Android.Media;
using AkilliDosyaDonusturucu.Core.Abstractions;
using AkilliDosyaDonusturucu.Core.Models;
using Path = System.IO.Path;

namespace AkilliDosyaDonusturucu.Platforms.Android.Services;

/// <summary>
/// Android yerleşik MediaExtractor + MediaMuxer + IAudioTranscoderEngine ile
/// %100 cihaz içi video dönüştürücü (videodan M4A/WAV ses çıkarma ve MP4 konteynerine hızlı remux).
/// </summary>
public sealed class AndroidVideoConverter : IVideoConverter
{
    private readonly IFileFormatRegistry _formatRegistry;
    private readonly IAudioTranscoderEngine _audioTranscoder;

    public FileCategory SupportedCategory => FileCategory.Video;

    public AndroidVideoConverter(
        IFileFormatRegistry formatRegistry,
        IAudioTranscoderEngine audioTranscoder)
    {
        _formatRegistry = formatRegistry;
        _audioTranscoder = audioTranscoder;
    }

    public bool CanConvert(FileFormatId sourceFormat, FileFormatId targetFormat)
    {
        var src = _formatRegistry.GetDescriptor(sourceFormat);
        return src is { Category: FileCategory.Video, CanDecodeOnDevice: true }
            && targetFormat is FileFormatId.Mp4 or FileFormatId.M4a or FileFormatId.Wav;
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
            ?? throw new NotSupportedException("Hedef format tanımlı değil.");

        Directory.CreateDirectory(outputDirectory);
        var baseName = Path.GetFileNameWithoutExtension(sourceFile.OriginalFileName);
        var safeName = SanitizeFileName(string.IsNullOrWhiteSpace(baseName) ? "video" : baseName);
        var outputFileName = $"{safeName}_{DateTime.Now:HHmmss}{targetDesc.Extension}";
        var outputPath = Path.Combine(outputDirectory, outputFileName);

        try
        {
            if (options.TargetFormat is FileFormatId.Wav or FileFormatId.M4a)
            {
                // Videodan ses kanalı çıkar
                await _audioTranscoder.TranscodeAsync(
                    sourceFile.LocalCachePath,
                    outputPath,
                    sourceFile.Format,
                    options,
                    progress,
                    cancellationToken);
            }
            else if (options.TargetFormat == FileFormatId.Mp4)
            {
                await Task.Run(() => RemuxVideoToMp4(sourceFile.LocalCachePath, outputPath, progress, cancellationToken), cancellationToken);
            }
            else
            {
                throw new NotSupportedException($"Hedef video formatı desteklenmiyor: {options.TargetFormat}");
            }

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

    private static void RemuxVideoToMp4(
        string inputPath,
        string outputPath,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        using var extractor = new MediaExtractor();
        extractor.SetDataSource(inputPath);

        using var muxer = new MediaMuxer(outputPath, MuxerOutputType.Mpeg4);
        var trackMap = new Dictionary<int, int>();
        long maxDurationUs = 0;

        for (int i = 0; i < extractor.TrackCount; i++)
        {
            var format = extractor.GetTrackFormat(i);
            var mime = format.GetString(MediaFormat.KeyMime) ?? string.Empty;
            if (mime.StartsWith("video/", StringComparison.OrdinalIgnoreCase) ||
                mime.StartsWith("audio/", StringComparison.OrdinalIgnoreCase))
            {
                extractor.SelectTrack(i);
                int dstTrack = muxer.AddTrack(format);
                trackMap[i] = dstTrack;

                if (format.ContainsKey(MediaFormat.KeyDuration))
                    maxDurationUs = Math.Max(maxDurationUs, format.GetLong(MediaFormat.KeyDuration));
            }
        }

        if (trackMap.Count == 0)
            throw new NotSupportedException("Video dosyasında uyumlu görüntü veya ses kanalı bulunamadı.");

        muxer.Start();
        try
        {
            var buffer = Java.Nio.ByteBuffer.Allocate(1024 * 1024);
            var info = new MediaCodec.BufferInfo();

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                info.Offset = 0;
                info.Size = extractor.ReadSampleData(buffer, 0);
                if (info.Size < 0)
                    break;

                int srcTrack = extractor.SampleTrackIndex;
                if (trackMap.TryGetValue(srcTrack, out int dstTrack))
                {
                    info.PresentationTimeUs = extractor.SampleTime;
                    info.Flags = (MediaCodecBufferFlags)extractor.SampleFlags;
                    muxer.WriteSampleData(dstTrack, buffer, info);

                    if (maxDurationUs > 0 && info.PresentationTimeUs >= 0)
                        progress?.Report(Math.Clamp((double)info.PresentationTimeUs / maxDurationUs, 0.05, 0.98));
                }

                extractor.Advance();
            }

            progress?.Report(1.0);
        }
        finally
        {
            muxer.Stop();
        }
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return string.Concat(name.Select(c => invalid.Contains(c) ? '_' : c));
    }
}
