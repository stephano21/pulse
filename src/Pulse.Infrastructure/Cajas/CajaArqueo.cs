using Microsoft.EntityFrameworkCore;
using Pulse.Application.Cajas;
using Pulse.Infrastructure.Data;

namespace Pulse.Infrastructure.Cajas;

/// <summary>Consultas de arqueo compartidas entre CajaService y SyncService.</summary>
internal static class CajaArqueo
{
    public static async Task<ArqueoCajaDto> CalcularAsync(PulseDbContext db, Guid sesionId, decimal montoApertura, decimal? montoContado, CancellationToken ct)
    {
        // Pocas filas por turno: se traen y se suman en memoria (mismo resultado en cualquier proveedor).
        var ventas = await db.Ventas.AsNoTracking().Where(v => v.CajaSesionId == sesionId)
            .Select(v => new ArqueoCalculator.VentaRow(v.Total, v.MetodoPago, v.Estado)).ToListAsync(ct);
        var cobros = await db.Cobros.AsNoTracking().Where(c => c.CajaSesionId == sesionId)
            .Select(c => new ArqueoCalculator.DineroRow(c.Monto, c.MetodoPago)).ToListAsync(ct);
        var pagos = await db.PagosProveedor.AsNoTracking().Where(p => p.CajaSesionId == sesionId)
            .Select(p => new ArqueoCalculator.DineroRow(p.Monto, p.MetodoPago)).ToListAsync(ct);
        var movs = await db.MovimientosCaja.AsNoTracking().Where(m => m.CajaSesionId == sesionId)
            .Select(m => new ArqueoCalculator.MovimientoRow(m.Monto, m.Tipo)).ToListAsync(ct);

        return ArqueoCalculator.Calcular(montoApertura, ventas, cobros, pagos, movs, montoContado);
    }

    /// <summary>
    /// Offline-first: un turno puede cerrarse en la app antes de que suban todas sus ventas. Cuando
    /// llega una transacción a un turno ya cerrado, se recalculan MontoEsperado y Diferencia (y se
    /// toca UpdatedAt para que el pull lo vuelva a bajar). No hace nada si el turno sigue abierto.
    /// </summary>
    public static async Task RefrescarSiCerradaAsync(PulseDbContext db, Guid? sesionId, CancellationToken ct)
    {
        if (sesionId is null) return;
        var sesion = await db.CajaSesiones.FirstOrDefaultAsync(s => s.Id == sesionId.Value, ct);
        if (sesion is null || sesion.CerradaAt is null) return;

        var a = await CalcularAsync(db, sesion.Id, sesion.MontoApertura, sesion.MontoContado, ct);
        if (sesion.MontoEsperado == a.EfectivoEsperado) return;

        sesion.MontoEsperado = a.EfectivoEsperado;
        sesion.Diferencia = a.Diferencia;
        sesion.UpdatedAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);
    }
}
