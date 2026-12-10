namespace SICAFIN.Pruebas.Comun;

/// <summary>
/// Aísla las pruebas que mutan <c>Application.Current.RequestedThemeVariant</c> para evitar
/// interferencias entre clases ejecutadas en paralelo.
/// </summary>
[CollectionDefinition("TemaGlobalAvalonia", DisableParallelization = true)]
public sealed class ColeccionTemaGlobalAvalonia;
