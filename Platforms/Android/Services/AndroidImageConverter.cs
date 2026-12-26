using System.Diagnostics;
using Android.Graphics;
using Android.Media;
using AkilliDosyaDonusturucu.Core.Abstractions;
using AkilliDosyaDonusturucu.Core.Models;
using Path = System.IO.Path;

namespace AkilliDosyaDonusturucu.Platforms.Android.Services;

/// <summary>
/// Android yerel BitmapFactory + Bitmap.Compress + ExifInterface API'leri ile
/// %100 cihaz içi, sıfır harici kütüphane ve OOM korumalı görsel dönüştürücü.
/// </summary>
public sealed class AndroidImageConverter : IImageConverter
{
    private const int DefaultSafeMaxDimension = 4096;
    private readonly IFileFormatRegistry _formatRegistry;

    public FileCategory SupportedCategory => FileCategory.Image;

    public AndroidImageConverter(IFileFormatRegistry formatRegistry)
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

    public Task<ConversionResult> ConvertAsync(
        DetectedFile sourceFile,
        ConversionOptions options,
        string outputDirectory,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(() => ConvertInternal(sourceFile, options, outputDirectory, progress, cancellationToken), cancellationToken);
    }

    private ConversionResult ConvertInternal(
        DetectedFile sourceFile,
        ConversionOptions options,
        string outputDirectory,
        IProgress<double>? progress,
        CancellationToken cancellationToken)
    {
        var sw = Stopwatch.StartNew();
        progress?.Report(0.05);

        var targetDesc = _formatRegistry.GetDescriptor(options.TargetFormat)
            ?? throw new NotSupportedException("Hedef görsel formatı desteklenmiyor.");

        cancellationToken.ThrowIfCancellationRequested();

        // 1. Önce yalnızca boyutları oku (belleğe piksel yüklemeden OOM koruması)
        var boundsOptions = new BitmapFactory.Options { InJustDecodeBounds = true };
        BitmapFactory.DecodeFile(sourceFile.LocalCachePath, boundsOptions);

        if (boundsOptions.OutWidth <= 0 || boundsOptions.OutHeight <= 0)
        {
            return ConversionResult.Fail(
                sourceFile.Id,
                ConversionErrorCode.CorruptedFile,
                "Görsel dosyası bozuk veya çözümlenemiyor.",
                sourceFile.SizeBytes);
        }

        int targetMaxW = options.MaxImageWidth ?? DefaultSafeMaxDimension;
        int targetMaxH = options.MaxImageHeight ?? DefaultSafeMaxDimension;
        int inSampleSize = CalculateInSampleSize(boundsOptions.OutWidth, boundsOptions.OutHeight, targetMaxW, targetMaxH);

        progress?.Report(0.20);
        cancellationToken.ThrowIfCancellationRequested();

        // 2. Optimize edilmiş örnekleme ile Bitmap'i çöz
        var decodeOptions = new BitmapFactory.Options
        {
            InSampleSize = inSampleSize,
            InPreferredConfig = Bitmap.Config.Argb8888
        };

        using var decodedBitmap = BitmapFactory.DecodeFile(sourceFile.LocalCachePath, decodeOptions);
        if (decodedBitmap is null)
        {
            return ConversionResult.Fail(
                sourceFile.Id,
                ConversionErrorCode.CorruptedFile,
                "Görsel belleğe çözümlenemedi.",
                sourceFile.SizeBytes);
        }

        progress?.Report(0.45);
        cancellationToken.ThrowIfCancellationRequested();

        // 3. EXIF yönlendirme düzeltmesi + isteğe bağlı tam yeniden boyutlandırma
        Bitmap workingBitmap = ApplyOrientationAndResize(
            decodedBitmap,
            sourceFile.LocalCachePath,
            options.MaxImageWidth,
            options.MaxImageHeight);

        bool ownsWorkingBitmap = !ReferenceEquals(workingBitmap, decodedBitmap);

        Directory.CreateDirectory(outputDirectory);
        var baseName = Path.GetFileNameWithoutExtension(sourceFile.OriginalFileName);
        var outputFileName = $"{SanitizeFileName(string.IsNullOrWhiteSpace(baseName) ? "gorsel" : baseName)}_{DateTime.Now:HHmmss}{targetDesc.Extension}";
        var outputPath = Path.Combine(outputDirectory, outputFileName);

        try
        {
            progress?.Report(0.70);
            cancellationToken.ThrowIfCancellationRequested();

            // Şeffaf PNG -> JPG dönüşümünde siyah arka plan yerine beyaz arka planla birleştir
            Bitmap bitmapToCompress = workingBitmap;
            bool ownsFlattened = false;
            if (options.TargetFormat == FileFormatId.Jpg && workingBitmap.HasAlpha)
            {
                var flattened = Bitmap.CreateBitmap(workingBitmap.Width, workingBitmap.Height, Bitmap.Config.Argb8888!)!;
                using (var canvas = new Canvas(flattened))
                {
                    canvas.DrawColor(global::Android.Graphics.Color.White);
                    canvas.DrawBitmap(workingBitmap, 0, 0, null);
                }
                bitmapToCompress = flattened;
                ownsFlattened = true;
            }

            try
            {
                var compressFormat = ResolveCompressFormat(options.TargetFormat);
                int quality = Math.Clamp(options.ImageQuality, 1, 100);

                using (var fs = File.Create(outputPath))
                {
                    bool ok = bitmapToCompress.Compress(compressFormat, quality, fs);
                    if (!ok)
                    {
                        return ConversionResult.Fail(
                            sourceFile.Id,
                            ConversionErrorCode.UnknownError,
                            "Görsel hedef formata sıkıştırılamadı.",
                            sourceFile.SizeBytes);
                    }
                }
            }
            finally
            {
                if (ownsFlattened)
                    bitmapToCompress.Dispose();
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
        finally
        {
            if (ownsWorkingBitmap)
                workingBitmap.Dispose();
        }
    }

    private static Bitmap.CompressFormat ResolveCompressFormat(FileFormatId targetFormat)
    {
        return targetFormat switch
        {
            FileFormatId.Jpg => Bitmap.CompressFormat.Jpeg!,
            FileFormatId.Png => Bitmap.CompressFormat.Png!,
            FileFormatId.Webp => OperatingSystem.IsAndroidVersionAtLeast(30)
                ? Bitmap.CompressFormat.WebpLossy!
#pragma warning disable CA1422
                : Bitmap.CompressFormat.Webp!,
#pragma warning restore CA1422
            _ => throw new NotSupportedException($"Görsel hedef formatı desteklenmiyor: {targetFormat}")
        };
    }

    private static int CalculateInSampleSize(int width, int height, int reqWidth, int reqHeight)
    {
        int sampleSize = 1;
        while ((width / sampleSize) > reqWidth * 2 || (height / sampleSize) > reqHeight * 2)
        {
            sampleSize *= 2;
        }
        return sampleSize;
    }

    private static Bitmap ApplyOrientationAndResize(
        Bitmap source,
        string sourcePath,
        int? maxWidth,
        int? maxHeight)
    {
        int rotationDegrees = 0;
        try
        {
            using var exif = new ExifInterface(sourcePath);
            var orientation = (Orientation)exif.GetAttributeInt(ExifInterface.TagOrientation, (int)Orientation.Normal);
            rotationDegrees = orientation switch
            {
                Orientation.Rotate90 => 90,
                Orientation.Rotate180 => 180,
                Orientation.Rotate270 => 270,
                _ => 0
            };
        }
        catch
        {
            // EXIF içermeyen PNG/WEBP gibi dosyalarda normaldir
        }

        float scale = 1f;
        int effectiveW = rotationDegrees is 90 or 270 ? source.Height : source.Width;
        int effectiveH = rotationDegrees is 90 or 270 ? source.Width : source.Height;

        if (maxWidth.HasValue && effectiveW > maxWidth.Value)
            scale = Math.Min(scale, (float)maxWidth.Value / effectiveW);

        if (maxHeight.HasValue && effectiveH > maxHeight.Value)
            scale = Math.Min(scale, (float)maxHeight.Value / effectiveH);

        if (rotationDegrees == 0 && Math.Abs(scale - 1f) < 0.001f)
            return source;

        using var matrix = new Matrix();
        if (rotationDegrees != 0)
            matrix.PostRotate(rotationDegrees);
        if (scale < 1f)
            matrix.PostScale(scale, scale);

        return Bitmap.CreateBitmap(source, 0, 0, source.Width, source.Height, matrix, true)!;
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return string.Concat(name.Select(c => invalid.Contains(c) ? '_' : c));
    }
}
