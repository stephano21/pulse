using Pulse.Application.Cajas;
using Pulse.Domain;
using static Pulse.Application.Cajas.ArqueoCalculator;

namespace Pulse.Tests;

public class ArqueoCalculatorTests
{
    [Fact]
    public void Solo_apertura_espera_el_fondo()
    {
        var a = Calcular(100m, [], [], [], [], montoContado: 100m);

        Assert.Equal(100m, a.EfectivoEsperado);
        Assert.Equal(0m, a.Diferencia);
    }

    [Fact]
    public void Turno_completo_suma_solo_lo_que_toca_el_cajon()
    {
        var ventas = new[]
        {
            new VentaRow(50m, MetodoPago.Efectivo, EstadoVenta.cobrado),
            new VentaRow(30m, MetodoPago.Efectivo, EstadoVenta.cobrado),
            new VentaRow(-10m, MetodoPago.Efectivo, EstadoVenta.cobrado),   // reverso
            new VentaRow(40m, MetodoPago.Transferencia, EstadoVenta.cobrado),
            new VentaRow(25m, MetodoPago.Efectivo, EstadoVenta.fiado),      // no entra plata
        };
        var cobros = new[] { new DineroRow(20m, MetodoPago.Efectivo), new DineroRow(15m, MetodoPago.Transferencia) };
        var pagos = new[] { new DineroRow(35m, MetodoPago.Efectivo), new DineroRow(60m, MetodoPago.Transferencia) };
        var movs = new[]
        {
            new MovimientoRow(5m, TipoMovimientoCaja.Ingreso),
            new MovimientoRow(50m, TipoMovimientoCaja.Retiro),
            new MovimientoRow(8m, TipoMovimientoCaja.Gasto),
        };

        var a = Calcular(100m, ventas, cobros, pagos, movs, montoContado: 100m);

        // 100 + (50+30−10) + 20 + 5 − 35 − 50 − 8 = 102
        Assert.Equal(70m, a.VentasCobradas.Efectivo);
        Assert.Equal(40m, a.VentasCobradas.Transferencia);
        Assert.Equal(4, a.VentasCobradas.Cantidad);
        Assert.Equal(25m, a.VentasFiado);
        Assert.Equal(1, a.VentasFiadoCantidad);
        Assert.Equal(102m, a.EfectivoEsperado);
        Assert.Equal(-2m, a.Diferencia);                 // faltan 2
        Assert.Equal(40m + 15m - 60m, a.TransferenciasNetas);
    }

    [Fact]
    public void Sin_conteo_no_hay_diferencia()
    {
        var a = Calcular(100m, [new VentaRow(10m, MetodoPago.Efectivo, EstadoVenta.cobrado)], [], [], [], montoContado: null);

        Assert.Equal(110m, a.EfectivoEsperado);
        Assert.Null(a.Diferencia);
    }

    [Fact]
    public void Sobrante_da_diferencia_positiva()
    {
        var a = Calcular(100m, [], [], [], [], montoContado: 103.5m);
        Assert.Equal(3.5m, a.Diferencia);
    }
}
