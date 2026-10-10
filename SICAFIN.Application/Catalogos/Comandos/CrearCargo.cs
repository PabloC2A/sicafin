using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using Permisos = SICAFIN.Domain.Seguridad.Permisos;

namespace SICAFIN.Application.Catalogos.Comandos;

/// <summary>
/// Alta de un cargo del catálogo. Los parámetros del final son los de un cargo de ahorros (Fineract): cómo se calcula
/// (<paramref name="TipoCalculo"/>: Fijo o PorcentajeDelMonto), el calendario de uno anual, mensual o semanal y la
/// cuenta contable de ingreso propia del cargo. Sin ellos el cargo es de monto fijo y sin calendario, como siempre.
/// </summary>
[RequierePermiso(Permisos.CatalogosGestionar)]
public sealed record CrearCargo(
    string Nombre,
    decimal Monto,
    string AplicaA,
    string Momento,
    string UsuarioId,
    bool EsMulta = false,
    string? Descripcion = null,
    string? TipoCalculo = null,
    int? MesCobro = null,
    int? DiaCobro = null,
    int? Intervalo = null,
    string? CuentaIngresoCodigo = null) : IComando<Guid>;
