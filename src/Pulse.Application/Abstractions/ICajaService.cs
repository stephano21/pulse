using Pulse.Application.Cajas;
using Pulse.Application.Sync;

namespace Pulse.Application.Abstractions;

public interface ICajaService
{
    // Configuración (online)
    Task<PagedCajasResponse> PullCajasAsync(Guid tenantId, DateTimeOffset? updatedSince, string? cursor, int limit, CancellationToken ct);
    Task<CajaDto> CreateCajaAsync(Guid tenantId, UpsertCajaRequest request, CancellationToken ct);
    /// <summary>Null si la caja no existe en el tenant.</summary>
    Task<CajaDto?> UpdateCajaAsync(Guid tenantId, Guid cajaId, UpsertCajaRequest request, CancellationToken ct);
    /// <summary>Baja lógica. Falla (InvalidOperationException) si tiene un turno abierto.</summary>
    Task<bool> DeleteCajaAsync(Guid tenantId, Guid cajaId, CancellationToken ct);

    // Turnos y movimientos (offline-first)
    /// <summary>`userId` queda como quien abrió (al crear) o quien cerró (al cerrar).</summary>
    Task<SyncBatchResponse> PushSesionesAsync(Guid tenantId, Guid userId, CajaSesionesSyncRequest request, CancellationToken ct);
    Task<SyncBatchResponse> PushMovimientosAsync(Guid tenantId, Guid userId, MovimientosCajaSyncRequest request, CancellationToken ct);
    /// <summary>
    /// `arqueoCiego` = true (Vendedor): MontoEsperado y Diferencia vuelven null, para que quien
    /// cuenta el efectivo no sepa cuánto "debería" haber. Solo Dueño/Gerente/SuperAdmin los ven.
    /// </summary>
    Task<PagedCajaSesionesResponse> PullSesionesAsync(Guid tenantId, DateTimeOffset? updatedSince, string? cursor, int limit, bool arqueoCiego, CancellationToken ct);
    Task<PagedMovimientosCajaResponse> PullMovimientosAsync(Guid tenantId, DateTimeOffset? createdSince, string? cursor, int limit, CancellationToken ct);

    /// <summary>Null si el turno no existe en el tenant.</summary>
    Task<ArqueoCajaDto?> GetArqueoAsync(Guid tenantId, Guid cajaSesionId, CancellationToken ct);
}
