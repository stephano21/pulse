using System.Text.Json.Serialization;
using Pulse.Domain;

namespace Pulse.Application.Cajas;

// ── Configuración de cajas (online, la gestiona el Dueño; la app la baja para usarla offline) ──

public sealed class CajaDto
{
    public Guid Id { get; set; }
    public string Nombre { get; set; } = "";
    public decimal MontoAperturaSugerido { get; set; }
    public bool Activa { get; set; }

    /// <summary>Turno abierto ahora mismo en esta caja (null = está cerrada).</summary>
    public Guid? SesionAbiertaId { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class PagedCajasResponse
{
    public List<CajaDto> Items { get; set; } = [];
    public string? NextCursor { get; set; }
}

public sealed class UpsertCajaRequest
{
    public string Nombre { get; set; } = "";
    public decimal MontoAperturaSugerido { get; set; }
    public bool Activa { get; set; } = true;
}

// ── Turnos de caja (offline-first: se abren y cierran en la app y suben por /v1/sync/caja-sesiones) ──

/// <summary>
/// Un turno visto desde la app. El mismo LocalId se manda dos veces: al abrir (sin datos de
/// cierre) y al cerrar (con CerradaAt + MontoContado). Si el turno se abrió y cerró sin
/// conexión, se puede mandar una sola vez con todo.
/// </summary>
public sealed class CajaSesionSyncItem
{
    public long LocalId { get; set; }

    /// <summary>Id remoto del turno si la app ya lo conoce (obligatorio para cerrar un turno que se abrió en otro teléfono).</summary>
    public Guid? CajaSesionId { get; set; }
    public string? MutationId { get; set; }
    public Guid CajaId { get; set; }
    public decimal MontoApertura { get; set; }
    public DateTimeOffset AbiertaAt { get; set; }

    /// <summary>No nulo = este push cierra el turno.</summary>
    public DateTimeOffset? CerradaAt { get; set; }

    /// <summary>Efectivo contado al cerrar (requerido si CerradaAt viene).</summary>
    public decimal? MontoContado { get; set; }

    public string? NotaCierre { get; set; }
}

public sealed class CajaSesionesSyncRequest
{
    public List<CajaSesionSyncItem> Items { get; set; } = [];
}

public sealed class CajaSesionDto
{
    public Guid Id { get; set; }
    public long? LocalId { get; set; }
    public Guid CajaId { get; set; }
    public Guid AbiertaPorUserId { get; set; }
    public DateTimeOffset AbiertaAt { get; set; }
    public decimal MontoApertura { get; set; }
    public Guid? CerradaPorUserId { get; set; }
    public DateTimeOffset? CerradaAt { get; set; }
    public decimal? MontoContado { get; set; }
    public decimal? MontoEsperado { get; set; }
    public decimal? Diferencia { get; set; }
    public string? NotaCierre { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

public sealed class PagedCajaSesionesResponse
{
    public List<CajaSesionDto> Items { get; set; } = [];
    public string? NextCursor { get; set; }
}

// ── Movimientos manuales de caja (ingresos, retiros, gastos) ──

public sealed class MovimientoCajaSyncItem
{
    public long LocalId { get; set; }
    public string? MutationId { get; set; }

    /// <summary>Turno al que pertenece: el id remoto, o el local si el turno todavía no tenía id remoto en la app.</summary>
    public Guid? CajaSesionId { get; set; }
    public long? CajaSesionLocalId { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public TipoMovimientoCaja Tipo { get; set; }

    /// <summary>Siempre positivo; el Tipo define si suma o resta.</summary>
    public decimal Monto { get; set; }

    public string Concepto { get; set; } = "";
    public DateTimeOffset Fecha { get; set; }
}

public sealed class MovimientosCajaSyncRequest
{
    public List<MovimientoCajaSyncItem> Items { get; set; } = [];
}

public sealed class MovimientoCajaDto
{
    public Guid Id { get; set; }
    public long? LocalId { get; set; }
    public Guid CajaSesionId { get; set; }

    [JsonConverter(typeof(JsonStringEnumConverter))]
    public TipoMovimientoCaja Tipo { get; set; }

    public decimal Monto { get; set; }
    public string Concepto { get; set; } = "";
    public DateTimeOffset Fecha { get; set; }
    public Guid? UsuarioId { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class PagedMovimientosCajaResponse
{
    public List<MovimientoCajaDto> Items { get; set; } = [];
    public string? NextCursor { get; set; }
}

// ── Arqueo ──

public sealed class TotalesPorMetodo
{
    public decimal Efectivo { get; set; }
    public decimal Transferencia { get; set; }
    public int Cantidad { get; set; }
}

/// <summary>
/// Arqueo de un turno, calculado en vivo con todo lo que ya llegó al servidor:
/// <code>
/// EfectivoEsperado = MontoApertura
///                  + Ventas cobradas en efectivo (los reversos restan solos: total negativo)
///                  + Cobros de deuda en efectivo
///                  + Ingresos manuales
///                  − Pagos a proveedor en efectivo
///                  − Retiros − Gastos
/// Diferencia       = MontoContado − EfectivoEsperado   (+ sobrante, − faltante)
/// </code>
/// Transferencias y fiado se informan pero no cuentan para el efectivo del cajón.
/// </summary>
public sealed class ArqueoCajaDto
{
    public Guid CajaSesionId { get; set; }
    public Guid CajaId { get; set; }
    public string CajaNombre { get; set; } = "";
    public bool Cerrada { get; set; }
    public DateTimeOffset AbiertaAt { get; set; }
    public DateTimeOffset? CerradaAt { get; set; }

    public decimal MontoApertura { get; set; }

    /// <summary>Ventas cobradas (no fiadas), incluidos reversos.</summary>
    public TotalesPorMetodo VentasCobradas { get; set; } = new();

    /// <summary>Ventas a crédito: no entra plata ahora, solo informativo.</summary>
    public decimal VentasFiado { get; set; }
    public int VentasFiadoCantidad { get; set; }

    public TotalesPorMetodo CobrosDeuda { get; set; } = new();
    public TotalesPorMetodo PagosProveedor { get; set; } = new();

    public decimal Ingresos { get; set; }
    public decimal Retiros { get; set; }
    public decimal Gastos { get; set; }

    public decimal EfectivoEsperado { get; set; }

    /// <summary>Total que entró por transferencia en el turno (ventas + cobros − pagos), solo informativo.</summary>
    public decimal TransferenciasNetas { get; set; }

    public decimal? MontoContado { get; set; }
    public decimal? Diferencia { get; set; }
}
