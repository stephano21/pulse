using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pulse.Application.Abstractions;
using Pulse.Application.Cajas;
using Pulse.Infrastructure.Identity;

namespace Pulse.Api.Controllers.V1;

/// <summary>
/// Cajas del negocio y su arqueo. La configuración (crear/editar/eliminar cajas) es online y
/// exclusiva del Dueño; abrir/cerrar turnos y registrar movimientos es offline-first y sube por
/// /v1/sync/caja-sesiones y /v1/sync/movimientos-caja. Acá solo se bajan (pull) y se consulta el arqueo.
///
/// Arqueo ciego: el Vendedor cuenta y cierra sin ver el efectivo esperado ni la diferencia (así
/// el conteo es honesto y no se "ajusta" al número). Solo Dueño, Gerente y SuperAdmin los ven.
/// </summary>
[ApiController]
[ApiVersion("1.0")]
[Route("v{version:apiVersion}")]
[Authorize]
public sealed class CajasController(ICajaService cajas) : ControllerBase
{
    [HttpGet("cajas")]
    public async Task<ActionResult<PagedCajasResponse>> List(
        [FromQuery(Name = "updated_since")] DateTimeOffset? updatedSince,
        [FromQuery] string? cursor,
        [FromQuery] int limit = 100,
        CancellationToken ct = default)
        => Ok(await cajas.PullCajasAsync(TenantId(), updatedSince, cursor, limit, ct));

    [HttpPost("cajas")]
    [Authorize(Roles = $"{Roles.Dueno},{Roles.SuperAdmin}")]
    public async Task<IActionResult> Create([FromBody] UpsertCajaRequest body, CancellationToken ct)
    {
        try
        {
            var caja = await cajas.CreateCajaAsync(TenantId(), body, ct);
            return StatusCode(StatusCodes.Status201Created, caja);
        }
        catch (InvalidOperationException e)
        {
            return Problem(title: "No se pudo crear la caja", detail: e.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpPut("cajas/{cajaId:guid}")]
    [Authorize(Roles = $"{Roles.Dueno},{Roles.SuperAdmin}")]
    public async Task<IActionResult> Update(Guid cajaId, [FromBody] UpsertCajaRequest body, CancellationToken ct)
    {
        try
        {
            var caja = await cajas.UpdateCajaAsync(TenantId(), cajaId, body, ct);
            return caja is null ? NotFound() : Ok(caja);
        }
        catch (InvalidOperationException e)
        {
            return Problem(title: "No se pudo actualizar la caja", detail: e.Message, statusCode: StatusCodes.Status400BadRequest);
        }
    }

    [HttpDelete("cajas/{cajaId:guid}")]
    [Authorize(Roles = $"{Roles.Dueno},{Roles.SuperAdmin}")]
    public async Task<IActionResult> Delete(Guid cajaId, CancellationToken ct)
    {
        try
        {
            return await cajas.DeleteCajaAsync(TenantId(), cajaId, ct) ? NoContent() : NotFound();
        }
        catch (InvalidOperationException e)
        {
            return Problem(title: "No se pudo eliminar la caja", detail: e.Message, statusCode: StatusCodes.Status409Conflict);
        }
    }

    [HttpGet("caja-sesiones")]
    public async Task<ActionResult<PagedCajaSesionesResponse>> Sesiones(
        [FromQuery(Name = "updated_since")] DateTimeOffset? updatedSince,
        [FromQuery] string? cursor,
        [FromQuery] int limit = 100,
        CancellationToken ct = default)
        => Ok(await cajas.PullSesionesAsync(TenantId(), updatedSince, cursor, limit, arqueoCiego: !PuedeVerArqueo(), ct));

    [HttpGet("movimientos-caja")]
    public async Task<ActionResult<PagedMovimientosCajaResponse>> Movimientos(
        [FromQuery(Name = "created_since")] DateTimeOffset? createdSince,
        [FromQuery] string? cursor,
        [FromQuery] int limit = 100,
        CancellationToken ct = default)
        => Ok(await cajas.PullMovimientosAsync(TenantId(), createdSince, cursor, limit, ct));

    /// <summary>Arqueo en vivo de un turno (abierto o cerrado): esperado vs. contado, con el desglose. Solo Dueño/Gerente/SuperAdmin.</summary>
    [HttpGet("caja-sesiones/{sesionId:guid}/arqueo")]
    public async Task<ActionResult<ArqueoCajaDto>> Arqueo(Guid sesionId, CancellationToken ct)
    {
        if (!PuedeVerArqueo())
            return Problem(title: "Arqueo ciego", detail: "Solo el dueño o el gerente pueden ver el efectivo esperado y la diferencia.", statusCode: StatusCodes.Status403Forbidden);

        var a = await cajas.GetArqueoAsync(TenantId(), sesionId, ct);
        return a is null ? NotFound() : Ok(a);
    }

    /// <summary>Cualquier otro rol (Vendedor, o sin rol) hace el arqueo a ciegas.</summary>
    private bool PuedeVerArqueo() =>
        User.IsInRole(Roles.Dueno) || User.IsInRole(Roles.Gerente) || User.IsInRole(Roles.SuperAdmin);

    private Guid TenantId()
    {
        var v = User.FindFirst("tenant_id")?.Value;
        if (v == null || !Guid.TryParse(v, out var g))
            throw new InvalidOperationException("Falta claim tenant_id.");
        return g;
    }
}
