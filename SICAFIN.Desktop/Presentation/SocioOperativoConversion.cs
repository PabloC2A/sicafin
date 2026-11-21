using SICAFIN.Application.Clientes.Dtos;

namespace SICAFIN.Desktop.Presentation;

internal static class SocioOperativoConversion
{
    public static SocioOperativoDto AOperativo(this ClienteDto socio) =>
        new(socio.Id, socio.NumeroCliente, socio.NumeroDocumento, socio.NombreCompleto, socio.Estado)
        {
            Iniciales = (socio.Nombres[..Math.Min(1, socio.Nombres.Length)]
                         + socio.Apellidos[..Math.Min(1, socio.Apellidos.Length)]).ToUpperInvariant()
        };
}
