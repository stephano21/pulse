using Pulse.Domain;

namespace Pulse.Application.Cajas;

/// <summary>Cálculo puro del arqueo (sin base de datos), para poder probarlo aislado.</summary>
public static class ArqueoCalculator
{
    public readonly record struct VentaRow(decimal Total, MetodoPago MetodoPago, EstadoVenta Estado);
    public readonly record struct DineroRow(decimal Monto, MetodoPago MetodoPago);
    public readonly record struct MovimientoRow(decimal Monto, TipoMovimientoCaja Tipo);

    public static ArqueoCajaDto Calcular(
        decimal montoApertura,
        IEnumerable<VentaRow> ventas,
        IEnumerable<DineroRow> cobros,
        IEnumerable<DineroRow> pagosProveedor,
        IEnumerable<MovimientoRow> movimientos,
        decimal? montoContado)
    {
        var a = new ArqueoCajaDto { MontoApertura = montoApertura, MontoContado = montoContado };

        foreach (var v in ventas)
        {
            if (v.Estado == EstadoVenta.fiado)
            {
                a.VentasFiado += v.Total;
                a.VentasFiadoCantidad++;
                continue;
            }
            Sumar(a.VentasCobradas, v.Total, v.MetodoPago);
        }

        foreach (var c in cobros) Sumar(a.CobrosDeuda, c.Monto, c.MetodoPago);
        foreach (var p in pagosProveedor) Sumar(a.PagosProveedor, p.Monto, p.MetodoPago);

        foreach (var m in movimientos)
        {
            switch (m.Tipo)
            {
                case TipoMovimientoCaja.Ingreso: a.Ingresos += m.Monto; break;
                case TipoMovimientoCaja.Retiro: a.Retiros += m.Monto; break;
                case TipoMovimientoCaja.Gasto: a.Gastos += m.Monto; break;
            }
        }

        a.EfectivoEsperado = a.MontoApertura
            + a.VentasCobradas.Efectivo
            + a.CobrosDeuda.Efectivo
            + a.Ingresos
            - a.PagosProveedor.Efectivo
            - a.Retiros
            - a.Gastos;

        a.TransferenciasNetas = a.VentasCobradas.Transferencia + a.CobrosDeuda.Transferencia - a.PagosProveedor.Transferencia;

        if (montoContado.HasValue)
            a.Diferencia = montoContado.Value - a.EfectivoEsperado;

        return a;
    }

    private static void Sumar(TotalesPorMetodo t, decimal monto, MetodoPago metodo)
    {
        if (metodo == MetodoPago.Efectivo) t.Efectivo += monto;
        else t.Transferencia += monto;
        t.Cantidad++;
    }
}
