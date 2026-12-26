namespace AkilliDosyaDonusturucu.Core.Models;

/// <summary>
/// Görsel ve ses dönüşümleri için isteğe bağlı kalite/boyut ve bitrate ayarları.
/// </summary>
public sealed record ConversionOptions
{
    public required FileFormatId TargetFormat { get; init; }

    // Görsel ayarları
    public int ImageQuality { get; init; } = 85; // 1 - 100
    public int? MaxImageWidth { get; init; }
    public int? MaxImageHeight { get; init; }
    public bool PreserveExifMetadata { get; init; } = false;

    // Ses ayarları
    public int AudioBitrateKbps { get; init; } = 192; // 64, 128, 192, 256, 320
    public int AudioSampleRateHz { get; init; } = 44100;
    public int AudioChannels { get; init; } = 2;
}
