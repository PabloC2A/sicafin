using SICAFIN.Escritorio.Controles;

namespace SICAFIN.Escritorio.Navegacion;

internal enum DestinoSocios
{
    Padron,
    Ficha,
    Admision,
    Baja,
    Liquidacion,
    Consentimiento,
    EmpleadosProveedores,
}

internal sealed record IntencionSocios(DestinoSocios Destino, OpcionBusquedaSocio Socio);

internal interface IPantallaConIntencionSocios
{
    DestinoSocios DestinoSocios { get; }
    Task AplicarIntencionSociosAsync(IntencionSocios intencion);
    Func<DestinoSocios, OpcionBusquedaSocio?, Task>? SolicitarNavegacionSocios { get; set; }
}
