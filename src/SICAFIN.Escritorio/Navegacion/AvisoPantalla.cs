namespace SICAFIN.Escritorio.Navegacion;

/// <summary>Resultado que emite una pantalla, independiente de cómo se redacta su mensaje.</summary>
internal readonly record struct AvisoPantalla(TipoNotificacion Tipo, string Mensaje, string? Codigo, bool SoloEnVista = false);
