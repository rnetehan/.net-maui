using AkilliDosyaDonusturucu.Core.Abstractions;

namespace AkilliDosyaDonusturucu.Platforms.Android.Services;

public sealed class AndroidMediaPermissionService : IMediaPermissionService
{
    public async Task<bool> EnsureMediaReadPermissionsAsync(CancellationToken cancellationToken = default)
    {
        var activity = MainActivity.Current;
        if (activity is null)
            return true;

        return await activity.RequestMediaPermissionsAsync();
    }
}
