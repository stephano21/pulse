using Microsoft.EntityFrameworkCore;
using Pulse.Application.Cajas;
using Pulse.Application.Sync;
using Pulse.Domain;
using Pulse.Infrastructure.Admin;
using Pulse.Infrastructure.Cajas;
using Pulse.Infrastructure.Data;
using Pulse.Infrastructure.Sync;

namespace Pulse.Tests;

/// <summary>
/// Contra un Postgres real (migraciones + índice único parcial incluidos). Cadena de conexión en
/// la variable PULSE_TEST_PG, ej.: Host=localhost;Port=55432;Username=pulse;Password=pulse_test
/// Cada test usa su propia base, que se crea con las migraciones y se borra al terminar.
/// </summary>
[Trait("Category", "Integration")]
public sealed class CajaIntegrationTests : IAsyncLifetime
{
    private PulseDbContext db = null!;
    private CajaService cajas = null!;
    private SyncService sync = null!;
    private readonly Guid tenantId = Guid.NewGuid();
    private readonly Guid userId = Guid.NewGuid();
    private Guid clienteId;
    private Guid proveedorId;
    private Guid cajaId;
    private static readonly DateTimeOffset T0 = new(2026, 11, 23, 8, 0, 0, TimeSpan.Zero);

    public async Task InitializeAsync()
    {
        var baseCs = Environment.GetEnvironmentVariable("PULSE_TEST_PG")
            ?? throw new InvalidOperationException("Definí PULSE_TEST_PG para correr los tests de integración.");
        var cs = $"{baseCs};Database=pulse_test_{Guid.NewGuid():N}";
        db = new PulseDbContext(new DbContextOptionsBuilder<PulseDbContext>().UseNpgsql(cs).Options);
        await db.Database.MigrateAsync();

        db.Tenants.Add(new Tenant { Id = tenantId, Name = "test", CreatedAt = T0 });
        var cliente = new Cliente { Id = Guid.NewGuid(), TenantId = tenantId, Nombre = "Ana", CreatedAt = T0, UpdatedAt = T0 };
        var proveedor = new Proveedor { Id = Guid.NewGuid(), TenantId = tenantId, Nombre = "Distri", CreatedAt = T0, UpdatedAt = T0 };
        db.AddRange(cliente, proveedor);
        await db.SaveChangesAsync();
        clienteId = cliente.Id;
        proveedorId = proveedor.Id;

        cajas = new CajaService(db, new FixedSyncDeviceContext("tel-A"));
        sync = new SyncService(db, null!, new FixedSyncDeviceContext("tel-A"));
        var caja = await cajas.CreateCajaAsync(tenantId, new UpsertCajaRequest { Nombre = "Caja principal", MontoAperturaSugerido = 100m }, default);
        cajaId = caja.Id;
    }

    public async Task DisposeAsync()
    {
        await db.Database.EnsureDeletedAsync();
        await db.DisposeAsync();
    }

    private Task<SyncBatchResponse> Abrir(long localId, decimal monto = 100m, string? mutation = null) =>
        cajas.PushSesionesAsync(tenantId, userId, new CajaSesionesSyncRequest
        {
            Items = [new CajaSesionSyncItem { LocalId = localId, MutationId = mutation, CajaId = cajaId, MontoApertura = monto, AbiertaAt = T0 }]
        }, default);

    private Task<SyncBatchResponse> Cerrar(long localId, decimal contado, decimal apertura = 100m) =>
        cajas.PushSesionesAsync(tenantId, userId, new CajaSesionesSyncRequest
        {
            Items = [new CajaSesionSyncItem { LocalId = localId, CajaId = cajaId, MontoApertura = apertura, AbiertaAt = T0, CerradaAt = T0.AddHours(9), MontoContado = contado }]
        }, default);

    private Task<SyncBatchResponse> Venta(long localId, decimal total, MetodoPago metodo, long sesionLocalId, EstadoVenta estado = EstadoVenta.cobrado) =>
        sync.PushVentasAsync(tenantId, userId, new VentasSyncRequest
        {
            Items = [new VentaSyncItem
            {
                LocalId = localId, Fecha = T0.AddHours(1), Total = total, MetodoPago = metodo, Estado = estado,
                ClienteId = estado == EstadoVenta.fiado ? clienteId : null,
                CajaSesionLocalId = sesionLocalId,
                LineItems = [new VentaLineaSyncItem { LocalId = localId * 10, Descripcion = "Item", Cantidad = 1, PrecioUnitario = total, Subtotal = total }]
            }]
        }, default);

    [Fact]
    public async Task Turno_completo_abre_vende_cobra_paga_retira_y_cierra_con_faltante()
    {
        var abierta = await Abrir(1);
        Assert.Equal("created", abierta.Results[0].Status);
        var sesionId = abierta.Results[0].RemoteId;

        await Venta(100, 50m, MetodoPago.Efectivo, 1);
        await Venta(101, 40m, MetodoPago.Transferencia, 1);
        await Venta(102, 25m, MetodoPago.Efectivo, 1, EstadoVenta.fiado);

        // Cobro sin método (app vieja) → se asume Efectivo
        await sync.PushCobrosAsync(tenantId, new CobrosSyncRequest
        {
            Items =
            [
                new CobroSyncItem { LocalId = 200, ClienteId = clienteId, Monto = 20m, Fecha = T0, CajaSesionLocalId = 1 },
                new CobroSyncItem { LocalId = 201, ClienteId = clienteId, Monto = 15m, MetodoPago = MetodoPago.Transferencia, Fecha = T0, CajaSesionId = sesionId },
            ]
        }, default);

        await sync.PushPagosProveedorAsync(tenantId, new PagosProveedorSyncRequest
        {
            Items = [new PagoProveedorSyncItem { LocalId = 300, ProveedorId = proveedorId, Monto = 30m, MetodoPago = MetodoPago.Efectivo, Fecha = T0, CajaSesionLocalId = 1 }]
        }, default);

        await cajas.PushMovimientosAsync(tenantId, userId, new MovimientosCajaSyncRequest
        {
            Items = [new MovimientoCajaSyncItem { LocalId = 400, CajaSesionLocalId = 1, Tipo = TipoMovimientoCaja.Retiro, Monto = 40m, Concepto = "Depósito banco", Fecha = T0 }]
        }, default);

        var enVivo = await cajas.GetArqueoAsync(tenantId, sesionId, default);
        Assert.NotNull(enVivo);
        // 100 + 50 + 20 − 30 − 40 = 100
        Assert.Equal(100m, enVivo.EfectivoEsperado);
        Assert.False(enVivo.Cerrada);
        Assert.Equal(20m, enVivo.CobrosDeuda.Efectivo);
        Assert.Equal(15m, enVivo.CobrosDeuda.Transferencia);
        Assert.Equal(25m, enVivo.VentasFiado);

        // La caja muestra su turno abierto
        var listado = await cajas.PullCajasAsync(tenantId, null, null, 100, default);
        Assert.Equal(sesionId, listado.Items.Single().SesionAbiertaId);

        var cierre = await Cerrar(1, contado: 95m);
        Assert.Equal("closed", cierre.Results[0].Status);

        var sesion = await db.CajaSesiones.AsNoTracking().SingleAsync(s => s.Id == sesionId);
        Assert.Equal(100m, sesion.MontoEsperado);
        Assert.Equal(-5m, sesion.Diferencia);
        Assert.Equal(userId, sesion.CerradaPorUserId);

        var final = await cajas.GetArqueoAsync(tenantId, sesionId, default);
        Assert.True(final!.Cerrada);
        Assert.Equal(-5m, final.Diferencia);

        // Cobro persistido con su método
        var metodos = await db.Cobros.AsNoTracking().OrderBy(c => c.Monto).Select(c => c.MetodoPago).ToListAsync();
        Assert.Equal([MetodoPago.Transferencia, MetodoPago.Efectivo], metodos);
    }

    [Fact]
    public async Task No_se_puede_abrir_dos_turnos_en_la_misma_caja()
    {
        var primero = await Abrir(1);
        var segundo = await Abrir(2);

        Assert.Equal("rejected", segundo.Results[0].Status);
        Assert.Contains("ya tiene un turno abierto", segundo.Results[0].Error);
        Assert.Equal(primero.Results[0].RemoteId, segundo.Results[0].RemoteId);

        // Una vez cerrado, se puede abrir el siguiente
        await Cerrar(1, 100m);
        var tercero = await Abrir(3);
        Assert.Equal("created", tercero.Results[0].Status);
    }

    [Fact]
    public async Task La_base_impide_dos_turnos_abiertos_aunque_se_saltee_el_servicio()
    {
        db.CajaSesiones.AddRange(
            new CajaSesion { Id = Guid.NewGuid(), TenantId = tenantId, CajaId = cajaId, AbiertaAt = T0, CreatedAt = T0, UpdatedAt = T0 },
            new CajaSesion { Id = Guid.NewGuid(), TenantId = tenantId, CajaId = cajaId, AbiertaAt = T0, CreatedAt = T0, UpdatedAt = T0 });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Reintentos_de_sync_son_idempotentes()
    {
        var a = await Abrir(1, mutation: "m-open-1");
        var b = await Abrir(1, mutation: "m-open-1");
        var c = await Abrir(1);

        Assert.Equal("created", a.Results[0].Status);
        Assert.Equal("duplicate", b.Results[0].Status);
        Assert.Equal("unchanged", c.Results[0].Status);
        Assert.Equal(1, await db.CajaSesiones.CountAsync());

        await Cerrar(1, 100m);
        var otraVez = await Cerrar(1, 999m);
        Assert.Equal("unchanged", otraVez.Results[0].Status);
        Assert.Equal(100m, (await db.CajaSesiones.AsNoTracking().SingleAsync()).MontoContado);
    }

    [Fact]
    public async Task Turno_cerrado_offline_se_recalcula_cuando_suben_sus_ventas_despues()
    {
        // La app abrió y cerró sin internet: llega todo junto, antes que sus ventas.
        var r = await cajas.PushSesionesAsync(tenantId, userId, new CajaSesionesSyncRequest
        {
            Items = [new CajaSesionSyncItem { LocalId = 1, CajaId = cajaId, MontoApertura = 100m, AbiertaAt = T0, CerradaAt = T0.AddHours(8), MontoContado = 160m }]
        }, default);
        Assert.Equal("closed", r.Results[0].Status);
        var sesionId = r.Results[0].RemoteId;

        var antes = await db.CajaSesiones.AsNoTracking().SingleAsync(s => s.Id == sesionId);
        Assert.Equal(100m, antes.MontoEsperado);
        Assert.Equal(60m, antes.Diferencia);   // parece sobrante porque faltan datos

        await Venta(100, 60m, MetodoPago.Efectivo, 1);

        var despues = await db.CajaSesiones.AsNoTracking().SingleAsync(s => s.Id == sesionId);
        Assert.Equal(160m, despues.MontoEsperado);
        Assert.Equal(0m, despues.Diferencia);
        Assert.True(despues.UpdatedAt > antes.UpdatedAt);
    }

    [Fact]
    public async Task Reverso_de_venta_en_efectivo_sale_del_turno_abierto()
    {
        var sesionId = (await Abrir(1)).Results[0].RemoteId;
        var ventaId = (await Venta(100, 50m, MetodoPago.Efectivo, 1)).Results[0].RemoteId;

        var admin = new AdminService(db, null!, null!);
        var reverso = await admin.ReversarVentaAsync(tenantId, ventaId, userId, null, new ReversarVentaRequest(), default);

        Assert.Equal(sesionId, reverso.CajaSesionId);
        var a = await cajas.GetArqueoAsync(tenantId, sesionId, default);
        Assert.Equal(100m, a!.EfectivoEsperado);   // 100 + 50 − 50
    }

    [Fact]
    public async Task Venta_con_turno_que_no_se_sincronizo_falla_con_mensaje_claro()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => Venta(100, 10m, MetodoPago.Efectivo, sesionLocalId: 999));
        Assert.Contains("caja_sesion_local_id=999", ex.Message);
    }

    [Fact]
    public async Task Caja_inactiva_rechaza_apertura_y_no_se_elimina_con_turno_abierto()
    {
        await Abrir(1);
        await Assert.ThrowsAsync<InvalidOperationException>(() => cajas.DeleteCajaAsync(tenantId, cajaId, default));

        await Cerrar(1, 100m);
        await cajas.UpdateCajaAsync(tenantId, cajaId, new UpsertCajaRequest { Nombre = "Caja principal", MontoAperturaSugerido = 100m, Activa = false }, default);
        var r = await Abrir(2);
        Assert.Equal("rejected", r.Results[0].Status);
        Assert.Contains("inactiva", r.Results[0].Error);
    }

    [Fact]
    public async Task Fechas_con_offset_local_se_guardan_en_utc()
    {
        // Ecuador (−05:00): Postgres timestamptz solo acepta offset 0 vía Npgsql.
        var local = new DateTimeOffset(2026, 11, 23, 8, 0, 0, TimeSpan.FromHours(-5));
        var r = await cajas.PushSesionesAsync(tenantId, userId, new CajaSesionesSyncRequest
        {
            Items = [new CajaSesionSyncItem { LocalId = 1, CajaId = cajaId, MontoApertura = 100m, AbiertaAt = local }]
        }, default);
        Assert.Equal("created", r.Results[0].Status);

        var v = await sync.PushVentasAsync(tenantId, userId, new VentasSyncRequest
        {
            Items = [new VentaSyncItem { LocalId = 5, Fecha = local.AddHours(1), Total = 1m, MetodoPago = MetodoPago.Efectivo, Estado = EstadoVenta.cobrado, CajaSesionLocalId = 1 }]
        }, default);
        Assert.Equal("created", v.Results[0].Status);

        var sesion = await db.CajaSesiones.AsNoTracking().SingleAsync();
        Assert.Equal(local.UtcDateTime, sesion.AbiertaAt.UtcDateTime);
    }

    [Fact]
    public async Task Arqueo_ciego_oculta_esperado_y_diferencia_al_vendedor()
    {
        await Abrir(1);
        await Venta(100, 50m, MetodoPago.Efectivo, 1);
        await Cerrar(1, contado: 140m);

        var dueno = (await cajas.PullSesionesAsync(tenantId, null, null, 100, arqueoCiego: false, default)).Items.Single();
        Assert.Equal(150m, dueno.MontoEsperado);
        Assert.Equal(-10m, dueno.Diferencia);

        var vendedor = (await cajas.PullSesionesAsync(tenantId, null, null, 100, arqueoCiego: true, default)).Items.Single();
        Assert.Null(vendedor.MontoEsperado);
        Assert.Null(vendedor.Diferencia);
        Assert.Equal(140m, vendedor.MontoContado);   // lo que él contó sí lo ve
        Assert.Equal(100m, vendedor.MontoApertura);
    }

    // ───────── Varios teléfonos en el mismo negocio (local_id repetidos) ─────────

    private SyncService SyncDe(string telefono) => new(db, null!, new FixedSyncDeviceContext(telefono));
    private CajaService CajasDe(string telefono) => new(db, new FixedSyncDeviceContext(telefono));

    private static VentasSyncRequest UnaVenta(long localId, decimal total) => new()
    {
        Items = [new VentaSyncItem
        {
            LocalId = localId, Fecha = T0, Total = total, MetodoPago = MetodoPago.Efectivo, Estado = EstadoVenta.cobrado,
            LineItems = [new VentaLineaSyncItem { LocalId = 1, Descripcion = "Item", Cantidad = 1, PrecioUnitario = total, Subtotal = total }]
        }]
    };

    [Fact]
    public async Task Dos_telefonos_con_el_mismo_local_id_crean_ventas_distintas()
    {
        // Antes del arreglo, la segunda volvía como "duplicate" de la primera y se perdía.
        var a = await SyncDe("tel-A").PushVentasAsync(tenantId, userId, UnaVenta(1, 10m), default);
        var b = await SyncDe("tel-B").PushVentasAsync(tenantId, userId, UnaVenta(1, 25m), default);

        Assert.Equal("created", a.Results[0].Status);
        Assert.Equal("created", b.Results[0].Status);
        Assert.NotEqual(a.Results[0].RemoteId, b.Results[0].RemoteId);
        Assert.Equal(new[] { 10m, 25m }, await db.Ventas.AsNoTracking().OrderBy(v => v.Total).Select(v => v.Total).ToArrayAsync());

        // El reintento de cada teléfono sí sigue siendo idempotente.
        var bOtraVez = await SyncDe("tel-B").PushVentasAsync(tenantId, userId, UnaVenta(1, 25m), default);
        Assert.Equal("duplicate", bOtraVez.Results[0].Status);
        Assert.Equal(b.Results[0].RemoteId, bOtraVez.Results[0].RemoteId);
    }

    [Fact]
    public async Task Productos_de_dos_telefonos_con_el_mismo_local_id_no_se_pisan()
    {
        ProductosSyncRequest Prod(string nombre, Guid? remoteId = null) => new()
        {
            Items = [new ProductoSyncItem { LocalId = 7, RemoteId = remoteId, Nombre = nombre, PrecioVenta = 1, Stock = 5, ClientUpdatedAt = T0 }]
        };

        var arroz = (await SyncDe("tel-A").PushProductosAsync(tenantId, Prod("Arroz"), default)).Results[0];
        var aceite = (await SyncDe("tel-B").PushProductosAsync(tenantId, Prod("Aceite"), default)).Results[0];
        Assert.Equal("created", aceite.Status);
        Assert.NotEqual(arroz.RemoteId, aceite.RemoteId);

        // tel-B edita el producto que creó tel-A usando el id remoto (lo bajó por pull).
        var edit = (await SyncDe("tel-B").PushProductosAsync(tenantId, Prod("Arroz 2kg", arroz.RemoteId), default)).Results[0];
        Assert.Equal("updated", edit.Status);
        Assert.Equal(arroz.RemoteId, edit.RemoteId);

        var nombres = await db.Products.AsNoTracking().OrderBy(p => p.Nombre).Select(p => p.Nombre).ToListAsync();
        Assert.Equal(["Aceite", "Arroz 2kg"], nombres);
    }

    [Fact]
    public async Task Venta_fiada_resuelve_el_cliente_local_del_propio_telefono()
    {
        ClientesSyncRequest Cli(string nombre) => new() { Items = [new ClienteSyncItem { LocalId = 3, Nombre = nombre, ClientUpdatedAt = T0 }] };
        var luis = (await SyncDe("tel-A").PushClientesAsync(tenantId, Cli("Luis"), default)).Results[0].RemoteId;
        var marta = (await SyncDe("tel-B").PushClientesAsync(tenantId, Cli("Marta"), default)).Results[0].RemoteId;

        var venta = await SyncDe("tel-B").PushVentasAsync(tenantId, userId, new VentasSyncRequest
        {
            Items = [new VentaSyncItem
            {
                LocalId = 50, Fecha = T0, Total = 5m, MetodoPago = MetodoPago.Efectivo, Estado = EstadoVenta.fiado, ClienteLocalId = 3,
                LineItems = [new VentaLineaSyncItem { LocalId = 1, Descripcion = "Item", Cantidad = 1, PrecioUnitario = 5m, Subtotal = 5m }]
            }]
        }, default);

        var clienteDeLaVenta = await db.Ventas.AsNoTracking().Where(v => v.Id == venta.Results[0].RemoteId).Select(v => v.ClienteId).SingleAsync();
        Assert.Equal(marta, clienteDeLaVenta);   // no Luis, que tiene el mismo local_id en tel-A
        Assert.NotEqual(luis, clienteDeLaVenta);
    }

    [Fact]
    public async Task Turno_abierto_en_un_telefono_se_cierra_desde_otro_por_id_remoto()
    {
        var sesionId = (await CajasDe("tel-A").PushSesionesAsync(tenantId, userId, new CajaSesionesSyncRequest
        {
            Items = [new CajaSesionSyncItem { LocalId = 1, CajaId = cajaId, MontoApertura = 100m, AbiertaAt = T0 }]
        }, default)).Results[0].RemoteId;

        // tel-B tiene su propio turno local 1 (otro número en su base) y cierra el turno compartido por id remoto.
        var cierre = await CajasDe("tel-B").PushSesionesAsync(tenantId, userId, new CajaSesionesSyncRequest
        {
            Items = [new CajaSesionSyncItem { LocalId = 99, CajaSesionId = sesionId, CajaId = cajaId, MontoApertura = 100m, AbiertaAt = T0, CerradaAt = T0.AddHours(8), MontoContado = 100m }]
        }, default);

        Assert.Equal("closed", cierre.Results[0].Status);
        Assert.Equal(sesionId, cierre.Results[0].RemoteId);
        Assert.Equal(1, await db.CajaSesiones.CountAsync());   // no se creó un turno nuevo
    }

    [Fact]
    public async Task App_vieja_sin_dispositivo_sigue_funcionando()
    {
        var r = await SyncDe("").PushVentasAsync(tenantId, userId, UnaVenta(1, 10m), default);
        var r2 = await SyncDe("").PushVentasAsync(tenantId, userId, UnaVenta(1, 10m), default);
        Assert.Equal("created", r.Results[0].Status);
        Assert.Equal("duplicate", r2.Results[0].Status);
    }

    [Fact]
    public async Task Movimiento_invalido_se_rechaza()
    {
        await Abrir(1);
        await Assert.ThrowsAsync<InvalidOperationException>(() => cajas.PushMovimientosAsync(tenantId, userId, new MovimientosCajaSyncRequest
        {
            Items = [new MovimientoCajaSyncItem { LocalId = 1, CajaSesionLocalId = 1, Tipo = TipoMovimientoCaja.Gasto, Monto = 0m, Concepto = "x", Fecha = T0 }]
        }, default));
    }
}
