using AkilliDosyaDonusturucu.Core.Abstractions;

namespace AkilliDosyaDonusturucu.Services;

public sealed class CrossPlatformMediaPermissionService : IMediaPermissionService
{
    public Task<bool> EnsureMediaReadPermissionsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult(true);
}
