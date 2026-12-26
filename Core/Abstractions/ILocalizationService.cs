using System.ComponentModel;
using AkilliDosyaDonusturucu.Core.Models;

namespace AkilliDosyaDonusturucu.Core.Abstractions;

public interface ILocalizationService : INotifyPropertyChanged
{
    string CurrentLanguageCode { get; }
    LanguageOption CurrentLanguage { get; }
    IReadOnlyList<LanguageOption> SupportedLanguages { get; }

    string this[string key] { get; }

    string Get(string key);
    string Format(string key, params object[] args);
    void SetLanguage(string languageCode, bool persist = true);
}
