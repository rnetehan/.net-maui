using AkilliDosyaDonusturucu.Core.Abstractions;
using AkilliDosyaDonusturucu.Services;
using AkilliDosyaDonusturucu.ViewModels;
using Microsoft.Extensions.Logging;
#if ANDROID
using AkilliDosyaDonusturucu.Platforms.Android.Services;
#elif WINDOWS
using AkilliDosyaDonusturucu.Platforms.Windows.Services;
#endif

namespace AkilliDosyaDonusturucu;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder
            .UseMauiApp<App>()
            .ConfigureFonts(fonts =>
            {
                fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
                fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
            });

        // 1. Çekirdek Format Kataloğu, Algılama & Çoklu Dil
        builder.Services.AddSingleton<ILocalizationService, LocalizationService>();
        builder.Services.AddSingleton<IFileFormatRegistry, FileFormatRegistry>();
        builder.Services.AddSingleton<IFileDetectionService, FileDetectionService>();

        // 2. Platforma Özgü Dosya/İzin Servisi & Native Dönüştürücüler
#if ANDROID
        builder.Services.AddSingleton<IMediaPermissionService, AndroidMediaPermissionService>();
        builder.Services.AddSingleton<IFileStorageService, AndroidFileStorageService>();
        builder.Services.AddSingleton<IImageConverter, AndroidImageConverter>();
        builder.Services.AddSingleton<IAudioTranscoderEngine, AndroidAudioTranscoderEngine>();
        builder.Services.AddSingleton<IVideoConverter, AndroidVideoConverter>();
#elif WINDOWS
        builder.Services.AddSingleton<IMediaPermissionService, CrossPlatformMediaPermissionService>();
        builder.Services.AddSingleton<IFileStorageService, WindowsFileStorageService>();
        builder.Services.AddSingleton<IImageConverter, WindowsImageConverter>();
        builder.Services.AddSingleton<IAudioTranscoderEngine, FallbackAudioTranscoderEngine>();
        builder.Services.AddSingleton<IVideoConverter, FallbackVideoConverter>();
#else
        builder.Services.AddSingleton<IMediaPermissionService, CrossPlatformMediaPermissionService>();
        builder.Services.AddSingleton<IFileStorageService, CrossPlatformFileStorageService>();
        builder.Services.AddSingleton<IImageConverter, FallbackImageConverter>();
        builder.Services.AddSingleton<IAudioTranscoderEngine, FallbackAudioTranscoderEngine>();
        builder.Services.AddSingleton<IVideoConverter, FallbackVideoConverter>();
#endif

        // 3. Modüler Dönüştürücü Kayıtları (İleride IDocumentConverter buraya eklenir)
        builder.Services.AddSingleton<IAudioConverter, AudioConverter>();
        builder.Services.AddSingleton<IFileConverter>(sp => sp.GetRequiredService<IImageConverter>());
        builder.Services.AddSingleton<IFileConverter>(sp => sp.GetRequiredService<IAudioConverter>());
        builder.Services.AddSingleton<IFileConverter>(sp => sp.GetRequiredService<IVideoConverter>());

        // 4. Orkestrasyon, Toplu Kuyruk, Share Intent ve İzole Monetization
        builder.Services.AddSingleton<IConversionEngine, ConversionEngine>();
        builder.Services.AddSingleton<IConversionQueueService, ConversionQueueService>();
        builder.Services.AddSingleton<IShareIntentService, ShareIntentService>();
        builder.Services.AddSingleton<IMonetizationService, MonetizationService>();

        // 5. UI & ViewModel
        builder.Services.AddTransient<MainViewModel>();
        builder.Services.AddTransient<MainPage>();

#if DEBUG
        builder.Logging.AddDebug();
#endif

        return builder.Build();
    }
}
