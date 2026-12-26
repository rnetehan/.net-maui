using System.Text;
using AkilliDosyaDonusturucu.Core.Abstractions;
using AkilliDosyaDonusturucu.Core.Models;

namespace AkilliDosyaDonusturucu.Services;

/// <summary>
/// Dosyanın gerçek türünü 3 aşamalı olarak algılar:
/// 1) Magic bytes (dosya başlığı) kontrolü — uzantısız veya yanlış uzantılı Share Intent dosyalarını yakalar.
/// 2) Android ContentResolver / FilePicker MIME ipucu.
/// 3) Dosya uzantısı fallback.
/// </summary>
public sealed class FileDetectionService : IFileDetectionService
{
    private readonly IFileFormatRegistry _formatRegistry;

    public FileDetectionService(IFileFormatRegistry formatRegistry)
    {
        _formatRegistry = formatRegistry;
    }

    public async Task<DetectedFile> DetectAsync(
        string localCachePath,
        string originalFileName,
        string? hintedMimeType = null,
        string? sourceUri = null,
        CancellationToken cancellationToken = default)
    {
        var id = Guid.NewGuid();
        var extension = Path.GetExtension(originalFileName)?.ToLowerInvariant() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(localCachePath) || !File.Exists(localCachePath))
        {
            return new DetectedFile(
                Id: id,
                OriginalFileName: originalFileName,
                LocalCachePath: localCachePath,
                SourceUri: sourceUri,
                SizeBytes: 0,
                DetectedMimeType: hintedMimeType ?? "application/octet-stream",
                Extension: extension,
                Category: FileCategory.Unknown,
                Format: FileFormatId.Unknown,
                IsSupported: false,
                IsCorrupted: true,
                ValidationError: "Dosya önbellekte bulunamadı.");
        }

        var fileInfo = new FileInfo(localCachePath);
        if (fileInfo.Length == 0)
        {
            return new DetectedFile(
                Id: id,
                OriginalFileName: originalFileName,
                LocalCachePath: localCachePath,
                SourceUri: sourceUri,
                SizeBytes: 0,
                DetectedMimeType: hintedMimeType ?? "application/octet-stream",
                Extension: extension,
                Category: FileCategory.Unknown,
                Format: FileFormatId.Unknown,
                IsSupported: false,
                IsCorrupted: true,
                ValidationError: "Dosya 0 bayt (boş veya bozuk).");
        }

        // 1. Magic Bytes ile gerçek format algılama
        var headerBytes = new byte[Math.Min(32, fileInfo.Length)];
        try
        {
            await using var stream = new FileStream(
                localCachePath,
                FileMode.Open,
                FileAccess.Read,
                FileShare.Read,
                bufferSize: 4096,
                useAsync: true);
            _ = await stream.ReadAsync(headerBytes, cancellationToken);
        }
        catch (Exception ex)
        {
            return new DetectedFile(
                Id: id,
                OriginalFileName: originalFileName,
                LocalCachePath: localCachePath,
                SourceUri: sourceUri,
                SizeBytes: fileInfo.Length,
                DetectedMimeType: hintedMimeType ?? "application/octet-stream",
                Extension: extension,
                Category: FileCategory.Unknown,
                Format: FileFormatId.Unknown,
                IsSupported: false,
                IsCorrupted: true,
                ValidationError: $"Dosya okunamadı: {ex.Message}");
        }

        var detectedId = SniffFormatFromHeader(headerBytes);

        // isom/mp42 konteyneri hem MP4 video hem M4A ses olabilir; MIME/uzantı ile netleştir
        if (detectedId == FileFormatId.Mp4 &&
            (extension == ".m4a" || (hintedMimeType?.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) ?? false)))
        {
            detectedId = FileFormatId.M4a;
        }

        FormatDescriptor? descriptor = detectedId != FileFormatId.Unknown
            ? _formatRegistry.GetDescriptor(detectedId)
            : null;

        // 2. MIME ipucu fallback
        descriptor ??= _formatRegistry.FindByMimeType(hintedMimeType);

        // 3. Uzantı fallback
        descriptor ??= _formatRegistry.FindByExtension(extension);

        if (descriptor is null)
        {
            return new DetectedFile(
                Id: id,
                OriginalFileName: originalFileName,
                LocalCachePath: localCachePath,
                SourceUri: sourceUri,
                SizeBytes: fileInfo.Length,
                DetectedMimeType: hintedMimeType ?? "application/octet-stream",
                Extension: extension,
                Category: FileCategory.Unknown,
                Format: FileFormatId.Unknown,
                IsSupported: false,
                IsCorrupted: false,
                ValidationError: "Bu dosya türü şu an desteklenmiyor (görsel, ses ve video desteklenir).");
        }

        var resolvedExtension = string.IsNullOrWhiteSpace(extension) ? descriptor.Extension : extension;

        return new DetectedFile(
            Id: id,
            OriginalFileName: originalFileName,
            LocalCachePath: localCachePath,
            SourceUri: sourceUri,
            SizeBytes: fileInfo.Length,
            DetectedMimeType: descriptor.PrimaryMimeType,
            Extension: resolvedExtension,
            Category: descriptor.Category,
            Format: descriptor.Id,
            IsSupported: descriptor.CanDecodeOnDevice,
            IsCorrupted: false,
            ValidationError: descriptor.CanDecodeOnDevice ? null : "Bu format cihazda çözümlenemiyor.");
    }

    private static FileFormatId SniffFormatFromHeader(ReadOnlySpan<byte> header)
    {
        if (header.Length < 4)
            return FileFormatId.Unknown;

        // JPEG: FF D8 FF
        if (header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
            return FileFormatId.Jpg;

        // PNG: 89 50 4E 47 0D 0A 1A 0A
        if (header.Length >= 8 &&
            header[0] == 0x89 && header[1] == 0x50 && header[2] == 0x4E && header[3] == 0x47 &&
            header[4] == 0x0D && header[5] == 0x0A && header[6] == 0x1A && header[7] == 0x0A)
            return FileFormatId.Png;

        // GIF: GIF87a / GIF89a
        if (header.Length >= 6 &&
            header[0] == 'G' && header[1] == 'I' && header[2] == 'F' && header[3] == '8')
            return FileFormatId.Gif;

        // BMP: BM
        if (header[0] == 'B' && header[1] == 'M')
            return FileFormatId.Bmp;

        // RIFF containers: WEBP, WAV veya AVI
        if (header.Length >= 12 &&
            header[0] == 'R' && header[1] == 'I' && header[2] == 'F' && header[3] == 'F')
        {
            var subType = Encoding.ASCII.GetString(header.Slice(8, 4));
            if (subType == "WEBP") return FileFormatId.Webp;
            if (subType == "WAVE") return FileFormatId.Wav;
            if (subType == "AVI ") return FileFormatId.Avi;
        }

        // ISO Base Media File Format (ftyp): HEIC/HEIF, M4A, MP4, MOV, 3GP
        if (header.Length >= 12 &&
            header[4] == 'f' && header[5] == 't' && header[6] == 'y' && header[7] == 'p')
        {
            var brand = Encoding.ASCII.GetString(header.Slice(8, 4));
            if (brand is "heic" or "heix" or "hevc" or "hevx" or "mif1" or "msf1")
                return FileFormatId.Heic;
            if (brand is "M4A " or "M4B ")
                return FileFormatId.M4a;
            if (brand is "qt  ")
                return FileFormatId.Mov;
            if (brand.StartsWith("3gp", StringComparison.OrdinalIgnoreCase))
                return FileFormatId.ThreeGp;
            if (brand is "mp41" or "mp42" or "isom" or "iso2" or "avc1" or "M4V ")
                return FileFormatId.Mp4;
        }

        // EBML (MKV / WEBM): 1A 45 DF A3
        if (header[0] == 0x1A && header[1] == 0x45 && header[2] == 0xDF && header[3] == 0xA3)
        {
            var ascii = Encoding.ASCII.GetString(header);
            return ascii.Contains("webm", StringComparison.OrdinalIgnoreCase)
                ? FileFormatId.Webm
                : FileFormatId.Mkv;
        }

        // FLAC: fLaC
        if (header[0] == 'f' && header[1] == 'L' && header[2] == 'a' && header[3] == 'C')
            return FileFormatId.Flac;

        // OGG: OggS
        if (header[0] == 'O' && header[1] == 'g' && header[2] == 'g' && header[3] == 'S')
            return FileFormatId.Ogg;

        // MP3: ID3 tag veya MPEG frame sync
        if (header[0] == 'I' && header[1] == 'D' && header[2] == '3')
            return FileFormatId.Mp3;

        if (header[0] == 0xFF && (header[1] & 0xE0) == 0xE0)
        {
            // ADTS AAC sync: 0xFFF1 / 0xFFF9
            if (header[1] is 0xF1 or 0xF9)
                return FileFormatId.Aac;
            // MPEG Layer 3 sync
            if (header[1] is 0xFB or 0xF3 or 0xF2)
                return FileFormatId.Mp3;
        }

        return FileFormatId.Unknown;
    }
}
