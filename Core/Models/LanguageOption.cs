namespace AkilliDosyaDonusturucu.Core.Models;

public sealed record LanguageOption(
    string Code,
    string NativeName,
    string EnglishName)
{
    public string DisplayLabel => NativeName == EnglishName
        ? NativeName
        : $"{NativeName} ({EnglishName})";
}
