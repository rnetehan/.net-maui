using AkilliDosyaDonusturucu.Core.Models;

namespace AkilliDosyaDonusturucu.Core.Abstractions;

/// <summary>
/// Ses kod çözme / kodlama için ayrıştırılmış native motor sözleşmesi.
/// Android'de yerleşik MediaExtractor/MediaCodec/MediaMuxer kullanılır;
/// gerekirse MP3/OGG/FLAC için harici hafif native eklenti bu arayüz arkasına bağlanır.
/// </summary>
public interface IAudioTranscoderEngine
{
    bool SupportsTargetFormat(FileFormatId targetFormat);

    Task TranscodeAsync(
        string inputPath,
        string outputPath,
        FileFormatId sourceFormat,
        ConversionOptions options,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default);
}
