using Microsoft.EntityFrameworkCore;
using Npgsql;
using Pulse.Application.Abstractions;
using Pulse.Application.Cajas;
using Pulse.Application.Sync;
using Pulse.Domain;
using Pulse.Infrastructure.Data;
using Pulse.Infrastructure.Sync;

namespace Pulse.Infrastructure.Cajas;

public sealed class CajaService(PulseDbContext db, ISyncDeviceContext device) : ICajaService
{
    /// <summary>Dispositivo del request: los local_id solo son únicos dentro de un teléfono.</summary>
    private string Dev => device.DeviceId;

    private const string EntityCajaSesion = "caja_sesion";
    private const string EntityMovimientoCaja = "movimiento_caja";

    // ───────────────────────── Configuración de cajas ─────────────────────────

    public async Task<PagedCajasResponse> PullCajasAsync(Guid tenantId, DateTimeOffset? updatedSince, string? cursor, int limit, CancellationToken ct)
    {
        limit = Math.Clamp(limit, 1, 500);
        var q = db.Cajas.AsNoTracking().Where(c => c.TenantId == tenantId && c.DeletedAt == null);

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

        var rows = await q.OrderBy(c => c.UpdatedAt).ThenBy(c => c.Id).Take(limit + 1).ToListAsync(ct);

        string? next = null;
        if (rows.Count > limit)
        {
            var last = rows[limit - 1];
            next = CursorHelper.Encode(last.UpdatedAt, last.Id);
            rows = rows.Take(limit).ToList();
        }

        var abiertas = await SesionesAbiertasAsync(rows.Select(r => r.Id).ToList(), ct);
        return new PagedCajasResponse
        {
            Items = rows.Select(c => ToDto(c, abiertas.TryGetValue(c.Id, out var sid) ? sid : null)).ToList(),
            NextCursor = next
        };
    }

    public async Task<CajaDto> CreateCajaAsync(Guid tenantId, UpsertCajaRequest request, CancellationToken ct)
    {
        Validar(request);
        var now = DateTimeOffset.UtcNow;
        var caja = new Caja
        {
            Id = Guid.NewGuid(),
            TenantId = tenantId,
            Nombre = request.Nombre.Trim(),
            MontoAperturaSugerido = request.MontoAperturaSugerido,
            Activa = request.Activa,
            CreatedAt = now,
            UpdatedAt = now
        };
        db.Cajas.Add(caja);
        await db.SaveChangesAsync(ct);
        return ToDto(caja, null);
    }

    public async Task<CajaDto?> UpdateCajaAsync(Guid tenantId, Guid cajaId, UpsertCajaRequest request, CancellationToken ct)
    {
        Validar(request);
        var caja = await db.Cajas.FirstOrDefaultAsync(c => c.Id == cajaId && c.TenantId == tenantId && c.DeletedAt == null, ct);
        if (caja is null) return null;

        caja.Nombre = request.Nombre.Trim();
        caja.MontoAperturaSugerido = request.MontoAperturaSugerido;
        caja.Activa = request.Activa;
        caja.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);

        var abiertas = await SesionesAbiertasAsync([caja.Id], ct);
        return ToDto(caja, abiertas.TryGetValue(caja.Id, out var sid) ? sid : null);
    }

    public async Task<bool> DeleteCajaAsync(Guid tenantId, Guid cajaId, CancellationToken ct)
    {
        var caja = await db.Cajas.FirstOrDefaultAsync(c => c.Id == cajaId && c.TenantId == tenantId && c.DeletedAt == null, ct);
        if (caja is null) return false;

        if (await db.CajaSesiones.AnyAsync(s => s.CajaId == cajaId && s.CerradaAt == null, ct))
            throw new InvalidOperationException("La caja tiene un turno abierto: cerralo antes de eliminarla.");

        caja.DeletedAt = DateTimeOffset.UtcNow;
        caja.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
        return true;
    }

    // ───────────────────────── Turnos (offline-first) ─────────────────────────

    public async Task<SyncBatchResponse> PushSesionesAsync(Guid tenantId, Guid userId, CajaSesionesSyncRequest request, CancellationToken ct)
    {
        var results = new List<SyncResultItem>();
        foreach (var item in request.Items)
        {
            if (!string.IsNullOrWhiteSpace(item.MutationId))
            {
                var dup = await FindMutationAsync(tenantId, item.MutationId, item.LocalId, ct);
                if (dup != null)
                {
                    results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = dup.Value, Status = "duplicate" });
                    continue;
                }
            }

            if (item.CerradaAt.HasValue && !item.MontoContado.HasValue)
                throw new InvalidOperationException($"Para cerrar el turno hace falta monto_contado (local_id={item.LocalId}).");
            if (item.MontoApertura < 0)
                throw new InvalidOperationException($"El monto de apertura no puede ser negativo (local_id={item.LocalId}).");
            if (item.MontoContado is < 0)
                throw new InvalidOperationException($"El monto contado no puede ser negativo (local_id={item.LocalId}).");

            // Turno ya conocido: por su id remoto (sirve también para cerrar un turno abierto en otro
            // teléfono) o por el local_id de este teléfono.
            var conocido = item.CajaSesionId is Guid sid
                ? await db.CajaSesiones.FirstOrDefaultAsync(x => x.Id == sid && x.TenantId == tenantId, ct)
                : null;
            conocido ??= (await db.CajaSesionLocalMappings
                .Include(m => m.CajaSesion)
                .FirstOrDefaultAsync(m => m.TenantId == tenantId && m.DeviceId == Dev && m.LocalId == item.LocalId, ct))?.CajaSesion;

            // ── Turno ya conocido: solo puede cerrarse ──
            if (conocido != null)
            {
                var existente = conocido;
                if (!item.CerradaAt.HasValue || existente.CerradaAt.HasValue)
                {
                    // Reintento de apertura, o cierre que ya se aplicó: nada que hacer.
                    await RegisterMutationIfAnyAsync(tenantId, item.MutationId, item.LocalId, existente.Id, "unchanged", ct);
                    results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = existente.Id, Status = "unchanged" });
                    continue;
                }

                await CerrarAsync(existente, userId, item, ct);
                await db.SaveChangesAsync(ct);
                await RegisterMutationIfAnyAsync(tenantId, item.MutationId, item.LocalId, existente.Id, "closed", ct);
                results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = existente.Id, Status = "closed" });
                continue;
            }

            // ── Turno nuevo ──
            var caja = await db.Cajas.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == item.CajaId && c.TenantId == tenantId, ct);
            if (caja is null)
                throw new InvalidOperationException($"Caja {item.CajaId} no existe en el tenant (local_id={item.LocalId}).");
            // Eliminada después de que el teléfono la bajó: se rechaza solo este turno, no el lote.
            if (caja.DeletedAt != null)
            {
                results.Add(Rejected(item.LocalId, $"La caja \"{caja.Nombre}\" fue eliminada."));
                continue;
            }

            // Reglas que pueden fallar por concurrencia entre dispositivos offline: no se tira el
            // lote entero, se rechaza solo este turno con el motivo para que la app lo muestre.
            if (!caja.Activa)
            {
                results.Add(Rejected(item.LocalId, $"La caja \"{caja.Nombre}\" está inactiva."));
                continue;
            }
            if (!item.CerradaAt.HasValue)
            {
                var abierta = await db.CajaSesiones.AsNoTracking()
                    .Where(s => s.CajaId == caja.Id && s.CerradaAt == null)
                    .Select(s => (Guid?)s.Id)
                    .FirstOrDefaultAsync(ct);
                if (abierta != null)
                {
                    results.Add(Rejected(item.LocalId, $"La caja \"{caja.Nombre}\" ya tiene un turno abierto ({abierta}).", abierta.Value));
                    continue;
                }
            }

            var now = DateTimeOffset.UtcNow;
            var sesion = new CajaSesion
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                CajaId = caja.Id,
                AbiertaPorUserId = userId,
                AbiertaAt = item.AbiertaAt.ToUniversalTime(),
                MontoApertura = item.MontoApertura,
                CreatedAt = now,
                UpdatedAt = now
            };
            db.CajaSesiones.Add(sesion);
            db.CajaSesionLocalMappings.Add(new CajaSesionLocalMapping
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                LocalId = item.LocalId,
                DeviceId = Dev,
                CajaSesionId = sesion.Id,
                CreatedAt = now
            });

            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (!item.CerradaAt.HasValue && ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // Otro dispositivo abrió la misma caja entre el chequeo y el insert (índice único parcial).
                db.ChangeTracker.Clear();
                results.Add(Rejected(item.LocalId, $"La caja \"{caja.Nombre}\" ya tiene un turno abierto."));
                continue;
            }

            var status = "created";
            if (item.CerradaAt.HasValue)
            {
                // Abierto y cerrado sin conexión: llega todo junto. Sus transacciones suben después
                // (necesitan el id del turno) y cada una refresca el esperado (CajaArqueo.RefrescarSiCerradaAsync).
                await CerrarAsync(sesion, userId, item, ct);
                await db.SaveChangesAsync(ct);
                status = "closed";
            }

            await RegisterMutationIfAnyAsync(tenantId, item.MutationId, item.LocalId, sesion.Id, status, ct);
            results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = sesion.Id, Status = status });
        }

        return new SyncBatchResponse { Results = results };
    }

    private async Task CerrarAsync(CajaSesion sesion, Guid userId, CajaSesionSyncItem item, CancellationToken ct)
    {
        var cerradaAt = item.CerradaAt!.Value.ToUniversalTime();
        if (cerradaAt < sesion.AbiertaAt)
            throw new InvalidOperationException($"El cierre no puede ser anterior a la apertura (local_id={item.LocalId}).");

        var arqueo = await CajaArqueo.CalcularAsync(db, sesion.Id, sesion.MontoApertura, item.MontoContado, ct);
        sesion.CerradaAt = cerradaAt;
        sesion.CerradaPorUserId = userId;
        sesion.MontoContado = item.MontoContado;
        sesion.MontoEsperado = arqueo.EfectivoEsperado;
        sesion.Diferencia = arqueo.Diferencia;
        sesion.NotaCierre = string.IsNullOrWhiteSpace(item.NotaCierre) ? null : item.NotaCierre.Trim();
        sesion.UpdatedAt = DateTimeOffset.UtcNow;
    }

    public async Task<PagedCajaSesionesResponse> PullSesionesAsync(Guid tenantId, DateTimeOffset? updatedSince, string? cursor, int limit, bool arqueoCiego, CancellationToken ct)
    {
        limit = Math.Clamp(limit, 1, 500);
        var q = db.CajaSesiones.AsNoTracking().Where(s => s.TenantId == tenantId);

        if (CursorHelper.TryDecode(cursor, out var cur) && cur != null)
        {
            var u = cur.UpdatedAt;
            var id = cur.Id;
            q = q.Where(s => s.UpdatedAt > u || (s.UpdatedAt == u && s.Id > id));
        }
        else if (updatedSince.HasValue)
        {
            q = q.Where(s => s.UpdatedAt > updatedSince.Value);
        }

        var rows = await q.OrderBy(s => s.UpdatedAt).ThenBy(s => s.Id).Take(limit + 1).ToListAsync(ct);

        string? next = null;
        if (rows.Count > limit)
        {
            var last = rows[limit - 1];
            next = CursorHelper.Encode(last.UpdatedAt, last.Id);
            rows = rows.Take(limit).ToList();
        }

        var ids = rows.Select(r => r.Id).ToList();
        var localIds = ids.Count == 0
            ? new Dictionary<Guid, long>()
            : await db.CajaSesionLocalMappings.AsNoTracking()
                .Where(m => m.TenantId == tenantId && m.DeviceId == Dev && ids.Contains(m.CajaSesionId))
                .ToDictionaryAsync(m => m.CajaSesionId, m => m.LocalId, ct);

        return new PagedCajaSesionesResponse
        {
            Items = rows.Select(s => new CajaSesionDto
            {
                Id = s.Id,
                LocalId = localIds.TryGetValue(s.Id, out var lid) ? lid : null,
                CajaId = s.CajaId,
                AbiertaPorUserId = s.AbiertaPorUserId,
                AbiertaAt = s.AbiertaAt,
                MontoApertura = s.MontoApertura,
                CerradaPorUserId = s.CerradaPorUserId,
                CerradaAt = s.CerradaAt,
                MontoContado = s.MontoContado,
                MontoEsperado = arqueoCiego ? null : s.MontoEsperado,
                Diferencia = arqueoCiego ? null : s.Diferencia,
                NotaCierre = s.NotaCierre,
                UpdatedAt = s.UpdatedAt
            }).ToList(),
            NextCursor = next
        };
    }

    // ───────────────────────── Movimientos manuales ─────────────────────────

    public async Task<SyncBatchResponse> PushMovimientosAsync(Guid tenantId, Guid userId, MovimientosCajaSyncRequest request, CancellationToken ct)
    {
        var results = new List<SyncResultItem>();
        foreach (var item in request.Items)
        {
            if (!string.IsNullOrWhiteSpace(item.MutationId))
            {
                var dup = await FindMutationAsync(tenantId, item.MutationId, item.LocalId, ct, EntityMovimientoCaja);
                if (dup != null)
                {
                    results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = dup.Value, Status = "duplicate" });
                    continue;
                }
            }

            var existingMap = await db.MovimientoCajaLocalMappings
                .FirstOrDefaultAsync(m => m.TenantId == tenantId && m.DeviceId == Dev && m.LocalId == item.LocalId, ct);
            if (existingMap != null)
            {
                results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = existingMap.MovimientoId, Status = "duplicate" });
                continue;
            }

            if (item.Monto <= 0)
                throw new InvalidOperationException($"El monto del movimiento debe ser mayor a cero (local_id={item.LocalId}).");
            if (string.IsNullOrWhiteSpace(item.Concepto))
                throw new InvalidOperationException($"El movimiento necesita un concepto (local_id={item.LocalId}).");
            if (!Enum.IsDefined(item.Tipo))
                throw new InvalidOperationException($"Tipo de movimiento inválido (local_id={item.LocalId}).");

            Guid? sesionId = item.CajaSesionId;
            if (sesionId.HasValue)
            {
                if (!await db.CajaSesiones.AnyAsync(s => s.Id == sesionId.Value && s.TenantId == tenantId, ct))
                    throw new InvalidOperationException($"Turno de caja {sesionId} no existe en el tenant (movimiento local_id={item.LocalId}).");
            }
            else if (item.CajaSesionLocalId.HasValue)
            {
                sesionId = await db.CajaSesionLocalMappings.AsNoTracking()
                    .Where(m => m.TenantId == tenantId && m.DeviceId == Dev && m.LocalId == item.CajaSesionLocalId.Value)
                    .Select(m => (Guid?)m.CajaSesionId)
                    .FirstOrDefaultAsync(ct);
                if (sesionId == null)
                    throw new InvalidOperationException($"Turno con caja_sesion_local_id={item.CajaSesionLocalId} todavía no se sincronizó (movimiento local_id={item.LocalId}).");
            }
            else
            {
                throw new InvalidOperationException($"Un movimiento de caja necesita su turno (movimiento local_id={item.LocalId}).");
            }

            var mov = new MovimientoCaja
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                CajaSesionId = sesionId.Value,
                Tipo = item.Tipo,
                Monto = item.Monto,
                Concepto = item.Concepto.Trim(),
                Fecha = item.Fecha.ToUniversalTime(),
                UsuarioId = userId,
                CreatedAt = DateTimeOffset.UtcNow
            };
            db.MovimientosCaja.Add(mov);
            db.MovimientoCajaLocalMappings.Add(new MovimientoCajaLocalMapping
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                LocalId = item.LocalId,
                DeviceId = Dev,
                MovimientoId = mov.Id,
                CreatedAt = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync(ct);
            await CajaArqueo.RefrescarSiCerradaAsync(db, mov.CajaSesionId, ct);
            await RegisterMutationIfAnyAsync(tenantId, item.MutationId, item.LocalId, mov.Id, "created", ct, EntityMovimientoCaja);
            results.Add(new SyncResultItem { LocalId = item.LocalId, RemoteId = mov.Id, Status = "created" });
        }

        return new SyncBatchResponse { Results = results };
    }

    public async Task<PagedMovimientosCajaResponse> PullMovimientosAsync(Guid tenantId, DateTimeOffset? createdSince, string? cursor, int limit, CancellationToken ct)
    {
        limit = Math.Clamp(limit, 1, 500);
        var q = db.MovimientosCaja.AsNoTracking().Where(m => m.TenantId == tenantId);

        if (CursorHelper.TryDecode(cursor, out var cur) && cur != null)
        {
            var ca = cur.UpdatedAt; // slot reused for CreatedAt
            var id = cur.Id;
            q = q.Where(m => m.CreatedAt > ca || (m.CreatedAt == ca && m.Id > id));
        }
        else if (createdSince.HasValue)
        {
            q = q.Where(m => m.CreatedAt > createdSince.Value);
        }

        var rows = await q.OrderBy(m => m.CreatedAt).ThenBy(m => m.Id).Take(limit + 1).ToListAsync(ct);

        string? next = null;
        if (rows.Count > limit)
        {
            var last = rows[limit - 1];
            next = CursorHelper.Encode(last.CreatedAt, last.Id);
            rows = rows.Take(limit).ToList();
        }

        var ids = rows.Select(r => r.Id).ToList();
        var localIds = ids.Count == 0
            ? new Dictionary<Guid, long>()
            : await db.MovimientoCajaLocalMappings.AsNoTracking()
                .Where(m => m.TenantId == tenantId && m.DeviceId == Dev && ids.Contains(m.MovimientoId))
                .ToDictionaryAsync(m => m.MovimientoId, m => m.LocalId, ct);

        return new PagedMovimientosCajaResponse
        {
            Items = rows.Select(m => new MovimientoCajaDto
            {
                Id = m.Id,
                LocalId = localIds.TryGetValue(m.Id, out var lid) ? lid : null,
                CajaSesionId = m.CajaSesionId,
                Tipo = m.Tipo,
                Monto = m.Monto,
                Concepto = m.Concepto,
                Fecha = m.Fecha,
                UsuarioId = m.UsuarioId,
                CreatedAt = m.CreatedAt
            }).ToList(),
            NextCursor = next
        };
    }

    // ───────────────────────── Arqueo ─────────────────────────

    public async Task<ArqueoCajaDto?> GetArqueoAsync(Guid tenantId, Guid cajaSesionId, CancellationToken ct)
    {
        var sesion = await db.CajaSesiones.AsNoTracking()
            .Include(s => s.Caja)
            .FirstOrDefaultAsync(s => s.Id == cajaSesionId && s.TenantId == tenantId, ct);
        if (sesion is null) return null;

        var a = await CajaArqueo.CalcularAsync(db, sesion.Id, sesion.MontoApertura, sesion.MontoContado, ct);
        a.CajaSesionId = sesion.Id;
        a.CajaId = sesion.CajaId;
        a.CajaNombre = sesion.Caja?.Nombre ?? "";
        a.Cerrada = sesion.CerradaAt.HasValue;
        a.AbiertaAt = sesion.AbiertaAt;
        a.CerradaAt = sesion.CerradaAt;
        return a;
    }

    // ───────────────────────── Helpers ─────────────────────────

    private async Task<Dictionary<Guid, Guid?>> SesionesAbiertasAsync(List<Guid> cajaIds, CancellationToken ct)
    {
        if (cajaIds.Count == 0) return [];
        return await db.CajaSesiones.AsNoTracking()
            .Where(s => cajaIds.Contains(s.CajaId) && s.CerradaAt == null)
            .ToDictionaryAsync(s => s.CajaId, s => (Guid?)s.Id, ct);
    }

    private static CajaDto ToDto(Caja c, Guid? sesionAbiertaId) => new()
    {
        Id = c.Id,
        Nombre = c.Nombre,
        MontoAperturaSugerido = c.MontoAperturaSugerido,
        Activa = c.Activa,
        SesionAbiertaId = sesionAbiertaId,
        UpdatedAt = c.UpdatedAt
    };

    private static void Validar(UpsertCajaRequest r)
    {
        if (string.IsNullOrWhiteSpace(r.Nombre))
            throw new InvalidOperationException("La caja necesita un nombre.");
        if (r.MontoAperturaSugerido < 0)
            throw new InvalidOperationException("El monto de apertura sugerido no puede ser negativo.");
    }

    private static SyncResultItem Rejected(long localId, string error, Guid remoteId = default) =>
        new() { LocalId = localId, RemoteId = remoteId, Status = "rejected", Error = error };

    private async Task<Guid?> FindMutationAsync(Guid tenantId, string mutationId, long localId, CancellationToken ct, string entityType = EntityCajaSesion)
    {
        var mid = mutationId.Trim();
        var row = await db.ProcessedMutations.AsNoTracking()
            .FirstOrDefaultAsync(m => m.TenantId == tenantId && m.MutationId == mid && m.EntityType == entityType, ct);
        if (row == null) return null;
        if (row.LocalId != localId)
            throw new InvalidOperationException("mutation_id reutilizado con distinto local_id.");
        return row.RemoteId;
    }

    private async Task RegisterMutationIfAnyAsync(Guid tenantId, string? mutationId, long localId, Guid remoteId, string status, CancellationToken ct, string entityType = EntityCajaSesion)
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
}
