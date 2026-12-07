using System.Security.Claims;
using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pulse.Application.Abstractions;
using Pulse.Application.Cajas;
using Pulse.Application.Sync;

namespace Pulse.Api.Controllers.V1;

[ApiController]
[ApiVersion("1.0")]
[Route("v{version:apiVersion}/sync")]
[Authorize]
public sealed class SyncController(ISyncService sync, ICajaService cajas) : ControllerBase
{
    [HttpPost("productos")]
    public async Task<ActionResult<SyncBatchResponse>> PushProductos([FromBody] ProductosSyncRequest body, CancellationToken ct)
    {
        var tid = TenantId();
        var result = await sync.PushProductosAsync(tid, body, ct);
        return Ok(result);
    }

    [HttpPost("clientes")]
    public async Task<ActionResult<SyncBatchResponse>> PushClientes([FromBody] ClientesSyncRequest body, CancellationToken ct)
    {
        var tid = TenantId();
        var result = await sync.PushClientesAsync(tid, body, ct);
        return Ok(result);
    }

    [HttpPost("ventas")]
    public async Task<ActionResult<SyncBatchResponse>> PushVentas([FromBody] VentasSyncRequest body, CancellationToken ct)
    {
        var tid = TenantId();
        var result = await sync.PushVentasAsync(tid, UserId(), body, ct);
        return Ok(result);
    }

    [HttpPost("cobros")]
    public async Task<ActionResult<SyncBatchResponse>> PushCobros([FromBody] CobrosSyncRequest body, CancellationToken ct)
    {
        var tid = TenantId();
        var result = await sync.PushCobrosAsync(tid, body, ct);
        return Ok(result);
    }

    [HttpPost("unidades")]
    public async Task<ActionResult<SyncBatchResponse>> PushUnidades([FromBody] UnidadesSyncRequest body, CancellationToken ct)
    {
        var tid = TenantId();
        var result = await sync.PushUnidadesAsync(tid, body, ct);
        return Ok(result);
    }

    [HttpPost("proveedores")]
    public async Task<ActionResult<SyncBatchResponse>> PushProveedores([FromBody] ProveedoresSyncRequest body, CancellationToken ct)
    {
        var tid = TenantId();
        var result = await sync.PushProveedoresAsync(tid, body, ct);
        return Ok(result);
    }

    [HttpPost("compras-proveedor")]
    public async Task<ActionResult<SyncBatchResponse>> PushComprasProveedor([FromBody] ComprasProveedorSyncRequest body, CancellationToken ct)
    {
        var tid = TenantId();
        var result = await sync.PushComprasProveedorAsync(tid, body, ct);
        return Ok(result);
    }

    [HttpPost("pagos-proveedor")]
    public async Task<ActionResult<SyncBatchResponse>> PushPagosProveedor([FromBody] PagosProveedorSyncRequest body, CancellationToken ct)
    {
        var tid = TenantId();
        var result = await sync.PushPagosProveedorAsync(tid, body, ct);
        return Ok(result);
    }

    /// <summary>
    /// Abre y/o cierra turnos de caja. Orden recomendado del push: caja-sesiones (aperturas) →
    /// ventas/cobros/pagos/movimientos → caja-sesiones (cierres). Un turno rechazado por regla de
    /// negocio (caja ya abierta, inactiva) vuelve con status "rejected" y error, sin tirar el lote.
    /// </summary>
    [HttpPost("caja-sesiones")]
    public async Task<ActionResult<SyncBatchResponse>> PushCajaSesiones([FromBody] CajaSesionesSyncRequest body, CancellationToken ct)
    {
        var result = await cajas.PushSesionesAsync(TenantId(), UserId(), body, ct);
        return Ok(result);
    }

    [HttpPost("movimientos-caja")]
    public async Task<ActionResult<SyncBatchResponse>> PushMovimientosCaja([FromBody] MovimientosCajaSyncRequest body, CancellationToken ct)
    {
        var result = await cajas.PushMovimientosAsync(TenantId(), UserId(), body, ct);
        return Ok(result);
    }

    private Guid TenantId()
    {
        var v = User.FindFirst("tenant_id")?.Value;
        if (v == null || !Guid.TryParse(v, out var g))
            throw new InvalidOperationException("Falta claim tenant_id.");
        return g;
    }

    private Guid UserId()
    {
        var v = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (v == null || !Guid.TryParse(v, out var g))
            throw new InvalidOperationException("Falta claim de usuario.");
        return g;
    }
}
