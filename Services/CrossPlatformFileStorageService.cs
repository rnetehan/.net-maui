using AkilliDosyaDonusturucu.Core.Abstractions;
using AkilliDosyaDonusturucu.Core.Models;

namespace AkilliDosyaDonusturucu.Services;

/// <summary>
/// Android dışı platformlarda (ör. Windows masaüstü geliştirme/test) projenin derlenebilmesi için
/// standart dosya seçici ve önbellek implementasyonu.
/// </summary>
public class CrossPlatformFileStorageService : IFileStorageService
{
    public virtual async Task<IReadOnlyList<PickedFilePayload>> PickFilesAsync(
        bool allowMultiple = true,
        CancellationToken cancellationToken = default)
    {
        var customTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
        {
            { DevicePlatform.Android, ["*/*"] },
            { DevicePlatform.iOS, ["public.image", "public.audio", "public.movie"] },
            { DevicePlatform.WinUI, [".jpg", ".jpeg", ".png", ".webp", ".heic", ".mp3", ".wav", ".aac", ".m4a", ".ogg", ".flac", ".mp4", ".mkv", ".mov", ".webm", ".avi", ".3gp"] },
            { DevicePlatform.MacCatalyst, ["public.image", "public.audio", "public.movie"] }
        });

        var options = new PickOptions
        {
            PickerTitle = "Dosya seçin",
            FileTypes = customTypes
        };

        IEnumerable<FileResult>? picked;
        if (allowMultiple)
        {
            picked = await FilePicker.Default.PickMultipleAsync(options);
        }
        else
        {
            var single = await FilePicker.Default.PickAsync(options);
            picked = single is null ? null : [single];
        }

        if (picked is null)
            return [];

        var incomingDir = Path.Combine(FileSystem.CacheDirectory, "incoming");
        Directory.CreateDirectory(incomingDir);

        var payloads = new List<PickedFilePayload>();
        foreach (var file in picked)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var safeName = $"{Guid.NewGuid():N}_{Path.GetFileName(file.FileName)}";
            var destPath = Path.Combine(incomingDir, safeName);

            await using var src = await file.OpenReadAsync();
            await using var dst = File.Create(destPath);
            await src.CopyToAsync(dst, cancellationToken);

            payloads.Add(new PickedFilePayload(
                LocalCachePath: destPath,
                OriginalFileName: file.FileName,
                ContentType: file.ContentType,
                SourceUri: file.FullPath));
        }

        return payloads;
    }

    public virtual Task<IReadOnlyList<PickedFilePayload>> PickFolderAsync(
        CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<PickedFilePayload>>([]);

    public string GetWorkingOutputDirectory()
    {
        var dir = Path.Combine(FileSystem.CacheDirectory, "converted");
        Directory.CreateDirectory(dir);
        return dir;
    }

    public virtual async Task<SaveFileResult> SaveToDeviceAsync(
        string sourceFilePath,
        string targetFileName,
        string mimeType,
        FileCategory category,
        CancellationToken cancellationToken = default)
    {
        var appExportDir = Path.Combine(FileSystem.AppDataDirectory, "Exports");
        Directory.CreateDirectory(appExportDir);
        var targetPath = Path.Combine(appExportDir, targetFileName);

        await using var src = File.OpenRead(sourceFilePath);
        await using var dst = File.Create(targetPath);
        await src.CopyToAsync(dst, cancellationToken);

        return new SaveFileResult(true, targetPath);
    }

    public virtual async Task<BatchSaveResult> SaveAllToFolderAsync(
        IReadOnlyList<BatchSaveItem> items,
        bool groupByCategory,
        CancellationToken cancellationToken = default)
    {
        var exportRoot = Path.Combine(FileSystem.AppDataDirectory, "Exports");
        Directory.CreateDirectory(exportRoot);

        int saved = 0, failed = 0;
        foreach (var item in items)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var targetDir = groupByCategory ? Path.Combine(exportRoot, item.SubfolderName) : exportRoot;
                Directory.CreateDirectory(targetDir);
                var dest = Path.Combine(targetDir, item.TargetFileName);
                await using var src = File.OpenRead(item.SourceFilePath);
                await using var dst = File.Create(dest);
                await src.CopyToAsync(dst, cancellationToken);
                saved++;
            }
            catch
            {
                failed++;
            }
        }

        return new BatchSaveResult(false, saved, failed, exportRoot);
    }

    public async Task ShareFileAsync(
        string filePath,
        string title,
        CancellationToken cancellationToken = default)
    {
        await Share.Default.RequestAsync(new ShareFileRequest
        {
            Title = title,
            File = new ShareFile(filePath)
        });
    }

    public void CleanupTempFiles(TimeSpan maxAge)
    {
        var cutoff = DateTime.UtcNow - maxAge;
        foreach (var sub in new[] { "incoming", "converted" })
        {
            var dir = Path.Combine(FileSystem.CacheDirectory, sub);
            if (!Directory.Exists(dir)) continue;

            foreach (var file in Directory.EnumerateFiles(dir))
            {
                try
                {
                    if (File.GetLastWriteTimeUtc(file) < cutoff)
                        File.Delete(file);
                }
                catch
                {
                    // Kullanımdaki geçici dosyaları sessizce atla
                }
            }
        }
    }
}
