using System.Security.Cryptography;
using System.Text;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.TiposCompartidos;

namespace SICAFIN.Dominio.AuditoriaInterna;

/// <summary>
/// Proyección determinista de un evento de <c>aud_bitacora_auditoria</c> conservando el literal exacto de
/// <c>fecha_hora_utc</c> para recalcular la huella SHA-256 de la cadena (<c>SCRUM-118 / CU-D14.4</c>).
/// </summary>
public sealed record EventoBitacoraVerificable(
    long EventoId,
    string FechaHoraUtcTexto,
    string Tabla,
    string RegistroId,
    string Accion,
    string? ValorAnterior,
    string? ValorNuevo,
    string? HashAnterior,
    string HashActual,
    Guid? SelloId);

/// <summary>Detalle de una inconsistencia detectada al recalcular la cadena de bitácora.</summary>
public sealed record ResultadoEventoCadenaRota(
    long EventoId,
    string Motivo);

/// <summary>Resultado determinista del recálculo de la cadena SHA-256 de eventos de bitácora.</summary>
public sealed record ResultadoVerificacionCadenaBitacora(
    bool CadenaIntegra,
    long CantidadEventosVerificados,
    long? PrimerEventoId,
    long? UltimoEventoId,
    string? UltimoHashActual,
    IReadOnlyList<ResultadoEventoCadenaRota> Inconsistencias);

/// <summary>Resultado determinista de la verificación criptográfica de un sello de bitácora.</summary>
public sealed record ResultadoVerificacionSello(
    Guid SelloId,
    DateOnly Fecha,
    long EventoDesde,
    long EventoHasta,
    long CantidadEventos,
    string HashRaizEsperado,
    string? HashRaizCalculado,
    bool Integro,
    string? Motivo);

/// <summary>Resultado determinista de la verificación SHA-256 de un respaldo documental en disco.</summary>
public sealed record ResultadoVerificacionDocumento(
    Guid ArchivoId,
    string Nombre,
    string HuellaEsperada,
    string? HuellaCalculada,
    long TamanoEsperadoBytes,
    long? TamanoCalculadoBytes,
    bool ExisteEnDisco,
    bool Integro,
    string? Motivo);

/// <summary>Dictamen consolidado de integridad de bitácora, sellos y documentos (<c>SCRUM-118 / CU-D14.4</c>).</summary>
public sealed record DictamenIntegridadAuditoria(
    bool EsIntegro,
    bool CadenaBitacoraIntegra,
    bool VistaCadenaRotaVacia,
    bool SellosIntegros,
    bool DocumentosIntegros,
    ResultadoVerificacionCadenaBitacora Cadena,
    IReadOnlyList<long> EventosEnVistaCadenaRota,
    IReadOnlyList<ResultadoVerificacionSello> Sellos,
    IReadOnlyList<ResultadoVerificacionDocumento> Documentos);

/// <summary>
/// Servicio de dominio puro para la verificación criptográfica determinista de la cadena SHA-256 de
/// bitácora, sus sellos y las huellas SHA-256 de documentos digitales (<c>SCRUM-118</c>, SEPS-2025-0174 Art. 53).
/// </summary>
public static class VerificadorIntegridadAuditoria
{
    public const string MotivoEnlaceRoto = "ENLACE_ROTO";
    public const string MotivoHashInconsistente = "HASH_INCONSISTENTE";
    public const string MotivoFormatoInvalido = "FORMATO_INVALIDO";
    public const string MotivoSelloSinEventos = "SIN_EVENTOS";
    public const string MotivoSelloRangoIncompleto = "RANGO_INCOMPLETO";
    public const string MotivoSelloEventoSinSello = "EVENTO_SIN_SELLO";
    public const string MotivoSelloHashRaizInconsistente = "HASH_RAIZ_INCONSISTENTE";
    public const string MotivoArchivoNoEncontradoEnDisco = "ARCHIVO_NO_ENCONTRADO_EN_DISCO";
    public const string MotivoTamanoInconsistente = "TAMANO_INCONSISTENTE";
    public const string MotivoHuellaSha256Inconsistente = "HUELLA_SHA256_INCONSISTENTE";

    /// <summary>
    /// Recalcula la huella SHA-256 esperada de un evento siguiendo exactamente la fórmula de
    /// <c>trg_aud_bitacora_auditoria__cadena</c> y <c>v_aud_cadena_rota</c>.
    /// </summary>
    public static string CalcularHashEvento(EventoBitacoraVerificable evento)
    {
        ArgumentNullException.ThrowIfNull(evento);

        var carga = string.Concat(
            evento.HashAnterior ?? string.Empty,
            "|",
            evento.FechaHoraUtcTexto,
            "|",
            evento.Tabla,
            "|",
            evento.RegistroId,
            "|",
            evento.Accion,
            "|",
            evento.ValorAnterior ?? string.Empty,
            "|",
            evento.ValorNuevo ?? string.Empty);

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(carga)));
    }

    /// <summary>
    /// Recalcula de forma determinista el encadenamiento y el hash SHA-256 de cada evento en
    /// orden ascendente de <c>EventoId</c>.
    /// </summary>
    public static ResultadoVerificacionCadenaBitacora VerificarCadena(
        IReadOnlyList<EventoBitacoraVerificable> eventos,
        string? hashAnteriorInicial = null)
    {
        ArgumentNullException.ThrowIfNull(eventos);

        if (eventos.Count == 0)
        {
            return new ResultadoVerificacionCadenaBitacora(
                CadenaIntegra: true,
                CantidadEventosVerificados: 0,
                PrimerEventoId: null,
                UltimoEventoId: null,
                UltimoHashActual: hashAnteriorInicial,
                Inconsistencias: []);
        }

        var inconsistencias = new List<ResultadoEventoCadenaRota>();
        var hashEsperadoAnterior = hashAnteriorInicial;

        for (var i = 0; i < eventos.Count; i++)
        {
            var actual = eventos[i];
            if (actual.EventoId <= 0
                || !EsHuellaSha256Valida(actual.HashActual)
                || (actual.HashAnterior is not null && !EsHuellaSha256Valida(actual.HashAnterior)))
            {
                inconsistencias.Add(new ResultadoEventoCadenaRota(actual.EventoId, MotivoFormatoInvalido));
                hashEsperadoAnterior = actual.HashActual;
                continue;
            }

            if (i > 0 && actual.EventoId <= eventos[i - 1].EventoId)
            {
                inconsistencias.Add(new ResultadoEventoCadenaRota(actual.EventoId, MotivoEnlaceRoto));
                hashEsperadoAnterior = actual.HashActual;
                continue;
            }

            if (!string.Equals(actual.HashAnterior, hashEsperadoAnterior, StringComparison.Ordinal))
            {
                inconsistencias.Add(new ResultadoEventoCadenaRota(actual.EventoId, MotivoEnlaceRoto));
            }
            else
            {
                var hashCalculado = CalcularHashEvento(actual);
                if (!string.Equals(hashCalculado, actual.HashActual, StringComparison.Ordinal))
                {
                    inconsistencias.Add(new ResultadoEventoCadenaRota(actual.EventoId, MotivoHashInconsistente));
                }
            }

            hashEsperadoAnterior = actual.HashActual;
        }

        return new ResultadoVerificacionCadenaBitacora(
            CadenaIntegra: inconsistencias.Count == 0,
            CantidadEventosVerificados: eventos.Count,
            PrimerEventoId: eventos[0].EventoId,
            UltimoEventoId: eventos[^1].EventoId,
            UltimoHashActual: eventos[^1].HashActual,
            Inconsistencias: inconsistencias);
    }

    /// <summary>Verifica un sello registrado en <c>aud_sello_bitacora</c> contra sus eventos.</summary>
    public static ResultadoVerificacionSello VerificarSello(
        SelloBitacora sello,
        IReadOnlyList<EventoBitacora> eventos)
    {
        ArgumentNullException.ThrowIfNull(sello);
        ArgumentNullException.ThrowIfNull(eventos);

        var hasta = sello.EventoHasta ?? sello.EventoDesde;
        if (eventos.Count == 0)
        {
            return new ResultadoVerificacionSello(
                sello.SelloId,
                sello.Fecha,
                sello.EventoDesde,
                hasta,
                CantidadEventos: 0,
                sello.HashRaiz,
                HashRaizCalculado: null,
                Integro: false,
                MotivoSelloSinEventos);
        }

        var hashCalculado = SelloBitacora.CalcularHashRaiz(sello.Fecha, eventos);
        if (eventos[0].EventoId != sello.EventoDesde || eventos[^1].EventoId != hasta)
        {
            return new ResultadoVerificacionSello(
                sello.SelloId,
                sello.Fecha,
                sello.EventoDesde,
                hasta,
                eventos.Count,
                sello.HashRaiz,
                hashCalculado,
                Integro: false,
                MotivoSelloRangoIncompleto);
        }

        foreach (var evento in eventos)
        {
            if (evento.SelloId != sello.SelloId)
            {
                return new ResultadoVerificacionSello(
                    sello.SelloId,
                    sello.Fecha,
                    sello.EventoDesde,
                    hasta,
                    eventos.Count,
                    sello.HashRaiz,
                    hashCalculado,
                    Integro: false,
                    MotivoSelloEventoSinSello);
            }
        }

        var integro = sello.VerificarIntegridad(eventos);
        return new ResultadoVerificacionSello(
            sello.SelloId,
            sello.Fecha,
            sello.EventoDesde,
            hasta,
            eventos.Count,
            sello.HashRaiz,
            hashCalculado,
            integro,
            integro ? null : MotivoSelloHashRaizInconsistente);
    }

    /// <summary>Recalcula la huella SHA-256 de un respaldo binario en disco y la contrasta con <paramref name="archivo"/>.</summary>
    public static ResultadoVerificacionDocumento VerificarDocumento(
        ArchivoDigital archivo,
        ReadOnlySpan<byte> contenidoDisco,
        bool existeEnDisco)
    {
        ArgumentNullException.ThrowIfNull(archivo);

        if (!existeEnDisco)
        {
            return new ResultadoVerificacionDocumento(
                archivo.ArchivoId,
                archivo.Nombre,
                archivo.Huella,
                HuellaCalculada: null,
                archivo.TamanoBytes,
                TamanoCalculadoBytes: null,
                ExisteEnDisco: false,
                Integro: false,
                MotivoArchivoNoEncontradoEnDisco);
        }

        var huellaCalculada = Convert.ToHexStringLower(SHA256.HashData(contenidoDisco));
        var tamanoCalculado = (long)contenidoDisco.Length;
        var integro = archivo.VerificarIntegridad(contenidoDisco);
        string? motivo = null;
        if (!integro)
        {
            motivo = tamanoCalculado != archivo.TamanoBytes
                ? MotivoTamanoInconsistente
                : MotivoHuellaSha256Inconsistente;
        }

        return new ResultadoVerificacionDocumento(
            archivo.ArchivoId,
            archivo.Nombre,
            archivo.Huella,
            huellaCalculada,
            archivo.TamanoBytes,
            tamanoCalculado,
            ExisteEnDisco: true,
            integro,
            motivo);
    }

    /// <summary>Consolida el dictamen integral de auditoría sobre bitácora, sellos y documentos.</summary>
    public static DictamenIntegridadAuditoria ConsolidarDictamen(
        ResultadoVerificacionCadenaBitacora cadena,
        IReadOnlyList<long> eventosEnVistaCadenaRota,
        IReadOnlyList<ResultadoVerificacionSello> sellos,
        IReadOnlyList<ResultadoVerificacionDocumento> documentos)
    {
        ArgumentNullException.ThrowIfNull(cadena);
        ArgumentNullException.ThrowIfNull(eventosEnVistaCadenaRota);
        ArgumentNullException.ThrowIfNull(sellos);
        ArgumentNullException.ThrowIfNull(documentos);

        var vistaVacia = eventosEnVistaCadenaRota.Count == 0;
        var sellosIntegros = sellos.All(static s => s.Integro);
        var documentosIntegros = documentos.All(static d => d.Integro);
        var esIntegro = cadena.CadenaIntegra && vistaVacia && sellosIntegros && documentosIntegros;

        return new DictamenIntegridadAuditoria(
            esIntegro,
            cadena.CadenaIntegra,
            vistaVacia,
            sellosIntegros,
            documentosIntegros,
            cadena,
            eventosEnVistaCadenaRota,
            sellos,
            documentos);
    }

    private static bool EsHuellaSha256Valida(string? huella)
    {
        if (string.IsNullOrEmpty(huella) || huella.Length != ArchivoDigital.LongitudHuellaSha256)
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
