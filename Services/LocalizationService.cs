using System.ComponentModel;
using System.Globalization;
using AkilliDosyaDonusturucu.Core.Abstractions;
using AkilliDosyaDonusturucu.Core.Models;

namespace AkilliDosyaDonusturucu.Services;

/// <summary>
/// 12 popüler dili destekleyen, cihaz dilini otomatik algılayan (desteklenmiyorsa İngilizce açan)
/// ve anlık UI güncellemesi sağlayan çoklu dil servisi.
/// </summary>
public sealed class LocalizationService : ILocalizationService
{
    private const string LanguagePreferenceKey = "smart_converter_language_code";

    private readonly Dictionary<string, Dictionary<string, string>> _translations;
    private LanguageOption _currentLanguage;

    public event PropertyChangedEventHandler? PropertyChanged;

    public IReadOnlyList<LanguageOption> SupportedLanguages { get; } = new[]
    {
        new LanguageOption("tr", "Türkçe", "Turkish"),
        new LanguageOption("en", "English", "English"),
        new LanguageOption("zh", "中文", "Chinese"),
        new LanguageOption("es", "Español", "Spanish"),
        new LanguageOption("de", "Deutsch", "German"),
        new LanguageOption("fr", "Français", "French"),
        new LanguageOption("ar", "العربية", "Arabic"),
        new LanguageOption("ru", "Русский", "Russian"),
        new LanguageOption("pt", "Português", "Portuguese"),
        new LanguageOption("ja", "日本語", "Japanese"),
        new LanguageOption("ko", "한국어", "Korean"),
        new LanguageOption("hi", "हिन्दी", "Hindi")
    };

    public string CurrentLanguageCode => _currentLanguage.Code;
    public LanguageOption CurrentLanguage => _currentLanguage;

    public string this[string key] => Get(key);

    public LocalizationService()
    {
        _translations = BuildTranslations();

        // 1) Kullanıcı daha önce dil seçtiyse onu kullan
        var saved = Preferences.Default.Get(LanguagePreferenceKey, string.Empty);
        if (!string.IsNullOrWhiteSpace(saved) && _translations.ContainsKey(saved))
        {
            _currentLanguage = SupportedLanguages.First(l => l.Code == saved);
            return;
        }

        // 2) Cihaz dilini algıla (ör. zh -> Çince); desteklenmiyorsa İngilizce ("en")
        var deviceCode = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.ToLowerInvariant();
        var resolvedCode = _translations.ContainsKey(deviceCode) ? deviceCode : "en";
        _currentLanguage = SupportedLanguages.First(l => l.Code == resolvedCode);
    }

    public string Get(string key)
    {
        if (_translations.TryGetValue(_currentLanguage.Code, out var dict) &&
            dict.TryGetValue(key, out var value))
            return value;

        if (_translations["en"].TryGetValue(key, out var fallback))
            return fallback;

        return key;
    }

    public string Format(string key, params object[] args)
    {
        var template = Get(key);
        try
        {
            return string.Format(template, args);
        }
        catch
        {
            return template;
        }
    }

    public void SetLanguage(string languageCode, bool persist = true)
    {
        var normalized = languageCode.Trim().ToLowerInvariant();
        if (!_translations.ContainsKey(normalized))
            normalized = "en";

        var next = SupportedLanguages.First(l => l.Code == normalized);
        if (persist)
            Preferences.Default.Set(LanguagePreferenceKey, next.Code);

        if (_currentLanguage.Code == next.Code)
            return;

        _currentLanguage = next;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentLanguageCode)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentLanguage)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(string.Empty));
    }

    private static Dictionary<string, Dictionary<string, string>> BuildTranslations() => new()
    {
        ["tr"] = new()
        {
            ["AppTitle"] = "Akıllı Dosya Dönüştürücü",
            ["InitialStatus"] = "Görsel, ses veya video dosyası seçerek hemen başlayın.",
            ["Clear"] = "Temizle",
            ["UploadTitle"] = "Dosya veya Klasör Yükle",
            ["UploadSubtitle"] = "Görsel, ses ve video formatlarını otomatik algılar.",
            ["PickFile"] = "Dosya Seç",
            ["PickFolder"] = "Klasör Seç",
            ["TargetFormat"] = "Hedef Format",
            ["StartConvert"] = "Dönüştürmeyi Başlat",
            ["CancelConvert"] = "İşlemi İptal Et",
            ["ResultsTitle"] = "Dönüşüm Sonuçları",
            ["Save"] = "Kaydet",
            ["SaveAll"] = "Tümünü Kaydet",
            ["SaveAllPromptTitle"] = "Nasıl Kaydedilsin?",
            ["SaveSameFolder"] = "Aynı Klasöre Kaydet",
            ["SaveSeparateFolders"] = "Türlere Göre Ayrı Klasörlere Kaydet",
            ["BatchSavedMessage"] = "{0} dosya seçilen klasöre kaydedildi.",
            ["Share"] = "Paylaş",
            ["Skip"] = "Atla",
            ["Next"] = "İleri",
            ["Start"] = "Başla",
            ["Continue"] = "Devam Et",
            ["ChooseLanguageTitle"] = "Dil Seçin",
            ["ChooseLanguageSubtitle"] = "Uygulamayı kullanmak istediğiniz dili seçebilirsiniz.",
            ["SettingsTitle"] = "Ayarlar",
            ["LanguageLabel"] = "Uygulama Dili",
            ["AppVersionLabel"] = "Uygulama Sürümü",
            ["ContactLabel"] = "İletişim & Geri Bildirim",
            ["Close"] = "Kapat",
            ["CategoryImage"] = "Görsel Dosyaları",
            ["CategoryAudio"] = "Ses Dosyaları",
            ["CategoryVideo"] = "Video Dosyaları",
            ["CategoryDefault"] = "Seçili Dosyalar",
            ["AudioMp3Note"] = "Not: MP3 dosyaları kaynak olarak dönüştürülebilir; hafif APK için MP3 çıktı kodlama kapalıdır (WAV / M4A önerilir).",
            ["SettingsBannerAdLabel"] = "Reklam Şeridi • Banner (320×50)",
            ["RewardedAdTitle"] = "Ödüllü Reklam",
            ["RewardedAdSubtitle"] = "Reklam tamamlandığında dosyanız hemen kaydedilecek...",
            ["RewardedAdCountdown"] = "Kalan süre: {0} sn",
            ["MixedTypesTitle"] = "Farklı Türde Dosyalar Bulundu",
            ["MixedTypesMessage"] = "Seçilen klasörde birden fazla dosya türü bulundu ({0}). Aynı anda yalnızca tek bir kategori dönüştürülebilir. İlk algılanan tür ({1}) yüklendi, diğer {2} dosya atlandı.",
            ["SavedAlertTitle"] = "Kaydedildi",
            ["SavedMessage"] = "Dosya başarıyla kaydedildi: {0}",
            ["SaveFailed"] = "Kaydetme başarısız: {0}",
            ["ScanningFolder"] = "Klasör taranıyor...",
            ["FolderEmpty"] = "Klasörde desteklenen medya dosyası bulunamadı veya seçim iptal edildi.",
            ["ReadyFiles"] = "{0} dosya hazır. Hedef formatı seçip dönüştürebilirsiniz.",
            ["ReadyFilesSkipped"] = "{0} dosya hazır ({1} uyumsuz/farklı tür dosya atlandı).",
            ["ClearedStatus"] = "Liste temizlendi. Yeni dosya veya klasör seçebilirsiniz.",
            ["Ok"] = "Tamam",
            ["Card1Badge"] = "GİZLİLİK & HIZ",
            ["Card1Title"] = "%100 Çevrimdışı ve Sunucusuz",
            ["Card1Desc"] = "Dosyalarınız hiçbir sunucuya yüklenmez. Tüm dönüşümler tamamen cihazınızda, internet olmadan güvenle yapılır.",
            ["Card2Badge"] = "AKILLI ALGILAMA",
            ["Card2Title"] = "Yalnızca Uyumlu Formatlar",
            ["Card2Desc"] = "Görsel, ses veya video seçin ya da başka uygulamadan paylaşın. Sistem formatı otomatik tanır ve uyumlu hedefleri sunar.",
            ["Card3Badge"] = "TOPLU İŞLEM",
            ["Card3Title"] = "Klasör Yükle & Tasarrufu Gör",
            ["Card3Desc"] = "Tek dokunuşla klasör yükleyin, boyut tasarrufu yüzdesini görün ve tek dokunuşla kaydedip paylaşın."
        },
        ["en"] = new()
        {
            ["AppTitle"] = "Smart File Converter",
            ["InitialStatus"] = "Select an image, audio, or video file to get started.",
            ["Clear"] = "Clear",
            ["UploadTitle"] = "Upload File or Folder",
            ["UploadSubtitle"] = "Automatically detects image, audio, and video formats.",
            ["PickFile"] = "Select File",
            ["PickFolder"] = "Select Folder",
            ["TargetFormat"] = "Target Format",
            ["StartConvert"] = "Start Conversion",
            ["CancelConvert"] = "Cancel",
            ["ResultsTitle"] = "Conversion Results",
            ["Save"] = "Save",
            ["SaveAll"] = "Save All",
            ["SaveAllPromptTitle"] = "How should files be saved?",
            ["SaveSameFolder"] = "Save to Same Folder",
            ["SaveSeparateFolders"] = "Separate Folders by Type",
            ["BatchSavedMessage"] = "{0} file(s) saved to the selected folder.",
            ["Share"] = "Share",
            ["Skip"] = "Skip",
            ["Next"] = "Next",
            ["Start"] = "Get Started",
            ["Continue"] = "Continue",
            ["ChooseLanguageTitle"] = "Choose Language",
            ["ChooseLanguageSubtitle"] = "Select your preferred language for the app.",
            ["SettingsTitle"] = "Settings",
            ["LanguageLabel"] = "App Language",
            ["AppVersionLabel"] = "App Version",
            ["ContactLabel"] = "Contact & Feedback",
            ["Close"] = "Close",
            ["CategoryImage"] = "Image Files",
            ["CategoryAudio"] = "Audio Files",
            ["CategoryVideo"] = "Video Files",
            ["CategoryDefault"] = "Selected Files",
            ["AudioMp3Note"] = "Note: MP3 files can be converted as input; MP3 encoding is disabled to keep the app lightweight (WAV / M4A recommended).",
            ["SettingsBannerAdLabel"] = "Ad Banner Strip • (320×50)",
            ["RewardedAdTitle"] = "Rewarded Ad",
            ["RewardedAdSubtitle"] = "Your file will be saved right after this short ad...",
            ["RewardedAdCountdown"] = "Remaining: {0}s",
            ["MixedTypesTitle"] = "Mixed File Types Detected",
            ["MixedTypesMessage"] = "Multiple file types were found in the folder ({0}). Only one category can be converted at a time. Loaded {1} and skipped {2} other file(s).",
            ["SavedAlertTitle"] = "Saved",
            ["SavedMessage"] = "File saved successfully: {0}",
            ["SaveFailed"] = "Save failed: {0}",
            ["ScanningFolder"] = "Scanning folder...",
            ["FolderEmpty"] = "No supported media files found in the folder or selection cancelled.",
            ["ReadyFiles"] = "{0} file(s) ready. Choose a target format to convert.",
            ["ReadyFilesSkipped"] = "{0} file(s) ready ({1} incompatible/different type skipped).",
            ["ClearedStatus"] = "List cleared. You can select new files or a folder.",
            ["Ok"] = "OK",
            ["Card1Badge"] = "PRIVACY & SPEED",
            ["Card1Title"] = "100% Offline & Serverless",
            ["Card1Desc"] = "Your files are never uploaded to any server. All conversions happen privately on your device without internet.",
            ["Card2Badge"] = "SMART DETECTION",
            ["Card2Title"] = "Compatible Formats Only",
            ["Card2Desc"] = "Pick images, audio, or videos or share from another app. Formats are detected automatically with matching targets.",
            ["Card3Badge"] = "BATCH MODE",
            ["Card3Title"] = "Load Folders & See Savings",
            ["Card3Desc"] = "Load an entire folder in one tap, see file size savings percentage, and save or share instantly."
        },
        ["zh"] = new()
        {
            ["AppTitle"] = "智能文件转换器",
            ["InitialStatus"] = "选择图片、音频或视频文件开始转换。",
            ["Clear"] = "清除",
            ["UploadTitle"] = "上传文件或文件夹",
            ["UploadSubtitle"] = "自动识别图片、音频和视频格式。",
            ["PickFile"] = "选择文件",
            ["PickFolder"] = "选择文件夹",
            ["TargetFormat"] = "目标格式",
            ["StartConvert"] = "开始转换",
            ["CancelConvert"] = "取消",
            ["ResultsTitle"] = "转换结果",
            ["Save"] = "保存",
            ["Share"] = "分享",
            ["Skip"] = "跳过",
            ["Next"] = "下一步",
            ["Start"] = "开始使用",
            ["Continue"] = "继续",
            ["ChooseLanguageTitle"] = "选择语言",
            ["ChooseLanguageSubtitle"] = "选择您偏好的应用语言。",
            ["SettingsTitle"] = "设置",
            ["LanguageLabel"] = "应用语言",
            ["AppVersionLabel"] = "应用版本",
            ["ContactLabel"] = "联系与反馈",
            ["Close"] = "关闭",
            ["CategoryImage"] = "图片文件",
            ["CategoryAudio"] = "音频文件",
            ["CategoryVideo"] = "视频文件",
            ["CategoryDefault"] = "已选文件",
            ["MixedTypesTitle"] = "检测到多种文件类型",
            ["MixedTypesMessage"] = "文件夹中包含多种文件类型（{0}）。每次只能转换同一类别，已加载 {1}，跳过其他 {2} 个文件。",
            ["SavedAlertTitle"] = "已保存",
            ["SavedMessage"] = "文件已保存：{0}",
            ["Ok"] = "确定",
            ["Card1Badge"] = "隐私与速度",
            ["Card1Title"] = "100% 离线无服务器",
            ["Card1Desc"] = "您的文件不会上传到任何服务器，所有转换均在设备本地安全完成。",
            ["Card2Badge"] = "智能识别",
            ["Card2Title"] = "仅显示兼容格式",
            ["Card2Desc"] = "选择或分享图片、音频、视频，自动识别并列出可用目标格式。",
            ["Card3Badge"] = "批量转换",
            ["Card3Title"] = "文件夹批量处理",
            ["Card3Desc"] = "一键导入文件夹，查看体积节省比例并即时保存分享。"
        },
        ["es"] = new()
        {
            ["AppTitle"] = "Conversor Inteligente",
            ["InitialStatus"] = "Selecciona una imagen, audio o video para comenzar.",
            ["Clear"] = "Limpiar",
            ["UploadTitle"] = "Subir Archivo o Carpeta",
            ["UploadSubtitle"] = "Detecta automáticamente formatos de imagen, audio y video.",
            ["PickFile"] = "Elegir Archivo",
            ["PickFolder"] = "Elegir Carpeta",
            ["TargetFormat"] = "Formato de Destino",
            ["StartConvert"] = "Iniciar Conversión",
            ["CancelConvert"] = "Cancelar",
            ["ResultsTitle"] = "Resultados",
            ["Save"] = "Guardar",
            ["Share"] = "Compartir",
            ["Skip"] = "Omitir",
            ["Next"] = "Siguiente",
            ["Start"] = "Empezar",
            ["Continue"] = "Continuar",
            ["ChooseLanguageTitle"] = "Elige el Idioma",
            ["ChooseLanguageSubtitle"] = "Selecciona tu idioma preferido para la aplicación.",
            ["SettingsTitle"] = "Ajustes",
            ["LanguageLabel"] = "Idioma de la App",
            ["AppVersionLabel"] = "Versión",
            ["ContactLabel"] = "Contacto y Soporte",
            ["Close"] = "Cerrar",
            ["CategoryImage"] = "Imágenes",
            ["CategoryAudio"] = "Audios",
            ["CategoryVideo"] = "Videos",
            ["MixedTypesTitle"] = "Tipos de Archivo Mezclados",
            ["MixedTypesMessage"] = "Se encontraron varios tipos de archivo ({0}). Solo se puede convertir una categoría a la vez. Se cargó {1} y se omitieron {2}.",
            ["SavedAlertTitle"] = "Guardado",
            ["SavedMessage"] = "Archivo guardado en: {0}",
            ["Ok"] = "Aceptar",
            ["Card1Badge"] = "PRIVACIDAD",
            ["Card1Title"] = "100% Sin Conexión",
            ["Card1Desc"] = "Tus archivos nunca se suben a servidores. Todo se procesa localmente en tu dispositivo.",
            ["Card2Badge"] = "DETECCIÓN INTELIGENTE",
            ["Card2Title"] = "Solo Formatos Compatibles",
            ["Card2Desc"] = "Selecciona o comparte imágenes, audios o videos y ve solo los destinos compatibles.",
            ["Card3Badge"] = "POR LOTES",
            ["Card3Title"] = "Carga Carpetas Completas",
            ["Card3Desc"] = "Convierte carpetas enteras, mira el ahorro de tamaño y guarda o comparte al instante."
        },
        ["de"] = new()
        {
            ["AppTitle"] = "Smarter Dateikonverter",
            ["InitialStatus"] = "Wähle ein Bild, Audio oder Video aus, um zu starten.",
            ["Clear"] = "Leeren",
            ["UploadTitle"] = "Datei oder Ordner laden",
            ["UploadSubtitle"] = "Erkennt Bild-, Audio- und Videoformate automatisch.",
            ["PickFile"] = "Datei wählen",
            ["PickFolder"] = "Ordner wählen",
            ["TargetFormat"] = "Zielformat",
            ["StartConvert"] = "Konvertierung starten",
            ["CancelConvert"] = "Abbrechen",
            ["ResultsTitle"] = "Ergebnisse",
            ["Save"] = "Speichern",
            ["Share"] = "Teilen",
            ["Skip"] = "Überspringen",
            ["Next"] = "Weiter",
            ["Start"] = "Starten",
            ["Continue"] = "Weiter",
            ["ChooseLanguageTitle"] = "Sprache wählen",
            ["ChooseLanguageSubtitle"] = "Wähle deine bevorzugte App-Sprache.",
            ["SettingsTitle"] = "Einstellungen",
            ["LanguageLabel"] = "App-Sprache",
            ["AppVersionLabel"] = "App-Version",
            ["ContactLabel"] = "Kontakt & Feedback",
            ["Close"] = "Schließen",
            ["MixedTypesTitle"] = "Gemischte Dateitypen erkannt",
            ["MixedTypesMessage"] = "Im Ordner wurden verschiedene Dateitypen gefunden ({0}). Es kann nur eine Kategorie gleichzeitig konvertiert werden. {1} geladen, {2} übersprungen.",
            ["SavedAlertTitle"] = "Gespeichert",
            ["SavedMessage"] = "Erfolgreich gespeichert: {0}",
            ["Ok"] = "OK",
            ["Card1Badge"] = "DATENSCHUTZ",
            ["Card1Title"] = "100% Offline & Lokal",
            ["Card1Desc"] = "Deine Dateien verlassen niemals dein Gerät. Alle Konvertierungen laufen ohne Server.",
            ["Card2Badge"] = "INTELLIGENT",
            ["Card2Title"] = "Nur passende Formate",
            ["Card2Desc"] = "Wähle oder teile Medien — die App erkennt das Format und zeigt nur kompatible Ziele.",
            ["Card3Badge"] = "STAPELVERARBEITUNG",
            ["Card3Title"] = "Ganze Ordner konvertieren",
            ["Card3Desc"] = "Lade komplette Ordner, sieh die Größenersparnis und teile mit einem Tipp."
        },
        ["fr"] = new()
        {
            ["AppTitle"] = "Convertisseur Intelligent",
            ["InitialStatus"] = "Sélectionnez une image, un audio ou une vidéo pour commencer.",
            ["Clear"] = "Effacer",
            ["UploadTitle"] = "Charger Fichier ou Dossier",
            ["UploadSubtitle"] = "Détecte automatiquement les formats image, audio et vidéo.",
            ["PickFile"] = "Choisir Fichier",
            ["PickFolder"] = "Choisir Dossier",
            ["TargetFormat"] = "Format Cible",
            ["StartConvert"] = "Lancer la Conversion",
            ["CancelConvert"] = "Annuler",
            ["ResultsTitle"] = "Résultats",
            ["Save"] = "Enregistrer",
            ["Share"] = "Partager",
            ["Skip"] = "Passer",
            ["Next"] = "Suivant",
            ["Start"] = "Commencer",
            ["Continue"] = "Continuer",
            ["ChooseLanguageTitle"] = "Choisir la Langue",
            ["ChooseLanguageSubtitle"] = "Sélectionnez la langue de l'application.",
            ["SettingsTitle"] = "Paramètres",
            ["LanguageLabel"] = "Langue",
            ["AppVersionLabel"] = "Version",
            ["ContactLabel"] = "Contact & Support",
            ["Close"] = "Fermer",
            ["MixedTypesTitle"] = "Types de Fichiers Mixtes",
            ["MixedTypesMessage"] = "Plusieurs types de fichiers trouvés ({0}). Une seule catégorie peut être convertie à la fois. {1} chargé, {2} ignoré(s).",
            ["SavedAlertTitle"] = "Enregistré",
            ["SavedMessage"] = "Fichier enregistré : {0}",
            ["Ok"] = "OK",
            ["Card1Badge"] = "CONFIDENTIALITÉ",
            ["Card1Title"] = "100% Hors Ligne",
            ["Card1Desc"] = "Vos fichiers ne sont jamais envoyés sur un serveur. Tout reste sur votre appareil.",
            ["Card2Badge"] = "DÉTECTION AUTO",
            ["Card2Title"] = "Formats Compatibles Uniquement",
            ["Card2Desc"] = "Sélectionnez ou partagez vos médias pour voir uniquement les formats compatibles.",
            ["Card3Badge"] = "TRAITEMENT PAR LOT",
            ["Card3Title"] = "Dossiers & Économie d'Espace",
            ["Card3Desc"] = "Importez un dossier entier, voyez la réduction de taille et partagez en un clic."
        },
        ["ar"] = new()
        {
            ["AppTitle"] = "محول الملفات الذكي",
            ["InitialStatus"] = "اختر صورة أو ملفًا صوتيًا أو فيديو للبدء.",
            ["Clear"] = "مسح",
            ["UploadTitle"] = "تحميل ملف أو مجلد",
            ["UploadSubtitle"] = "يتعرف تلقائيًا على صيغ الصور والصوت والفيديو.",
            ["PickFile"] = "اختر ملفًا",
            ["PickFolder"] = "اختر مجلدًا",
            ["TargetFormat"] = "الصيغة المستهدفة",
            ["StartConvert"] = "بدء التحويل",
            ["CancelConvert"] = "إلغاء",
            ["ResultsTitle"] = "نتائج التحويل",
            ["Save"] = "حفظ",
            ["Share"] = "مشاركة",
            ["Skip"] = "تخطي",
            ["Next"] = "التالي",
            ["Start"] = "ابدأ",
            ["Continue"] = "متابعة",
            ["ChooseLanguageTitle"] = "اختر اللغة",
            ["ChooseLanguageSubtitle"] = "اختر اللغة المفضلة للتطبيق.",
            ["SettingsTitle"] = "الإعدادات",
            ["LanguageLabel"] = "لغة التطبيق",
            ["AppVersionLabel"] = "إصدار التطبيق",
            ["ContactLabel"] = "التواصل والدعم",
            ["Close"] = "إغلاق",
            ["MixedTypesTitle"] = "تم اكتشاف أنواع ملفات مختلطة",
            ["MixedTypesMessage"] = "يحتوي المجلد على أكثر من نوع ملف ({0}). يمكن تحويل فئة واحدة فقط في كل مرة.",
            ["SavedAlertTitle"] = "تم الحفظ",
            ["SavedMessage"] = "تم حفظ الملف بنجاح: {0}",
            ["Ok"] = "حسنًا",
            ["Card1Badge"] = "الخصوصية والسرعة",
            ["Card1Title"] = "يعمل 100% دون إنترنت",
            ["Card1Desc"] = "لا يتم رفع ملفاتك إلى أي خادم. جميع التحويلات تتم محليًا على جهازك.",
            ["Card2Badge"] = "كشف ذكي",
            ["Card2Title"] = "صيغ متوافقة فقط",
            ["Card2Desc"] = "اختر أو شارك ملفاتك وسيتم عرض الصيغ المتوافقة فقط تلقائيًا.",
            ["Card3Badge"] = "تحويل جماعي",
            ["Card3Title"] = "تحويل المجلدات بلمسة واحدة",
            ["Card3Desc"] = "حمّل مجلدًا كاملًا وشاهد نسبة التوفير في الحجم وشارك فورًا."
        },
        ["ru"] = new()
        {
            ["AppTitle"] = "Умный Конвертер Файлов",
            ["InitialStatus"] = "Выберите изображение, аудио или видео для начала.",
            ["Clear"] = "Очистить",
            ["UploadTitle"] = "Загрузить файл или папку",
            ["UploadSubtitle"] = "Автоматически определяет форматы фото, аудио и видео.",
            ["PickFile"] = "Выбрать файл",
            ["PickFolder"] = "Выбрать папку",
            ["TargetFormat"] = "Целевой формат",
            ["StartConvert"] = "Начать конвертацию",
            ["CancelConvert"] = "Отмена",
            ["ResultsTitle"] = "Результаты",
            ["Save"] = "Сохранить",
            ["Share"] = "Поделиться",
            ["Skip"] = "Пропустить",
            ["Next"] = "Далее",
            ["Start"] = "Начать",
            ["Continue"] = "Продолжить",
            ["ChooseLanguageTitle"] = "Выберите язык",
            ["ChooseLanguageSubtitle"] = "Выберите удобный язык интерфейса.",
            ["SettingsTitle"] = "Настройки",
            ["LanguageLabel"] = "Язык приложения",
            ["AppVersionLabel"] = "Версия",
            ["ContactLabel"] = "Связаться с нами",
            ["Close"] = "Закрыть",
            ["MixedTypesTitle"] = "Обнаружены разные типы файлов",
            ["MixedTypesMessage"] = "В папке найдены файлы разных типов ({0}). За один раз можно конвертировать только одну категорию.",
            ["SavedAlertTitle"] = "Сохранено",
            ["SavedMessage"] = "Файл сохранён: {0}",
            ["Ok"] = "ОК",
            ["Card1Badge"] = "ПРИВАТНОСТЬ",
            ["Card1Title"] = "100% Офлайн на устройстве",
            ["Card1Desc"] = "Файлы не отправляются на серверы. Вся обработка происходит локально и безопасно.",
            ["Card2Badge"] = "УМНЫЙ ВЫБОР",
            ["Card2Title"] = "Только совместимые форматы",
            ["Card2Desc"] = "Выберите или поделитесь медиафайлом — приложение само подберёт нужные форматы.",
            ["Card3Badge"] = "ПАКЕТНЫЙ РЕЖИМ",
            ["Card3Title"] = "Загрузка целых папок",
            ["Card3Desc"] = "Загружайте папки, отслеживайте экономию места и сохраняйте в одно касание."
        },
        ["pt"] = new()
        {
            ["AppTitle"] = "Conversor Inteligente",
            ["InitialStatus"] = "Selecione uma imagem, áudio ou vídeo para começar.",
            ["Clear"] = "Limpar",
            ["UploadTitle"] = "Carregar Arquivo ou Pasta",
            ["UploadSubtitle"] = "Detecta automaticamente formatos de imagem, áudio e vídeo.",
            ["PickFile"] = "Escolher Arquivo",
            ["PickFolder"] = "Escolher Pasta",
            ["TargetFormat"] = "Formato de Destino",
            ["StartConvert"] = "Iniciar Conversão",
            ["CancelConvert"] = "Cancelar",
            ["ResultsTitle"] = "Resultados",
            ["Save"] = "Salvar",
            ["Share"] = "Compartilhar",
            ["Skip"] = "Pular",
            ["Next"] = "Próximo",
            ["Start"] = "Começar",
            ["Continue"] = "Continuar",
            ["ChooseLanguageTitle"] = "Escolher Idioma",
            ["ChooseLanguageSubtitle"] = "Selecione seu idioma preferido.",
            ["SettingsTitle"] = "Configurações",
            ["LanguageLabel"] = "Idioma do App",
            ["AppVersionLabel"] = "Versão",
            ["ContactLabel"] = "Contato e Feedback",
            ["Close"] = "Fechar",
            ["MixedTypesTitle"] = "Tipos de Arquivo Mistos",
            ["MixedTypesMessage"] = "Foram encontrados vários tipos de arquivo ({0}). Apenas uma categoria pode ser convertida por vez.",
            ["SavedAlertTitle"] = "Salvo",
            ["SavedMessage"] = "Arquivo salvo em: {0}",
            ["Ok"] = "OK",
            ["Card1Badge"] = "PRIVACIDADE",
            ["Card1Title"] = "100% Offline e Local",
            ["Card1Desc"] = "Seus arquivos nunca vão para servidores. Tudo acontece no seu aparelho.",
            ["Card2Badge"] = "DETECÇÃO SMART",
            ["Card2Title"] = "Apenas Formatos Compatíveis",
            ["Card2Desc"] = "Escolha ou compartilhe mídias e veja somente os destinos compatíveis.",
            ["Card3Badge"] = "EM LOTE",
            ["Card3Title"] = "Pastas e Economia de Espaço",
            ["Card3Desc"] = "Carregue pastas inteiras, veja a economia de tamanho e salve com um toque."
        },
        ["ja"] = new()
        {
            ["AppTitle"] = "スマートファイル変換",
            ["InitialStatus"] = "画像・音声・動画ファイルを選択してください。",
            ["Clear"] = "クリア",
            ["UploadTitle"] = "ファイルまたはフォルダを選択",
            ["UploadSubtitle"] = "画像・音声・動画フォーマットを自動判定します。",
            ["PickFile"] = "ファイル選択",
            ["PickFolder"] = "フォルダ選択",
            ["TargetFormat"] = "変換先フォーマット",
            ["StartConvert"] = "変換を開始",
            ["CancelConvert"] = "キャンセル",
            ["ResultsTitle"] = "変換結果",
            ["Save"] = "保存",
            ["Share"] = "共有",
            ["Skip"] = "スキップ",
            ["Next"] = "次へ",
            ["Start"] = "はじめる",
            ["Continue"] = "続ける",
            ["ChooseLanguageTitle"] = "言語を選択",
            ["ChooseLanguageSubtitle"] = "アプリで使用する言語を選んでください。",
            ["SettingsTitle"] = "設定",
            ["LanguageLabel"] = "アプリ言語",
            ["AppVersionLabel"] = "バージョン",
            ["ContactLabel"] = "お問い合わせ",
            ["Close"] = "閉じる",
            ["MixedTypesTitle"] = "異なるファイル形式が混在しています",
            ["MixedTypesMessage"] = "フォルダ内に複数の種類（{0}）が見つかりました。一度に変換できるのは1種類のみです。",
            ["SavedAlertTitle"] = "保存完了",
            ["SavedMessage"] = "保存しました: {0}",
            ["Ok"] = "OK",
            ["Card1Badge"] = "プライバシー",
            ["Card1Title"] = "100% オフライン処理",
            ["Card1Desc"] = "ファイルはサーバーに送信されず、すべて端末内で安全に変換されます。",
            ["Card2Badge"] = "自動判定",
            ["Card2Title"] = "対応フォーマットのみ表示",
            ["Card2Desc"] = "メディアを選ぶだけで互換性のある変換先のみを自動で提案します。",
            ["Card3Badge"] = "一括変換",
            ["Card3Title"] = "フォルダ一括＆容量削減",
            ["Card3Desc"] = "フォルダごと読み込み、削減率を確認してすぐに保存・共有できます。"
        },
        ["ko"] = new()
        {
            ["AppTitle"] = "스마트 파일 변환기",
            ["InitialStatus"] = "이미지, 오디오 또는 비디오 파일을 선택하세요.",
            ["Clear"] = "지우기",
            ["UploadTitle"] = "파일 또는 폴더 불러오기",
            ["UploadSubtitle"] = "이미지, 오디오, 비디오 형식을 자동으로 감지합니다.",
            ["PickFile"] = "파일 선택",
            ["PickFolder"] = "폴더 선택",
            ["TargetFormat"] = "변환 형식",
            ["StartConvert"] = "변환 시작",
            ["CancelConvert"] = "취소",
            ["ResultsTitle"] = "변환 결과",
            ["Save"] = "저장",
            ["Share"] = "공유",
            ["Skip"] = "건너뛰기",
            ["Next"] = "다음",
            ["Start"] = "시작하기",
            ["Continue"] = "계속",
            ["ChooseLanguageTitle"] = "언어 선택",
            ["ChooseLanguageSubtitle"] = "앱에서 사용할 언어를 선택하세요.",
            ["SettingsTitle"] = "설정",
            ["LanguageLabel"] = "앱 언어",
            ["AppVersionLabel"] = "앱 버전",
            ["ContactLabel"] = "문의 및 피드백",
            ["Close"] = "닫기",
            ["MixedTypesTitle"] = "서로 다른 파일 유형 감지됨",
            ["MixedTypesMessage"] = "폴더에 여러 유형({0})의 파일이 있습니다. 한 번에 하나의 유형만 변환할 수 있습니다.",
            ["SavedAlertTitle"] = "저장 완료",
            ["SavedMessage"] = "저장되었습니다: {0}",
            ["Ok"] = "확인",
            ["Card1Badge"] = "개인정보 보호",
            ["Card1Title"] = "100% 오프라인 변환",
            ["Card1Desc"] = "파일이 서버로 전송되지 않으며 모든 변환이 기기에서 안전하게 처리됩니다.",
            ["Card2Badge"] = "스마트 감지",
            ["Card2Title"] = "호환 형식만 표시",
            ["Card2Desc"] = "파일을 선택하거나 공유하면 호환되는 대상 형식만 자동으로 표시됩니다.",
            ["Card3Badge"] = "일괄 변환",
            ["Card3Title"] = "폴더 일괄 변환 & 용량 절약",
            ["Card3Desc"] = "폴더를 한 번에 불러오고 용량 절감률을 확인한 뒤 바로 저장·공유하세요."
        },
        ["hi"] = new()
        {
            ["AppTitle"] = "स्मार्ट फ़ाइल कन्वर्टर",
            ["InitialStatus"] = "शुरू करने के लिए कोई इमेज, ऑडियो या वीडियो फ़ाइल चुनें।",
            ["Clear"] = "साफ़ करें",
            ["UploadTitle"] = "फ़ाइल या फ़ोल्डर चुनें",
            ["UploadSubtitle"] = "इमेज, ऑडियो और वीडियो फ़ॉर्मेट अपने आप पहचानता है।",
            ["PickFile"] = "फ़ाइल चुनें",
            ["PickFolder"] = "फ़ोल्डर चुनें",
            ["TargetFormat"] = "लक्ष्य फ़ॉर्मेट",
            ["StartConvert"] = "कन्वर्ज़न शुरू करें",
            ["CancelConvert"] = "रद्द करें",
            ["ResultsTitle"] = "परिणाम",
            ["Save"] = "सहेजें",
            ["Share"] = "शेयर करें",
            ["Skip"] = "छोड़ें",
            ["Next"] = "आगे",
            ["Start"] = "शुरू करें",
            ["Continue"] = "जारी रखें",
            ["ChooseLanguageTitle"] = "भाषा चुनें",
            ["ChooseLanguageSubtitle"] = "ऐप के लिए अपनी पसंदीदा भाषा चुनें।",
            ["SettingsTitle"] = "सेटिंग्स",
            ["LanguageLabel"] = "ऐप की भाषा",
            ["AppVersionLabel"] = "ऐप वर्ज़न",
            ["ContactLabel"] = "संपर्क और फ़ीडबैक",
            ["Close"] = "बंद करें",
            ["MixedTypesTitle"] = "अलग-अलग फ़ाइल प्रकार मिले",
            ["MixedTypesMessage"] = "फ़ोल्डर में एक से अधिक प्रकार की फ़ाइलें ({0}) मिलीं। एक समय में केवल एक श्रेणी बदली जा सकती है।",
            ["SavedAlertTitle"] = "सहेजा गया",
            ["SavedMessage"] = "फ़ाइल सफलतापूर्वक सहेजी गई: {0}",
            ["Ok"] = "ठीक है",
            ["Card1Badge"] = "गोपनीयता",
            ["Card1Title"] = "100% ऑफ़लाइन और सुरक्षित",
            ["Card1Desc"] = "आपकी फ़ाइलें किसी सर्वर पर नहीं जातीं, सब कुछ आपके डिवाइस पर होता है।",
            ["Card2Badge"] = "स्मार्ट पहचान",
            ["Card2Title"] = "केवल संगत फ़ॉर्मेट",
            ["Card2Desc"] = "मीडिया चुनें या शेयर करें, ऐप केवल उपयुक्त लक्ष्य फ़ॉर्मेट दिखाता है।",
            ["Card3Badge"] = "बैच मोड",
            ["Card3Title"] = "फ़ोल्डर लोड करें और बचत देखें",
            ["Card3Desc"] = "पूरा फ़ोल्डर एक साथ बदलें, आकार में बचत देखें और तुरंत सहेजें।"
        }
    };
}
