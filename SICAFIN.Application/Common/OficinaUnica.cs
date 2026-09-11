namespace SICAFIN.Application.Common;

/// <summary>
/// Oficina única: el MVP opera una sola sucursal (matriz "01").
/// Constante compartida por el seed de infraestructura y la UI al
/// preseleccionar agencia, para no duplicar el literal ni acoplar
/// Desktop a Infrastructure.
/// </summary>
public static class OficinaUnica
{
    public const string CodigoSucursal = "01";
}
