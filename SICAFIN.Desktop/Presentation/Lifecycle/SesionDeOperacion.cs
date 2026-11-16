using System;
using System.Threading;
using SICAFIN.Application.Seguridad.Dtos;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.Presentation.Lifecycle;

/// <summary>
/// Identidad y vida con las que comenzó una acción de pantalla. Volver a iniciar
/// sesión con el mismo usuario no habilita una respuesta o confirmación anterior.
/// </summary>
public sealed class SesionDeOperacion
{
    private readonly SesionActual _sesion;
    private readonly SesionDto? _original;
    private readonly CancellationToken _vida;
    private readonly long _version;

    public SesionDeOperacion(SesionActual sesion, CancellationToken vida)
    {
        ArgumentNullException.ThrowIfNull(sesion);
        _sesion = sesion;
        _original = sesion.Sesion;
        _vida = vida;
        _version = sesion.Version;
    }

    public string UsuarioId => _original?.Codigo ?? string.Empty;

    public bool SigueAutenticada() => _original is not null
        && _version == _sesion.Version
        && ReferenceEquals(_sesion.Sesion, _original)
        && !_vida.IsCancellationRequested;

    public bool SigueVigente(string permiso) => SigueAutenticada() && _sesion.Tiene(permiso);
}
