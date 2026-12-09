using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;
using SICAFIN.Aplicacion.Puertos;

namespace SICAFIN.Infraestructura.Datos.Seguridad;

/// <summary>
/// Derivación y verificación de contraseñas con Argon2id en formato PHC estándar
/// (<c>$argon2id$v=19$m=...,t=...,p=...$sal$hash</c>; SCRUM-31, OWASP ASVS 5.0 V6, ADR-033).
/// </summary>
public sealed class DerivadorClaves : IDerivadorClaves
{
    private const int MemoriaKib = 65536;
    private const int MemoriaMinimaKib = 19_456;
    private const int MemoriaMaximaKib = 262_144;
    private const int Iteraciones = 3;
    private const int Paralelismo = 4;
    private const int TamanoSalBytes = 16;
    private const int TamanoHashBytes = 32;
    private static readonly int MaxConcurrenciaKdf = Math.Clamp(Environment.ProcessorCount, 2, 4);
    private static readonly SemaphoreSlim ConcurrenciaKdf = new(MaxConcurrenciaKdf, MaxConcurrenciaKdf);

    /// <inheritdoc />
    public string Derivar(string contrasenia)
    {
        ArgumentException.ThrowIfNullOrEmpty(contrasenia);

        var sal = RandomNumberGenerator.GetBytes(TamanoSalBytes);
        var resumen = CalcularArgon2Id(contrasenia, sal, MemoriaKib, Iteraciones, Paralelismo, TamanoHashBytes);

        var salB64 = CodificarBase64SinRelleno(sal);
        var resumenB64 = CodificarBase64SinRelleno(resumen);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"$argon2id$v=19$m={MemoriaKib},t={Iteraciones},p={Paralelismo}${salB64}${resumenB64}");
    }

    /// <inheritdoc />
    public bool Verificar(string contrasenia, string hashPhc)
    {
        if (string.IsNullOrEmpty(contrasenia) || string.IsNullOrWhiteSpace(hashPhc))
        {
            return false;
        }

        if (!IntentarParsearPhc(hashPhc, out var memoria, out var iteraciones, out var paralelismo, out var sal, out var esperado))
        {
            return false;
        }

        var calculado = CalcularArgon2Id(contrasenia, sal, memoria, iteraciones, paralelismo, esperado.Length);
        return CryptographicOperations.FixedTimeEquals(calculado, esperado);
    }

    private static byte[] CalcularArgon2Id(
        string contrasenia,
        byte[] sal,
        int memoriaKib,
        int iteraciones,
        int paralelismo,
        int longitudSalida)
    {
        var secreto = Encoding.UTF8.GetBytes(contrasenia);
        ConcurrenciaKdf.Wait();
        try
        {
            using var argon2 = new Argon2id(secreto)
            {
                Salt = sal,
                MemorySize = memoriaKib,
                Iterations = iteraciones,
                DegreeOfParallelism = paralelismo,
            };
            return argon2.GetBytes(longitudSalida);
        }
        finally
        {
            ConcurrenciaKdf.Release();
            CryptographicOperations.ZeroMemory(secreto);
        }
    }

    private static bool IntentarParsearPhc(
        string hashPhc,
        out int memoriaKib,
        out int iteraciones,
        out int paralelismo,
        out byte[] sal,
        out byte[] esperado)
    {
        memoriaKib = 0;
        iteraciones = 0;
        paralelismo = 0;
        sal = [];
        esperado = [];

        var segmentos = hashPhc.Split('$');
        if (segmentos.Length != 6
            || segmentos[0].Length != 0
            || !string.Equals(segmentos[1], "argon2id", StringComparison.Ordinal)
            || !string.Equals(segmentos[2], "v=19", StringComparison.Ordinal))
        {
            return false;
        }

        var parametros = segmentos[3].Split(',');
        if (parametros.Length != 3
            || !parametros[0].StartsWith("m=", StringComparison.Ordinal)
            || !parametros[1].StartsWith("t=", StringComparison.Ordinal)
            || !parametros[2].StartsWith("p=", StringComparison.Ordinal)
            || !int.TryParse(parametros[0].AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out memoriaKib)
            || !int.TryParse(parametros[1].AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out iteraciones)
            || !int.TryParse(parametros[2].AsSpan(2), NumberStyles.None, CultureInfo.InvariantCulture, out paralelismo))
        {
            return false;
        }

        if (memoriaKib is < MemoriaMinimaKib or > MemoriaMaximaKib
            || iteraciones is < 1 or > 64
            || paralelismo is < 1 or > 64)
        {
            return false;
        }

        if (!IntentarDecodificarBase64SinRelleno(segmentos[4], out sal)
            || !IntentarDecodificarBase64SinRelleno(segmentos[5], out esperado))
        {
            return false;
        }

        return sal.Length >= 8 && esperado.Length is >= 16 and <= 128;
    }

    private static string CodificarBase64SinRelleno(ReadOnlySpan<byte> bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=');

    private static bool IntentarDecodificarBase64SinRelleno(string texto, out byte[] bytes)
    {
        bytes = [];
        if (string.IsNullOrWhiteSpace(texto))
        {
            return false;
        }

        var resto = texto.Length % 4;
        if (resto == 1)
        {
            return false;
        }

        var conRelleno = resto == 0 ? texto : texto + new string('=', 4 - resto);
        try
        {
            bytes = Convert.FromBase64String(conRelleno);
            return true;
        }
        catch (FormatException)
        {
            return false;
        }
    }
}
