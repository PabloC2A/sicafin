using System.Globalization;
using System.Security.Cryptography;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.TiposCompartidos;
using SICAFIN.Dominio.AuditoriaInterna;
using SICAFIN.Dominio.Bitacora;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;
using SICAFIN.Dominio.GestionDocumental;


namespace SICAFIN.Aplicacion.D15;

/// <summary>
/// Comando para ejecutar el sellado diario o por rango de la bitácora de auditoría
/// (<c>CU-D15.7</c>, <c>SCRUM-61</c>).
/// </summary>
public sealed record SellarBitacoraComando(
    Guid ComandoId,
    DateOnly? Fecha = null,
    long? EventoDesde = null,
    long? EventoHasta = null,
    Guid? PoliticaRetencionId = null);

/// <summary>Proyección libre de dominio del sello generado y su comprobante archivado (<c>ADR-034</c>).</summary>
public sealed record SelloBitacoraDto(
    Guid SelloId,
    DateOnly Fecha,
    long EventoDesde,
    long EventoHasta,
    int CantidadEventos,
    string HashRaiz,
    Guid ComprobanteArchivoId,
    string ComprobanteNombre,
    string ComprobanteHuellaSha256,
    long ComprobanteTamanoBytes,
    DateTimeOffset EmitidoEnUtc,
    string HuellaSolicitud);

/// <summary>
/// Caso de uso <c>CU-D15.7 Sellar bitácora</c> (<c>SD-D15.7</c>, <c>SCRUM-61</c>):
/// verifica la cadena en <c>v_aud_cadena_rota</c>, sella eventos del día o rango sin permitir
/// resellado (<c>E-AUD-009</c>), emite y archiva el comprobante digital con la huella raíz para el
/// anclaje externo en acta (<c>P-02</c>, <c>DEC-78</c>) e idempotencia estricta.
/// </summary>
public sealed class ServicioSellarBitacora(
    EjecutorComandoIdempotente ejecutor,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    IEventoBitacoraRepositorio eventos,
    ISelloBitacoraRepositorio sellos,
    IArchivoDigitalRepositorio archivos,
    TimeProvider reloj,
    IAlmacenArchivoDigital? almacen = null)
{
    /// <summary>Código del permiso funcional asignado al caso de uso (<c>SCRUM-61</c>).</summary>
    public const string PermisoSellarBitacora = "d15.sellar_bitacora";

    /// <summary>Política digital de retención de bitácora sembrada (15 años, SEPS-2025-0174 Art. 53).</summary>
    public static readonly Guid PoliticaRetencionBitacoraDigitalId =
        Guid.Parse("01920000-0000-7000-8000-0000000000b1");

    private const int AniosRetencionComprobantePorDefecto = 15;
    private const string OperacionSellar = "D15.SellarBitacora";
    private const string TablaSello = "aud_sello_bitacora";

    private static readonly JsonSerializerOptions OpcionesComprobanteJson = new(JsonSerializerDefaults.Web)
    {
        WriteIndented = true,
    };

    /// <summary>Sella la bitácora para la fecha o rango indicado y devuelve el sello con su comprobante.</summary>
    public async Task<RespuestaAplicacion<SelloBitacoraDto>> SellarDia(
        SellarBitacoraComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!sesion.Autenticada
            || sesion.UsuarioId is not { } actorId || actorId == Guid.Empty
            || sesion.SesionId is not { } sesionId || sesionId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<SelloBitacoraDto>(
                "E-SEG-SESION",
                "Se requiere una sesión autenticada para sellar la bitácora.");
        }

        if (comando.ComandoId == Guid.Empty || comando.ComandoId.Version != 7)
        {
            return RespuestaAplicacion.Fallo<SelloBitacoraDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando debe ser un UUID versión 7.");
        }

        if (ValidarParametros(comando, out var fechaObjetivo, out var politicaId) is { EsFallo: true } errorEntrada)
        {
            return RespuestaAplicacion.Fallo<SelloBitacoraDto>(errorEntrada.Error.Codigo, errorEntrada.Error.Mensaje);
        }

        var huellaSolicitud = CalcularHuellaSolicitud(fechaObjetivo, comando.EventoDesde, comando.EventoHasta, politicaId);
        Guid? archivoEscritoEnEsteIntento = null;

        try
        {
            var respuesta = await ejecutor.EjecutarParaServicio(
                new EstrategiaSellar(
                    this,
                    comando.ComandoId,
                    actorId,
                    fechaObjetivo,
                    comando.EventoDesde,
                    comando.EventoHasta,
                    politicaId,
                    huellaSolicitud,
                    id => archivoEscritoEnEsteIntento = id),
                ct).ConfigureAwait(false);

            if (archivoEscritoEnEsteIntento is { } archivoId
                && (respuesta.EsFallo || respuesta.Datos?.ComprobanteArchivoId != archivoId))
            {
                await LimpiarArchivoHuerfanoAsync(archivoId).ConfigureAwait(false);
            }

            return respuesta;
        }
        catch
        {
            if (archivoEscritoEnEsteIntento is { } archivoId)
            {
                await LimpiarArchivoHuerfanoAsync(archivoId).ConfigureAwait(false);
            }

            throw;
        }
    }

    /// <summary>Consulta los sellos registrados en bitácora (<c>Auditor=P</c> o permiso <c>d15.sellar_bitacora</c>).</summary>
    public async Task<RespuestaAplicacion<IReadOnlyList<SelloBitacoraResumen>>> ConsultarSellos(
        DateOnly? fecha = null,
        CancellationToken ct = default)
    {
        if (!sesion.Autenticada
            || sesion.UsuarioId is not { } actorId || actorId == Guid.Empty
            || sesion.SesionId is not { } sesionId || sesionId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<IReadOnlyList<SelloBitacoraResumen>>(
                "E-SEG-SESION",
                "Se requiere una sesión autenticada para consultar los sellos de la bitácora.");
        }

        if (!sesion.EsSistema
            && !await sellos.UsuarioPuedeConsultar(actorId, PermisoSellarBitacora, ct).ConfigureAwait(false))
        {
            return RespuestaAplicacion.Fallo<IReadOnlyList<SelloBitacoraResumen>>(
                "E-SEG-PERMISO-DENEGADO",
                "Su usuario no tiene permiso para consultar los sellos de la bitácora.");
        }

        var resumenes = await sellos.ListarResumenes(fecha, ct).ConfigureAwait(false);
        return RespuestaAplicacion.Exito(resumenes);
    }

    private Resultado ValidarParametros(
        SellarBitacoraComando comando,
        out DateOnly fechaObjetivo,
        out Guid politicaId)
    {
        fechaObjetivo = comando.Fecha ?? RelojNegocio.FechaActual(reloj);
        politicaId = comando.PoliticaRetencionId ?? PoliticaRetencionBitacoraDigitalId;

        if (fechaObjetivo == default)
        {
            return Error.Funcional("E-AUD-SELLO-FECHA", "La fecha del sello de bitácora es obligatoria.");
        }

        if (comando.EventoDesde.HasValue != comando.EventoHasta.HasValue)
        {
            return Error.Funcional(
                "E-AUD-SELLO-RANGO",
                "Para sellar por rango debe indicar tanto el evento inicial como el evento final.");
        }

        if (comando.EventoDesde is { } desde && comando.EventoHasta is { } hasta && (desde <= 0 || hasta < desde))
        {
            return Error.Funcional(
                "E-AUD-SELLO-RANGO",
                "El rango de eventos del sello debe ser positivo y terminar en un evento mayor o igual al inicial.");
        }

        if (politicaId == Guid.Empty)
        {
            return Error.Funcional(
                "E-CMP-POLITICA-RETENCION",
                "La política de retención documental es obligatoria.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado> AutorizarAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        if (sesion.EsSistema)
        {
            return Resultado.Exito();
        }

        var actor = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (actor.Roles.Contains(Rol.NombreAuditor, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "El rol Auditor tiene acceso de solo lectura evaluadora y no puede ejecutar el sellado de bitácora.");
        }

        if (!actor.Permisos.Contains(PermisoSellarBitacora, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Su usuario no tiene el permiso d15.sellar_bitacora para sellar la bitácora.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<SelloBitacoraDto>>> EjecutarSelladoAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        DateOnly fechaObjetivo,
        long? eventoDesde,
        long? eventoHasta,
        Guid politicaId,
        string huellaSolicitud,
        Action<Guid> registrarArchivoEscrito,
        CancellationToken ct)
    {
        if (!await eventos.CadenaEstaIntegra(tx, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                CodigosError.Aud008,
                "La verificación de la bitácora encontró una inconsistencia. Informe al administrador.");
        }

        IReadOnlyList<EventoBitacora> eventosPeriodo;
        if (eventoDesde is { } desde && eventoHasta is { } hasta)
        {
            eventosPeriodo = await eventos.ListarPorRango(tx, desde, hasta, ct).ConfigureAwait(false);
            if (eventosPeriodo.Count == 0)
            {
                return Error.Funcional(
                    "E-AUD-SIN-EVENTOS",
                    "No existen eventos en la bitácora para sellar en el rango indicado.");
            }

            if (eventosPeriodo[0].EventoId != desde || eventosPeriodo[^1].EventoId != hasta)
            {
                return Error.Funcional(
                    "E-AUD-SELLO-RANGO",
                    "El rango solicitado no coincide con eventos existentes en la bitácora.");
            }
        }
        else
        {
            eventosPeriodo = await eventos.ListarPorFecha(tx, fechaObjetivo, ct).ConfigureAwait(false);
            if (eventosPeriodo.Count == 0)
            {
                return Error.Funcional(
                    "E-AUD-SIN-EVENTOS",
                    "No existen eventos en la bitácora para sellar en la fecha indicada.");
            }
        }

        var selloId = Guid.CreateVersion7();
        var creacionSello = SelloBitacora.SellarEventos(selloId, fechaObjetivo, eventosPeriodo);
        if (creacionSello.EsFallo)
        {
            return creacionSello.Error;
        }

        var sello = creacionSello.Valor;
        await sellos.Insertar(tx, sello, ct).ConfigureAwait(false);

        var emitidoEnUtc = reloj.GetUtcNow().ToUniversalTime();
        var contenidoComprobante = SerializarComprobante(sello, eventosPeriodo.Count, emitidoEnUtc, actorId);
        var archivoId = Guid.CreateVersion7();
        var nombreArchivo = string.Create(
            CultureInfo.InvariantCulture,
            $"comprobante-sello-bitacora-{sello.Fecha:yyyy-MM-dd}-{sello.SelloId:D}.json");

        var archivoRes = ArchivoDigital.CrearValidandoContenido(
            archivoId,
            nombreArchivo,
            "EVIDENCIA",
            "INTERNA",
            huellaInformada: null,
            contenidoComprobante.Length,
            contenidoComprobante,
            emitidoEnUtc,
            actorId,
            politicaId,
            sello.Fecha.AddYears(AniosRetencionComprobantePorDefecto));

        if (archivoRes.EsFallo)
        {
            return archivoRes.Error;
        }

        var comprobante = archivoRes.Valor;
        await archivos.Insertar(tx, comprobante, ct).ConfigureAwait(false);

        if (almacen is not null)
        {
            await almacen.Guardar(comprobante.ArchivoId, contenidoComprobante, ct).ConfigureAwait(false);
            registrarArchivoEscrito(comprobante.ArchivoId);
        }

        var adjuncion = sello.AdjuntarComprobante(comprobante);
        if (adjuncion.EsFallo)
        {
            return adjuncion.Error;
        }

        await sellos.AdjuntarArchivo(tx, sello.SelloId, comprobante.ArchivoId, ct).ConfigureAwait(false);
        await eventos.AsignarSello(tx, sello.SelloId, eventosPeriodo, ct).ConfigureAwait(false);

        if (!await eventos.CadenaEstaIntegra(tx, ct).ConfigureAwait(false))
        {
            return Error.Funcional(
                CodigosError.Aud008,
                "La verificación de la bitácora encontró una inconsistencia. Informe al administrador.");
        }

        var dto = new SelloBitacoraDto(
            sello.SelloId,
            sello.Fecha,
            sello.EventoDesde,
            sello.EventoHasta ?? sello.EventoDesde,
            eventosPeriodo.Count,
            sello.HashRaiz,
            comprobante.ArchivoId,
            comprobante.Nombre,
            comprobante.Huella,
            comprobante.TamanoBytes,
            emitidoEnUtc,
            huellaSolicitud);

        return new SalidaComando<SelloBitacoraDto>(sello.SelloId.ToString("D"), dto);
    }

    private static byte[] SerializarComprobante(
        SelloBitacora sello,
        int cantidadEventos,
        DateTimeOffset emitidoEnUtc,
        Guid actorId)
    {
        var comprobante = new
        {
            selloId = sello.SelloId,
            fecha = sello.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            eventoDesde = sello.EventoDesde,
            eventoHasta = sello.EventoHasta,
            cantidadEventos,
            hashRaiz = sello.HashRaiz,
            emitidoEnUtc = emitidoEnUtc.ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            emitidoPorUsuarioId = actorId,
            anclajeExterno = "Anotar hashRaiz en el acta mensual del órgano de control (SEPS-2025-0174 Art. 53, DEC-78).",
        };

        return JsonSerializer.SerializeToUtf8Bytes(comprobante, OpcionesComprobanteJson);
    }

    private static string CalcularHuellaSolicitud(
        DateOnly fecha,
        long? eventoDesde,
        long? eventoHasta,
        Guid politicaId)
    {
        var datos = JsonSerializer.SerializeToUtf8Bytes(new
        {
            Fecha = fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            EventoDesde = eventoDesde,
            EventoHasta = eventoHasta,
            PoliticaRetencionId = politicaId.ToString("D"),
        });

        return Convert.ToHexStringLower(SHA256.HashData(datos));
    }

    private async Task LimpiarArchivoHuerfanoAsync(Guid archivoId)
    {
        if (almacen is null)
        {
            return;
        }

        try
        {
            await almacen.EliminarSiExiste(archivoId, CancellationToken.None).ConfigureAwait(false);
        }
        catch (IOException)
        {
            // Evita ocultar el rechazo de dominio o persistencia si la limpieza falla.
        }
    }

    private sealed class EstrategiaSellar(
        ServicioSellarBitacora servicio,
        Guid comandoId,
        Guid actorId,
        DateOnly fechaObjetivo,
        long? eventoDesde,
        long? eventoHasta,
        Guid politicaId,
        string huellaSolicitud,
        Action<Guid> registrarArchivoEscrito) : IEstrategiaComandoIdempotente<SelloBitacoraDto>
    {
        public Guid ComandoId => comandoId;

        public string Operacion => OperacionSellar;

        public string EntidadTabla => TablaSello;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => servicio.AutorizarAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<SelloBitacoraDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            servicio.EjecutarSelladoAsync(
                transaccion,
                actorId,
                fechaObjetivo,
                eventoDesde,
                eventoHasta,
                politicaId,
                huellaSolicitud,
                registrarArchivoEscrito,
                ct);

        public Resultado<SelloBitacoraDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            var previo = existente.Como<SelloBitacoraDto>();
            return string.Equals(previo.HuellaSolicitud, huellaSolicitud, StringComparison.Ordinal)
                ? previo
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con parámetros de sellado distintos.");
        }
    }
}
