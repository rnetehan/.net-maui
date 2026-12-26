using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;
using AkilliDosyaDonusturucu.Core.Abstractions;
using AkilliDosyaDonusturucu.Core.Models;

namespace AkilliDosyaDonusturucu.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private const string OnboardingSeenKey = "smart_converter_onboarding_seen_v2";
    private const string SupportEmailAddress = "metehantambas4116@gmail.com";

    private readonly IFileStorageService _storageService;
    private readonly IFileDetectionService _detectionService;
    private readonly IFileFormatRegistry _formatRegistry;
    private readonly IConversionQueueService _queueService;
    private readonly IShareIntentService _shareIntentService;
    private readonly IMonetizationService _monetizationService;
    private readonly ILocalizationService _localization;
    private readonly IMediaPermissionService _permissionService;

    private bool _isConverting;
    private double _overallProgress;
    private string _statusMessage;
    private bool _showOnboardingCards;
    private bool _showOnboardingLanguage;
    private int _onboardingPosition;
    private bool _isFolderSelection;
    private bool _showSettingsModal;
    private bool _isShowingRewardedAd;
    private string _rewardedAdCountdownText = string.Empty;
    private LanguageOption _selectedLanguage;

    public event PropertyChangedEventHandler? PropertyChanged;

    public ILocalizationService Loc => _localization;
    public IReadOnlyList<LanguageOption> SupportedLanguages => _localization.SupportedLanguages;

    public ObservableCollection<OnboardingCard> OnboardingCards { get; } = [];
    public ObservableCollection<CategoryConversionGroup> FileGroups { get; } = [];
    public ObservableCollection<ConversionResult> CompletedResults { get; } = [];

    public string SupportEmail => SupportEmailAddress;
    public string AppVersionText => $"v{AppInfo.Current.VersionString} ({AppInfo.Current.BuildString})";

    public ICommand PickFilesCommand { get; }
    public ICommand PickFolderCommand { get; }
    public ICommand ClearFilesCommand { get; }
    public ICommand RemoveFileCommand { get; }
    public ICommand StartConversionCommand { get; }
    public ICommand CancelConversionCommand { get; }
    public ICommand SaveResultCommand { get; }
    public ICommand SaveAllResultsCommand { get; }
    public ICommand ShareResultCommand { get; }
    public ICommand NextOnboardingCommand { get; }
    public ICommand SkipOnboardingCommand { get; }
    public ICommand FinishLanguageOnboardingCommand { get; }
    public ICommand OpenSettingsCommand { get; }
    public ICommand CloseSettingsCommand { get; }
    public ICommand SendSupportEmailCommand { get; }

    public MainViewModel(
        IFileStorageService storageService,
        IFileDetectionService detectionService,
        IFileFormatRegistry formatRegistry,
        IConversionQueueService queueService,
        IShareIntentService shareIntentService,
        IMonetizationService monetizationService,
        ILocalizationService localization,
        IMediaPermissionService permissionService)
    {
        _storageService = storageService;
        _detectionService = detectionService;
        _formatRegistry = formatRegistry;
        _queueService = queueService;
        _shareIntentService = shareIntentService;
        _monetizationService = monetizationService;
        _localization = localization;
        _permissionService = permissionService;

        _selectedLanguage = _localization.CurrentLanguage;
        _statusMessage = _localization.Get("InitialStatus");
        _showOnboardingCards = !Preferences.Default.Get(OnboardingSeenKey, false);

        RebuildOnboardingCards();

        PickFilesCommand = new Command(async () => await PickFilesAsync(), () => !IsConverting);
        PickFolderCommand = new Command(async () => await PickFolderAsync(), () => !IsConverting);
        ClearFilesCommand = new Command(ClearSelection, () => !IsConverting && HasFiles);
        RemoveFileCommand = new Command<DetectedFile>(RemoveFile);
        StartConversionCommand = new Command(async () => await StartConversionAsync(), CanStartConversion);
        CancelConversionCommand = new Command(() => _queueService.CancelCurrentBatch(), () => IsConverting);
        SaveResultCommand = new Command<ConversionResult>(async r => await SaveResultAsync(r));
        SaveAllResultsCommand = new Command(async () => await SaveAllResultsAsync(), () => HasSuccessfulResults);
        ShareResultCommand = new Command<ConversionResult>(async r => await ShareResultAsync(r));
        NextOnboardingCommand = new Command(AdvanceOnboarding);
        SkipOnboardingCommand = new Command(GoToLanguageStep);
        FinishLanguageOnboardingCommand = new Command(async () => await CompleteOnboardingAsync());
        OpenSettingsCommand = new Command(() => ShowSettingsModal = true);
        CloseSettingsCommand = new Command(() => ShowSettingsModal = false);
        SendSupportEmailCommand = new Command(async () => await SendSupportEmailAsync());

        _shareIntentService.FilesReceived += OnShareIntentFilesReceived;
    }

    public bool ShowOnboardingCards
    {
        get => _showOnboardingCards;
        private set => SetProperty(ref _showOnboardingCards, value);
    }

    public bool ShowOnboardingLanguage
    {
        get => _showOnboardingLanguage;
        private set => SetProperty(ref _showOnboardingLanguage, value);
    }

    public bool ShowSettingsModal
    {
        get => _showSettingsModal;
        set => SetProperty(ref _showSettingsModal, value);
    }

    public LanguageOption SelectedLanguage
    {
        get => _selectedLanguage;
        set
        {
            if (value is not null && SetProperty(ref _selectedLanguage, value))
                ApplyLanguage(value);
        }
    }

    public int OnboardingPosition
    {
        get => _onboardingPosition;
        set
        {
            if (SetProperty(ref _onboardingPosition, value))
                OnPropertyChanged(nameof(OnboardingPrimaryButtonText));
        }
    }

    public string OnboardingPrimaryButtonText =>
        OnboardingPosition >= OnboardingCards.Count - 1
            ? _localization.Get("Continue")
            : _localization.Get("Next");

    public bool HasFiles => FileGroups.Any(g => g.Files.Count > 0);
    public int TotalFileCount => FileGroups.Sum(g => g.Files.Count);
    public bool HasResults => CompletedResults.Count > 0;
    public bool HasSuccessfulResults => CompletedResults.Any(r => r.Success);
    public bool ShowMainBannerAd => _monetizationService.ShowMainBannerAd;
    public bool ShowSettingsBannerAd => _monetizationService.ShowSettingsBannerAd;

    public bool IsShowingRewardedAd
    {
        get => _isShowingRewardedAd;
        private set => SetProperty(ref _isShowingRewardedAd, value);
    }

    public string RewardedAdCountdownText
    {
        get => _rewardedAdCountdownText;
        private set => SetProperty(ref _rewardedAdCountdownText, value);
    }

    public bool IsConverting
    {
        get => _isConverting;
        private set
        {
            if (SetProperty(ref _isConverting, value))
                RefreshCommandStates();
        }
    }

    public double OverallProgress
    {
        get => _overallProgress;
        private set => SetProperty(ref _overallProgress, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public async Task InitializeAsync()
    {
        _storageService.CleanupTempFiles(TimeSpan.FromHours(12));

        // Uygulama açılır açılmaz ödüllü reklamı cihaza önbelleğe al (internet kapatılsa bile oynatılabilsin)
        _ = _monetizationService.PreloadRewardedAdAsync();

        var pending = _shareIntentService.ConsumePendingFiles();
        if (pending.Count > 0)
        {
            ShowOnboardingCards = false;
            ShowOnboardingLanguage = false;
            Preferences.Default.Set(OnboardingSeenKey, true);
            await LoadIncomingPayloadsAsync(pending);
            return;
        }

        // İlk açılış tamamlandıysa Play Store uyumlu medya okuma iznini kibarca iste
        if (!ShowOnboardingCards && !ShowOnboardingLanguage)
            await _permissionService.EnsureMediaReadPermissionsAsync();
    }

    private void RebuildOnboardingCards()
    {
        OnboardingCards.Clear();
        OnboardingCards.Add(new OnboardingCard(
            Badge: _localization.Get("Card1Badge"),
            Title: _localization.Get("Card1Title"),
            Description: _localization.Get("Card1Desc"),
            AccentHex: "#4F46E5",
            ImageSource: "onboarding_offline.png"));
        OnboardingCards.Add(new OnboardingCard(
            Badge: _localization.Get("Card2Badge"),
            Title: _localization.Get("Card2Title"),
            Description: _localization.Get("Card2Desc"),
            AccentHex: "#0EA5E9",
            ImageSource: "onboarding_formats.png"));
        OnboardingCards.Add(new OnboardingCard(
            Badge: _localization.Get("Card3Badge"),
            Title: _localization.Get("Card3Title"),
            Description: _localization.Get("Card3Desc"),
            AccentHex: "#16A34A",
            ImageSource: "onboarding_folder.png"));
    }

    private void ApplyLanguage(LanguageOption? option)
    {
        if (option is null)
            return;

        _localization.SetLanguage(option.Code, persist: true);
        _selectedLanguage = _localization.CurrentLanguage;
        RebuildOnboardingCards();

        foreach (var group in FileGroups)
            group.Title = GetCategoryDisplayName(group.Category);

        if (!HasFiles && !HasResults)
            StatusMessage = _localization.Get("InitialStatus");

        OnPropertyChanged(nameof(SelectedLanguage));
        OnPropertyChanged(nameof(OnboardingPrimaryButtonText));
        OnPropertyChanged(nameof(Loc));
    }

    private void AdvanceOnboarding()
    {
        if (OnboardingPosition < OnboardingCards.Count - 1)
            OnboardingPosition++;
        else
            GoToLanguageStep();
    }

    private void GoToLanguageStep()
    {
        ShowOnboardingCards = false;
        ShowOnboardingLanguage = true;
    }

    private async Task CompleteOnboardingAsync()
    {
        _localization.SetLanguage(SelectedLanguage.Code, persist: true);
        Preferences.Default.Set(OnboardingSeenKey, true);
        ShowOnboardingCards = false;
        ShowOnboardingLanguage = false;

        await _permissionService.EnsureMediaReadPermissionsAsync();
    }

    private void OnShareIntentFilesReceived(object? sender, IReadOnlyList<PickedFilePayload> files)
    {
        MainThread.BeginInvokeOnMainThread(async () =>
        {
            ShowOnboardingCards = false;
            ShowOnboardingLanguage = false;
            Preferences.Default.Set(OnboardingSeenKey, true);
            await LoadIncomingPayloadsAsync(files);
        });
    }

    private async Task PickFilesAsync()
    {
        try
        {
            await _permissionService.EnsureMediaReadPermissionsAsync();
            var picked = await _storageService.PickFilesAsync(allowMultiple: true);
            if (picked.Count > 0)
                await LoadIncomingPayloadsAsync(picked);
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    private async Task PickFolderAsync()
    {
        try
        {
            await _permissionService.EnsureMediaReadPermissionsAsync();
            StatusMessage = _localization.Get("ScanningFolder");
            var picked = await _storageService.PickFolderAsync();
            if (picked.Count > 0)
            {
                _isFolderSelection = true;
                await LoadIncomingPayloadsAsync(picked);
            }
            else
            {
                StatusMessage = _localization.Get("FolderEmpty");
            }
        }
        catch (Exception ex)
        {
            StatusMessage = ex.Message;
        }
    }

    /// <summary>
    /// Gelen tüm desteklenen dosyaları kategorilerine göre (Görsel / Ses / Video) ayrı panellere yerleştirir.
    /// Her kategori paneli kendi bağımsız hedef format seçicisine sahiptir.
    /// </summary>
    private async Task LoadIncomingPayloadsAsync(IReadOnlyList<PickedFilePayload> payloads)
    {
        CompletedResults.Clear();
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(HasSuccessfulResults));

        int addedCount = 0;
        foreach (var payload in payloads)
        {
            var detected = await _detectionService.DetectAsync(
                payload.LocalCachePath,
                payload.OriginalFileName,
                payload.ContentType,
                payload.SourceUri);

            if (!detected.IsSupported || detected.IsCorrupted)
                continue;

            var group = FileGroups.FirstOrDefault(g => g.Category == detected.Category);
            if (group is null)
            {
                group = new CategoryConversionGroup(detected.Category, GetCategoryDisplayName(detected.Category));
                group.PropertyChanged += OnGroupPropertyChanged;
                FileGroups.Add(group);
            }

            group.Files.Add(detected);
            addedCount++;
        }

        if (addedCount == 0 && !HasFiles)
        {
            StatusMessage = _localization.Get("FolderEmpty");
            return;
        }

        foreach (var group in FileGroups)
            RefreshGroupFormats(group);

        OnPropertyChanged(nameof(HasFiles));
        OnPropertyChanged(nameof(TotalFileCount));
        RefreshCommandStates();

        StatusMessage = _localization.Format("ReadyFiles", TotalFileCount);
    }

    private void OnGroupPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(CategoryConversionGroup.SelectedTargetFormat))
            RefreshCommandStates();
    }

    private void RemoveFile(DetectedFile? file)
    {
        if (file is null || IsConverting)
            return;

        var group = FileGroups.FirstOrDefault(g => g.Files.Contains(file));
        if (group is null)
            return;

        group.Files.Remove(file);
        if (group.Files.Count == 0)
        {
            group.PropertyChanged -= OnGroupPropertyChanged;
            FileGroups.Remove(group);
        }
        else
        {
            RefreshGroupFormats(group);
        }

        if (!HasFiles)
        {
            ClearSelection();
            return;
        }

        OnPropertyChanged(nameof(HasFiles));
        OnPropertyChanged(nameof(TotalFileCount));
        RefreshCommandStates();
        StatusMessage = _localization.Format("ReadyFiles", TotalFileCount);
    }

    private void RefreshGroupFormats(CategoryConversionGroup group)
    {
        var previousSelectedId = group.SelectedTargetFormat?.Id;
        group.CompatibleFormats.Clear();

        // Tek dosya modunda (ve klasör değilse) aynı formatı hariç tut; klasör/çoklu modda tüm hedefleri aç
        bool isSingleFileInGroup = !_isFolderSelection && TotalFileCount == 1 && group.Files.Count == 1;
        FileFormatId? excludedSourceFormat = isSingleFileInGroup ? group.Files[0].Format : null;

        var targets = _formatRegistry.GetCompatibleTargetFormats(
            group.Category,
            excludedSourceFormat,
            includeSameFormatForRecompression: !isSingleFileInGroup);

        foreach (var format in targets)
            group.CompatibleFormats.Add(format);

        group.SelectedTargetFormat = targets.FirstOrDefault(t => t.Id == previousSelectedId)
            ?? targets.FirstOrDefault();
    }

    private bool CanStartConversion() =>
        !IsConverting && HasFiles && FileGroups.All(g => g.SelectedTargetFormat is not null);

    private async Task StartConversionAsync()
    {
        if (!CanStartConversion())
            return;

        int totalCount = TotalFileCount;

        IsConverting = true;
        OverallProgress = 0;
        CompletedResults.Clear();
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(HasSuccessfulResults));

        var items = new List<BatchConversionItem>(totalCount);
        foreach (var group in FileGroups)
        {
            if (group.SelectedTargetFormat is null)
                continue;

            var options = new ConversionOptions
            {
                TargetFormat = group.SelectedTargetFormat.Id,
                ImageQuality = 85,
                AudioBitrateKbps = 192
            };

            foreach (var file in group.Files)
            {
                items.Add(new BatchConversionItem { SourceFile = file, Options = options });
            }
        }

        var progress = new Progress<BatchConversionProgress>(p =>
        {
            OverallProgress = p.OverallProgress;
            StatusMessage = p.IsFinished
                ? $"{p.CompletedItems}/{p.TotalItems}"
                : $"({p.CurrentItemIndex}/{p.TotalItems}) {p.CurrentFileName}";
        });

        try
        {
            var results = await _queueService.RunBatchAsync(items, progress);
            foreach (var r in results)
                CompletedResults.Add(r);

            OnPropertyChanged(nameof(HasResults));
            OnPropertyChanged(nameof(HasSuccessfulResults));
            RefreshCommandStates();
        }
        finally
        {
            IsConverting = false;
        }
    }

    private async Task<bool> RunRewardedAdBeforeSaveAsync()
    {
        if (IsShowingRewardedAd)
            return false;

        IsShowingRewardedAd = true;
        try
        {
            return await _monetizationService.ShowRewardedAdForSaveAsync(seconds =>
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    RewardedAdCountdownText = seconds > 0
                        ? _localization.Format("RewardedAdCountdown", seconds)
                        : string.Empty;
                });
            });
        }
        catch
        {
            return false;
        }
        finally
        {
            IsShowingRewardedAd = false;
            RewardedAdCountdownText = string.Empty;
        }
    }

    private async Task SaveResultAsync(ConversionResult? result)
    {
        if (result is null || !result.Success || string.IsNullOrEmpty(result.OutputPath))
            return;

        // Kaydetmeden önce ödüllü reklamı oynat; tamamlanınca ödül olarak kaydet
        bool rewarded = await RunRewardedAdBeforeSaveAsync();
        if (!rewarded)
            return;

        var mime = result.OutputMimeType ?? "application/octet-stream";
        var saveCategory = mime.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
            ? FileCategory.Image
            : mime.StartsWith("audio/", StringComparison.OrdinalIgnoreCase)
                ? FileCategory.Audio
                : mime.StartsWith("video/", StringComparison.OrdinalIgnoreCase)
                    ? FileCategory.Video
                    : FileCategory.Unknown;

        var save = await _storageService.SaveToDeviceAsync(
            result.OutputPath,
            result.OutputFileName ?? Path.GetFileName(result.OutputPath),
            mime,
            saveCategory);

        if (save.Success)
        {
            var msg = _localization.Format("SavedMessage", save.DisplayLocation ?? string.Empty);
            StatusMessage = msg;
            await ShowAlertAsync(_localization.Get("SavedAlertTitle"), msg);
        }
        else if (!string.Equals(save.ErrorMessage, "Kaydetme iptal edildi.", StringComparison.Ordinal))
        {
            var msg = _localization.Format("SaveFailed", save.ErrorMessage ?? string.Empty);
            StatusMessage = msg;
            await ShowAlertAsync(_localization.Get("Save"), msg);
        }
    }

    private async Task SaveAllResultsAsync()
    {
        var successful = CompletedResults
            .Where(r => r.Success && !string.IsNullOrEmpty(r.OutputPath))
            .ToList();

        if (successful.Count == 0)
            return;

        var batchItems = successful.Select(r =>
        {
            var mime = r.OutputMimeType ?? "application/octet-stream";
            var category = mime.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                ? FileCategory.Image
                : mime.StartsWith("audio/", StringComparison.OrdinalIgnoreCase)
                    ? FileCategory.Audio
                    : mime.StartsWith("video/", StringComparison.OrdinalIgnoreCase)
                        ? FileCategory.Video
                        : FileCategory.Unknown;

            var subfolder = category switch
            {
                FileCategory.Image => GetCategoryDisplayName(FileCategory.Image),
                FileCategory.Audio => GetCategoryDisplayName(FileCategory.Audio),
                FileCategory.Video => GetCategoryDisplayName(FileCategory.Video),
                _ => "Diger"
            };

            return new BatchSaveItem(
                SourceFilePath: r.OutputPath!,
                TargetFileName: r.OutputFileName ?? Path.GetFileName(r.OutputPath!),
                MimeType: mime,
                Category: category,
                SubfolderName: subfolder);
        }).ToList();

        bool groupByCategory = false;
        var distinctCategories = batchItems.Select(i => i.Category).Distinct().Count();
        if (distinctCategories > 1)
        {
            var page = Application.Current?.Windows.FirstOrDefault()?.Page;
            if (page is not null)
            {
                var sameOption = _localization.Get("SaveSameFolder");
                var separateOption = _localization.Get("SaveSeparateFolders");
                var choice = await page.DisplayActionSheetAsync(
                    _localization.Get("SaveAllPromptTitle"),
                    _localization.Get("CancelConvert"),
                    null,
                    sameOption,
                    separateOption);

                if (string.IsNullOrEmpty(choice) || choice == _localization.Get("CancelConvert"))
                    return;

                groupByCategory = choice == separateOption;
            }
        }

        // Toplu kaydetmeden önce ödüllü reklamı oynat; tamamlanınca ödül olarak kaydet
        bool rewarded = await RunRewardedAdBeforeSaveAsync();
        if (!rewarded)
            return;

        var result = await _storageService.SaveAllToFolderAsync(batchItems, groupByCategory);
        if (result.Cancelled)
            return;

        if (result.SavedCount > 0)
        {
            var msg = _localization.Format("BatchSavedMessage", result.SavedCount);
            StatusMessage = msg;
            await ShowAlertAsync(_localization.Get("SavedAlertTitle"), msg);
        }
        else if (!string.IsNullOrWhiteSpace(result.ErrorMessage))
        {
            var msg = _localization.Format("SaveFailed", result.ErrorMessage);
            StatusMessage = msg;
            await ShowAlertAsync(_localization.Get("SaveAll"), msg);
        }
    }

    private async Task ShareResultAsync(ConversionResult? result)
    {
        if (result is null || !result.Success || string.IsNullOrEmpty(result.OutputPath))
            return;

        await _storageService.ShareFileAsync(
            result.OutputPath,
            result.OutputFileName ?? "File");
    }

    private async Task SendSupportEmailAsync()
    {
        try
        {
            var uri = new Uri($"mailto:{SupportEmailAddress}?subject=Formatly%20Destek");
            await Launcher.Default.OpenAsync(uri);
        }
        catch
        {
            await ShowAlertAsync(_localization.Get("ContactLabel"), SupportEmailAddress);
        }
    }

    private void ClearSelection()
    {
        foreach (var g in FileGroups)
            g.PropertyChanged -= OnGroupPropertyChanged;

        FileGroups.Clear();
        CompletedResults.Clear();
        _isFolderSelection = false;
        OverallProgress = 0;
        StatusMessage = _localization.Get("ClearedStatus");
        OnPropertyChanged(nameof(HasFiles));
        OnPropertyChanged(nameof(TotalFileCount));
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(HasSuccessfulResults));
        RefreshCommandStates();
    }

    private string GetCategoryDisplayName(FileCategory category) => category switch
    {
        FileCategory.Image => _localization.Get("CategoryImage"),
        FileCategory.Audio => _localization.Get("CategoryAudio"),
        FileCategory.Video => _localization.Get("CategoryVideo"),
        _ => category.ToString()
    };

    private async Task ShowAlertAsync(string title, string message)
    {
        var page = Application.Current?.Windows.FirstOrDefault()?.Page;
        if (page is not null)
            await page.DisplayAlertAsync(title, message, _localization.Get("Ok"));
    }

    private void RefreshCommandStates()
    {
        (PickFilesCommand as Command)?.ChangeCanExecute();
        (PickFolderCommand as Command)?.ChangeCanExecute();
        (ClearFilesCommand as Command)?.ChangeCanExecute();
        (StartConversionCommand as Command)?.ChangeCanExecute();
        (CancelConversionCommand as Command)?.ChangeCanExecute();
        (SaveAllResultsCommand as Command)?.ChangeCanExecute();
    }

    private bool SetProperty<T>(ref T backingStore, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(backingStore, value))
            return false;

        backingStore = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
