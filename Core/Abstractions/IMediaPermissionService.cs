namespace AkilliDosyaDonusturucu.Core.Abstractions;

/// <summary>
/// Google Play Store kurallarına uyumlu kapsamlı medya okuma izni servisi.
/// Android 13+ (API 33+) için READ_MEDIA_IMAGES/AUDIO/VIDEO,
/// Android 12 ve altı için READ_EXTERNAL_STORAGE ister; MANAGE_EXTERNAL_STORAGE kullanmaz.
/// </summary>
public interface IMediaPermissionService
{
    Task<bool> EnsureMediaReadPermissionsAsync(CancellationToken cancellationToken = default);
}
