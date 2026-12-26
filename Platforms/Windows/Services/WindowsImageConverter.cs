using System.Diagnostics;
using AkilliDosyaDonusturucu.Core.Abstractions;
using AkilliDosyaDonusturucu.Core.Models;
using SkiaSharp;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;

namespace AkilliDosyaDonusturucu.Platforms.Windows.Services;

/// <summary>
/// Windows yerleşik WIC (Windows.Graphics.Imaging) API'leri ile
/// %100 cihaz içi görsel dönüştürücü (PNG, JPG, WEBP, BMP, GIF).
/// </summary>
public sealed class WindowsImageConverter : IImageConverter
{
    private readonly IFileFormatRegistry _formatRegistry;

    public FileCategory SupportedCategory => FileCategory.Image;

    public WindowsImageConverter(IFileFormatRegistry formatRegistry)
    {
        _formatRegistry = formatRegistry;
    }

    public bool CanConvert(FileFormatId sourceFormat, FileFormatId targetFormat)
    {
        var src = _formatRegistry.GetDescriptor(sourceFormat);
        var dst = _formatRegistry.GetDescriptor(targetFormat);
        return src is { Category: FileCategory.Image, CanDecodeOnDevice: true }
            && dst is { Category: FileCategory.Image, CanEncodeOnDevice: true };
    }

    public async Task<ConversionResult> ConvertAsync(
        DetectedFile sourceFile,
        ConversionOptions options,
        string outputDirectory,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var sw = Stopwatch.StartNew();
        progress?.Report(0.1);

        var targetDesc = _formatRegistry.GetDescriptor(options.TargetFormat)
            ?? throw new NotSupportedException("Hedef görsel formatı desteklenmiyor.");

        Directory.CreateDirectory(outputDirectory);
        var baseName = Path.GetFileNameWithoutExtension(sourceFile.OriginalFileName);
        var safeBase = SanitizeFileName(string.IsNullOrWhiteSpace(baseName) ? "gorsel" : baseName);
        var outputFileName = $"{safeBase}_{DateTime.Now:HHmmss}{targetDesc.Extension}";
        var outputPath = Path.Combine(outputDirectory, outputFileName);

        try
        {
            cancellationToken.ThrowIfCancellationRequested();

            var inputStorageFile = await StorageFile.GetFileFromPathAsync(sourceFile.LocalCachePath);
            using IRandomAccessStream inputStream = await inputStorageFile.OpenAsync(FileAccessMode.Read);
            var decoder = await BitmapDecoder.CreateAsync(inputStream);

            progress?.Report(0.35);
            cancellationToken.ThrowIfCancellationRequested();

            uint pixelWidth = decoder.PixelWidth;
            uint pixelHeight = decoder.PixelHeight;

            uint targetWidth = pixelWidth;
            uint targetHeight = pixelHeight;

            if (options.MaxImageWidth.HasValue && targetWidth > options.MaxImageWidth.Value)
            {
                double scale = (double)options.MaxImageWidth.Value / targetWidth;
                targetWidth = (uint)Math.Max(1, Math.Round(targetWidth * scale));
                targetHeight = (uint)Math.Max(1, Math.Round(targetHeight * scale));
            }

            if (options.MaxImageHeight.HasValue && targetHeight > options.MaxImageHeight.Value)
            {
                double scale = (double)options.MaxImageHeight.Value / targetHeight;
                targetWidth = (uint)Math.Max(1, Math.Round(targetWidth * scale));
                targetHeight = (uint)Math.Max(1, Math.Round(targetHeight * scale));
            }

            var transform = new BitmapTransform
            {
                ScaledWidth = targetWidth,
                ScaledHeight = targetHeight,
                InterpolationMode = BitmapInterpolationMode.Fant
            };

            var pixelData = await decoder.GetPixelDataAsync(
                BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Premultiplied,
                transform,
                ExifOrientationMode.RespectExifOrientation,
                ColorManagementMode.DoNotColorManage);

            var pixels = pixelData.DetachPixelData();

            // Şeffaf PNG -> JPG dönüşümünde siyah arka plan yerine beyaz arka planla birleştir
            if (options.TargetFormat == FileFormatId.Jpg)
            {
                CompositeOnWhiteBackgroundBgra8(pixels);
            }

            progress?.Report(0.70);
            cancellationToken.ThrowIfCancellationRequested();

            // Windows WIC yerleşik WebP encoder içermediği için WebP çıktısı SkiaSharp ile yerel olarak kodlanır
            if (options.TargetFormat == FileFormatId.Webp)
            {
                EncodeWebpWithSkia(pixels, (int)targetWidth, (int)targetHeight, Math.Clamp(options.ImageQuality, 1, 100), outputPath);
            }
            else
            {
                var encoderId = options.TargetFormat switch
                {
                    FileFormatId.Jpg => BitmapEncoder.JpegEncoderId,
                    FileFormatId.Png => BitmapEncoder.PngEncoderId,
                    FileFormatId.Bmp => BitmapEncoder.BmpEncoderId,
                    FileFormatId.Gif => BitmapEncoder.GifEncoderId,
                    _ => throw new NotSupportedException($"Hedef görsel formatı Windows'ta desteklenmiyor: {options.TargetFormat}")
                };

                var propertySet = new BitmapPropertySet();
                if (options.TargetFormat == FileFormatId.Jpg)
                {
                    float quality = Math.Clamp(options.ImageQuality, 1, 100) / 100f;
                    propertySet.Add("ImageQuality", new BitmapTypedValue(quality, global::Windows.Foundation.PropertyType.Single));
                }

                using var outputFs = File.Create(outputPath);
                using var outputRandomStream = outputFs.AsRandomAccessStream();
                var encoder = propertySet.Count > 0
                    ? await BitmapEncoder.CreateAsync(encoderId, outputRandomStream, propertySet)
                    : await BitmapEncoder.CreateAsync(encoderId, outputRandomStream);

                encoder.SetPixelData(
                    BitmapPixelFormat.Bgra8,
                    options.TargetFormat == FileFormatId.Jpg ? BitmapAlphaMode.Ignore : BitmapAlphaMode.Premultiplied,
                    targetWidth,
                    targetHeight,
                    decoder.DpiX,
                    decoder.DpiY,
                    pixels);

                await encoder.FlushAsync();
            }

            progress?.Report(1.0);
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

    private static void EncodeWebpWithSkia(byte[] bgraPixels, int width, int height, int quality, string outputPath)
    {
        var info = new SKImageInfo(width, height, SKColorType.Bgra8888, SKAlphaType.Premul);
        using var bitmap = new SKBitmap(info);
        System.Runtime.InteropServices.Marshal.Copy(bgraPixels, 0, bitmap.GetPixels(), bgraPixels.Length);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Webp, quality)
            ?? throw new InvalidOperationException("WebP kodlama başarısız oldu.");
        using var fs = File.Create(outputPath);
        data.SaveTo(fs);
    }

    private static void CompositeOnWhiteBackgroundBgra8(byte[] bgra)
    {
        for (int i = 0; i + 3 < bgra.Length; i += 4)
        {
            byte a = bgra[i + 3];
            if (a == 255) continue;

            int invA = 255 - a;
            bgra[i] = (byte)Math.Min(255, bgra[i] + invA);         // B
            bgra[i + 1] = (byte)Math.Min(255, bgra[i + 1] + invA); // G
            bgra[i + 2] = (byte)Math.Min(255, bgra[i + 2] + invA); // R
            bgra[i + 3] = 255;                                      // A
        }
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return string.Concat(name.Select(c => invalid.Contains(c) ? '_' : c));
    }
}
