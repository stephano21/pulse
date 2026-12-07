using Microsoft.AspNetCore.Http;
using Pulse.Application.Abstractions;

namespace Pulse.Infrastructure.Sync;

/// <summary>Lee el dispositivo del header <c>X-Device-Id</c> del request actual.</summary>
public sealed class HttpSyncDeviceContext(IHttpContextAccessor http) : ISyncDeviceContext
{
    public const string Header = "X-Device-Id";
    private const int MaxLength = 64;

    public string DeviceId
    {
        get
        {
            var raw = http.HttpContext?.Request.Headers[Header].ToString().Trim() ?? "";
            return raw.Length > MaxLength ? raw[..MaxLength] : raw;
        }
    }
}

/// <summary>Dispositivo fijo (tests, o llamadas fuera de un request HTTP).</summary>
public sealed class FixedSyncDeviceContext(string deviceId) : ISyncDeviceContext
{
    public string DeviceId { get; } = deviceId;
}
