using AkilliDosyaDonusturucu.Core.Abstractions;
using AkilliDosyaDonusturucu.Core.Models;

namespace AkilliDosyaDonusturucu.Services;

/// <summary>
/// MIME tipi, dosya uzantısı ve kategori tabanlı uyumlu hedef format kataloğu.
/// Popüler formatlar her zaman en üstte listelenir.
/// </summary>
public sealed class FileFormatRegistry : IFileFormatRegistry
{
    private readonly IReadOnlyList<FormatDescriptor> _formats;
    private readonly Dictionary<FileFormatId, FormatDescriptor> _byId;
    private readonly Dictionary<string, FormatDescriptor> _byMime;
    private readonly Dictionary<string, FormatDescriptor> _byExtension;

    public FileFormatRegistry()
    {
        _formats =
        [
            // --- GÖRSEL FORMATLARI ---
            new FormatDescriptor(
                Id: FileFormatId.Jpg,
                DisplayName: "JPG",
                Extension: ".jpg",
                PrimaryMimeType: "image/jpeg",
                AliasMimeTypes: ["image/jpg", "image/pjpeg"],
                AliasExtensions: [".jpeg", ".jpe"],
                Category: FileCategory.Image,
                IsPopular: true,
                SortOrder: 1,
                CanDecodeOnDevice: true,
                CanEncodeOnDevice: true,
                SupportsQualitySetting: true,
                SupportsResizeSetting: true),

            new FormatDescriptor(
                Id: FileFormatId.Png,
                DisplayName: "PNG",
                Extension: ".png",
                PrimaryMimeType: "image/png",
                AliasMimeTypes: [],
                AliasExtensions: [],
                Category: FileCategory.Image,
                IsPopular: true,
                SortOrder: 2,
                CanDecodeOnDevice: true,
                CanEncodeOnDevice: true,
                SupportsQualitySetting: false,
                SupportsResizeSetting: true),

            new FormatDescriptor(
                Id: FileFormatId.Webp,
                DisplayName: "WEBP",
                Extension: ".webp",
                PrimaryMimeType: "image/webp",
                AliasMimeTypes: [],
                AliasExtensions: [],
                Category: FileCategory.Image,
                IsPopular: true,
                SortOrder: 3,
                CanDecodeOnDevice: true,
                CanEncodeOnDevice: true,
                SupportsQualitySetting: true,
                SupportsResizeSetting: true),

            new FormatDescriptor(
                Id: FileFormatId.Heic,
                DisplayName: "HEIC",
                Extension: ".heic",
                PrimaryMimeType: "image/heic",
                AliasMimeTypes: ["image/heif", "image/heic-sequence"],
                AliasExtensions: [".heif"],
                Category: FileCategory.Image,
                IsPopular: false,
                SortOrder: 4,
                CanDecodeOnDevice: true,
                CanEncodeOnDevice: false), // Android Bitmap API yerel HEIC encode desteklemez; kaynak olarak okunabilir.

            new FormatDescriptor(
                Id: FileFormatId.Bmp,
                DisplayName: "BMP",
                Extension: ".bmp",
                PrimaryMimeType: "image/bmp",
                AliasMimeTypes: ["image/x-ms-bmp"],
                AliasExtensions: [],
                Category: FileCategory.Image,
                IsPopular: false,
                SortOrder: 5,
                CanDecodeOnDevice: true,
                CanEncodeOnDevice: false),

            new FormatDescriptor(
                Id: FileFormatId.Gif,
                DisplayName: "GIF",
                Extension: ".gif",
                PrimaryMimeType: "image/gif",
                AliasMimeTypes: [],
                AliasExtensions: [],
                Category: FileCategory.Image,
                IsPopular: false,
                SortOrder: 6,
                CanDecodeOnDevice: true,
                CanEncodeOnDevice: false),

            // --- SES FORMATLARI ---
            new FormatDescriptor(
                Id: FileFormatId.M4a,
                DisplayName: "M4A (AAC)",
                Extension: ".m4a",
                PrimaryMimeType: "audio/mp4",
                AliasMimeTypes: ["audio/x-m4a", "audio/m4a"],
                AliasExtensions: [],
                Category: FileCategory.Audio,
                IsPopular: true,
                SortOrder: 1,
                CanDecodeOnDevice: true,
                CanEncodeOnDevice: true,
                SupportsBitrateSetting: true),

            new FormatDescriptor(
                Id: FileFormatId.Wav,
                DisplayName: "WAV",
                Extension: ".wav",
                PrimaryMimeType: "audio/wav",
                AliasMimeTypes: ["audio/x-wav", "audio/vnd.wave"],
                AliasExtensions: [],
                Category: FileCategory.Audio,
                IsPopular: true,
                SortOrder: 2,
                CanDecodeOnDevice: true,
                CanEncodeOnDevice: true,
                SupportsBitrateSetting: false),

            new FormatDescriptor(
                Id: FileFormatId.Mp3,
                DisplayName: "MP3",
                Extension: ".mp3",
                PrimaryMimeType: "audio/mpeg",
                AliasMimeTypes: ["audio/mp3"],
                AliasExtensions: [],
                Category: FileCategory.Audio,
                IsPopular: true,
                SortOrder: 3,
                CanDecodeOnDevice: true,
                CanEncodeOnDevice: false, // MVP'de kapalı: Android yerleşik MediaCodec MP3 encoder içermez (kaynak olarak okunur)
                SupportsBitrateSetting: true),

            new FormatDescriptor(
                Id: FileFormatId.Aac,
                DisplayName: "AAC",
                Extension: ".aac",
                PrimaryMimeType: "audio/aac",
                AliasMimeTypes: ["audio/aacp", "audio/adts"],
                AliasExtensions: [],
                Category: FileCategory.Audio,
                IsPopular: false,
                SortOrder: 4,
                CanDecodeOnDevice: true,
                CanEncodeOnDevice: true,
                SupportsBitrateSetting: true),

            new FormatDescriptor(
                Id: FileFormatId.Ogg,
                DisplayName: "OGG",
                Extension: ".ogg",
                PrimaryMimeType: "audio/ogg",
                AliasMimeTypes: ["application/ogg"],
                AliasExtensions: [".oga"],
                Category: FileCategory.Audio,
                IsPopular: false,
                SortOrder: 5,
                CanDecodeOnDevice: true,
                CanEncodeOnDevice: false),

            new FormatDescriptor(
                Id: FileFormatId.Flac,
                DisplayName: "FLAC",
                Extension: ".flac",
                PrimaryMimeType: "audio/flac",
                AliasMimeTypes: ["audio/x-flac"],
                AliasExtensions: [],
                Category: FileCategory.Audio,
                IsPopular: false,
                SortOrder: 6,
                CanDecodeOnDevice: true,
                CanEncodeOnDevice: false),

            // --- VİDEO FORMATLARI ---
            new FormatDescriptor(
                Id: FileFormatId.Mp4,
                DisplayName: "MP4",
                Extension: ".mp4",
                PrimaryMimeType: "video/mp4",
                AliasMimeTypes: ["video/mpeg4"],
                AliasExtensions: [".m4v"],
                Category: FileCategory.Video,
                IsPopular: true,
                SortOrder: 1,
                CanDecodeOnDevice: true,
                CanEncodeOnDevice: true),

            new FormatDescriptor(
                Id: FileFormatId.Mkv,
                DisplayName: "MKV",
                Extension: ".mkv",
                PrimaryMimeType: "video/x-matroska",
                AliasMimeTypes: ["video/mkv"],
                AliasExtensions: [],
                Category: FileCategory.Video,
                IsPopular: false,
                SortOrder: 2,
                CanDecodeOnDevice: true,
                CanEncodeOnDevice: false),

            new FormatDescriptor(
                Id: FileFormatId.Mov,
                DisplayName: "MOV",
                Extension: ".mov",
                PrimaryMimeType: "video/quicktime",
                AliasMimeTypes: [],
                AliasExtensions: [],
                Category: FileCategory.Video,
                IsPopular: false,
                SortOrder: 3,
                CanDecodeOnDevice: true,
                CanEncodeOnDevice: false),

            new FormatDescriptor(
                Id: FileFormatId.Webm,
                DisplayName: "WEBM",
                Extension: ".webm",
                PrimaryMimeType: "video/webm",
                AliasMimeTypes: [],
                AliasExtensions: [],
                Category: FileCategory.Video,
                IsPopular: false,
                SortOrder: 4,
                CanDecodeOnDevice: true,
                CanEncodeOnDevice: false),

            new FormatDescriptor(
                Id: FileFormatId.Avi,
                DisplayName: "AVI",
                Extension: ".avi",
                PrimaryMimeType: "video/x-msvideo",
                AliasMimeTypes: ["video/avi"],
                AliasExtensions: [],
                Category: FileCategory.Video,
                IsPopular: false,
                SortOrder: 5,
                CanDecodeOnDevice: true,
                CanEncodeOnDevice: false),

            new FormatDescriptor(
                Id: FileFormatId.ThreeGp,
                DisplayName: "3GP",
                Extension: ".3gp",
                PrimaryMimeType: "video/3gpp",
                AliasMimeTypes: [],
                AliasExtensions: [".3gpp"],
                Category: FileCategory.Video,
                IsPopular: false,
                SortOrder: 6,
                CanDecodeOnDevice: true,
                CanEncodeOnDevice: false)
        ];

        _byId = _formats.ToDictionary(f => f.Id);
        _byMime = new Dictionary<string, FormatDescriptor>(StringComparer.OrdinalIgnoreCase);
        _byExtension = new Dictionary<string, FormatDescriptor>(StringComparer.OrdinalIgnoreCase);

        foreach (var format in _formats)
        {
            _byMime[format.PrimaryMimeType] = format;
            foreach (var alias in format.AliasMimeTypes)
                _byMime[alias] = format;

            _byExtension[NormalizeExtension(format.Extension)] = format;
            foreach (var ext in format.AliasExtensions)
                _byExtension[NormalizeExtension(ext)] = format;
        }
    }

    public IReadOnlyList<FormatDescriptor> GetAllFormats() => _formats;

    public FormatDescriptor? GetDescriptor(FileFormatId formatId) =>
        _byId.TryGetValue(formatId, out var descriptor) ? descriptor : null;

    public FormatDescriptor? FindByMimeType(string? mimeType)
    {
        if (string.IsNullOrWhiteSpace(mimeType))
            return null;

        var cleanMime = mimeType.Split(';')[0].Trim();
        return _byMime.TryGetValue(cleanMime, out var descriptor) ? descriptor : null;
    }

    public FormatDescriptor? FindByExtension(string? extension)
    {
        if (string.IsNullOrWhiteSpace(extension))
            return null;

        var normalized = NormalizeExtension(extension);
        return _byExtension.TryGetValue(normalized, out var descriptor) ? descriptor : null;
    }

    public IReadOnlyList<FormatDescriptor> GetCompatibleTargetFormats(
        FileCategory sourceCategory,
        FileFormatId? sourceFormat = null,
        bool includeSameFormatForRecompression = false)
    {
        if (sourceCategory is FileCategory.Unknown)
            return [];

        // Video dosyaları için hem MP4 konteynerine remux hem de ses çıkarma (M4A, WAV) hedeflerini sun
        IEnumerable<FormatDescriptor> candidates = sourceCategory == FileCategory.Video
            ? _formats.Where(f =>
                f.CanEncodeOnDevice &&
                (f.Category == FileCategory.Video || f.Id is FileFormatId.M4a or FileFormatId.Wav))
            : _formats.Where(f => f.Category == sourceCategory && f.CanEncodeOnDevice);

        return candidates
            .Where(f =>
                includeSameFormatForRecompression ||
                !sourceFormat.HasValue ||
                f.Id != sourceFormat.Value)
            .OrderByDescending(f => f.IsPopular)
            .ThenBy(f => f.SortOrder)
            .ToList();
    }

    private static string NormalizeExtension(string ext)
    {
        var trimmed = ext.Trim().ToLowerInvariant();
        return trimmed.StartsWith('.') ? trimmed : "." + trimmed;
    }
}
