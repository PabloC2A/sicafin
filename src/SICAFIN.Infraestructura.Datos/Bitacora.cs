using System.Data.Common;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Bitacora;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ProteccionDatos;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos;

/// <summary>
/// Implementación del puerto <see cref="IBitacora"/> para consulta sensible, sellado diario y
/// verificación continua de la cadena SHA-256 en <c>aud_bitacora_auditoria</c> (<c>U-01 CA-3</c>, <c>SCRUM-61</c>).
/// </summary>
public sealed class Bitacora : IBitacora
{
    private const string PoliticaBitacoraDigitalId = "01920000-0000-7000-8000-0000000000b1";

    private const string SqlUltimoHash = """
        SELECT hash_actual
        FROM aud_bitacora_auditoria
        ORDER BY evento_id DESC
        LIMIT 1;
        """;

    private const string SqlInsertarConsultaSensible = """
        INSERT INTO aud_bitacora_auditoria (
            sesion_usuario_id,
            politica_retencion_id,
            fecha_hora_utc,
            tabla,
            registro_id,
            accion,
            valor_anterior,
            valor_nuevo,
            motivo,
            hash_anterior,
            hash_actual
        ) VALUES (
            ctx_sesion(),
            @politicaRetencionId,
            @fechaHoraUtc,
            'aud_log_acceso_dato',
            @registroId,
            'CONSULTA_SENSIBLE',
            NULL,
            @valorNuevo,
            @motivo,
            @hashAnterior,
            @hashActual
        );
        """;

    private readonly IUnidadDeTrabajo _unidadDeTrabajo;
    private readonly IEventoBitacoraRepositorio _eventos;
    private readonly ISelloBitacoraRepositorio _sellos;
    private readonly ITraductorErrores _traductorErrores;
    private readonly TimeProvider _reloj;

    /// <summary>Inicializa el servicio de bitácora.</summary>
    public Bitacora(
        IUnidadDeTrabajo unidadDeTrabajo,
        IEventoBitacoraRepositorio eventos,
        ISelloBitacoraRepositorio sellos,
        ITraductorErrores traductorErrores,
        TimeProvider reloj)
    {
        ArgumentNullException.ThrowIfNull(unidadDeTrabajo);
        ArgumentNullException.ThrowIfNull(eventos);
        ArgumentNullException.ThrowIfNull(sellos);
        ArgumentNullException.ThrowIfNull(traductorErrores);
        ArgumentNullException.ThrowIfNull(reloj);

        ManejadoresDeTipo.Registrar();
        _unidadDeTrabajo = unidadDeTrabajo;
        _eventos = eventos;
        _sellos = sellos;
        _traductorErrores = traductorErrores;
        _reloj = reloj;
    }

    /// <inheritdoc />
    public async Task<Resultado> RegistrarConsultaSensible(
        Guid usuarioId,
        string dato,
        string finalidad,
        CancellationToken ct = default)
    {
        if (usuarioId == Guid.Empty)
        {
            return Error.Funcional("E-SEG-USUARIO-ID", "El identificador del usuario es obligatorio.");
        }

        var datoLimpio = dato?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(datoLimpio) || datoLimpio.Length > AccesoDatoPersonal.LongitudMaximaDato)
        {
            return Error.Funcional("E-AUD-ACCESO-DATO", "El dato consultado es obligatorio y no debe superar 200 caracteres.");
        }

        var finalidadLimpia = finalidad?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(finalidadLimpia) || finalidadLimpia.Length > AccesoDatoPersonal.LongitudMaximaFinalidad)
        {
            return Error.Funcional("E-AUD-ACCESO-FINALIDAD", "La finalidad de la consulta sensible es obligatoria y no debe superar 2000 caracteres.");
        }

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var ahoraUtc = _reloj.GetUtcNow().ToUniversalTime();
            var fechaHoraUtc = ahoraUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture);
            var registroId = usuarioId.ToString("D");
            var valorNuevo = JsonSerializer.Serialize(new
            {
                usuario_id = registroId,
                dato = datoLimpio,
                finalidad = finalidadLimpia,
            });

            var hashAnterior = await tx.Conexion.QuerySingleOrDefaultAsync<string?>(new CommandDefinition(
                SqlUltimoHash,
                transaction: tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

            var cadena = string.Concat(
                hashAnterior ?? string.Empty,
                "|",
                fechaHoraUtc,
                "|aud_log_acceso_dato|",
                registroId,
                "|CONSULTA_SENSIBLE||",
                valorNuevo);
            var hashActual = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(cadena)));

            await tx.Conexion.ExecuteAsync(new CommandDefinition(
                SqlInsertarConsultaSensible,
                new
                {
                    politicaRetencionId = PoliticaBitacoraDigitalId,
                    fechaHoraUtc,
                    registroId,
                    valorNuevo,
                    motivo = finalidadLimpia,
                    hashAnterior,
                    hashActual,
                },
                tx.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);

            return await tx.Confirmar(ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            return _traductorErrores.Traducir(ex);
        }
    }

    /// <inheritdoc />
    public async Task<Resultado<string>> SellarDia(DateOnly dia, CancellationToken ct = default)
    {
        if (dia == default)
        {
            return Error.Funcional("E-AUD-SELLO-FECHA", "La fecha del sello de bitácora es obligatoria.");
        }

        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            if (!await _eventos.CadenaEstaIntegra(tx, ct).ConfigureAwait(false))
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(CodigosError.Aud008, "La verificación de la bitácora encontró una inconsistencia.");
            }

            var eventosDia = await _eventos.ListarPorFecha(tx, dia, ct).ConfigureAwait(false);
            if (eventosDia.Count == 0)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-AUD-SIN-EVENTOS", "No existen eventos en la bitácora para sellar en la fecha indicada.");
            }

            var selloRes = SelloBitacora.SellarEventos(Guid.CreateVersion7(), dia, eventosDia);
            if (selloRes.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return selloRes.Error;
            }

            var sello = selloRes.Valor;
            await _sellos.Insertar(tx, sello, ct).ConfigureAwait(false);
            await _eventos.AsignarSello(tx, sello.SelloId, eventosDia, ct).ConfigureAwait(false);

            var confirmado = await tx.Confirmar(ct).ConfigureAwait(false);
            return confirmado.EsExito ? sello.HashRaiz : confirmado.Error;
        }
        catch (DbException ex)
        {
            return _traductorErrores.Traducir(ex);
        }
    }

    /// <inheritdoc />
    public async Task<Resultado<bool>> VerificarCadena(CancellationToken ct = default)
    {
        try
        {
            await using var tx = await _unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var integra = await _eventos.CadenaEstaIntegra(tx, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);
            return integra;
        }
        catch (DbException ex)
        {
            return _traductorErrores.Traducir(ex);
        }
    }
}
