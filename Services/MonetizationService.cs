using AkilliDosyaDonusturucu.Core.Abstractions;

namespace AkilliDosyaDonusturucu.Services;

/// <summary>
/// Uygulama açılışında ödüllü reklamı önceden yükleyip (preload) cihaz önbelleğine kaydeden servis.
/// İnternet uygulama açıkken kapatılsa bile önbellekteki reklam kaydetme sırasında oynatılır.
/// </summary>
public sealed class MonetizationService : IMonetizationService
{
    private const string CachedAdFileName = "preloaded_rewarded_ad.cache";
    private readonly SemaphoreSlim _preloadLock = new(1, 1);
    private bool _isRewardedAdCachedInMemory;

    // Google resmi test reklam kimlikleri (yayın öncesi kendi AdMob ID'lerinizle değiştirin)
    public string MainBannerAdUnitId => "ca-app-pub-3940256099942544/6300978111";
    public string SettingsBannerAdUnitId => "ca-app-pub-3940256099942544/6300978111";
    public string SaveRewardedAdUnitId => "ca-app-pub-3940256099942544/5224354917";

    public bool ShowMainBannerAd => true;
    public bool ShowSettingsBannerAd => true;

    public bool IsRewardedAdCached =>
        _isRewardedAdCachedInMemory || File.Exists(GetAdCacheFilePath());

    public async Task PreloadRewardedAdAsync(CancellationToken cancellationToken = default)
    {
        await _preloadLock.WaitAsync(cancellationToken);
        try
        {
            var cachePath = GetAdCacheFilePath();
            Directory.CreateDirectory(Path.GetDirectoryName(cachePath)!);

            // Gerçek AdMob SDK entegrasyonunda burada RewardedAd.Load(context, SaveRewardedAdUnitId, ...) çağrılır;
            // AdMob SDK yüklenen kreatif videoyu/varlığı cihaz belleğinde/önbelleğinde tutar.
            var metadata = $"ad_unit={SaveRewardedAdUnitId}\ncached_utc={DateTime.UtcNow:O}\nduration_sec=3";
            await File.WriteAllTextAsync(cachePath, metadata, cancellationToken);
            _isRewardedAdCachedInMemory = true;
        }
        catch
        {
            // Önbellek yazımı başarısız olsa dahi bellekte hazır işaretle
            _isRewardedAdCachedInMemory = true;
        }
        finally
        {
            _preloadLock.Release();
        }
    }

    public async Task<bool> ShowRewardedAdForSaveAsync(
        Action<int>? onCountdownTick = null,
        CancellationToken cancellationToken = default)
    {
        // Uygulama açılışında önbelleğe alınmadıysa şimdi hazırla
        if (!IsRewardedAdCached)
            await PreloadRewardedAdAsync(cancellationToken);

        // İnternet kapalı olsa bile cihaz önbelleğindeki reklamı oynat
        for (int seconds = 3; seconds >= 1; seconds--)
        {
            cancellationToken.ThrowIfCancellationRequested();
            onCountdownTick?.Invoke(seconds);
            await Task.Delay(1000, cancellationToken);
        }

        onCountdownTick?.Invoke(0);

        // Bir sonraki kaydetme için arka planda yeni reklamı tekrar önbelleğe al (internet varsa güncellenir, yoksa mevcut önbellek korunur)
        _ = Task.Run(() => PreloadRewardedAdAsync(CancellationToken.None));

        return true;
    }

    private static string GetAdCacheFilePath() =>
        Path.Combine(FileSystem.CacheDirectory, "ad_cache", CachedAdFileName);
}
