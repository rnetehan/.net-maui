namespace AkilliDosyaDonusturucu.Core.Abstractions;

/// <summary>
/// Android Share Intent (ACTION_SEND / ACTION_SEND_MULTIPLE) ile gelen dosyaları
/// soğuk başlangıçta tamponlar, sıcak başlangıçta anlık olarak UI'a iletir.
/// </summary>
public interface IShareIntentService
{
    event EventHandler<IReadOnlyList<PickedFilePayload>>? FilesReceived;

    void PublishIncomingFiles(IReadOnlyList<PickedFilePayload> files);

    IReadOnlyList<PickedFilePayload> ConsumePendingFiles();
}
