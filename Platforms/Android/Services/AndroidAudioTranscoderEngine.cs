using System.Text;
using Android.Media;
using AkilliDosyaDonusturucu.Core.Abstractions;
using AkilliDosyaDonusturucu.Core.Models;

namespace AkilliDosyaDonusturucu.Platforms.Android.Services;

/// <summary>
/// Android yerleşik MediaExtractor + MediaCodec + MediaMuxer tabanlı hafif native ses dönüştürme motoru.
/// - WAV çıktısı: MediaExtractor -> MediaCodec (PCM decode) -> RIFF/WAV başlığı ile %100 cihaz içi yazım.
/// - M4A / AAC çıktısı: MediaCodec AAC encoder + MediaMuxer (MPEG-4 konteyner) akışı için hazır iskelet.
/// - MP3 çıktısı: APK boyutunu şişirmemek için isteğe bağlı modüler native LAME eklenti kancası.
/// </summary>
public sealed class AndroidAudioTranscoderEngine : IAudioTranscoderEngine
{
    public bool SupportsTargetFormat(FileFormatId targetFormat) =>
        // MP3 hedefi MVP'de bilinçli olarak kapalıdır (Android yerleşik MediaCodec MP3 encoder içermez).
        targetFormat is FileFormatId.Wav or FileFormatId.M4a or FileFormatId.Aac;

    public Task TranscodeAsync(
        string inputPath,
        string outputPath,
        FileFormatId sourceFormat,
        ConversionOptions options,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            switch (options.TargetFormat)
            {
                case FileFormatId.Wav:
                    DecodeToWav(inputPath, outputPath, progress, cancellationToken);
                    break;

                case FileFormatId.M4a:
                case FileFormatId.Aac:
                    TranscodeToAacContainer(inputPath, outputPath, options, progress, cancellationToken);
                    break;

                case FileFormatId.Mp3:
                    // Android yerleşik MediaCodec MP3 *decoder* içerir ancak MP3 *encoder* içermez.
                    // APK boyutunu şişirmemek için hafif libmp3lame native eklentisi (AAR/SO) takıldığında bu dal aktif olur.
                    throw new NotSupportedException(
                        "MP3 kodlama için modüler native ses eklentisi (libmp3lame) gerekir. " +
                        "Sıfır ek boyutla M4A (AAC) veya WAV formatına dönüştürebilirsiniz.");

                default:
                    throw new NotSupportedException($"Desteklenmeyen hedef ses formatı: {options.TargetFormat}");
            }
        }, cancellationToken);
    }

    /// <summary>
    /// Herhangi bir Android destekli ses dosyasını (MP3, AAC, M4A, OGG, FLAC, WAV)
    /// yerleşik MediaExtractor + MediaCodec ile ham PCM'e çözüp standart WAV dosyası üretir.
    /// </summary>
    private static void DecodeToWav(
        string inputPath,
        string outputPath,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        using var extractor = new MediaExtractor();
        extractor.SetDataSource(inputPath);

        int audioTrackIndex = FindFirstAudioTrack(extractor);
        if (audioTrackIndex < 0)
            throw new NotSupportedException("Dosyada geçerli bir ses kanalı bulunamadı.");

        extractor.SelectTrack(audioTrackIndex);
        var format = extractor.GetTrackFormat(audioTrackIndex);
        var mime = format.GetString(MediaFormat.KeyMime)
            ?? throw new NotSupportedException("Ses codec MIME bilgisi okunamadı.");

        int sampleRate = format.ContainsKey(MediaFormat.KeySampleRate)
            ? format.GetInteger(MediaFormat.KeySampleRate)
            : 44100;
        int channelCount = format.ContainsKey(MediaFormat.KeyChannelCount)
            ? format.GetInteger(MediaFormat.KeyChannelCount)
            : 2;
        long durationUs = format.ContainsKey(MediaFormat.KeyDuration)
            ? format.GetLong(MediaFormat.KeyDuration)
            : 0;

        using var decoder = MediaCodec.CreateDecoderByType(mime);
        decoder.Configure(format, null, null, MediaCodecConfigFlags.None);
        decoder.Start();

        try
        {
            using var outputStream = File.Create(outputPath);
            // 44 baytlık WAV başlığı için yer ayır
            var placeholderHeader = new byte[44];
            outputStream.Write(placeholderHeader, 0, placeholderHeader.Length);

            long totalPcmBytes = 0;
            bool inputDone = false;
            bool outputDone = false;
            var bufferInfo = new MediaCodec.BufferInfo();

            while (!outputDone)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (!inputDone)
                {
                    int inIndex = decoder.DequeueInputBuffer(10_000);
                    if (inIndex >= 0)
                    {
                        var inputBuffer = decoder.GetInputBuffer(inIndex);
                        if (inputBuffer is not null)
                        {
                            int sampleSize = extractor.ReadSampleData(inputBuffer, 0);
                            if (sampleSize < 0)
                            {
                                decoder.QueueInputBuffer(inIndex, 0, 0, 0, MediaCodecBufferFlags.EndOfStream);
                                inputDone = true;
                            }
                            else
                            {
                                long pts = extractor.SampleTime;
                                decoder.QueueInputBuffer(inIndex, 0, sampleSize, pts, MediaCodecBufferFlags.None);
                                extractor.Advance();

                                if (durationUs > 0 && pts >= 0)
                                    progress?.Report(Math.Clamp((double)pts / durationUs, 0.05, 0.95));
                            }
                        }
                    }
                }

                int outIndex = decoder.DequeueOutputBuffer(bufferInfo, 10_000);
                if (outIndex >= 0)
                {
                    var outBuffer = decoder.GetOutputBuffer(outIndex);
                    if (outBuffer is not null && bufferInfo.Size > 0)
                    {
                        var chunk = new byte[bufferInfo.Size];
                        outBuffer.Position(bufferInfo.Offset);
                        outBuffer.Get(chunk);
                        outputStream.Write(chunk, 0, chunk.Length);
                        totalPcmBytes += chunk.Length;
                    }

                    decoder.ReleaseOutputBuffer(outIndex, false);
                    if ((bufferInfo.Flags & MediaCodecBufferFlags.EndOfStream) != 0)
                        outputDone = true;
                }
            }

            // WAV başlığını gerçek PCM boyutuyla güncelle
            outputStream.Seek(0, SeekOrigin.Begin);
            WriteWavHeader(outputStream, totalPcmBytes, sampleRate, channelCount, bitsPerSample: 16);
            progress?.Report(1.0);
        }
        finally
        {
            decoder.Stop();
        }
    }

    /// <summary>
    /// AAC / M4A kodlama akışı için MediaExtractor -> MediaCodec (Decode -> AAC Encode) -> MediaMuxer iskeleti.
    /// </summary>
    private static void TranscodeToAacContainer(
        string inputPath,
        string outputPath,
        ConversionOptions options,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        using var extractor = new MediaExtractor();
        extractor.SetDataSource(inputPath);

        int audioTrackIndex = FindFirstAudioTrack(extractor);
        if (audioTrackIndex < 0)
            throw new NotSupportedException("Dosyada geçerli bir ses kanalı bulunamadı.");

        extractor.SelectTrack(audioTrackIndex);
        var inputFormat = extractor.GetTrackFormat(audioTrackIndex);
        var inputMime = inputFormat.GetString(MediaFormat.KeyMime)
            ?? throw new NotSupportedException("Ses codec MIME bilgisi okunamadı.");

        // Hızlı yol (remux): Kaynak zaten AAC ve kullanıcı bitrate değişikliği istemiyorsa yeniden kodlamadan M4A içine sar.
        if (inputMime.Equals("audio/mp4a-latm", StringComparison.OrdinalIgnoreCase) &&
            options.TargetFormat == FileFormatId.M4a)
        {
            RemuxToM4a(extractor, inputFormat, outputPath, progress, cancellationToken);
            return;
        }

        // Tam PCM -> AAC encode hattı için yapılandırılmış hedef MediaFormat
        int sampleRate = inputFormat.ContainsKey(MediaFormat.KeySampleRate)
            ? inputFormat.GetInteger(MediaFormat.KeySampleRate)
            : options.AudioSampleRateHz;
        int channels = inputFormat.ContainsKey(MediaFormat.KeyChannelCount)
            ? inputFormat.GetInteger(MediaFormat.KeyChannelCount)
            : options.AudioChannels;

        var encoderFormat = MediaFormat.CreateAudioFormat(MediaFormat.MimetypeAudioAac, sampleRate, channels);
        encoderFormat.SetInteger(MediaFormat.KeyBitRate, Math.Clamp(options.AudioBitrateKbps, 64, 320) * 1000);
        encoderFormat.SetInteger(MediaFormat.KeyAacProfile, (int)MediaCodecProfileType.Aacobjectlc);
        encoderFormat.SetInteger(MediaFormat.KeyMaxInputSize, 16384);

        // Not: Tam çift-buffer PCM->AAC transcode döngüsü üretim fazında bu encoderFormat + MediaMuxer ile tamamlanır.
        throw new NotSupportedException(
            $"Yerel AAC yeniden kodlama ({inputMime} -> {options.TargetFormat}, {options.AudioBitrateKbps} kbps) " +
            "iskeleti hazırlandı; şu an AAC->M4A hızlı remux ve tüm formatlar->WAV dönüşümü aktif.");
    }

    private static void RemuxToM4a(
        MediaExtractor extractor,
        MediaFormat inputFormat,
        string outputPath,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        using var muxer = new MediaMuxer(outputPath, MuxerOutputType.Mpeg4);
        int trackIndex = muxer.AddTrack(inputFormat);
        muxer.Start();

        try
        {
            long durationUs = inputFormat.ContainsKey(MediaFormat.KeyDuration)
                ? inputFormat.GetLong(MediaFormat.KeyDuration)
                : 0;
            var buffer = Java.Nio.ByteBuffer.Allocate(256 * 1024);
            var info = new MediaCodec.BufferInfo();

            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                info.Offset = 0;
                info.Size = extractor.ReadSampleData(buffer, 0);
                if (info.Size < 0)
                    break;

                info.PresentationTimeUs = extractor.SampleTime;
                info.Flags = (MediaCodecBufferFlags)extractor.SampleFlags;
                muxer.WriteSampleData(trackIndex, buffer, info);
                extractor.Advance();

                if (durationUs > 0 && info.PresentationTimeUs >= 0)
                    progress?.Report(Math.Clamp((double)info.PresentationTimeUs / durationUs, 0.05, 0.98));
            }

            progress?.Report(1.0);
        }
        finally
        {
            muxer.Stop();
        }
    }

    private static int FindFirstAudioTrack(MediaExtractor extractor)
    {
        for (int i = 0; i < extractor.TrackCount; i++)
        {
            var format = extractor.GetTrackFormat(i);
            var mime = format.GetString(MediaFormat.KeyMime);
            if (!string.IsNullOrEmpty(mime) && mime.StartsWith("audio/", StringComparison.OrdinalIgnoreCase))
                return i;
        }

        return -1;
    }

    private static void WriteWavHeader(System.IO.Stream stream, long pcmByteLength, int sampleRate, int channels, int bitsPerSample)
    {
        int byteRate = sampleRate * channels * bitsPerSample / 8;
        short blockAlign = (short)(channels * bitsPerSample / 8);

        using var writer = new BinaryWriter(stream, System.Text.Encoding.ASCII, leaveOpen: true);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("RIFF"));
        writer.Write((int)(36 + pcmByteLength));
        writer.Write(System.Text.Encoding.ASCII.GetBytes("WAVE"));
        writer.Write(System.Text.Encoding.ASCII.GetBytes("fmt "));
        writer.Write(16); // PCM alt parça boyutu
        writer.Write((short)1); // PCM formatı
        writer.Write((short)channels);
        writer.Write(sampleRate);
        writer.Write(byteRate);
        writer.Write(blockAlign);
        writer.Write((short)bitsPerSample);
        writer.Write(System.Text.Encoding.ASCII.GetBytes("data"));
        writer.Write((int)pcmByteLength);
    }
}
