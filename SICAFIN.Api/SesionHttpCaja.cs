using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.WebUtilities;
using SICAFIN.Application.Caja.Remota;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Seguridad.Dtos;

namespace SICAFIN.Api;

internal sealed class RegistroSesionesCaja(TimeProvider reloj)
{
    private readonly ConcurrentDictionary<string, SesionRegistrada> _sesiones = new(StringComparer.Ordinal);

    public SesionPuesto? Crear(SesionDto identidad)
    {
        foreach (var (clave, sesion) in _sesiones)
            if (!sesion.Vigente) _sesiones.TryRemove(clave, out _);

        if (_sesiones.Count >= 1_000) return null;
        var token = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32));
        _sesiones[Huella(token)] = new SesionRegistrada(identidad, reloj);
        return new SesionPuesto(token, identidad.Codigo, identidad.Nombres);
    }

    public SesionRegistrada? Buscar(string token) =>
        token.Length == 43 && _sesiones.TryGetValue(Huella(token), out var sesion) && sesion.Vigente ? sesion : null;

    private static string Huella(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}

internal sealed class SesionRegistrada(SesionDto identidad, TimeProvider reloj)
{
    private readonly object _sincronizacion = new();
    private readonly DateTimeOffset _caducidad = reloj.GetUtcNow().AddHours(8);
    private bool _revocada;
    public SesionDto Identidad { get; } = identidad;

    public bool Vigente
    {
        get
        {
            lock (_sincronizacion) return !_revocada && reloj.GetUtcNow() < _caducidad;
        }
    }

    public void Revocar()
    {
        lock (_sincronizacion) _revocada = true;
    }

    public bool Confirmar(Action confirmar)
    {
        lock (_sincronizacion)
        {
            if (_revocada || reloj.GetUtcNow() >= _caducidad) return false;
            confirmar();
            return true;
        }
    }
}

internal sealed class SesionHttpCaja(RegistroSesionesCaja registro, IConsultaSesionPersistida persistida)
    : IUsuarioActual, IValidacionSesionActual
{
    private SesionRegistrada? _sesion;
    public Guid UsuarioId => _sesion?.Identidad.UsuarioId ?? Guid.Empty;
    public long Version => 1;
    public bool Autenticado => _sesion?.Vigente == true;
    public string Codigo => _sesion?.Identidad.Codigo ?? string.Empty;
    public bool Tiene(string permiso) => _sesion?.Identidad.Permisos.Contains(permiso, StringComparer.Ordinal) == true;

    public async Task<bool> VincularAsync(string token, CancellationToken ct)
    {
        _sesion = registro.Buscar(token);
        return await SigueVigenteAsync(Version, ct);
    }

    public async Task<bool> SigueVigenteAsync(long version, CancellationToken ct)
    {
        if (version != Version || _sesion is not { Vigente: true } actual) return false;
        if (!await persistida.CoincideAsync(actual.Identidad, ct)) actual.Revocar();
        return actual.Vigente;
    }

    public AutorizacionDeEscritura? CapturarEscritura(long version)
        => version == Version && _sesion is { Vigente: true } actual
            ? new(actual.Identidad, () => actual.Vigente, actual.Confirmar, actual.Revocar)
            : null;

    public void Cerrar() => _sesion?.Revocar();
}
