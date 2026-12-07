using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

/// <summary>
/// Sello criptográfico diario o por rango de la bitácora de auditoría y su comprobante archivado
/// (<c>aud_sello_bitacora</c>; SCRUM-61, SEPS-2025-0174 Art. 53).
/// </summary>
public sealed class SelloBitacora
{
    /// <summary>Longitud exacta en caracteres hexadecimales minúsculos de la huella SHA-256.</summary>
    public const int LongitudHuellaSha256 = 64;

    private SelloBitacora(
        Guid selloId,
        DateOnly fecha,
        long eventoDesde,
        long? eventoHasta,
        string hashRaiz,
        Guid? archivoId)
    {
        SelloId = selloId;
        Fecha = fecha;
        EventoDesde = eventoDesde;
        EventoHasta = eventoHasta;
        HashRaiz = hashRaiz;
        ArchivoId = archivoId;
    }

    /// <summary>Identificador único del sello (<c>aud_sello_bitacora.sello_id</c>).</summary>
    public Guid SelloId { get; }

    /// <summary>Fecha operativa o de corte del sello (<c>aud_sello_bitacora.fecha</c>).</summary>
    public DateOnly Fecha { get; }

    /// <summary>Primer identificador de evento incluido en el sello.</summary>
    public long EventoDesde { get; }

    /// <summary>Último identificador de evento incluido en el sello, si se cerró el rango.</summary>
    public long? EventoHasta { get; }

    /// <summary>Huella raíz SHA-256 calculada sobre la cadena de eventos sellados.</summary>
    public string HashRaiz { get; }

    /// <summary>Identificador del comprobante emitido en <c>cmp_archivo_digital</c>, si ya se archivó.</summary>
    public Guid? ArchivoId { get; private set; }

    /// <summary>Crea un sello validando identificador, fecha, rango y formato SHA-256 de la huella raíz.</summary>
    public static Resultado<SelloBitacora> Crear(
        Guid selloId,
        DateOnly fecha,
        long eventoDesde,
        long? eventoHasta,
        string hashRaiz)
    {
        if (selloId == Guid.Empty)
        {
            return Error.Funcional("E-AUD-SELLO-ID", "El identificador del sello es obligatorio.");
        }

        if (fecha == default)
        {
            return Error.Funcional("E-AUD-SELLO-FECHA", "La fecha del sello de bitácora es obligatoria.");
        }

        if (eventoDesde <= 0 || (eventoHasta.HasValue && eventoHasta.Value < eventoDesde))
        {
            return Error.Funcional(
                "E-AUD-SELLO-RANGO",
                "El rango de eventos del sello debe ser positivo y terminar en un evento mayor o igual al inicial.");
        }

        var huellaLimpia = hashRaiz?.Trim() ?? string.Empty;
        if (!EsHuellaSha256Valida(huellaLimpia))
        {
            return Error.Funcional(
                "E-AUD-SELLO-HASH",
                "La huella raíz del sello debe tener exactamente 64 caracteres hexadecimales minúsculos (SHA-256).");
        }

        return new SelloBitacora(selloId, fecha, eventoDesde, eventoHasta, huellaLimpia, archivoId: null);
    }

    /// <summary>
    /// Verifica la secuencia ordenada de eventos sin sello previo, calcula su huella raíz SHA-256,
    /// sella cada evento mediante <see cref="EventoBitacora.Sellar"/> y construye el <see cref="SelloBitacora"/>.
    /// </summary>
    public static Resultado<SelloBitacora> SellarEventos(
        Guid selloId,
        DateOnly fecha,
        IReadOnlyList<EventoBitacora>? eventos)
    {
        if (selloId == Guid.Empty)
        {
            return Error.Funcional("E-AUD-SELLO-ID", "El identificador del sello es obligatorio.");
        }

        if (fecha == default)
        {
            return Error.Funcional("E-AUD-SELLO-FECHA", "La fecha del sello de bitácora es obligatoria.");
        }

        if (eventos is null || eventos.Count == 0)
        {
            return Error.Funcional(
                "E-AUD-SIN-EVENTOS",
                "No existen eventos en la bitácora para sellar en el periodo o rango indicado.");
        }

        var validacionCadena = ValidarCadenaYDisponibilidad(eventos);
        if (validacionCadena.EsFallo)
        {
            return validacionCadena.Error;
        }

        var hashRaiz = CalcularHashRaiz(fecha, eventos);
        var creacion = Crear(selloId, fecha, eventos[0].EventoId, eventos[^1].EventoId, hashRaiz);
        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        foreach (var evento in eventos)
        {
            var sellado = evento.Sellar(selloId);
            if (sellado.EsFallo)
            {
                return sellado.Error;
            }
        }

        return creacion;
    }

    /// <summary>Reconstruye un sello persistido en <c>aud_sello_bitacora</c>.</summary>
    public static SelloBitacora Reconstruir(
        Guid selloId,
        DateOnly fecha,
        long eventoDesde,
        long? eventoHasta,
        string hashRaiz,
        Guid? archivoId) =>
        new(selloId, fecha, eventoDesde, eventoHasta, hashRaiz, archivoId);

    /// <summary>Asocia una única vez el comprobante archivado del sello (<c>E-AUD-007</c>).</summary>
    public Resultado AdjuntarComprobante(ArchivoDigital? comprobante)
    {
        if (comprobante is null)
        {
            return Error.Funcional(
                "E-AUD-COMPROBANTE-REQUERIDO",
                "El comprobante digital del sello es obligatorio.");
        }

        if (ArchivoId is not null)
        {
            return Error.Funcional(
                CodigosError.Aud007,
                "La evidencia archivada del sello no se puede reemplazar. Consulte el documento registrado.");
        }

        ArchivoId = comprobante.ArchivoId;
        return Resultado.Exito();
    }

    /// <summary>
    /// Verifica de forma determinista si la secuencia de eventos corresponde al rango sellado y
    /// reproduce la <see cref="HashRaiz"/> almacenada (<c>SCRUM-118 / CU-D14.4</c>).
    /// </summary>
    public bool VerificarIntegridad(IReadOnlyList<EventoBitacora>? eventos)
    {
        if (eventos is null || eventos.Count == 0)
        {
            return false;
        }

        var hastaEsperado = EventoHasta ?? EventoDesde;
        if (eventos[0].EventoId != EventoDesde || eventos[^1].EventoId != hastaEsperado)
        {
            return false;
        }

        for (var i = 0; i < eventos.Count; i++)
        {
            var actual = eventos[i];
            if (actual.EventoId <= 0 || !EsHuellaSha256Valida(actual.HashActual))
            {
                return false;
            }

            if (actual.SelloId != SelloId)
            {
                return false;
            }

            if (actual.EventoId == 1 && actual.HashAnterior is not null)
            {
                return false;
            }

            if (i > 0)
            {
                var previo = eventos[i - 1];
                if (actual.EventoId != previo.EventoId + 1
                    || !string.Equals(actual.HashAnterior, previo.HashActual, StringComparison.Ordinal))
                {
                    return false;
                }
            }
        }

        var hashCalculado = CalcularHashRaiz(Fecha, eventos);
        return string.Equals(hashCalculado, HashRaiz, StringComparison.Ordinal);
    }

    /// <summary>Calcula deterministamente la huella raíz SHA-256 de un conjunto ordenado de eventos.</summary>
    public static string CalcularHashRaiz(DateOnly fecha, IReadOnlyList<EventoBitacora> eventos)
    {
        ArgumentNullException.ThrowIfNull(eventos);
        if (eventos.Count == 0)
        {
            throw new ArgumentException("Se requiere al menos un evento para calcular la huella raíz.", nameof(eventos));
        }

        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var encabezado = string.Create(
            CultureInfo.InvariantCulture,
            $"{fecha:yyyy-MM-dd}|{eventos[0].EventoId}|{eventos[^1].EventoId}");
        sha.AppendData(Encoding.UTF8.GetBytes(encabezado));

        foreach (var evento in eventos)
        {
            var nodo = string.Create(
                CultureInfo.InvariantCulture,
                $"|{evento.EventoId}|{evento.HashActual}");
            sha.AppendData(Encoding.UTF8.GetBytes(nodo));
        }

        return Convert.ToHexStringLower(sha.GetHashAndReset());
    }

    private static Resultado ValidarCadenaYDisponibilidad(IReadOnlyList<EventoBitacora> eventos)
    {
        for (var i = 0; i < eventos.Count; i++)
        {
            var actual = eventos[i];
            if (actual.EventoId <= 0 || !EsHuellaSha256Valida(actual.HashActual))
            {
                return Error.Funcional(
                    CodigosError.Aud008,
                    "La verificación de la bitácora encontró una inconsistencia. Informe al administrador.");
            }

            if (actual.EventoId == 1 && actual.HashAnterior is not null)
            {
                return Error.Funcional(
                    CodigosError.Aud008,
                    "La verificación de la bitácora encontró una inconsistencia. Informe al administrador.");
            }

            if (i > 0)
            {
                var previo = eventos[i - 1];
                if (actual.EventoId != previo.EventoId + 1
                    || !string.Equals(actual.HashAnterior, previo.HashActual, StringComparison.Ordinal))
                {
                    return Error.Funcional(
                        CodigosError.Aud008,
                        "La verificación de la bitácora encontró una inconsistencia. Informe al administrador.");
                }
            }

            if (actual.SelloId is not null)
            {
                return Error.Funcional(CodigosError.Aud009, "El evento ya está sellado. Consulte el sello registrado.");
            }
        }

        return Resultado.Exito();
    }

    private static bool EsHuellaSha256Valida(string? huella)
    {
        if (string.IsNullOrEmpty(huella) || huella.Length != LongitudHuellaSha256)
        {
            return false;
        }

        foreach (var c in huella)
        {
            var esHexMinuscula = (c >= '0' && c <= '9') || (c >= 'a' && c <= 'f');
            if (!esHexMinuscula)
            {
                return false;
            }
        }

        return true;
    }
}
