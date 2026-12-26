using AkilliDosyaDonusturucu.Core.Abstractions;
using AkilliDosyaDonusturucu.Core.Models;
using AkilliDosyaDonusturucu.Services;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace AkilliDosyaDonusturucu.Platforms.Windows.Services;

/// <summary>
/// Windows masaüstü için çökme korumalı klasör seçici (FolderPicker) ve
/// kullanıcı klasörlerine (Resimler / Müzik / Videolar) doğrudan kaydetme desteği.
/// </summary>
public sealed class WindowsFileStorageService : CrossPlatformFileStorageService
{
    private static readonly HashSet<string> SupportedExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".jpg", ".jpeg", ".jpe", ".png", ".webp", ".heic", ".heif", ".bmp", ".gif",
        ".mp3", ".wav", ".aac", ".m4a", ".ogg", ".flac",
        ".mp4", ".mkv", ".mov", ".webm", ".avi", ".3gp"
    };

    public override async Task<IReadOnlyList<PickedFilePayload>> PickFolderAsync(
        CancellationToken cancellationToken = default)
    {
        string? folderPath = await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            try
            {
                var picker = new FolderPicker
                {
                    SuggestedStartLocation = PickerLocationId.PicturesLibrary
                };
                picker.FileTypeFilter.Add("*");

                var mauiWindow = Application.Current?.Windows.FirstOrDefault();
                if (mauiWindow?.Handler?.PlatformView is Microsoft.UI.Xaml.Window nativeWindow)
                {
                    var hwnd = WindowNative.GetWindowHandle(nativeWindow);
                    InitializeWithWindow.Initialize(picker, hwnd);
                }

                var folder = await picker.PickSingleFolderAsync();
                return folder?.Path;
            }
            catch
            {
                return null;
            }
        });

        if (string.IsNullOrWhiteSpace(folderPath) || !Directory.Exists(folderPath))
            return [];

        return await Task.Run(() =>
        {
            var incomingDir = Path.Combine(FileSystem.CacheDirectory, "incoming");
            Directory.CreateDirectory(incomingDir);

            var payloads = new List<PickedFilePayload>();
            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(folderPath, "*.*", SearchOption.TopDirectoryOnly);
            }
            catch
            {
                return (IReadOnlyList<PickedFilePayload>)payloads;
            }

            foreach (var filePath in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    var ext = Path.GetExtension(filePath);
                    if (string.IsNullOrWhiteSpace(ext) || !SupportedExtensions.Contains(ext))
                        continue;

                    var fileName = Path.GetFileName(filePath);
                    var safeName = $"{Guid.NewGuid():N}_{fileName}";
                    var destPath = Path.Combine(incomingDir, safeName);

                    File.Copy(filePath, destPath, overwrite: true);

                    payloads.Add(new PickedFilePayload(
                        LocalCachePath: destPath,
                        OriginalFileName: fileName,
                        ContentType: null,
                        SourceUri: filePath));
                }
                catch
                {
                    // Kilitli veya okunamayan dosyayı sessizce atla
                }
            }

            return (IReadOnlyList<PickedFilePayload>)payloads;
        }, cancellationToken);
    }

    public override async Task<SaveFileResult> SaveToDeviceAsync(
        string sourceFilePath,
        string targetFileName,
        string mimeType,
        FileCategory category,
        CancellationToken cancellationToken = default)
    {
        if (!File.Exists(sourceFilePath))
            return new SaveFileResult(false, null, "Kaydedilecek dönüştürülmüş dosya bulunamadı.");

        try
        {
            var ext = Path.GetExtension(targetFileName);
            if (string.IsNullOrWhiteSpace(ext))
                ext = ".bin";

            var chosenFile = await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                var savePicker = new FileSavePicker
                {
                    SuggestedStartLocation = category switch
                    {
                        FileCategory.Image => PickerLocationId.PicturesLibrary,
                        FileCategory.Audio => PickerLocationId.MusicLibrary,
                        FileCategory.Video => PickerLocationId.VideosLibrary,
                        _ => PickerLocationId.Downloads
                    },
                    SuggestedFileName = Path.GetFileNameWithoutExtension(targetFileName)
                };
                savePicker.FileTypeChoices.Add(ext.TrimStart('.').ToUpperInvariant(), new List<string> { ext });

                var mauiWindow = Application.Current?.Windows.FirstOrDefault();
                if (mauiWindow?.Handler?.PlatformView is Microsoft.UI.Xaml.Window nativeWindow)
                {
                    var hwnd = WindowNative.GetWindowHandle(nativeWindow);
                    InitializeWithWindow.Initialize(savePicker, hwnd);
                }

                return await savePicker.PickSaveFileAsync();
            });

            if (chosenFile is null)
                return new SaveFileResult(false, null, "Kaydetme iptal edildi.");

            await using var src = File.OpenRead(sourceFilePath);
            await using var dst = await chosenFile.OpenStreamForWriteAsync();
            dst.SetLength(0);
            await src.CopyToAsync(dst, cancellationToken);

            return new SaveFileResult(true, chosenFile.Path);
        }
        catch (Exception ex)
        {
            return new SaveFileResult(false, null, ex.Message);
        }
    }

    public override async Task<BatchSaveResult> SaveAllToFolderAsync(
        IReadOnlyList<BatchSaveItem> items,
        bool groupByCategory,
        CancellationToken cancellationToken = default)
    {
        if (items.Count == 0)
            return new BatchSaveResult(false, 0, 0, null);

        string? folderPath = await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            try
            {
                var picker = new FolderPicker
                {
                    SuggestedStartLocation = PickerLocationId.PicturesLibrary
                };
                picker.FileTypeFilter.Add("*");

                var mauiWindow = Application.Current?.Windows.FirstOrDefault();
                if (mauiWindow?.Handler?.PlatformView is Microsoft.UI.Xaml.Window nativeWindow)
                {
                    var hwnd = WindowNative.GetWindowHandle(nativeWindow);
                    InitializeWithWindow.Initialize(picker, hwnd);
                }

                var folder = await picker.PickSingleFolderAsync();
                return folder?.Path;
            }
            catch
            {
                return null;
            }
        });

        if (string.IsNullOrWhiteSpace(folderPath))
            return new BatchSaveResult(true, 0, 0, null);

        return await Task.Run(() =>
        {
            int saved = 0;
            int failed = 0;
            foreach (var item in items)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    if (!File.Exists(item.SourceFilePath))
                    {
                        failed++;
                        continue;
                    }

                    var targetDir = groupByCategory && !string.IsNullOrWhiteSpace(item.SubfolderName)
                        ? Path.Combine(folderPath, item.SubfolderName)
                        : folderPath;
                    Directory.CreateDirectory(targetDir);

                    var destPath = Path.Combine(targetDir, item.TargetFileName);
                    if (File.Exists(destPath))
                    {
                        var name = Path.GetFileNameWithoutExtension(item.TargetFileName);
                        var ext = Path.GetExtension(item.TargetFileName);
                        destPath = Path.Combine(targetDir, $"{name}_{DateTime.Now:fff}{ext}");
                    }

                    File.Copy(item.SourceFilePath, destPath, overwrite: true);
                    saved++;
                }
                catch
                {
                    failed++;
                }
            }

            return new BatchSaveResult(false, saved, failed, folderPath);
        }, cancellationToken);
    }
}
