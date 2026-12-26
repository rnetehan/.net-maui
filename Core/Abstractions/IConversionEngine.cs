using AkilliDosyaDonusturucu.Core.Models;

namespace AkilliDosyaDonusturucu.Core.Abstractions;

public interface IConversionEngine
{
    Task<ConversionResult> ConvertAsync(
        DetectedFile sourceFile,
        ConversionOptions options,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default);
}
