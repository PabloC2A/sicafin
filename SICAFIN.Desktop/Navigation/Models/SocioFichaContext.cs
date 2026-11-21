namespace SICAFIN.Desktop.Navigation.Models;

/// <summary>Estado de la ficha y, si corresponde, del padrón de origen.</summary>
public sealed record SocioFichaContext(Guid SocioId, int TabIndex, SociosPadronContext? Padron = null);

/// <summary>Resultados visibles del padrón al abrir una ficha.</summary>
public sealed record SociosPadronContext(
    string? Busqueda, string Estado, int Pagina, string? ColumnaOrden, bool OrdenAscendente,
    Guid SocioSeleccionadoId, long VersionSesion);
