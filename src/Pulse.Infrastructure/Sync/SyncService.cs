using Microsoft.EntityFrameworkCore;
using Pulse.Application.Abstractions;
using Pulse.Application.Sync;
using Pulse.Domain;
using Pulse.Infrastructure.Cajas;
using Pulse.Infrastructure.Data;

namespace Pulse.Infrastructure.Sync;

public sealed class SyncService(PulseDbContext db, IFileStorageService storage, ISyncDeviceContext device) : ISyncService
{
    /// <summary>Dispositivo del request: los local_id solo son únicos dentro de un teléfono.</summary>
    private string Dev => device.DeviceId;

    private const string EntityProducto = "producto";
    private const string EntityCliente = "cliente";
    private const string EntityVenta = "venta";
    private const string EntityCobro = "cobro";
    private const string EntityUnidad = "unidad";
    private const string EntityProveedor = "proveedor";
    private const string EntityCompraProveedor = "compra_proveedor";
    private const string EntityPagoProveedor = "pago_proveedor";

    public async Task<SyncBatchResponse> PushProductosAsync(Guid tenantId, ProductosSyncRequest request, CancellationToken ct)
    {
        var results = new List<SyncResultItem>();
        foreach (var item in request.Items)
        {
            if (!string.IsNullOrWhiteSpace(item.MutationId))
            {
                var dup = await FindMutationAsync(tenantId, item.MutationId, EntityProducto, item.LocalId, ct);
                if (dup != null)
                {
                    results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = dup.Value, Status = "duplicate" });
                    continue;
                }
            }

            // Si la app ya conoce el id remoto lo manda: se actualiza directo, sin depender del local_id.
            var existente = item.RemoteId is Guid rid
                ? await db.Products.FirstOrDefaultAsync(x => x.Id == rid && x.TenantId == tenantId, ct)
                : null;
            existente ??= (await db.ProductLocalMappings
                .Include(m => m.Product)
                .FirstOrDefaultAsync(m => m.TenantId == tenantId && m.DeviceId == Dev && m.LocalId == item.LocalId, ct))?.Product;

            if (item.Deleted)
            {
                if (existente != null)
                {
                    existente.DeletedAt = DateTimeOffset.UtcNow;
                    existente.UpdatedAt = DateTimeOffset.UtcNow;
                    await db.SaveChangesAsync(ct);
                    await RegisterMutationIfAnyAsync(tenantId, item.MutationId, EntityProducto, item.LocalId, existente.Id, "deleted", ct);
                    results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = existente.Id, Status = "deleted" });
                }
                else
                {
                    results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = Guid.Empty, Status = "deleted" });
                }
                continue;
            }

            if (existente != null)
            {
                var p = existente;
                p.Nombre = item.Nombre;
                p.PrecioVenta = item.PrecioVenta;
                p.PrecioCosto = item.PrecioCosto;
                p.PrecioMinimo = item.PrecioMinimo;
                p.Stock = item.Stock;
                p.UpdatedAt = ClockMax(p.UpdatedAt, item.ClientUpdatedAt);
                await db.SaveChangesAsync(ct);
                await RegisterMutationIfAnyAsync(tenantId, item.MutationId, EntityProducto, item.LocalId, p.Id, "updated", ct);
                results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = p.Id, Status = "updated" });
                continue;
            }

            var product = new Product
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Nombre = item.Nombre,
                PrecioVenta = item.PrecioVenta,
                PrecioCosto = item.PrecioCosto,
                PrecioMinimo = item.PrecioMinimo,
                Stock = item.Stock,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = item.ClientUpdatedAt
            };
            db.Products.Add(product);
            db.ProductLocalMappings.Add(new ProductLocalMapping
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                LocalId = item.LocalId,
                DeviceId = Dev,
                ProductId = product.Id,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync(ct);
            await RegisterMutationIfAnyAsync(tenantId, item.MutationId, EntityProducto, item.LocalId, product.Id, "created", ct);
            results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = product.Id, Status = "created" });
        }

        return new SyncBatchResponse { Results = results };
    }

    public async Task<SyncBatchResponse> PushClientesAsync(Guid tenantId, ClientesSyncRequest request, CancellationToken ct)
    {
        var results = new List<SyncResultItem>();
        foreach (var item in request.Items)
        {
            if (!string.IsNullOrWhiteSpace(item.MutationId))
            {
                var dup = await FindMutationAsync(tenantId, item.MutationId, EntityCliente, item.LocalId, ct);
                if (dup != null)
                {
                    results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = dup.Value, Status = "duplicate" });
                    continue;
                }
            }

            // Si la app ya conoce el id remoto lo manda: se actualiza directo, sin depender del local_id.
            var existente = item.RemoteId is Guid rid
                ? await db.Clientes.FirstOrDefaultAsync(x => x.Id == rid && x.TenantId == tenantId, ct)
                : null;
            existente ??= (await db.ClienteLocalMappings
                .Include(m => m.Cliente)
                .FirstOrDefaultAsync(m => m.TenantId == tenantId && m.DeviceId == Dev && m.LocalId == item.LocalId, ct))?.Cliente;

            if (item.Deleted)
            {
                if (existente != null)
                {
                    existente.DeletedAt = DateTimeOffset.UtcNow;
                    existente.UpdatedAt = DateTimeOffset.UtcNow;
                    await db.SaveChangesAsync(ct);
                    await RegisterMutationIfAnyAsync(tenantId, item.MutationId, EntityCliente, item.LocalId, existente.Id, "deleted", ct);
                    results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = existente.Id, Status = "deleted" });
                }
                else
                {
                    results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = Guid.Empty, Status = "deleted" });
                }
                continue;
            }

            if (existente != null)
            {
                var c = existente;
                c.Nombre = item.Nombre;
                c.DeudaInicial = item.DeudaInicial;
                c.SaldoAFavor = item.SaldoAFavor;
                c.UpdatedAt = ClockMax(c.UpdatedAt, item.ClientUpdatedAt);
                await db.SaveChangesAsync(ct);
                await RegisterMutationIfAnyAsync(tenantId, item.MutationId, EntityCliente, item.LocalId, c.Id, "updated", ct);
                results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = c.Id, Status = "updated" });
                continue;
            }

            var cliente = new Cliente
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Nombre = item.Nombre,
                DeudaInicial = item.DeudaInicial,
                SaldoAFavor = item.SaldoAFavor,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = item.ClientUpdatedAt
            };
            db.Clientes.Add(cliente);
            db.ClienteLocalMappings.Add(new ClienteLocalMapping
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                LocalId = item.LocalId,
                DeviceId = Dev,
                ClienteId = cliente.Id,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync(ct);
            await RegisterMutationIfAnyAsync(tenantId, item.MutationId, EntityCliente, item.LocalId, cliente.Id, "created", ct);
            results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = cliente.Id, Status = "created" });
        }

        return new SyncBatchResponse { Results = results };
    }

    public async Task<SyncBatchResponse> PushVentasAsync(Guid tenantId, Guid vendedorId, VentasSyncRequest request, CancellationToken ct)
    {
        var results = new List<SyncResultItem>();
        foreach (var item in request.Items)
        {
            if (!string.IsNullOrWhiteSpace(item.MutationId))
            {
                var dup = await FindMutationAsync(tenantId, item.MutationId, EntityVenta, item.LocalId, ct);
                if (dup != null)
                {
                    results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = dup.Value, Status = "duplicate" });
                    continue;
                }
            }

            var existingMap = await db.VentaLocalMappings
                .FirstOrDefaultAsync(m => m.TenantId == tenantId && m.DeviceId == Dev && m.LocalId == item.LocalId, ct);
            if (existingMap != null)
            {
                results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = existingMap.VentaId, Status = "duplicate" });
                continue;
            }

            if (item.Estado == EstadoVenta.fiado)
            {
                var cid = await ResolveClienteIdAsync(tenantId, item.ClienteId, item.ClienteLocalId, ct);
                if (cid == null)
                    throw new InvalidOperationException($"Venta fiado requiere cliente_id o cliente_local_id válido (local_id={item.LocalId}).");
            }

            var cajaSesionId = await ResolveCajaSesionIdAsync(tenantId, item.CajaSesionId, item.CajaSesionLocalId, $"venta local_id={item.LocalId}", ct);

            await using var tx = await db.Database.BeginTransactionAsync(ct);
            try
            {
                var ventaId = Guid.NewGuid();
                var clienteResolved = await ResolveClienteIdAsync(tenantId, item.ClienteId, item.ClienteLocalId, ct);

                var venta = new Venta
                {
                    Id = ventaId,
                    TenantId = tenantId,
                    Fecha = item.Fecha.ToUniversalTime(),
                    Total = item.Total,
                    MetodoPago = item.MetodoPago,
                    Estado = item.Estado,
                    ClienteId = clienteResolved,
                    VendedorId = vendedorId,
                    CajaSesionId = cajaSesionId,
                    CreatedAt = DateTimeOffset.UtcNow
                };
                db.Ventas.Add(venta);

                var lineResults = new List<VentaLineaSyncResult>();
                foreach (var line in item.LineItems)
                {
                    var productoId = await ResolveProductoIdAsync(tenantId, line.ProductoRemoteId, line.ProductoLocalId, ct);
                    var lineaId = Guid.NewGuid();
                    db.VentaLineas.Add(new VentaLinea
                    {
                        Id = lineaId,
                        VentaId = ventaId,
                        Descripcion = line.Descripcion,
                        Cantidad = line.Cantidad,
                        PrecioUnitario = line.PrecioUnitario,
                        Subtotal = line.Subtotal,
                        ProductoId = productoId
                    });
                    lineResults.Add(new VentaLineaSyncResult { LocalId = line.LocalId, RemoteId = lineaId });
                }

                db.VentaLocalMappings.Add(new VentaLocalMapping
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    LocalId = item.LocalId,
                    DeviceId = Dev,
                    VentaId = ventaId,
                    CreatedAt = DateTimeOffset.UtcNow
                });

                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                await CajaArqueo.RefrescarSiCerradaAsync(db, cajaSesionId, ct);
                await RegisterMutationIfAnyAsync(tenantId, item.MutationId, EntityVenta, item.LocalId, ventaId, "created", ct);
                results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = ventaId, Status = "created", Lineas = lineResults });
            }
            catch
            {
                await tx.RollbackAsync(ct);
                throw;
            }
        }

        return new SyncBatchResponse { Results = results };
    }

    public async Task<SyncBatchResponse> PushCobrosAsync(Guid tenantId, CobrosSyncRequest request, CancellationToken ct)
    {
        var results = new List<SyncResultItem>();
        foreach (var item in request.Items)
        {
            if (!string.IsNullOrWhiteSpace(item.MutationId))
            {
                var dup = await FindMutationAsync(tenantId, item.MutationId, EntityCobro, item.LocalId, ct);
                if (dup != null)
                {
                    results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = dup.Value, Status = "duplicate" });
                    continue;
                }
            }

            var existingMap = await db.CobroLocalMappings
                .FirstOrDefaultAsync(m => m.TenantId == tenantId && m.DeviceId == Dev && m.LocalId == item.LocalId, ct);
            if (existingMap != null)
            {
                results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = existingMap.CobroId, Status = "duplicate" });
                continue;
            }

            var clienteExists = await db.Clientes.AnyAsync(c => c.TenantId == tenantId && c.Id == item.ClienteId, ct);
            if (!clienteExists)
                throw new InvalidOperationException($"Cliente {item.ClienteId} no existe en el tenant.");

            var cobroCajaSesionId = await ResolveCajaSesionIdAsync(tenantId, item.CajaSesionId, item.CajaSesionLocalId, $"cobro local_id={item.LocalId}", ct);

            var cobro = new Cobro
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ClienteId = item.ClienteId,
                Monto = item.Monto,
                MetodoPago = item.MetodoPago,
                Fecha = item.Fecha.ToUniversalTime(),
                CajaSesionId = cobroCajaSesionId,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.Cobros.Add(cobro);
            db.CobroLocalMappings.Add(new CobroLocalMapping
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                LocalId = item.LocalId,
                DeviceId = Dev,
                CobroId = cobro.Id,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync(ct);
            await CajaArqueo.RefrescarSiCerradaAsync(db, cobroCajaSesionId, ct);
            await RegisterMutationIfAnyAsync(tenantId, item.MutationId, EntityCobro, item.LocalId, cobro.Id, "created", ct);
            results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = cobro.Id, Status = "created" });
        }

        return new SyncBatchResponse { Results = results };
    }

    public async Task<SyncBatchResponse> PushProveedoresAsync(Guid tenantId, ProveedoresSyncRequest request, CancellationToken ct)
    {
        var results = new List<SyncResultItem>();
        foreach (var item in request.Items)
        {
            if (!string.IsNullOrWhiteSpace(item.MutationId))
            {
                var dup = await FindMutationAsync(tenantId, item.MutationId, EntityProveedor, item.LocalId, ct);
                if (dup != null)
                {
                    results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = dup.Value, Status = "duplicate" });
                    continue;
                }
            }

            // Si la app ya conoce el id remoto lo manda: se actualiza directo, sin depender del local_id.
            var existente = item.RemoteId is Guid rid
                ? await db.Proveedores.FirstOrDefaultAsync(x => x.Id == rid && x.TenantId == tenantId, ct)
                : null;
            existente ??= (await db.ProveedorLocalMappings
                .Include(m => m.Proveedor)
                .FirstOrDefaultAsync(m => m.TenantId == tenantId && m.DeviceId == Dev && m.LocalId == item.LocalId, ct))?.Proveedor;

            if (item.Deleted)
            {
                if (existente != null)
                {
                    existente.DeletedAt = DateTimeOffset.UtcNow;
                    existente.UpdatedAt = DateTimeOffset.UtcNow;
                    await db.SaveChangesAsync(ct);
                    await RegisterMutationIfAnyAsync(tenantId, item.MutationId, EntityProveedor, item.LocalId, existente.Id, "deleted", ct);
                    results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = existente.Id, Status = "deleted" });
                }
                else
                {
                    results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = Guid.Empty, Status = "deleted" });
                }
                continue;
            }

            if (existente != null)
            {
                var pr = existente;
                pr.Nombre = item.Nombre;
                pr.Telefono = NullIfBlank(item.Telefono);
                pr.Notas = NullIfBlank(item.Notas);
                pr.DeudaInicial = item.DeudaInicial;
                pr.UpdatedAt = ClockMax(pr.UpdatedAt, item.ClientUpdatedAt);
                await db.SaveChangesAsync(ct);
                await RegisterMutationIfAnyAsync(tenantId, item.MutationId, EntityProveedor, item.LocalId, pr.Id, "updated", ct);
                results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = pr.Id, Status = "updated" });
                continue;
            }

            var proveedor = new Proveedor
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Nombre = item.Nombre,
                Telefono = NullIfBlank(item.Telefono),
                Notas = NullIfBlank(item.Notas),
                DeudaInicial = item.DeudaInicial,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = item.ClientUpdatedAt
            };
            db.Proveedores.Add(proveedor);
            db.ProveedorLocalMappings.Add(new ProveedorLocalMapping
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                LocalId = item.LocalId,
                DeviceId = Dev,
                ProveedorId = proveedor.Id,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync(ct);
            await RegisterMutationIfAnyAsync(tenantId, item.MutationId, EntityProveedor, item.LocalId, proveedor.Id, "created", ct);
            results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = proveedor.Id, Status = "created" });
        }

        return new SyncBatchResponse { Results = results };
    }

    public async Task<SyncBatchResponse> PushComprasProveedorAsync(Guid tenantId, ComprasProveedorSyncRequest request, CancellationToken ct)
    {
        var results = new List<SyncResultItem>();
        foreach (var item in request.Items)
        {
            if (!string.IsNullOrWhiteSpace(item.MutationId))
            {
                var dup = await FindMutationAsync(tenantId, item.MutationId, EntityCompraProveedor, item.LocalId, ct);
                if (dup != null)
                {
                    results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = dup.Value, Status = "duplicate" });
                    continue;
                }
            }

            var existingMap = await db.CompraProveedorLocalMappings
                .FirstOrDefaultAsync(m => m.TenantId == tenantId && m.DeviceId == Dev && m.LocalId == item.LocalId, ct);
            if (existingMap != null)
            {
                results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = existingMap.CompraId, Status = "duplicate" });
                continue;
            }

            if (item.Monto <= 0)
                throw new InvalidOperationException($"El monto de la compra debe ser mayor a cero (local_id={item.LocalId}).");

            var proveedorExists = await db.Proveedores.AnyAsync(p => p.TenantId == tenantId && p.Id == item.ProveedorId, ct);
            if (!proveedorExists)
                throw new InvalidOperationException($"Proveedor {item.ProveedorId} no existe en el tenant.");

            var compra = new CompraProveedor
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ProveedorId = item.ProveedorId,
                Monto = item.Monto,
                Fecha = item.Fecha.ToUniversalTime(),
                Nota = NullIfBlank(item.Nota),
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.ComprasProveedor.Add(compra);
            db.CompraProveedorLocalMappings.Add(new CompraProveedorLocalMapping
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                LocalId = item.LocalId,
                DeviceId = Dev,
                CompraId = compra.Id,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync(ct);
            await RegisterMutationIfAnyAsync(tenantId, item.MutationId, EntityCompraProveedor, item.LocalId, compra.Id, "created", ct);
            results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = compra.Id, Status = "created" });
        }

        return new SyncBatchResponse { Results = results };
    }

    public async Task<SyncBatchResponse> PushPagosProveedorAsync(Guid tenantId, PagosProveedorSyncRequest request, CancellationToken ct)
    {
        var results = new List<SyncResultItem>();
        foreach (var item in request.Items)
        {
            if (!string.IsNullOrWhiteSpace(item.MutationId))
            {
                var dup = await FindMutationAsync(tenantId, item.MutationId, EntityPagoProveedor, item.LocalId, ct);
                if (dup != null)
                {
                    results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = dup.Value, Status = "duplicate" });
                    continue;
                }
            }

            var existingMap = await db.PagoProveedorLocalMappings
                .FirstOrDefaultAsync(m => m.TenantId == tenantId && m.DeviceId == Dev && m.LocalId == item.LocalId, ct);
            if (existingMap != null)
            {
                results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = existingMap.PagoId, Status = "duplicate" });
                continue;
            }

            if (item.Monto <= 0)
                throw new InvalidOperationException($"El monto del pago debe ser mayor a cero (local_id={item.LocalId}).");

            var proveedorExists = await db.Proveedores.AnyAsync(p => p.TenantId == tenantId && p.Id == item.ProveedorId, ct);
            if (!proveedorExists)
                throw new InvalidOperationException($"Proveedor {item.ProveedorId} no existe en el tenant.");

            if (item.ComprobanteFileId.HasValue)
            {
                var fileOk = await db.Files.AnyAsync(f => f.Id == item.ComprobanteFileId.Value && f.TenantId == tenantId, ct);
                if (!fileOk)
                    throw new InvalidOperationException("El comprobante no existe o no pertenece a este tenant.");
            }

            var pagoCajaSesionId = await ResolveCajaSesionIdAsync(tenantId, item.CajaSesionId, item.CajaSesionLocalId, $"pago local_id={item.LocalId}", ct);

            var pago = new PagoProveedor
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                ProveedorId = item.ProveedorId,
                Monto = item.Monto,
                MetodoPago = item.MetodoPago,
                Fecha = item.Fecha.ToUniversalTime(),
                Nota = NullIfBlank(item.Nota),
                ComprobanteFileId = item.ComprobanteFileId,
                CajaSesionId = pagoCajaSesionId,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.PagosProveedor.Add(pago);
            db.PagoProveedorLocalMappings.Add(new PagoProveedorLocalMapping
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                LocalId = item.LocalId,
                DeviceId = Dev,
                PagoId = pago.Id,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync(ct);
            await CajaArqueo.RefrescarSiCerradaAsync(db, pagoCajaSesionId, ct);
            await RegisterMutationIfAnyAsync(tenantId, item.MutationId, EntityPagoProveedor, item.LocalId, pago.Id, "created", ct);
            results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = pago.Id, Status = "created" });
        }

        return new SyncBatchResponse { Results = results };
    }

    public async Task<SyncBatchResponse> PushUnidadesAsync(Guid tenantId, UnidadesSyncRequest request, CancellationToken ct)
    {
        var results = new List<SyncResultItem>();
        foreach (var item in request.Items)
        {
            if (!string.IsNullOrWhiteSpace(item.MutationId))
            {
                var dup = await FindMutationAsync(tenantId, item.MutationId, EntityUnidad, item.LocalId, ct);
                if (dup != null)
                {
                    results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = dup.Value, Status = "duplicate" });
                    continue;
                }
            }

            // Si la app ya conoce el id remoto lo manda: se actualiza directo, sin depender del local_id.
            var existente = item.RemoteId is Guid rid
                ? await db.Unidades.FirstOrDefaultAsync(x => x.Id == rid && x.TenantId == tenantId, ct)
                : null;
            existente ??= (await db.UnidadMedidaLocalMappings
                .Include(m => m.Unidad)
                .FirstOrDefaultAsync(m => m.TenantId == tenantId && m.DeviceId == Dev && m.LocalId == item.LocalId, ct))?.Unidad;

            if (item.Deleted)
            {
                if (existente != null)
                {
                    existente.DeletedAt = DateTimeOffset.UtcNow;
                    existente.UpdatedAt = DateTimeOffset.UtcNow;
                    await db.SaveChangesAsync(ct);
                    await RegisterMutationIfAnyAsync(tenantId, item.MutationId, EntityUnidad, item.LocalId, existente.Id, "deleted", ct);
                    results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = existente.Id, Status = "deleted" });
                }
                else
                {
                    results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = Guid.Empty, Status = "deleted" });
                }
                continue;
            }

            if (existente != null)
            {
                var u = existente;
                u.Nombre = item.Nombre;
                u.Unidades = item.Unidades;
                u.UpdatedAt = ClockMax(u.UpdatedAt, item.ClientUpdatedAt);
                await db.SaveChangesAsync(ct);
                await RegisterMutationIfAnyAsync(tenantId, item.MutationId, EntityUnidad, item.LocalId, u.Id, "updated", ct);
                results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = u.Id, Status = "updated" });
                continue;
            }

            var unidad = new UnidadMedida
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Nombre = item.Nombre,
                Unidades = item.Unidades,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = item.ClientUpdatedAt
            };
            db.Unidades.Add(unidad);
            db.UnidadMedidaLocalMappings.Add(new UnidadMedidaLocalMapping
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                LocalId = item.LocalId,
                DeviceId = Dev,
                UnidadId = unidad.Id,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync(ct);
            await RegisterMutationIfAnyAsync(tenantId, item.MutationId, EntityUnidad, item.LocalId, unidad.Id, "created", ct);
            results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = unidad.Id, Status = "created" });
        }

        return new SyncBatchResponse { Results = results };
    }

    public async Task<PagedProductosResponse> PullProductosAsync(Guid tenantId, DateTimeOffset? updatedSince, string? cursor, int limit, CancellationToken ct)
    {
        limit = Math.Clamp(limit, 1, 500);
        var q = db.Products.AsNoTracking().Where(p => p.TenantId == tenantId && p.DeletedAt == null);

        if (CursorHelper.TryDecode(cursor, out var cur) && cur != null)
        {
            var u = cur.UpdatedAt;
            var id = cur.Id;
            q = q.Where(p => p.UpdatedAt > u || (p.UpdatedAt == u && p.Id > id));
        }
        else if (updatedSince.HasValue)
        {
            q = q.Where(p => p.UpdatedAt > updatedSince.Value);
        }

        var rows = await q
            .OrderBy(p => p.UpdatedAt).ThenBy(p => p.Id)
            .Take(limit + 1)
            .ToListAsync(ct);

        string? next = null;
        if (rows.Count > limit)
        {
            var last = rows[limit - 1];
            next = CursorHelper.Encode(last.UpdatedAt, last.Id);
            rows = rows.Take(limit).ToList();
        }

        var productIds = rows.Select(r => r.Id).ToList();
        var localIds = new Dictionary<Guid, long>();
        if (productIds.Count > 0)
        {
            localIds = await db.ProductLocalMappings.AsNoTracking()
                .Where(m => m.TenantId == tenantId && m.DeviceId == Dev && productIds.Contains(m.ProductId))
                .ToDictionaryAsync(m => m.ProductId, m => m.LocalId, ct);
        }

        // Las fotos viven en un bucket privado: se firma una URL temporal por cada producto con imagen.
        var imagenFileIds = rows.Where(r => r.ImagenFileId.HasValue).Select(r => r.ImagenFileId!.Value).Distinct().ToList();
        var keysByFileId = imagenFileIds.Count > 0 && storage.IsConfigured
            ? await db.Files.AsNoTracking().Where(f => imagenFileIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, f => f.Key, ct)
            : new Dictionary<Guid, string>();

        var items = rows.Select(p => new ProductoDto
        {
            Id = p.Id,
            LocalId = localIds.TryGetValue(p.Id, out var plid) ? plid : null,
            Nombre = p.Nombre,
            PrecioVenta = p.PrecioVenta,
            PrecioCosto = p.PrecioCosto,
            PrecioMinimo = p.PrecioMinimo,
            Stock = p.Stock,
            ImagenFileId = p.ImagenFileId,
            ImagenUrl = p.ImagenFileId.HasValue && keysByFileId.TryGetValue(p.ImagenFileId.Value, out var imgKey)
                ? storage.GetPresignedUrl(imgKey)
                : null,
            UpdatedAt = p.UpdatedAt
        }).ToList();

        return new PagedProductosResponse { Items = items, NextCursor = next };
    }

    public async Task<PagedClientesResponse> PullClientesAsync(Guid tenantId, DateTimeOffset? updatedSince, string? cursor, int limit, CancellationToken ct)
    {
        limit = Math.Clamp(limit, 1, 500);
        var q = db.Clientes.AsNoTracking().Where(c => c.TenantId == tenantId && c.DeletedAt == null);

        if (CursorHelper.TryDecode(cursor, out var cur) && cur != null)
        {
            var u = cur.UpdatedAt;
            var id = cur.Id;
            q = q.Where(c => c.UpdatedAt > u || (c.UpdatedAt == u && c.Id > id));
        }
        else if (updatedSince.HasValue)
        {
            q = q.Where(c => c.UpdatedAt > updatedSince.Value);
        }

        var rows = await q
            .OrderBy(c => c.UpdatedAt).ThenBy(c => c.Id)
            .Take(limit + 1)
            .ToListAsync(ct);

        string? next = null;
        if (rows.Count > limit)
        {
            var last = rows[limit - 1];
            next = CursorHelper.Encode(last.UpdatedAt, last.Id);
            rows = rows.Take(limit).ToList();
        }

        var clienteIds = rows.Select(r => r.Id).ToList();
        var localIds = new Dictionary<Guid, long>();
        if (clienteIds.Count > 0)
        {
            localIds = await db.ClienteLocalMappings.AsNoTracking()
                .Where(m => m.TenantId == tenantId && m.DeviceId == Dev && clienteIds.Contains(m.ClienteId))
                .ToDictionaryAsync(m => m.ClienteId, m => m.LocalId, ct);
        }

        var items = rows.Select(c => new ClienteDto
        {
            Id = c.Id,
            LocalId = localIds.TryGetValue(c.Id, out var clid) ? clid : null,
            Nombre = c.Nombre,
            DeudaInicial = c.DeudaInicial,
            SaldoAFavor = c.SaldoAFavor,
            UpdatedAt = c.UpdatedAt
        }).ToList();

        return new PagedClientesResponse { Items = items, NextCursor = next };
    }

    public async Task<PagedVentasResponse> PullVentasAsync(Guid tenantId, Guid? scopeToVendedorId, DateTimeOffset? createdSince, string? cursor, int limit, CancellationToken ct)
    {
        limit = Math.Clamp(limit, 1, 500);
        var q = db.Ventas.AsNoTracking().Where(v => v.TenantId == tenantId);
        if (scopeToVendedorId.HasValue)
            q = q.Where(v => v.VendedorId == scopeToVendedorId.Value || v.Estado == EstadoVenta.fiado);

        if (CursorHelper.TryDecode(cursor, out var cur) && cur != null)
        {
            var c = cur.UpdatedAt; // slot reused for CreatedAt
            var id = cur.Id;
            q = q.Where(v => v.CreatedAt > c || (v.CreatedAt == c && v.Id > id));
        }
        else if (createdSince.HasValue)
        {
            q = q.Where(v => v.CreatedAt > createdSince.Value);
        }

        var rows = await q
            .Include(v => v.Lineas)
            .OrderBy(v => v.CreatedAt).ThenBy(v => v.Id)
            .Take(limit + 1)
            .ToListAsync(ct);

        string? next = null;
        if (rows.Count > limit)
        {
            var last = rows[limit - 1];
            next = CursorHelper.Encode(last.CreatedAt, last.Id);
            rows = rows.Take(limit).ToList();
        }

        var ventaIds = rows.Select(r => r.Id).ToList();
        var localIds = new Dictionary<Guid, long>();
        if (ventaIds.Count > 0)
        {
            localIds = await db.VentaLocalMappings.AsNoTracking()
                .Where(m => m.TenantId == tenantId && m.DeviceId == Dev && ventaIds.Contains(m.VentaId))
                .ToDictionaryAsync(m => m.VentaId, m => m.LocalId, ct);
        }

        // Atribución (quién vendió qué): solo tiene sentido para quien ve todo el tenant, no para
        // un Vendedor mirando su propia lista.
        var emailsByVendedorId = new Dictionary<Guid, string>();
        var nombresByVendedorId = new Dictionary<Guid, string?>();
        if (!scopeToVendedorId.HasValue)
        {
            var vendedorIds = rows.Where(r => r.VendedorId.HasValue).Select(r => r.VendedorId!.Value).Distinct().ToList();
            if (vendedorIds.Count > 0)
            {
                var vendedores = await db.Users.AsNoTracking()
                    .Where(u => vendedorIds.Contains(u.Id))
                    .Select(u => new { u.Id, u.Email, u.FullName })
                    .ToListAsync(ct);
                emailsByVendedorId = vendedores.ToDictionary(u => u.Id, u => u.Email ?? "");
                nombresByVendedorId = vendedores.ToDictionary(u => u.Id, u => u.FullName);
            }
        }

        var items = rows.Select(v => new VentaDto
        {
            Id = v.Id,
            LocalId = localIds.TryGetValue(v.Id, out var vlid) ? vlid : null,
            Fecha = v.Fecha,
            Total = v.Total,
            MetodoPago = v.MetodoPago,
            Estado = v.Estado,
            ClienteId = v.ClienteId,
            VendedorId = v.VendedorId,
            VendedorEmail = v.VendedorId.HasValue && emailsByVendedorId.TryGetValue(v.VendedorId.Value, out var vEmail) ? vEmail : null,
            VendedorNombre = v.VendedorId.HasValue && nombresByVendedorId.TryGetValue(v.VendedorId.Value, out var vNombre) ? vNombre : null,
            ReversaDeVentaId = v.ReversaDeVentaId,
            MotivoReverso = v.MotivoReverso,
            CajaSesionId = v.CajaSesionId,
            CreatedAt = v.CreatedAt,
            Lineas = v.Lineas.Select(l => new VentaLineaDto
            {
                Id = l.Id,
                Descripcion = l.Descripcion,
                Cantidad = l.Cantidad,
                PrecioUnitario = l.PrecioUnitario,
                Subtotal = l.Subtotal,
                ProductoId = l.ProductoId,
                ReversaDeVentaLineaId = l.ReversaDeVentaLineaId
            }).ToList()
        }).ToList();

        return new PagedVentasResponse { Items = items, NextCursor = next };
    }

    public async Task<PagedCobrosResponse> PullCobrosAsync(Guid tenantId, DateTimeOffset? createdSince, string? cursor, int limit, CancellationToken ct)
    {
        limit = Math.Clamp(limit, 1, 500);
        var q = db.Cobros.AsNoTracking().Where(c => c.TenantId == tenantId);

        if (CursorHelper.TryDecode(cursor, out var cur) && cur != null)
        {
            var ca = cur.UpdatedAt; // slot reused for CreatedAt
            var id = cur.Id;
            q = q.Where(c => c.CreatedAt > ca || (c.CreatedAt == ca && c.Id > id));
        }
        else if (createdSince.HasValue)
        {
            q = q.Where(c => c.CreatedAt > createdSince.Value);
        }

        var rows = await q
            .OrderBy(c => c.CreatedAt).ThenBy(c => c.Id)
            .Take(limit + 1)
            .ToListAsync(ct);

        string? next = null;
        if (rows.Count > limit)
        {
            var last = rows[limit - 1];
            next = CursorHelper.Encode(last.CreatedAt, last.Id);
            rows = rows.Take(limit).ToList();
        }

        var cobroIds = rows.Select(r => r.Id).ToList();
        var localIds = new Dictionary<Guid, long>();
        if (cobroIds.Count > 0)
        {
            localIds = await db.CobroLocalMappings.AsNoTracking()
                .Where(m => m.TenantId == tenantId && m.DeviceId == Dev && cobroIds.Contains(m.CobroId))
                .ToDictionaryAsync(m => m.CobroId, m => m.LocalId, ct);
        }

        var items = rows.Select(c => new CobroDto
        {
            Id = c.Id,
            LocalId = localIds.TryGetValue(c.Id, out var clid) ? clid : null,
            ClienteId = c.ClienteId,
            Monto = c.Monto,
            MetodoPago = c.MetodoPago,
            Fecha = c.Fecha,
            CajaSesionId = c.CajaSesionId,
            CreatedAt = c.CreatedAt
        }).ToList();

        return new PagedCobrosResponse { Items = items, NextCursor = next };
    }

    public async Task<PagedUnidadesResponse> PullUnidadesAsync(Guid tenantId, DateTimeOffset? updatedSince, string? cursor, int limit, CancellationToken ct)
    {
        limit = Math.Clamp(limit, 1, 500);
        var q = db.Unidades.AsNoTracking().Where(u => u.TenantId == tenantId && u.DeletedAt == null);

        if (CursorHelper.TryDecode(cursor, out var cur) && cur != null)
        {
            var u = cur.UpdatedAt;
            var id = cur.Id;
            q = q.Where(x => x.UpdatedAt > u || (x.UpdatedAt == u && x.Id > id));
        }
        else if (updatedSince.HasValue)
        {
            q = q.Where(x => x.UpdatedAt > updatedSince.Value);
        }

        var rows = await q
            .OrderBy(x => x.UpdatedAt).ThenBy(x => x.Id)
            .Take(limit + 1)
            .ToListAsync(ct);

        string? next = null;
        if (rows.Count > limit)
        {
            var last = rows[limit - 1];
            next = CursorHelper.Encode(last.UpdatedAt, last.Id);
            rows = rows.Take(limit).ToList();
        }

        var unidadIds = rows.Select(r => r.Id).ToList();
        var localIds = new Dictionary<Guid, long>();
        if (unidadIds.Count > 0)
        {
            localIds = await db.UnidadMedidaLocalMappings.AsNoTracking()
                .Where(m => m.TenantId == tenantId && m.DeviceId == Dev && unidadIds.Contains(m.UnidadId))
                .ToDictionaryAsync(m => m.UnidadId, m => m.LocalId, ct);
        }

        var items = rows.Select(u => new UnidadDto
        {
            Id = u.Id,
            LocalId = localIds.TryGetValue(u.Id, out var ulid) ? ulid : null,
            Nombre = u.Nombre,
            Unidades = u.Unidades,
            UpdatedAt = u.UpdatedAt
        }).ToList();

        return new PagedUnidadesResponse { Items = items, NextCursor = next };
    }

    public async Task<PagedProveedoresResponse> PullProveedoresAsync(Guid tenantId, DateTimeOffset? updatedSince, string? cursor, int limit, CancellationToken ct)
    {
        limit = Math.Clamp(limit, 1, 500);
        var q = db.Proveedores.AsNoTracking().Where(p => p.TenantId == tenantId && p.DeletedAt == null);

        if (CursorHelper.TryDecode(cursor, out var cur) && cur != null)
        {
            var u = cur.UpdatedAt;
            var id = cur.Id;
            q = q.Where(p => p.UpdatedAt > u || (p.UpdatedAt == u && p.Id > id));
        }
        else if (updatedSince.HasValue)
        {
            q = q.Where(p => p.UpdatedAt > updatedSince.Value);
        }

        var rows = await q
            .OrderBy(p => p.UpdatedAt).ThenBy(p => p.Id)
            .Take(limit + 1)
            .ToListAsync(ct);

        string? next = null;
        if (rows.Count > limit)
        {
            var last = rows[limit - 1];
            next = CursorHelper.Encode(last.UpdatedAt, last.Id);
            rows = rows.Take(limit).ToList();
        }

        var ids = rows.Select(r => r.Id).ToList();
        var localIds = new Dictionary<Guid, long>();
        if (ids.Count > 0)
        {
            localIds = await db.ProveedorLocalMappings.AsNoTracking()
                .Where(m => m.TenantId == tenantId && m.DeviceId == Dev && ids.Contains(m.ProveedorId))
                .ToDictionaryAsync(m => m.ProveedorId, m => m.LocalId, ct);
        }

        var items = rows.Select(p => new ProveedorDto
        {
            Id = p.Id,
            LocalId = localIds.TryGetValue(p.Id, out var plid) ? plid : null,
            Nombre = p.Nombre,
            Telefono = p.Telefono,
            Notas = p.Notas,
            DeudaInicial = p.DeudaInicial,
            UpdatedAt = p.UpdatedAt
        }).ToList();

        return new PagedProveedoresResponse { Items = items, NextCursor = next };
    }

    public async Task<PagedComprasProveedorResponse> PullComprasProveedorAsync(Guid tenantId, DateTimeOffset? createdSince, string? cursor, int limit, CancellationToken ct)
    {
        limit = Math.Clamp(limit, 1, 500);
        var q = db.ComprasProveedor.AsNoTracking().Where(c => c.TenantId == tenantId);

        if (CursorHelper.TryDecode(cursor, out var cur) && cur != null)
        {
            var ca = cur.UpdatedAt; // slot reused for CreatedAt
            var id = cur.Id;
            q = q.Where(c => c.CreatedAt > ca || (c.CreatedAt == ca && c.Id > id));
        }
        else if (createdSince.HasValue)
        {
            q = q.Where(c => c.CreatedAt > createdSince.Value);
        }

        var rows = await q
            .OrderBy(c => c.CreatedAt).ThenBy(c => c.Id)
            .Take(limit + 1)
            .ToListAsync(ct);

        string? next = null;
        if (rows.Count > limit)
        {
            var last = rows[limit - 1];
            next = CursorHelper.Encode(last.CreatedAt, last.Id);
            rows = rows.Take(limit).ToList();
        }

        var ids = rows.Select(r => r.Id).ToList();
        var localIds = new Dictionary<Guid, long>();
        if (ids.Count > 0)
        {
            localIds = await db.CompraProveedorLocalMappings.AsNoTracking()
                .Where(m => m.TenantId == tenantId && m.DeviceId == Dev && ids.Contains(m.CompraId))
                .ToDictionaryAsync(m => m.CompraId, m => m.LocalId, ct);
        }

        var items = rows.Select(c => new CompraProveedorDto
        {
            Id = c.Id,
            LocalId = localIds.TryGetValue(c.Id, out var clid) ? clid : null,
            ProveedorId = c.ProveedorId,
            Monto = c.Monto,
            Fecha = c.Fecha,
            Nota = c.Nota,
            CreatedAt = c.CreatedAt
        }).ToList();

        return new PagedComprasProveedorResponse { Items = items, NextCursor = next };
    }

    public async Task<PagedPagosProveedorResponse> PullPagosProveedorAsync(Guid tenantId, DateTimeOffset? createdSince, string? cursor, int limit, CancellationToken ct)
    {
        limit = Math.Clamp(limit, 1, 500);
        var q = db.PagosProveedor.AsNoTracking().Where(p => p.TenantId == tenantId);

        if (CursorHelper.TryDecode(cursor, out var cur) && cur != null)
        {
            var ca = cur.UpdatedAt; // slot reused for CreatedAt
            var id = cur.Id;
            q = q.Where(p => p.CreatedAt > ca || (p.CreatedAt == ca && p.Id > id));
        }
        else if (createdSince.HasValue)
        {
            q = q.Where(p => p.CreatedAt > createdSince.Value);
        }

        var rows = await q
            .OrderBy(p => p.CreatedAt).ThenBy(p => p.Id)
            .Take(limit + 1)
            .ToListAsync(ct);

        string? next = null;
        if (rows.Count > limit)
        {
            var last = rows[limit - 1];
            next = CursorHelper.Encode(last.CreatedAt, last.Id);
            rows = rows.Take(limit).ToList();
        }

        var ids = rows.Select(r => r.Id).ToList();
        var localIds = new Dictionary<Guid, long>();
        if (ids.Count > 0)
        {
            localIds = await db.PagoProveedorLocalMappings.AsNoTracking()
                .Where(m => m.TenantId == tenantId && m.DeviceId == Dev && ids.Contains(m.PagoId))
                .ToDictionaryAsync(m => m.PagoId, m => m.LocalId, ct);
        }

        // Las fotos viven en un bucket privado: se firma una URL temporal por cada comprobante.
        var fileIds = rows.Where(r => r.ComprobanteFileId.HasValue).Select(r => r.ComprobanteFileId!.Value).Distinct().ToList();
        var keysByFileId = fileIds.Count > 0 && storage.IsConfigured
            ? await db.Files.AsNoTracking().Where(f => fileIds.Contains(f.Id)).ToDictionaryAsync(f => f.Id, f => f.Key, ct)
            : new Dictionary<Guid, string>();

        var items = rows.Select(p => new PagoProveedorDto
        {
            Id = p.Id,
            LocalId = localIds.TryGetValue(p.Id, out var plid) ? plid : null,
            ProveedorId = p.ProveedorId,
            Monto = p.Monto,
            MetodoPago = p.MetodoPago,
            Fecha = p.Fecha,
            Nota = p.Nota,
            ComprobanteFileId = p.ComprobanteFileId,
            ComprobanteUrl = p.ComprobanteFileId.HasValue && keysByFileId.TryGetValue(p.ComprobanteFileId.Value, out var key)
                ? storage.GetPresignedUrl(key)
                : null,
            CajaSesionId = p.CajaSesionId,
            CreatedAt = p.CreatedAt
        }).ToList();

        return new PagedPagosProveedorResponse { Items = items, NextCursor = next };
    }

    private async Task<Guid?> FindMutationAsync(Guid tenantId, string mutationId, string entityType, long localId, CancellationToken ct)
    {
        var row = await db.ProcessedMutations.AsNoTracking()
            .FirstOrDefaultAsync(m => m.TenantId == tenantId && m.MutationId == mutationId && m.EntityType == entityType, ct);
        if (row == null) return null;
        if (row.LocalId != localId)
            throw new InvalidOperationException("mutation_id reutilizado con distinto local_id.");
        return row.RemoteId;
    }

    private async Task RegisterMutationIfAnyAsync(Guid tenantId, string? mutationId, string entityType, long localId, Guid remoteId, string status, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(mutationId)) return;
        var mid = mutationId.Trim();
        if (await db.ProcessedMutations.AnyAsync(m => m.TenantId == tenantId && m.MutationId == mid && m.EntityType == entityType, ct))
            return;
        db.ProcessedMutations.Add(new ProcessedMutation
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            MutationId = mid,
            EntityType = entityType,
            LocalId = localId,
            RemoteId = remoteId,
            Status = status,
            CreatedAt = DateTimeOffset.UtcNow
        });
        await db.SaveChangesAsync(ct);
    }

    private async Task<Guid?> ResolveClienteIdAsync(Guid tenantId, Guid? remote, long? localId, CancellationToken ct)
    {
        if (remote.HasValue)
        {
            var ok = await db.Clientes.AnyAsync(c => c.TenantId == tenantId && c.Id == remote.Value, ct);
            return ok ? remote : null;
        }
        if (localId.HasValue)
        {
            var m = await db.ClienteLocalMappings.AsNoTracking()
                .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.DeviceId == Dev && x.LocalId == localId.Value, ct);
            return m?.ClienteId;
        }
        return null;
    }

    private async Task<Guid?> ResolveProductoIdAsync(Guid tenantId, Guid? remote, long? localId, CancellationToken ct)
    {
        if (remote.HasValue)
        {
            var ok = await db.Products.AnyAsync(p => p.TenantId == tenantId && p.Id == remote.Value && p.DeletedAt == null, ct);
            return ok ? remote : null;
        }
        if (localId.HasValue)
        {
            var m = await db.ProductLocalMappings.AsNoTracking()
                .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.DeviceId == Dev && x.LocalId == localId.Value, ct);
            return m?.ProductId;
        }
        return null;
    }

    /// <summary>
    /// Turno de caja de una transacción: por id remoto o por el local de la app. Ninguno = null
    /// (transacción sin caja, como las anteriores a esta función). Si se mandó alguno y no
    /// existe en el tenant, falla: la app tiene que subir el turno antes que sus transacciones.
    /// </summary>
    private async Task<Guid?> ResolveCajaSesionIdAsync(Guid tenantId, Guid? remote, long? localId, string contexto, CancellationToken ct)
    {
        if (remote.HasValue)
        {
            var ok = await db.CajaSesiones.AnyAsync(s => s.TenantId == tenantId && s.Id == remote.Value, ct);
            if (!ok)
                throw new InvalidOperationException($"Turno de caja {remote.Value} no existe en el tenant ({contexto}).");
            return remote;
        }
        if (localId.HasValue)
        {
            var m = await db.CajaSesionLocalMappings.AsNoTracking()
                .FirstOrDefaultAsync(x => x.TenantId == tenantId && x.DeviceId == Dev && x.LocalId == localId.Value, ct);
            if (m == null)
                throw new InvalidOperationException($"Turno de caja con caja_sesion_local_id={localId.Value} todavía no se sincronizó; subí /sync/caja-sesiones primero ({contexto}).");
            return m.CajaSesionId;
        }
        return null;
    }

    private static string? NullIfBlank(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();

    private static DateTimeOffset ClockMax(DateTimeOffset a, DateTimeOffset b) => a >= b ? a : b;
}
