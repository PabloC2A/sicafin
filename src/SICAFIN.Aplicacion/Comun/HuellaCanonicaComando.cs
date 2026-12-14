using System.Collections;
using System.Collections.Concurrent;
using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace SICAFIN.Aplicacion.Comun;

/// <summary>
/// Marca una propiedad estrictamente técnica (no económica, como <c>ComandoId</c>) para excluirla
/// de la huella canónica de idempotencia calculada por <see cref="HuellaCanonicaComando"/>.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class ExcluirDeHuellaIdempotenciaAttribute : Attribute;

/// <summary>
/// Generador determinista y canónico de huellas SHA-256 para comandos de aplicación.
/// Garantiza que toda propiedad económica o de autorización de un comando (incluyendo colecciones
/// de fuentes de pago, documentos binarios y referencias externas) forme parte de su identidad
/// de idempotencia, evitando omisiones manuales al evolucionar contratos.
/// </summary>
public static class HuellaCanonicaComando
{
    private static readonly ConcurrentDictionary<Type, PropertyInfo[]> PropiedadesCache = new();
    private static readonly JsonWriterOptions OpcionesEscritor = new() { Indented = false };

    /// <summary>Calcula la huella SHA-256 hexadecimal en minúsculas de un comando.</summary>
    public static string Calcular<TComando>(TComando comando) where TComando : notnull
    {
        ArgumentNullException.ThrowIfNull(comando);

        using var buffer = new MemoryStream();
        using (var escritor = new Utf8JsonWriter(buffer, OpcionesEscritor))
        {
            EscribirValor(escritor, comando, esRaizComando: true);
        }

        return Convert.ToHexStringLower(SHA256.HashData(buffer.GetBuffer().AsSpan(0, (int)buffer.Length)));
    }

    private static void EscribirValor(Utf8JsonWriter escritor, object? valor, bool esRaizComando)
    {
        if (valor is null)
        {
            escritor.WriteNullValue();
            return;
        }

        switch (valor)
        {
            case string texto:
                var limpio = texto.Trim();
                if (limpio.Length == 0)
                {
                    escritor.WriteNullValue();
                }
                else
                {
                    escritor.WriteStringValue(limpio);
                }
                return;

            case bool b:
                escritor.WriteBooleanValue(b);
                return;

            case byte n:
                escritor.WriteNumberValue(n);
                return;

            case short n:
                escritor.WriteNumberValue(n);
                return;

            case int n:
                escritor.WriteNumberValue(n);
                return;

            case long n:
                escritor.WriteNumberValue(n);
                return;

            case decimal d:
                escritor.WriteStringValue(d.ToString("G29", CultureInfo.InvariantCulture));
                return;

            case Guid g:
                escritor.WriteStringValue(g.ToString("D"));
                return;

            case DateOnly fecha:
                escritor.WriteStringValue(fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
                return;

            case DateTimeOffset dto:
                escritor.WriteStringValue(dto.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
                return;

            case DateTime dt:
                escritor.WriteStringValue(dt.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture));
                return;

            case Enum e:
                escritor.WriteStringValue(e.ToString());
                return;

            case byte[] bytes:
                escritor.WriteStringValue(Convert.ToHexStringLower(SHA256.HashData(bytes)));
                return;

            case ReadOnlyMemory<byte> memoria:
                escritor.WriteStringValue(Convert.ToHexStringLower(SHA256.HashData(memoria.Span)));
                return;

            case Memory<byte> memoriaMutable:
                escritor.WriteStringValue(Convert.ToHexStringLower(SHA256.HashData(memoriaMutable.Span)));
                return;

            case IEnumerable secuencia:
                escritor.WriteStartArray();
                foreach (var elemento in secuencia)
                {
                    EscribirValor(escritor, elemento, esRaizComando: false);
                }
                escritor.WriteEndArray();
                return;
        }

        var tipo = valor.GetType();
        var propiedades = PropiedadesCache.GetOrAdd(tipo, static t =>
            [.. t.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(static p => p.CanRead && p.GetIndexParameters().Length == 0)
                .OrderBy(static p => p.Name, StringComparer.Ordinal)]);

        escritor.WriteStartObject();
        foreach (var prop in propiedades)
        {
            if (prop.IsDefined(typeof(ExcluirDeHuellaIdempotenciaAttribute), inherit: true))
            {
                continue;
            }

            // En el objeto raíz del comando, ComandoId es la clave de idempotencia y no forma parte del payload.
            if (esRaizComando && string.Equals(prop.Name, "ComandoId", StringComparison.Ordinal))
            {
                continue;
            }

            escritor.WritePropertyName(prop.Name);
            EscribirValor(escritor, prop.GetValue(valor), esRaizComando: false);
        }
        escritor.WriteEndObject();
    }
}
