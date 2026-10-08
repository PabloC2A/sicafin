namespace SICAFIN.Desktop.Navigation.Models;

/// <summary>Origen de una consulta financiera abierta desde la ficha del socio.</summary>
public sealed record SocioFichaContext(Guid SocioId, int TabIndex);
