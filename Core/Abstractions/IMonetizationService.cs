namespace AkilliDosyaDonusturucu.Core.Abstractions;

/// <summary>
/// Reklam iş kurallarını dönüşüm motorundan ayıran servis.
/// - Uygulama açılır açılmaz ödüllü reklamı önceden yükleyip (preload) cihaza önbellekler.
/// - Uygulama açıkken internet kapatılsa bile önbelleğe alınan reklam kaydetme öncesinde oynatılır.
/// - Ana ekran ve Ayarlar menüsü alt şerit banner yapılandırmasını yönetir.
/// </summary>
public interface IMonetizationService
{
    bool ShowMainBannerAd { get; }
    bool ShowSettingsBannerAd { get; }
    bool IsRewardedAdCached { get; }

    string MainBannerAdUnitId { get; }
    string SettingsBannerAdUnitId { get; }
    string SaveRewardedAdUnitId { get; }

    /// <summary>
    /// Uygulama açılır açılmaz reklamı önceden yükler ve cihaz önbelleğine kaydeder.
    /// </summary>
    Task PreloadRewardedAdAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Önceden cihaza önbelleklenmiş ödüllü reklamı oynatır (internet kesilse dahi çalışır).
    /// Kullanıcı reklamı tamamlarsa true döner.
    /// </summary>
    Task<bool> ShowRewardedAdForSaveAsync(
        Action<int>? onCountdownTick = null,
        CancellationToken cancellationToken = default);
}
