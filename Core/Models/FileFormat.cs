namespace AkilliDosyaDonusturucu.Core.Models;

public enum FileFormatId
{
    Unknown = 0,

    // Görsel formatları
    Jpg = 100,
    Png = 101,
    Webp = 102,
    Heic = 103,
    Bmp = 104,
    Gif = 105,

    // Ses formatları
    Mp3 = 200,
    Wav = 201,
    Aac = 202,
    M4a = 203,
    Ogg = 204,
    Flac = 205,

    // Video formatları
    Mp4 = 300,
    Mkv = 301,
    Mov = 302,
    Webm = 303,
    Avi = 304,
    ThreeGp = 305
}

/// <summary>
/// Bir dosya formatının MIME, uzantı, kategori, popülerlik ve cihaz içi yetenek tanımı.
/// </summary>
public sealed record FormatDescriptor(
    FileFormatId Id,
    string DisplayName,
    string Extension,
    string PrimaryMimeType,
    IReadOnlyList<string> AliasMimeTypes,
    IReadOnlyList<string> AliasExtensions,
    FileCategory Category,
    bool IsPopular,
    int SortOrder,
    bool CanDecodeOnDevice,
    bool CanEncodeOnDevice,
    bool SupportsQualitySetting = false,
    bool SupportsResizeSetting = false,
    bool SupportsBitrateSetting = false)
{
    public string BadgeText => IsPopular ? "Popüler" : string.Empty;
}
