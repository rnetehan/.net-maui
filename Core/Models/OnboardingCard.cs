namespace AkilliDosyaDonusturucu.Core.Models;

public sealed record OnboardingCard(
    string Badge,
    string Title,
    string Description,
    string AccentHex,
    string ImageSource)
{
    public Color AccentColor => Color.FromArgb(AccentHex);
}
