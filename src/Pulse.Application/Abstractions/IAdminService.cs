using Pulse.Application.Admin;
using Pulse.Application.Sync;

namespace Pulse.Application.Abstractions;

public interface IAdminService
{
    Task<IReadOnlyList<AdminTenantDto>> ListTenantsAsync(CancellationToken ct);
    Task<AdminTenantDto?> GetTenantAsync(Guid tenantId, CancellationToken ct);
    Task<AdminTenantDto> CreateTenantAsync(string name, CancellationToken ct);
    Task<AdminTenantDto?> UpdateTenantAsync(Guid tenantId, string name, string? notificationEmail, CancellationToken ct);

    /// <summary>
    /// Asocia un archivo ya subido (POST /v1/files) como logo del tenant. Devuelve null si el
    /// tenant no existe; lanza InvalidOperationException si el archivo no existe o es de otro tenant.
    /// </summary>
    Task<AdminTenantDto?> SetTenantLogoAsync(Guid tenantId, Guid fileId, CancellationToken ct);

    /// <summary>Como SetTenantLogoAsync, pero sin exigir que el archivo pertenezca al tenant (lo usa /v1/admin, el SuperAdmin gestiona cualquier tenant).</summary>
    Task<AdminTenantDto?> SetTenantLogoAdminAsync(Guid tenantId, Guid fileId, CancellationToken ct);

    /// <summary>
    /// Borra un tenant SOLO si no tiene usuarios (pensado para limpiar huérfanos de registros que
    /// fallaron a mitad de camino, no para negocios reales con datos). Null = no existe;
    /// false = existe pero tiene usuarios, no se borró; true = borrado.
    /// </summary>
    Task<bool?> DeleteTenantAsync(Guid tenantId, CancellationToken ct);

    Task<IReadOnlyList<AdminUserDto>> ListUsersAsync(Guid? tenantId, CancellationToken ct);

    /// <summary>
    /// Crea un usuario dentro de un tenant existente, con el correo ya confirmado (lo da de alta
    /// alguien que ya pertenece al tenant, así que no hace falta el flujo de confirmación por
    /// correo). Usado por POST /v1/team/users (Dueño, su propio tenant) y POST
    /// /v1/admin/tenants/{id}/users (SuperAdmin, cualquier tenant; verifica antes que exista). `role` debe ser uno de Roles.Dueno/Gerente/Vendedor.
    /// Lanza InvalidOperationException si Identity rechaza el alta (correo duplicado, contraseña
    /// débil, etc.) o si `role` no es válido.
    /// </summary>
    Task<AdminUserDto> CreateTeamUserAsync(Guid tenantId, string email, string password, string role, string? fullName, CancellationToken ct);

    /// <summary>
    /// Edita nombre y/o rol de un miembro del propio equipo (null = no tocar ese campo; nombre ""
    /// lo borra). Null si el usuario no existe o es de otro tenant. Lanza InvalidOperationException
    /// (→ 400) si el rol es inválido o si el cambio dejaría al tenant sin ningún Dueño activo.
    /// </summary>
    Task<AdminUserDto?> UpdateTeamUserAsync(Guid tenantId, Guid userId, string? fullName, string? role, CancellationToken ct);

    /// <summary>Promueve/revoca SuperAdmin. Devuelve false si la operación dejaría el sistema sin ningún SuperAdmin.</summary>
    Task<bool> SetSuperAdminAsync(Guid userId, bool enabled, CancellationToken ct);

    /// <summary>
    /// Cambia el rol de tenant de un usuario (Dueno/Gerente/Vendedor) — un usuario tiene como
    /// mucho uno de estos tres a la vez, así que esto reemplaza el que tuviera, no lo acumula.
    /// No toca SuperAdmin (es un rol aparte, global). Devuelve false si el usuario no existe o
    /// `role` no es válido.
    /// </summary>
    Task<bool> SetTenantRoleAsync(Guid userId, string role, CancellationToken ct);

    /// <summary>Marca/desmarca el correo como confirmado a mano (soporte). Devuelve false si el usuario no existe.</summary>
    Task<bool> SetEmailConfirmedAsync(Guid userId, bool confirmed, CancellationToken ct);

    /// <summary>
    /// Activa/desactiva el acceso del usuario (lockout indefinido de Identity — no puede iniciar
    /// sesión ni refrescar el token mientras esté inactivo). Devuelve false si el usuario no existe
    /// o si esta acción dejaría el sistema sin ningún SuperAdmin.
    /// </summary>
    Task<bool> SetUserActiveAsync(Guid userId, bool active, CancellationToken ct);

    /// <summary>Mueve un usuario a otro tenant. Devuelve null si el usuario o el tenant destino no existen.</summary>
    Task<AdminUserDto?> MoveUserToTenantAsync(Guid userId, Guid tenantId, CancellationToken ct);

    /// <summary>
    /// Restablece la contraseña de un usuario a mano (soporte: perdió el correo, quedó trabado, etc.).
    /// Devuelve false si el usuario no existe. Lanza InvalidOperationException si la contraseña no
    /// cumple la política (se mapea a 400).
    /// </summary>
    Task<bool> ResetPasswordAsync(Guid userId, string newPassword, CancellationToken ct);

    /// <summary>Como SetUserActiveAsync, pero solo si el usuario pertenece a `tenantId` (lo usa /v1/team — el Dueño solo gestiona su propio equipo). Null = no existe o es de otro tenant. Lanza InvalidOperationException si desactivaría al último Dueño activo.</summary>
    Task<bool?> SetTeamUserActiveAsync(Guid tenantId, Guid userId, bool active, CancellationToken ct);

    /// <summary>Como ResetPasswordAsync, pero solo si el usuario pertenece a `tenantId`. Null = no existe o es de otro tenant.</summary>
    Task<bool?> ResetTeamUserPasswordAsync(Guid tenantId, Guid userId, string newPassword, CancellationToken ct);

    /// <summary>Corrige manualmente el stock de un producto. Devuelve null si el producto no existe en el tenant.</summary>
    Task<ProductoDto?> AdjustProductoStockAsync(Guid tenantId, Guid productoId, int stock, CancellationToken ct);

    /// <summary>
    /// Asocia un archivo ya subido (POST /v1/files) como imagen del producto. Devuelve null si el
    /// producto no existe; lanza InvalidOperationException si el archivo no existe o es de otro tenant.
    /// </summary>
    Task<ProductoDto?> SetProductoImagenAsync(Guid tenantId, Guid productoId, Guid fileId, CancellationToken ct);

    /// <summary>Como SetProductoImagenAsync, pero sin exigir que el archivo pertenezca al tenant (lo usa /v1/admin, el SuperAdmin gestiona cualquier tenant).</summary>
    Task<ProductoDto?> SetProductoImagenAdminAsync(Guid tenantId, Guid productoId, Guid fileId, CancellationToken ct);

    /// <summary>Corrige manualmente deuda_inicial/saldo_a_favor de un cliente. Devuelve null si no existe en el tenant.</summary>
    Task<ClienteDto?> AdjustClienteSaldoAsync(Guid tenantId, Guid clienteId, decimal deudaInicial, decimal saldoAFavor, CancellationToken ct);

    /// <summary>
    /// Registra una venta a nombre del tenant (ej: soporte telefónico) y descuenta el stock de cada
    /// línea con producto asociado, igual que haría el propio negocio desde la app.
    /// </summary>
    Task<VentaDto> CreateVentaAsync(Guid tenantId, AdminCreateVentaRequest request, CancellationToken ct);

    /// <summary>
    /// Reversa (total o parcialmente) una venta: crea una nueva venta compensatoria con líneas en
    /// negativo — nunca edita ni borra la original — y repone el stock de cada línea reversada.
    /// `restrictToVendedorId` no nulo exige que la venta sea de ese vendedor (uso desde la app);
    /// null = sin restricción (Dueño). Lanza KeyNotFoundException si la venta no existe en el
    /// tenant, UnauthorizedAccessException si `restrictToVendedorId` no coincide con el vendedor
    /// de la venta, InvalidOperationException si ya es un reverso, si las cantidades pedidas
    /// exceden lo pendiente de reversar, o si ya se reversó por completo.
    /// </summary>
    Task<VentaDto> ReversarVentaAsync(
        Guid tenantId,
        Guid ventaId,
        Guid actorUserId,
        Guid? restrictToVendedorId,
        ReversarVentaRequest request,
        CancellationToken ct);

    /// <summary>Da de alta un proveedor a nombre del tenant (soporte). Lanza InvalidOperationException si el nombre está vacío.</summary>
    Task<ProveedorDto> CreateProveedorAsync(Guid tenantId, AdminCreateProveedorRequest request, CancellationToken ct);

    /// <summary>Registra una compra a crédito al proveedor (aumenta lo que se le debe).</summary>
    Task<CompraProveedorDto> CreateCompraProveedorAsync(Guid tenantId, AdminCreateCompraProveedorRequest request, CancellationToken ct);

    /// <summary>Registra un pago al proveedor (resta del neto del día), con foto de comprobante opcional.</summary>
    Task<PagoProveedorDto> CreatePagoProveedorAsync(Guid tenantId, AdminCreatePagoProveedorRequest request, CancellationToken ct);
}
