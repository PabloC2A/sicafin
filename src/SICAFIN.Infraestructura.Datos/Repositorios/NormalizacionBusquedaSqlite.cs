namespace SICAFIN.Infraestructura.Datos.Repositorios;

internal static class NormalizacionBusquedaSqlite
{
    // Conserva los diacríticos: el SQL equipara el caso de estas letras y lower() solo pliega ASCII.
    internal static string Normalizar(string busqueda) =>
        string.Create(busqueda.Length, busqueda, static (destino, origen) =>
        {
            for (var i = 0; i < origen.Length; i++)
            {
                char letra = origen[i];
                destino[i] = letra switch
                {
                    >= 'A' and <= 'Z' => char.ToLowerInvariant(letra),
                    'Á' => 'á',
                    'É' => 'é',
                    'Í' => 'í',
                    'Ó' => 'ó',
                    'Ú' => 'ú',
                    'Ñ' => 'ñ',
                    'Ü' => 'ü',
                    _ => letra,
                };
            }
        });
}
