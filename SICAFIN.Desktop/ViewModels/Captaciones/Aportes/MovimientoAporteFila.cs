using System;
using System.Globalization;
using SICAFIN.Application.Aportes.Dtos;
using SICAFIN.Domain.Aportes;

namespace SICAFIN.Desktop.ViewModels.Captaciones.Aportes;

public sealed class MovimientoAporteFila(MovimientoAporteDto movimiento)
{
    public MovimientoAporteDto Movimiento { get; } = movimiento;
    public string Tipo => Movimiento.Tipo;
    public string TipoTexto => Tipo switch
    {
        nameof(TipoMovimientoAporte.Compra) => "Compra de certificados",
        nameof(TipoMovimientoAporte.Devolucion) => "Devolución de aportes",
        nameof(TipoMovimientoAporte.Dividendo) => "Excedente declarado",
        nameof(TipoMovimientoAporte.PagoDividendo) => "Pago de excedente",
        _ => Tipo
    };
    public bool EsCertificado => Tipo is nameof(TipoMovimientoAporte.Compra) or nameof(TipoMovimientoAporte.Devolucion);
    public string CantidadTexto => EsCertificado ? Movimiento.Certificados.ToString(CultureInfo.CurrentCulture) : "—";
    public string ValorUnitarioTexto => EsCertificado ? "$ " + Movimiento.ValorNominal.ToString("N2", CultureInfo.CurrentCulture) : "—";
    public decimal Total => Movimiento.Total;
    public DateTime Fecha => DateTime.SpecifyKind(Movimiento.Fecha, DateTimeKind.Utc).ToLocalTime();
    public DateOnly FechaValor => Movimiento.FechaValor;
    public string? Referencia => Movimiento.Referencia;
    public int? Ejercicio => Movimiento.Ejercicio;
    public string UsuarioId => Movimiento.UsuarioId;
}
