using Android.Content;
using Android.OS;
using Android.Provider;
using AkilliDosyaDonusturucu.Core.Abstractions;
using AkilliDosyaDonusturucu.Core.Models;
using AkilliDosyaDonusturucu.Services;
using AndroidEnv = Android.OS.Environment;

namespace AkilliDosyaDonusturucu.Platforms.Android.Services;

/// <summary>
/// Google Play Store uyumlu Android depolama servisi:
/// - MANAGE_EXTERNAL_STORAGE veya WRITE_EXTERNAL_STORAGE izni gerektirmez.
/// - Dosya seçimi: SAF ACTION_OPEN_DOCUMENT (görsel + ses + video).
/// - Klasör seçimi: SAF ACTION_OPEN_DOCUMENT_TREE.
/// - Kaydetme: Android 10+ MediaStore (Pictures / Music / Movies / Downloads).
/// </summary>
public sealed class AndroidFileStorageService : CrossPlatformFileStorageService
{
    public override async Task<IReadOnlyList<PickedFilePayload>> PickFilesAsync(
        bool allowMultiple = true,
        CancellationToken cancellationToken = default)
    {
        var activity = MainActivity.Current;
        if (activity is null)
            return await base.PickFilesAsync(allowMultiple, cancellationToken);

        var uris = await activity.PickDocumentsAsync(allowMultiple);
        if (uris.Count == 0)
            return [];

        var incomingDir = Path.Combine(FileSystem.CacheDirectory, "incoming");
        Directory.CreateDirectory(incomingDir);

        return await Task.Run(() =>
        {
            var results = new List<PickedFilePayload>();
            var resolver = activity.ContentResolver;

            foreach (var uri in uris)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var payload = MainActivity.CopyContentUriToCache(resolver, uri, incomingDir);
                if (payload is not null)
                    results.Add(payload);
            }

            return (IReadOnlyList<PickedFilePayload>)results;
        }, cancellationToken);
    }

    public override async Task<IReadOnlyList<PickedFilePayload>> PickFolderAsync(
        CancellationToken cancellationToken = default)
    {
        var activity = MainActivity.Current;
        if (activity is null)
            return [];

        global::Android.Net.Uri? treeUri;
        try
        {
            treeUri = await activity.PickFolderTreeAsync();
        }
        catch
        {
            return [];
        }

        if (treeUri is null)
            return [];

        var incomingDir = Path.Combine(FileSystem.CacheDirectory, "incoming");
        Directory.CreateDirectory(incomingDir);

        return await Task.Run(() =>
        {
            var results = new List<PickedFilePayload>();
            try
            {
                var resolver = activity.ContentResolver;
                if (resolver is null)
                    return (IReadOnlyList<PickedFilePayload>)results;

                var rootDocId = DocumentsContract.GetTreeDocumentId(treeUri);
                if (string.IsNullOrEmpty(rootDocId))
                    return results;

                var childrenUri = DocumentsContract.BuildChildDocumentsUriUsingTree(treeUri, rootDocId);
                if (childrenUri is null)
                    return results;

                string[] projection =
                [
                    DocumentsContract.Document.ColumnDocumentId,
                    DocumentsContract.Document.ColumnDisplayName,
                    DocumentsContract.Document.ColumnMimeType
                ];

                using var cursor = resolver.Query(childrenUri, projection, null, null, null);
                if (cursor is null)
                    return results;

                int idCol = cursor.GetColumnIndex(DocumentsContract.Document.ColumnDocumentId);
                int nameCol = cursor.GetColumnIndex(DocumentsContract.Document.ColumnDisplayName);
                int mimeCol = cursor.GetColumnIndex(DocumentsContract.Document.ColumnMimeType);

                while (cursor.MoveToNext())
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    try
                    {
                        var docId = idCol >= 0 ? cursor.GetString(idCol) : null;
                        var displayName = nameCol >= 0 ? cursor.GetString(nameCol) : null;
                        var mimeType = mimeCol >= 0 ? cursor.GetString(mimeCol) : null;

                        // Alt klasörleri veya medya olmayan dosyaları kopyalamadan önce atla (çökme ve bellek koruması)
                        if (string.IsNullOrEmpty(docId) ||
                            mimeType == DocumentsContract.Document.MimeTypeDir)
                            continue;

                        if (!IsLikelySupportedMedia(mimeType, displayName))
                            continue;

                        var docUri = DocumentsContract.BuildDocumentUriUsingTree(treeUri, docId);
                        if (docUri is null)
                            continue;

                        var payload = MainActivity.CopyContentUriToCache(resolver, docUri, incomingDir, displayName, mimeType);
                        if (payload is not null)
                            results.Add(payload);
                    }
                    catch
                    {
                        // Tekil bozuk/yetkisiz öğe klasör taramasını çökertmemeli
                    }
                }
            }
            catch
            {
                // Bazı OEM dosya yöneticilerinin kısıtlı URI'lerinde çökme yerine güvenli dönüş
            }

            return (IReadOnlyList<PickedFilePayload>)results;
        }, cancellationToken);
    }

    private static bool IsLikelySupportedMedia(string? mimeType, string? fileName)
    {
        if (!string.IsNullOrWhiteSpace(mimeType) &&
            (mimeType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) ||
             mimeType.StartsWith("audio/", StringComparison.OrdinalIgnoreCase) ||
             mimeType.StartsWith("video/", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }

        var ext = Path.GetExtension(fileName ?? string.Empty)?.ToLowerInvariant();
        return ext is ".jpg" or ".jpeg" or ".jpe" or ".png" or ".webp" or ".heic" or ".heif" or ".bmp" or ".gif"
            or ".mp3" or ".wav" or ".aac" or ".m4a" or ".ogg" or ".flac"
            or ".mp4" or ".mkv" or ".mov" or ".webm" or ".avi" or ".3gp";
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

        var activity = MainActivity.Current;
        var resolver = Platform.AppContext.ContentResolver;
        if (activity is null || resolver is null)
            return new SaveFileResult(false, null, "Android dosya kaydetme servisi hazır değil.");

        // Kullanıcıya kaydedeceği klasörü ve dosya adını SAF ACTION_CREATE_DOCUMENT ile seçtir
        global::Android.Net.Uri? targetUri;
        try
        {
            targetUri = await activity.CreateDocumentAsync(targetFileName, mimeType);
        }
        catch (Exception ex)
        {
            return new SaveFileResult(false, null, ex.Message);
        }

        if (targetUri is null)
            return new SaveFileResult(false, null, "Kaydetme iptal edildi.");

        try
        {
            await using (var output = resolver.OpenOutputStream(targetUri, "w"))
            {
                if (output is null)
                    return new SaveFileResult(false, null, "Seçilen konuma yazılamadı.");

                await using var input = File.OpenRead(sourceFilePath);
                await input.CopyToAsync(output, cancellationToken);
            }

            var displayName = MainActivity.QueryDisplayName(resolver, targetUri) ?? targetFileName;
            return new SaveFileResult(true, displayName);
        }
        catch (Exception ex)
        {
            return new SaveFileResult(false, null, $"Kaydetme hatası: {ex.Message}");
        }
    }

    public override async Task<BatchSaveResult> SaveAllToFolderAsync(
        IReadOnlyList<BatchSaveItem> items,
        bool groupByCategory,
        CancellationToken cancellationToken = default)
    {
        if (items.Count == 0)
            return new BatchSaveResult(false, 0, 0, null);

        var activity = MainActivity.Current;
        var resolver = Platform.AppContext.ContentResolver;
        if (activity is null || resolver is null)
            return new BatchSaveResult(false, 0, items.Count, null, "Android dosya kaydetme servisi hazır değil.");

        global::Android.Net.Uri? treeUri;
        try
        {
            treeUri = await activity.PickFolderTreeAsync();
        }
        catch (Exception ex)
        {
            return new BatchSaveResult(false, 0, items.Count, null, ex.Message);
        }

        if (treeUri is null)
            return new BatchSaveResult(true, 0, 0, null);

        return await Task.Run(() =>
        {
            int saved = 0;
            int failed = 0;
            try
            {
                var rootDocId = DocumentsContract.GetTreeDocumentId(treeUri);
                var rootDocUri = string.IsNullOrEmpty(rootDocId)
                    ? null
                    : DocumentsContract.BuildDocumentUriUsingTree(treeUri, rootDocId);

                if (rootDocUri is null)
                    return new BatchSaveResult(false, 0, items.Count, null, "Seçilen klasöre erişilemedi.");

                var subfolderCache = new Dictionary<string, global::Android.Net.Uri>(StringComparer.OrdinalIgnoreCase);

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

                        var parentUri = rootDocUri;
                        if (groupByCategory && !string.IsNullOrWhiteSpace(item.SubfolderName))
                        {
                            if (!subfolderCache.TryGetValue(item.SubfolderName, out var subUri))
                            {
                                subUri = FindOrCreateSubfolder(resolver, treeUri, rootDocId!, rootDocUri, item.SubfolderName)
                                    ?? rootDocUri;
                                subfolderCache[item.SubfolderName] = subUri;
                            }
                            parentUri = subUri;
                        }

                        var mime = string.IsNullOrWhiteSpace(item.MimeType) ? "application/octet-stream" : item.MimeType;
                        var createdUri = DocumentsContract.CreateDocument(resolver, parentUri, mime, item.TargetFileName);
                        if (createdUri is null)
                        {
                            failed++;
                            continue;
                        }

                        using (var output = resolver.OpenOutputStream(createdUri, "w"))
                        {
                            if (output is null)
                            {
                                failed++;
                                continue;
                            }

                            using var input = File.OpenRead(item.SourceFilePath);
                            input.CopyTo(output);
                        }

                        saved++;
                    }
                    catch
                    {
                        failed++;
                    }
                }

                var folderDisplay = MainActivity.QueryDisplayName(resolver, rootDocUri) ?? treeUri.LastPathSegment;
                return new BatchSaveResult(false, saved, failed, folderDisplay);
            }
            catch (Exception ex)
            {
                return new BatchSaveResult(false, saved, items.Count - saved, null, ex.Message);
            }
        }, cancellationToken);
    }

    private static global::Android.Net.Uri? FindOrCreateSubfolder(
        ContentResolver resolver,
        global::Android.Net.Uri treeUri,
        string rootDocId,
        global::Android.Net.Uri rootDocUri,
        string folderName)
    {
        try
        {
            var childrenUri = DocumentsContract.BuildChildDocumentsUriUsingTree(treeUri, rootDocId);
            if (childrenUri is not null)
            {
                string[] projection =
                [
                    DocumentsContract.Document.ColumnDocumentId,
                    DocumentsContract.Document.ColumnDisplayName,
                    DocumentsContract.Document.ColumnMimeType
                ];
                using var cursor = resolver.Query(childrenUri, projection, null, null, null);
                if (cursor is not null)
                {
                    int idCol = cursor.GetColumnIndex(DocumentsContract.Document.ColumnDocumentId);
                    int nameCol = cursor.GetColumnIndex(DocumentsContract.Document.ColumnDisplayName);
                    int mimeCol = cursor.GetColumnIndex(DocumentsContract.Document.ColumnMimeType);

                    while (cursor.MoveToNext())
                    {
                        var name = nameCol >= 0 ? cursor.GetString(nameCol) : null;
                        var mime = mimeCol >= 0 ? cursor.GetString(mimeCol) : null;
                        var docId = idCol >= 0 ? cursor.GetString(idCol) : null;

                        if (mime == DocumentsContract.Document.MimeTypeDir &&
                            string.Equals(name, folderName, StringComparison.OrdinalIgnoreCase) &&
                            !string.IsNullOrEmpty(docId))
                        {
                            return DocumentsContract.BuildDocumentUriUsingTree(treeUri, docId);
                        }
                    }
                }
            }

            return DocumentsContract.CreateDocument(resolver, rootDocUri, DocumentsContract.Document.MimeTypeDir, folderName);
        }
        catch
        {
            return null;
        }
    }
}
