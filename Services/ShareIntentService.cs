using AkilliDosyaDonusturucu.Core.Abstractions;

namespace AkilliDosyaDonusturucu.Services;

public sealed class ShareIntentService : IShareIntentService
{
    private readonly object _lock = new();
    private readonly List<PickedFilePayload> _pendingFiles = [];

    public event EventHandler<IReadOnlyList<PickedFilePayload>>? FilesReceived;

    public void PublishIncomingFiles(IReadOnlyList<PickedFilePayload> files)
    {
        if (files.Count == 0)
            return;

        EventHandler<IReadOnlyList<PickedFilePayload>>? handler;
        lock (_lock)
        {
            handler = FilesReceived;
            if (handler is null)
            {
                // Soğuk başlangıç (cold start): UI henüz abone olmadıysa dosyaları tamponla
                _pendingFiles.AddRange(files);
                return;
            }
        }

        // Sıcak başlangıç (warm start): doğrudan UI'a bildir
        handler.Invoke(this, files);
    }

    public IReadOnlyList<PickedFilePayload> ConsumePendingFiles()
    {
        lock (_lock)
        {
            if (_pendingFiles.Count == 0)
                return [];

            var snapshot = _pendingFiles.ToList();
            _pendingFiles.Clear();
            return snapshot;
        }
    }
}
