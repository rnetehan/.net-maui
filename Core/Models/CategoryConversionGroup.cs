using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace AkilliDosyaDonusturucu.Core.Models;

/// <summary>
/// Tek bir dosya kategorisi (Görsel, Ses veya Video) için bağımsız dosya listesi ve hedef format seçici paneli.
/// Karışık klasörlerde her dosya türü için ayrı bir panel oluşturulur.
/// </summary>
public sealed class CategoryConversionGroup : INotifyPropertyChanged
{
    private string _title;
    private FormatDescriptor? _selectedTargetFormat;

    public event PropertyChangedEventHandler? PropertyChanged;

    public FileCategory Category { get; }
    public ObservableCollection<DetectedFile> Files { get; } = [];
    public ObservableCollection<FormatDescriptor> CompatibleFormats { get; } = [];

    public bool IsAudioCategory => Category == FileCategory.Audio;
    public int FileCount => Files.Count;

    public string Title
    {
        get => _title;
        set
        {
            if (_title != value)
            {
                _title = value;
                OnPropertyChanged();
            }
        }
    }

    public FormatDescriptor? SelectedTargetFormat
    {
        get => _selectedTargetFormat;
        set
        {
            if (!Equals(_selectedTargetFormat, value))
            {
                _selectedTargetFormat = value;
                OnPropertyChanged();
            }
        }
    }

    public CategoryConversionGroup(FileCategory category, string title)
    {
        Category = category;
        _title = title;
        Files.CollectionChanged += (_, _) => OnPropertyChanged(nameof(FileCount));
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
