namespace Pulse.Application.Abstractions;

/// <summary>
/// Teléfono que hace el sync (header <c>X-Device-Id</c>). Los <c>local_id</c> que manda la app son
/// autoincrementales de SU base SQLite, así que dos teléfonos del mismo negocio repiten números:
/// los mapeos local→remoto se guardan por (negocio, dispositivo, local_id).
/// "" = app vieja que no manda el header (comportamiento anterior, sin aislamiento).
/// </summary>
public interface ISyncDeviceContext
{
    string DeviceId { get; }
}
