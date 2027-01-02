using System.Text.Json;

namespace SICAFIN.Escritorio.Servicios;

internal sealed record EstadoProgresoGuia(IReadOnlyCollection<int> Visitados, int UltimoPaso, bool Finalizado);

/// <summary>Avance de lectura local por usuario, independiente de las operaciones del escritorio.</summary>
internal sealed class ServicioProgresoGuias(string? directorio = null)
{
    private const int MaximoGrupos = 128;
    private const int MaximoPasos = 512;
    private const int MaximoLongitudId = 128;
    private const int MaximoBytes = 128 * 1024;

    private static readonly JsonSerializerOptions OpcionesJson = new() { MaxDepth = 8 };
    private static readonly EstadoProgresoGuia SinProgreso = new([], -1, false);

    private readonly string _directorio = directorio ??
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Sicafin", "guias");

    private Dictionary<string, EstadoProgresoGuia> _guias = new(StringComparer.Ordinal);
    private string? _archivo;
    private bool _sugerencias;

    internal bool Sugerencias
    {
        get => _sugerencias;
        set
        {
            if (_archivo is null || _sugerencias == value)
            {
                return;
            }

            _sugerencias = value;
            Guardar();
        }
    }

    internal void CambiarUsuario(Guid? usuarioId)
    {
        _guias.Clear();
        _sugerencias = false;
        _archivo = usuarioId is { } id && id != Guid.Empty
            ? Path.Combine(_directorio, $"{id:N}.json")
            : null;
        if (_archivo is null)
        {
            return;
        }

        try
        {
            var datos = ArchivoPreferencias.Leer<PreferenciasGuias>(_archivo, MaximoBytes, OpcionesJson);
            if (datos?.Guias is not { } guias || guias.Count > MaximoGrupos ||
                guias.Any(entrada => !EsIdValido(entrada.Key) || !EsProgresoValido(entrada.Value)))
            {
                return;
            }

            _guias = new Dictionary<string, EstadoProgresoGuia>(guias, StringComparer.Ordinal);
            _sugerencias = datos.Sugerencias;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException)
        {
            // Las guías pueden volver a utilizarse aunque el archivo local no sea recuperable.
        }
    }

    internal EstadoProgresoGuia Obtener(string grupoId)
    {
        if (!EsIdValido(grupoId) || !_guias.TryGetValue(grupoId, out var estado))
        {
            return SinProgreso;
        }

        return estado with { Visitados = Array.AsReadOnly(estado.Visitados.ToArray()) };
    }

    internal void Visitar(string grupoId, int paso, bool finalizado = false)
    {
        if (_archivo is null || !EsIdValido(grupoId) || paso is < 0 or >= MaximoPasos)
        {
            return;
        }

        var previo = Obtener(grupoId);
        if (!_guias.ContainsKey(grupoId) && _guias.Count >= MaximoGrupos)
        {
            return;
        }

        var visitados = previo.Visitados.Append(paso).Distinct().Order().ToArray();
        _guias[grupoId] = new EstadoProgresoGuia(visitados, paso, previo.Finalizado || finalizado);
        Guardar();
    }

    internal void Reiniciar(string grupoId)
    {
        if (_archivo is not null && EsIdValido(grupoId) && _guias.Remove(grupoId))
        {
            Guardar();
        }
    }

    private void Guardar()
    {
        if (_archivo is not { } archivo)
        {
            return;
        }

        try
        {
            var datos = new PreferenciasGuias(_sugerencias, _guias);
            // El tamaño máximo también se aplica al archivo que producimos, no solo al que leemos.
            if (JsonSerializer.SerializeToUtf8Bytes(datos, OpcionesJson).Length <= MaximoBytes)
            {
                ArchivoPreferencias.Guardar(archivo, datos, OpcionesJson);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // El progreso queda disponible durante la sesión aunque no se pueda escribir en disco.
        }
    }

    private static bool EsIdValido(string? id) => id is { Length: > 0 and <= MaximoLongitudId }
        && id.All(caracter => char.IsAsciiLetterOrDigit(caracter) || caracter is '-' or '_');

    private static bool EsProgresoValido(EstadoProgresoGuia? estado)
    {
        return estado?.Visitados is { Count: > 0 and <= MaximoPasos } visitados
            && visitados.All(paso => paso is >= 0 and < MaximoPasos)
            && visitados.Distinct().Count() == visitados.Count
            && visitados.Contains(estado.UltimoPaso);
    }

    private sealed record PreferenciasGuias(bool Sugerencias, Dictionary<string, EstadoProgresoGuia> Guias);
}
