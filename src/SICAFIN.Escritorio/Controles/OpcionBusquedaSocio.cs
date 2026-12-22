using SICAFIN.Contratos.Socios;

namespace SICAFIN.Escritorio.Controles;

/// <summary>Identidad seleccionable en el buscador de Socios.</summary>
public sealed record OpcionBusquedaSocio(
    string PersonaId,
    string SocioId,
    string NumeroSocio,
    string TipoIdentificacion,
    string Identificacion,
    string NombreCompleto,
    string Estado)
{
    /// <summary>Nombre, número de socio e identificación para distinguir homónimos.</summary>
    public string Etiqueta => $"{NombreCompleto} · {NumeroSocio} · {Identificacion}";

    internal static OpcionBusquedaSocio DesdePadron(PadronSocioResumen socio) =>
        new(socio.PersonaId, socio.SocioId, socio.NumeroSocio, socio.TipoIdentificacion,
            socio.Identificacion, socio.NombreCompleto, socio.Estado);
}
