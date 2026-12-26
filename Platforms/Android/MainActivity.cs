using Android;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Android.Provider;
using AndroidX.Core.App;
using AndroidX.Core.Content;
using AkilliDosyaDonusturucu.Core.Abstractions;

namespace AkilliDosyaDonusturucu;

[Activity(
    Theme = "@style/Maui.SplashTheme",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTask,
    Exported = true,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
[IntentFilter(
    [Intent.ActionSend, Intent.ActionSendMultiple],
    Categories = [Intent.CategoryDefault],
    DataMimeTypes = ["image/*", "audio/*", "video/*"],
    Label = "Formatly ile Dönüştür")]
public class MainActivity : MauiAppCompatActivity
{
    private const int RequestCodePickFiles = 9101;
    private const int RequestCodePickFolder = 9102;
    private const int RequestCodeCreateDocument = 9103;
    private const int RequestCodeMediaPermissions = 9104;

    private static MainActivity? _current;
    private TaskCompletionSource<IReadOnlyList<Android.Net.Uri>>? _pickFilesTcs;
    private TaskCompletionSource<Android.Net.Uri?>? _pickFolderTcs;
    private TaskCompletionSource<Android.Net.Uri?>? _createDocTcs;
    private TaskCompletionSource<bool>? _permissionsTcs;

    public static MainActivity? Current => _current;

    protected override void OnCreate(Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        _current = this;
        HandleShareIntent(Intent);
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        Intent = intent;
        HandleShareIntent(intent);
    }

    /// <summary>
    /// Play Store uyumlu çalışma zamanı medya okuma izinlerini ister.
    /// </summary>
    public Task<bool> RequestMediaPermissionsAsync()
    {
        string[] required = OperatingSystem.IsAndroidVersionAtLeast(33)
            ? [Manifest.Permission.ReadMediaImages, Manifest.Permission.ReadMediaAudio, Manifest.Permission.ReadMediaVideo]
            : [Manifest.Permission.ReadExternalStorage];

        var missing = required
            .Where(p => ContextCompat.CheckSelfPermission(this, p) != Permission.Granted)
            .ToArray();

        if (missing.Length == 0)
            return Task.FromResult(true);

        _permissionsTcs?.TrySetResult(false);
        var tcs = new TaskCompletionSource<bool>();
        _permissionsTcs = tcs;

        MainThread.BeginInvokeOnMainThread(() =>
        {
            try
            {
                ActivityCompat.RequestPermissions(this, missing, RequestCodeMediaPermissions);
            }
            catch
            {
                tcs.TrySetResult(false);
            }
        });

        return tcs.Task;
    }

    public override void OnRequestPermissionsResult(int requestCode, string[] permissions, Permission[] grantResults)
    {
#pragma warning disable CA1416
        base.OnRequestPermissionsResult(requestCode, permissions, grantResults);
#pragma warning restore CA1416

        if (requestCode == RequestCodeMediaPermissions)
        {
            var tcs = _permissionsTcs;
            _permissionsTcs = null;
            bool anyGranted = grantResults.Any(r => r == Permission.Granted);
            tcs?.TrySetResult(anyGranted);
        }
    }

    /// <summary>
    /// Android SAF ACTION_OPEN_DOCUMENT ile görsel, ses ve video dosyalarını seçer.
    /// </summary>
    public Task<IReadOnlyList<Android.Net.Uri>> PickDocumentsAsync(bool allowMultiple)
    {
        _pickFilesTcs?.TrySetResult([]);
        var tcs = new TaskCompletionSource<IReadOnlyList<Android.Net.Uri>>();
        _pickFilesTcs = tcs;

        MainThread.BeginInvokeOnMainThread(() =>
        {
            try
            {
                var intent = new Intent(Intent.ActionOpenDocument);
                intent.AddCategory(Intent.CategoryOpenable);
                intent.SetType("*/*");
                intent.PutExtra(Intent.ExtraMimeTypes, new[] { "image/*", "audio/*", "video/*" });
                intent.PutExtra(Intent.ExtraAllowMultiple, allowMultiple);

#pragma warning disable CA1422
                StartActivityForResult(intent, RequestCodePickFiles);
#pragma warning restore CA1422
            }
            catch
            {
                tcs.TrySetResult([]);
            }
        });

        return tcs.Task;
    }

    /// <summary>
    /// Android SAF ACTION_OPEN_DOCUMENT_TREE ile doğrudan klasör seçer.
    /// </summary>
    public Task<Android.Net.Uri?> PickFolderTreeAsync()
    {
        _pickFolderTcs?.TrySetResult(null);
        var tcs = new TaskCompletionSource<Android.Net.Uri?>();
        _pickFolderTcs = tcs;

        MainThread.BeginInvokeOnMainThread(() =>
        {
            try
            {
                var intent = new Intent(Intent.ActionOpenDocumentTree);
                intent.AddFlags(ActivityFlags.GrantReadUriPermission | ActivityFlags.GrantWriteUriPermission);

#pragma warning disable CA1422
                StartActivityForResult(intent, RequestCodePickFolder);
#pragma warning restore CA1422
            }
            catch
            {
                tcs.TrySetResult(null);
            }
        });

        return tcs.Task;
    }

    /// <summary>
    /// Android SAF ACTION_CREATE_DOCUMENT ile kullanıcının kaydedilecek klasörü ve dosya adını seçmesini sağlar.
    /// </summary>
    public Task<Android.Net.Uri?> CreateDocumentAsync(string suggestedFileName, string mimeType)
    {
        _createDocTcs?.TrySetResult(null);
        var tcs = new TaskCompletionSource<Android.Net.Uri?>();
        _createDocTcs = tcs;

        MainThread.BeginInvokeOnMainThread(() =>
        {
            try
            {
                var intent = new Intent(Intent.ActionCreateDocument);
                intent.AddCategory(Intent.CategoryOpenable);
                intent.SetType(string.IsNullOrWhiteSpace(mimeType) ? "*/*" : mimeType);
                intent.PutExtra(Intent.ExtraTitle, suggestedFileName);

#pragma warning disable CA1422
                StartActivityForResult(intent, RequestCodeCreateDocument);
#pragma warning restore CA1422
            }
            catch
            {
                tcs.TrySetResult(null);
            }
        });

        return tcs.Task;
    }

    protected override void OnActivityResult(int requestCode, Result resultCode, Intent? data)
    {
#pragma warning disable CA1422
        base.OnActivityResult(requestCode, resultCode, data);
#pragma warning restore CA1422

        if (requestCode == RequestCodePickFiles)
        {
            var tcs = _pickFilesTcs;
            _pickFilesTcs = null;

            if (resultCode != Result.Ok || data is null)
            {
                tcs?.TrySetResult([]);
                return;
            }

            var uris = new List<Android.Net.Uri>();
            if (data.ClipData is not null)
            {
                for (int i = 0; i < data.ClipData.ItemCount; i++)
                {
                    var u = data.ClipData.GetItemAt(i)?.Uri;
                    if (u is not null)
                        uris.Add(u);
                }
            }
            else if (data.Data is not null)
            {
                uris.Add(data.Data);
            }

            tcs?.TrySetResult(uris);
            return;
        }

        if (requestCode == RequestCodePickFolder)
        {
            var tcs = _pickFolderTcs;
            _pickFolderTcs = null;
            tcs?.TrySetResult(resultCode == Result.Ok ? data?.Data : null);
            return;
        }

        if (requestCode == RequestCodeCreateDocument)
        {
            var tcs = _createDocTcs;
            _createDocTcs = null;
            tcs?.TrySetResult(resultCode == Result.Ok ? data?.Data : null);
        }
    }

    private void HandleShareIntent(Intent? intent)
    {
        if (intent is null)
            return;

        var action = intent.Action;
        if (action is not (Intent.ActionSend or Intent.ActionSendMultiple))
            return;

        var uris = ExtractSharedUris(intent);
        if (uris.Count == 0)
            return;

        var payloads = new List<PickedFilePayload>();
        var incomingDir = Path.Combine(FileSystem.CacheDirectory, "incoming");
        Directory.CreateDirectory(incomingDir);

        foreach (var uri in uris)
        {
            var payload = CopyContentUriToCache(ContentResolver, uri, incomingDir);
            if (payload is not null)
                payloads.Add(payload);
        }

        if (payloads.Count == 0)
            return;

        var shareService = IPlatformApplication.Current?.Services.GetService<IShareIntentService>();
        shareService?.PublishIncomingFiles(payloads);
    }

    private static List<Android.Net.Uri> ExtractSharedUris(Intent intent)
    {
        var result = new List<Android.Net.Uri>();

        if (intent.Action == Intent.ActionSend)
        {
#pragma warning disable CA1422
            var singleUri = OperatingSystem.IsAndroidVersionAtLeast(33)
                ? intent.GetParcelableExtra(Intent.ExtraStream, Java.Lang.Class.FromType(typeof(Android.Net.Uri))) as Android.Net.Uri
                : intent.GetParcelableExtra(Intent.ExtraStream) as Android.Net.Uri;
#pragma warning restore CA1422

            if (singleUri is not null)
                result.Add(singleUri);
        }
        else if (intent.Action == Intent.ActionSendMultiple)
        {
#pragma warning disable CA1422
            var multiUris = OperatingSystem.IsAndroidVersionAtLeast(33)
                ? intent.GetParcelableArrayListExtra(Intent.ExtraStream, Java.Lang.Class.FromType(typeof(Android.Net.Uri)))
                : intent.GetParcelableArrayListExtra(Intent.ExtraStream);
#pragma warning restore CA1422

            if (multiUris is not null)
            {
                foreach (var item in multiUris)
                {
                    if (item is Android.Net.Uri uri)
                        result.Add(uri);
                }
            }
        }

        return result;
    }

    internal static PickedFilePayload? CopyContentUriToCache(
        ContentResolver? resolver,
        Android.Net.Uri uri,
        string incomingDir,
        string? knownDisplayName = null,
        string? knownMimeType = null)
    {
        try
        {
            if (resolver is null)
                return null;

            var mimeType = knownMimeType ?? resolver.GetType(uri);
            var originalName = knownDisplayName ?? QueryDisplayName(resolver, uri) ?? $"dosya_{DateTime.Now:HHmmss}";
            var safeFileName = $"{Guid.NewGuid():N}_{SanitizeName(originalName)}";
            var destPath = Path.Combine(incomingDir, safeFileName);

            using var input = resolver.OpenInputStream(uri);
            if (input is null)
                return null;

            using var output = File.Create(destPath);
            input.CopyTo(output);

            return new PickedFilePayload(
                LocalCachePath: destPath,
                OriginalFileName: originalName,
                ContentType: mimeType,
                SourceUri: uri.ToString());
        }
        catch
        {
            return null;
        }
    }

    internal static string? QueryDisplayName(ContentResolver resolver, Android.Net.Uri uri)
    {
        try
        {
            using var cursor = resolver.Query(uri, [IOpenableColumns.DisplayName], null, null, null);
            if (cursor is not null && cursor.MoveToFirst())
            {
                var idx = cursor.GetColumnIndex(IOpenableColumns.DisplayName);
                if (idx >= 0)
                    return cursor.GetString(idx);
            }
        }
        catch { /* yoksay */ }

        return uri.LastPathSegment;
    }

    private static string SanitizeName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return string.Concat(name.Select(c => invalid.Contains(c) ? '_' : c));
    }
}
