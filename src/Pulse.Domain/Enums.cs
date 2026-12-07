namespace Pulse.Domain;

public enum MetodoPago
{
    Efectivo,
    Transferencia
}

public enum EstadoVenta
{
    cobrado,
    fiado
}

/// <summary>Ingreso suma al efectivo esperado; Retiro y Gasto restan.</summary>
public enum TipoMovimientoCaja
{
    Ingreso,
    Retiro,
    Gasto
}
