namespace AkilliDosyaDonusturucu.Core.Models;

/// <summary>
/// Desteklenen ve ileride genişletilebilecek dosya kategorileri.
/// MVP kapsamında Image ve Audio aktiftir; Video ve Document gelecek modüller için ayrılmıştır.
/// </summary>
public enum FileCategory
{
    Unknown = 0,
    Image = 1,
    Audio = 2,
    Video = 3,
    Document = 4
}
