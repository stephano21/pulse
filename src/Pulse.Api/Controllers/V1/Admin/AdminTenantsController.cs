using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Pulse.Application.Abstractions;
using Pulse.Infrastructure.Identity;

namespace Pulse.Api.Controllers.V1.Admin;

[ApiController]
[ApiVersion("1.0")]
[Route("v{version:apiVersion}/admin/tenants")]
[Authorize(Roles = Roles.SuperAdmin)]
public sealed class AdminTenantsController(IAdminService admin) : ControllerBase
{
    public sealed class CreateTenantRequest
    {
        public string Name { get; set; } = "";
    }

    public sealed class UpdateTenantRequest
    {
        public string Name { get; set; } = "";
        public string? NotificationEmail { get; set; }
    }

    public sealed class CreateTenantUserRequest
    {
        public string Email { get; set; } = "";
        public string Password { get; set; } = "";
        /// <summary>Dueno, Gerente o Vendedor.</summary>
        public string Role { get; set; } = "";
        /// <summary>Nombre para mostrar (opcional; si falta se muestra el correo).</summary>
        public string? FullName { get; set; }
    }

    public sealed class SetTenantLogoRequest
    {
        /// <summary>Id devuelto por POST /v1/files — subí el archivo primero, después asociálo acá.</summary>
        public Guid FileId { get; set; }
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var tenants = await admin.ListTenantsAsync(ct);
        return Ok(tenants);
    }

    [HttpGet("{tenantId:guid}")]
    public async Task<IActionResult> Get(Guid tenantId, CancellationToken ct)
    {
        var tenant = await admin.GetTenantAsync(tenantId, ct);
        return tenant is null ? NotFound() : Ok(tenant);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] CreateTenantRequest body, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(body.Name))
            return Problem(title: "Nombre requerido", statusCode: StatusCodes.Status400BadRequest);

        var tenant = await admin.CreateTenantAsync(body.Name, ct);
        return CreatedAtAction(nameof(Get), new { tenantId = tenant.Id, version = "1.0" }, tenant);
    }

    /// <summary>
    /// Alta de un usuario (Dueño, Gerente o Vendedor) en cualquier negocio, con el correo ya
    /// confirmado — p. ej. para crear el negocio de un cliente y su Dueño sin que se registre.
    /// 404 si el negocio no existe; 400 si el correo ya existe, la contraseña es débil o el rol no es válido.
    /// </summary>
    [HttpPost("{tenantId:guid}/users")]
    public async Task<IActionResult> CreateUser(Guid tenantId, [FromBody] CreateTenantUserRequest body, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(body.Email) || string.IsNullOrWhiteSpace(body.Password))
            return Problem(title: "Correo y contraseña requeridos", statusCode: StatusCodes.Status400BadRequest);

        if (await admin.GetTenantAsync(tenantId, ct) is null)
            return NotFound();

        var user = await admin.CreateTeamUserAsync(tenantId, body.Email.Trim(), body.Password, body.Role, body.FullName, ct);
        return Created($"/v1/admin/users?tenant_id={tenantId}", user);
    }

    [HttpPut("{tenantId:guid}")]
    public async Task<IActionResult> Update(Guid tenantId, [FromBody] UpdateTenantRequest body, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(body.Name))
            return Problem(title: "Nombre requerido", statusCode: StatusCodes.Status400BadRequest);

        var tenant = await admin.UpdateTenantAsync(tenantId, body.Name, body.NotificationEmail, ct);
        return tenant is null ? NotFound() : Ok(tenant);
    }

    [HttpPut("{tenantId:guid}/logo")]
    public async Task<IActionResult> SetLogo(Guid tenantId, [FromBody] SetTenantLogoRequest body, CancellationToken ct)
    {
        var tenant = await admin.SetTenantLogoAdminAsync(tenantId, body.FileId, ct);
        return tenant is null ? NotFound() : Ok(tenant);
    }

    [HttpDelete("{tenantId:guid}")]
    public async Task<IActionResult> Delete(Guid tenantId, CancellationToken ct)
    {
        var result = await admin.DeleteTenantAsync(tenantId, ct);
        return result switch
        {
            null => NotFound(),
            false => Problem(title: "No se puede borrar", detail: "El tenant tiene usuarios.", statusCode: StatusCodes.Status409Conflict),
            true => NoContent()
        };
    }
}
