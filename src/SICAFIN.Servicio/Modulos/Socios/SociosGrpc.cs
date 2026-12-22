using System.Globalization;
using Google.Protobuf;
using Grpc.Core;
using SICAFIN.Aplicacion.Puertos.Ahorro;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Aplicacion.Socios;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Socios;

namespace SICAFIN.Servicio.Modulos.Socios;

/// <summary>
/// Adaptador gRPC del módulo Socios (
/// ); valida la sintaxis de transporte y
/// delega la lógica transaccional en la capa de Aplicación.
/// </summary>
public sealed class SociosGrpc(
    ServicioRegistrarConsentimientoDeDatos servicioConsentimientos,
    ServicioRegistrarPersona servicioPersonas,
    ServicioAdmitirSocio? servicioAdmitirSocio = null,
    ServicioAbrirCuentaDeAhorro? servicioAbrirCuentaDeAhorro = null,
    ServicioRegistrarEmpleadoOProveedor? servicioRegistrarEmpleadoOProveedor = null,
    ServicioDarDeBajaSocio? servicioDarDeBajaSocio = null,
    ServicioLiquidarHaberes? servicioLiquidarHaberes = null,
    ServicioAplicarOrdenJudicialACuenta? servicioOrdenJudicial = null,
    ServicioListarCuentasAhorro? servicioListarCuentasAhorro = null) : ServicioSocios.ServicioSociosBase
{
    /// <summary>Lista cuentas de ahorro con identificación enmascarada.</summary>
    public override async Task<ListarCuentasAhorroRespuesta> ListarCuentasAhorro(
        ListarCuentasAhorroSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        if (servicioListarCuentasAhorro is null)
        {
            return new ListarCuentasAhorroRespuesta { Error = CrearError("E-AHO-LISTADO", "Consulta no disponible.", true) };
        }
        var resultado = await servicioListarCuentasAhorro.ListarAsync(
            new FiltroListadoCuentasAhorro(request.Busqueda, request.Estado, request.Pagina, request.TamanoPagina),
            context.CancellationToken).ConfigureAwait(false);
        if (resultado.Pagina is not { } pagina)
        {
            return new ListarCuentasAhorroRespuesta
            {
                Error = CrearError(resultado.CodigoError ?? "E-AHO-LISTADO",
                resultado.MensajeError ?? "No se pudo consultar las cuentas.", resultado.EsErrorTecnico)
            };
        }
        var respuesta = new ListarCuentasAhorroRespuesta
        {
            Exito = true,
            TotalRegistros = pagina.TotalRegistros,
            Pagina = pagina.Pagina,
            TamanoPagina = pagina.TamanoPagina
        };
        foreach (var cuenta in pagina.Cuentas)
        {
            respuesta.Cuentas.Add(new CuentaAhorroPadronResumen
            {
                CuentaAhorroId = cuenta.CuentaAhorroId,
                SocioId = cuenta.SocioId,
                NumeroCuenta = cuenta.NumeroCuenta,
                TitularNombre = cuenta.TitularNombre,
                TipoIdentificacion = cuenta.TipoIdentificacion,
                IdentificacionEnmascarada = cuenta.IdentificacionEnmascarada,
                ProductoCodigo = cuenta.ProductoCodigo,
                ProductoNombre = cuenta.ProductoNombre,
                SaldoContableCentavos = cuenta.SaldoContableCentavos,
                SaldoBloqueadoCentavos = cuenta.SaldoBloqueadoCentavos,
                SaldoDisponibleCentavos = cuenta.SaldoDisponibleCentavos,
                Estado = cuenta.Estado,
                FechaApertura = cuenta.FechaApertura,
            });
        }
        return respuesta;
    }

    /// <summary>Registra el otorgamiento de consentimiento con respaldo digital firmado.</summary>
    public override Task<ConsentimientoDatosRespuesta> OtorgarConsentimiento(
        OtorgarConsentimientoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        return EjecutarAsync(
            request.ComandoId?.Valor,
            request.PersonaId,
            request.Respaldo,
            (comandoId, personaId, respaldo) => servicioConsentimientos.OtorgarConsentimientoParaServicio(
                new OtorgarConsentimientoComando(comandoId, personaId, request.Finalidad, respaldo),
                context.CancellationToken));
    }

    /// <summary>Registra una revocatoria inmutable sin eliminar el otorgamiento previo.</summary>
    public override Task<ConsentimientoDatosRespuesta> RevocarConsentimiento(
        RevocarConsentimientoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        return EjecutarAsync(
            request.ComandoId?.Valor,
            request.PersonaId,
            request.Respaldo,
            (comandoId, personaId, respaldo) => servicioConsentimientos.RevocarConsentimientoParaServicio(
                new RevocarConsentimientoComando(comandoId, personaId, request.Finalidad, respaldo),
                context.CancellationToken));
    }

    /// <summary>Consulta el historial cronológico de consentimientos de una persona.</summary>
    public override async Task<ConsultarConsentimientosRespuesta> ConsultarConsentimientos(
        ConsultarConsentimientosSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Guid.TryParseExact(request.PersonaId?.Trim(), "D", out var personaId))
        {
            return new ConsultarConsentimientosRespuesta
            {
                Exito = false,
                Error = CrearError("E-PER-PERSONA-REQUERIDA", "El identificador de la persona no tiene el formato UUID requerido.", esTecnico: false),
            };
        }

        var respuesta = await servicioConsentimientos
            .ConsultarConsentimientosPorPersonaParaServicio(personaId, context.CancellationToken)
            .ConfigureAwait(false);

        if (!respuesta.Exito)
        {
            return new ConsultarConsentimientosRespuesta
            {
                Exito = false,
                Error = CrearError(
                    respuesta.CodigoError ?? "E-PER-CONSENTIMIENTO",
                    respuesta.MensajeError ?? "No se pudo consultar el historial de consentimientos.",
                    respuesta.EsErrorTecnico),
            };
        }

        var salida = new ConsultarConsentimientosRespuesta { Exito = true };
        foreach (var item in respuesta.Consentimientos)
        {
            salida.Consentimientos.Add(MapearConsentimientoResumen(item));
        }

        return salida;
    }

    /// <summary>Lista la proyección de solo lectura del padrón de socios.</summary>
    public override async Task<ListarPadronSociosRespuesta> ListarPadronSocios(
        ListarPadronSociosSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        var resultado = await servicioPersonas.ListarPadronSociosParaServicioAsync(
            new FiltroPadronSocios(request.Busqueda, request.Estado, request.Pagina, request.TamanoPagina),
            context.CancellationToken).ConfigureAwait(false);
        if (resultado.Pagina is not { } pagina)
        {
            return new ListarPadronSociosRespuesta
            {
                Error = CrearError(resultado.CodigoError ?? "E-PER-PADRON",
                    resultado.MensajeError ?? "No se pudo consultar el padrón de socios.", resultado.EsErrorTecnico),
            };
        }

        var salida = new ListarPadronSociosRespuesta
        {
            Exito = true,
            TotalRegistros = pagina.Conteo.TotalRegistros,
            TotalPadron = pagina.Conteo.TotalPadron,
            TotalActivos = pagina.Conteo.TotalActivos,
            TotalInactivosOBaja = pagina.Conteo.TotalInactivosOBaja,
            TotalFallecidos = pagina.Conteo.TotalFallecidos,
        };
        foreach (var socio in pagina.Socios)
        {
            salida.Socios.Add(new PadronSocioResumen
            {
                SocioId = socio.SocioId,
                PersonaId = socio.PersonaId,
                NumeroSocio = socio.NumeroSocio,
                TipoIdentificacion = socio.TipoIdentificacion,
                Identificacion = socio.Identificacion,
                NombreCompleto = socio.NombreCompleto,
                Estado = socio.Estado,
                FechaIngreso = socio.FechaIngreso,
                CorreoPrincipal = socio.CorreoPrincipal,
                TelefonoPrincipal = socio.TelefonoPrincipal,
            });
        }

        return salida;
    }

    /// <summary>Busca una persona por su identificación para editar sus contactos.</summary>
    public override async Task<BuscarPersonaRespuesta> BuscarPersona(
        BuscarPersonaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var tipo = string.IsNullOrWhiteSpace(request.TipoIdentificacion) ? null : request.TipoIdentificacion;
        var respuesta = await servicioPersonas
            .BuscarPersonaParaServicio(request.Identificacion, tipo, context.CancellationToken)
            .ConfigureAwait(false);

        if (!respuesta.Exito || respuesta.Resultado is null)
        {
            return new BuscarPersonaRespuesta
            {
                Exito = false,
                Error = CrearError(
                    respuesta.CodigoError ?? "E-PER-BUSQUEDA",
                    respuesta.MensajeError ?? "No se pudo consultar la persona solicitada.",
                    respuesta.EsErrorTecnico),
            };
        }

        var salida = new BuscarPersonaRespuesta
        {
            Exito = true,
            Encontrada = respuesta.Resultado.Encontrada,
        };

        if (respuesta.Resultado.Persona is { } persona)
        {
            salida.Persona = MapearPersonaResumen(persona);
        }

        foreach (var item in respuesta.Resultado.Consentimientos)
        {
            salida.Consentimientos.Add(MapearConsentimientoResumen(item));
        }

        return salida;
    }

    /// <summary>Registra una persona única con dirección, contactos, relaciones y consentimiento inicial.</summary>
    public override async Task<RegistrarPersonaRespuesta> RegistrarPersona(
        RegistrarPersonaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Guid.TryParseExact(request.ComandoId?.Valor?.Trim(), "D", out var comandoId))
        {
            return RespuestaPersonaError("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!TryParsearFecha(request.FechaNacimiento, out var fechaNacimiento))
        {
            return RespuestaPersonaError("E-PER-FECHA-NACIMIENTO", "La fecha de nacimiento debe expresarse en formato AAAA-MM-DD.", esTecnico: false);
        }

        var direcciones = new List<DatosDireccionPersona>(request.Direcciones.Count);
        foreach (var d in request.Direcciones)
        {
            if (!TryParsearFecha(d.VigenteDesde, out var desde)
                || !TryParsearFechaOpcional(d.VigenteHasta, out var hasta))
            {
                return RespuestaPersonaError("E-PER-DIRECCION-VIGENCIA", "Las fechas de vigencia de la dirección deben tener formato AAAA-MM-DD.", esTecnico: false);
            }

            direcciones.Add(new DatosDireccionPersona(
                d.ParroquiaId,
                d.Tipo,
                d.Direccion,
                string.IsNullOrWhiteSpace(d.Referencia) ? null : d.Referencia,
                desde,
                hasta));
        }

        var contactos = request.Contactos
            .Select(c => new DatosContactoPersona(c.Tipo, c.Valor, c.Principal))
            .ToArray();

        var relaciones = new List<DatosRelacionPersona>(request.Relaciones.Count);
        foreach (var r in request.Relaciones)
        {
            if (!Guid.TryParseExact(r.PersonaDestinoId?.Trim(), "D", out var destinoId))
            {
                return RespuestaPersonaError("E-PER-RELACION-ID", "El identificador de la persona vinculada no tiene formato UUID válido.", esTecnico: false);
            }

            if (!Guid.TryParseExact(r.TipoRelacionId?.Trim(), "D", out var tipoRelacionId))
            {
                return RespuestaPersonaError("E-PER-TIPO-RELACION", "El identificador del tipo de relación no tiene formato UUID válido.", esTecnico: false);
            }

            if (!TryParsearFecha(r.VigenteDesde, out var desde)
                || !TryParsearFechaOpcional(r.VigenteHasta, out var hasta))
            {
                return RespuestaPersonaError("E-PER-RELACION-VIGENCIA", "Las fechas de vigencia de la relación deben tener formato AAAA-MM-DD.", esTecnico: false);
            }

            relaciones.Add(new DatosRelacionPersona(
                destinoId,
                tipoRelacionId,
                r.HasGrado ? r.Grado : null,
                r.HasPorcentajeMillonesimas ? r.PorcentajeMillonesimas : null,
                desde,
                hasta));
        }

        DatosConsentimientoInicial? consentimientoInicial = null;
        if (request.ConsentimientoInicial is { } ci)
        {
            var respaldo = ParsearRespaldoProto(ci.Respaldo);
            if (respaldo.CodigoError is not null)
            {
                return RespuestaPersonaError(respaldo.CodigoError, respaldo.MensajeError!, esTecnico: false);
            }

            consentimientoInicial = new DatosConsentimientoInicial(ci.Finalidad, respaldo.Respaldo);
        }

        var comando = new RegistrarPersonaComando(
            comandoId,
            request.TipoPersona,
            request.TipoIdentificacion,
            request.Identificacion,
            request.Nombres,
            string.IsNullOrWhiteSpace(request.Apellidos) ? null : request.Apellidos,
            string.IsNullOrWhiteSpace(request.RazonSocial) ? null : request.RazonSocial,
            fechaNacimiento,
            request.Genero,
            request.EstadoCivil,
            request.Nacionalidad,
            request.PaisNacimiento,
            request.NivelInstruccion,
            request.ActividadSujeto,
            request.ActividadEconomica,
            request.IngresoMensualCentavos,
            string.IsNullOrWhiteSpace(request.OrigenFondos) ? null : request.OrigenFondos,
            string.IsNullOrWhiteSpace(request.RucPersonaNatural) ? null : request.RucPersonaNatural,
            request.EnRegistroEmprendimiento,
            request.HasEsPep ? request.EsPep : null,
            direcciones,
            contactos,
            relaciones,
            consentimientoInicial);

        var respuesta = await servicioPersonas
            .RegistrarPersonaParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (!respuesta.Exito || respuesta.Resultado is null)
        {
            return RespuestaPersonaError(
                respuesta.CodigoError ?? "E-PER-REGISTRO",
                respuesta.MensajeError ?? "No se pudo registrar la persona.",
                respuesta.EsErrorTecnico);
        }

        var salida = new RegistrarPersonaRespuesta
        {
            Exito = true,
            Persona = MapearPersonaResumen(respuesta.Resultado.Persona),
        };

        if (respuesta.Resultado.ConsentimientoInicial is { } regCons)
        {
            salida.ConsentimientoInicial = new ConsentimientoResumen
            {
                ConsentimientoId = regCons.ConsentimientoId.ToString("D"),
                PersonaId = regCons.PersonaId.ToString("D"),
                Finalidad = regCons.Finalidad,
                Otorgado = regCons.Otorgado,
                FechaUtc = regCons.FechaUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
                ArchivoId = regCons.ArchivoId?.ToString("D") ?? string.Empty,
            };
        }

        return salida;
    }

    /// <summary>Agrega nuevos contactos a una persona ya registrada (Flujo 2a).</summary>
    public override async Task<ActualizarContactosPersonaRespuesta> ActualizarContactosPersona(
        ActualizarContactosPersonaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Guid.TryParseExact(request.ComandoId?.Valor?.Trim(), "D", out var comandoId))
        {
            return RespuestaContactosError("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!Guid.TryParseExact(request.PersonaId?.Trim(), "D", out var personaId))
        {
            return RespuestaContactosError("E-PER-PERSONA-REQUERIDA", "El identificador de la persona no tiene el formato UUID requerido.", esTecnico: false);
        }

        var contactos = new List<DatosContactoPersona>(request.Contactos.Count);
        foreach (var c in request.Contactos)
        {
            Guid? contactoId = null;
            if (!string.IsNullOrWhiteSpace(c.ContactoId))
            {
                if (!Guid.TryParseExact(c.ContactoId.Trim(), "D", out var cid) || cid == Guid.Empty)
                {
                    return RespuestaContactosError(
                        "E-PER-CONTACTO-INVALIDO",
                        "El identificador del contacto no tiene el formato UUID requerido.",
                        esTecnico: false);
                }

                contactoId = cid;
            }

            contactos.Add(new DatosContactoPersona(c.Tipo, c.Valor, c.Principal, contactoId));
        }

        var respuesta = await servicioPersonas
            .ActualizarContactosPersonaParaServicio(
                new ActualizarContactosPersonaComando(comandoId, personaId, contactos),
                context.CancellationToken)
            .ConfigureAwait(false);

        if (!respuesta.Exito)
        {
            return RespuestaContactosError(
                respuesta.CodigoError ?? "E-PER-CONTACTOS",
                respuesta.MensajeError ?? "No se pudieron actualizar los contactos de la persona.",
                respuesta.EsErrorTecnico);
        }

        var salida = new ActualizarContactosPersonaRespuesta
        {
            Exito = true,
            PersonaId = respuesta.PersonaId.ToString("D"),
        };

        foreach (var c in respuesta.Contactos)
        {
            salida.Contactos.Add(new ContactoPersonaResumen
            {
                ContactoId = c.ContactoId.ToString("D"),
                Tipo = c.Tipo,
                Valor = c.Valor,
                Principal = c.Principal,
            });
        }

        return salida;
    }

    /// <summary>Recupera el respaldo digital firmado asociado a un consentimiento.</summary>
    public override async Task<ObtenerRespaldoConsentimientoRespuesta> ObtenerRespaldoConsentimiento(
        ObtenerRespaldoConsentimientoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Guid.TryParseExact(request.ConsentimientoId?.Trim(), "D", out var consentimientoId))
        {
            return new ObtenerRespaldoConsentimientoRespuesta
            {
                Exito = false,
                Error = CrearError("E-PER-CONSENTIMIENTO-ID", "El identificador del consentimiento no tiene el formato UUID requerido.", esTecnico: false),
            };
        }

        var respuesta = await servicioConsentimientos
            .ObtenerRespaldoConsentimientoParaServicio(consentimientoId, context.CancellationToken)
            .ConfigureAwait(false);

        if (!respuesta.Exito || respuesta.Respaldo is null)
        {
            return new ObtenerRespaldoConsentimientoRespuesta
            {
                Exito = false,
                Error = CrearError(
                    respuesta.CodigoError ?? "E-CMP-RESPALDO-NO-DISPONIBLE",
                    respuesta.MensajeError ?? "No se pudo recuperar el respaldo digital firmado.",
                    respuesta.EsErrorTecnico),
            };
        }

        var r = respuesta.Respaldo;
        return new ObtenerRespaldoConsentimientoRespuesta
        {
            Exito = true,
            ArchivoId = r.ArchivoId.ToString("D"),
            Nombre = r.Nombre,
            TipoDocumental = r.TipoDocumental,
            Clasificacion = r.Clasificacion,
            Huella = r.Huella,
            TamanoBytes = r.TamanoBytes,
            Contenido = ByteString.CopyFrom(r.Contenido),
        };
    }

    /// <summary>Admite una persona natural como socio activo con vínculo común verificado.</summary>
    public override async Task<AdmitirSocioRespuesta> AdmitirSocio(
        AdmitirSocioSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverServicioAdmitirSocio(context);

        if (!Guid.TryParseExact(request.ComandoId?.Valor?.Trim(), "D", out var comandoId))
        {
            return RespuestaAdmitirSocioError("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!Guid.TryParseExact(request.PersonaId?.Trim(), "D", out var personaId))
        {
            return RespuestaAdmitirSocioError("E-PER-PERSONA-REQUERIDA", "El identificador de la persona no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!Guid.TryParseExact(request.ResolucionId?.Trim(), "D", out var resolucionId))
        {
            return RespuestaAdmitirSocioError("E-PER-RESOLUCION-REQUERIDA", "El identificador de la resolución del órgano directivo no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!TryParsearGuidOpcional(request.VinculoId, out var vinculoId))
        {
            return RespuestaAdmitirSocioError("E-PER-VINCULO-REQUERIDO", "El identificador del vínculo común no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!TryParsearGuidOpcional(request.CertificadoPorDignatarioId, out var certificadoPorId))
        {
            return RespuestaAdmitirSocioError("E-PER-DIGNATARIO-CERTIFICADOR", "El identificador del dignatario certificador no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!TryParsearFechaOpcional(request.FechaSolicitud, out var fechaSolicitud))
        {
            return RespuestaAdmitirSocioError("E-PER-FECHA-SOLICITUD", "La fecha de solicitud debe expresarse en formato AAAA-MM-DD.", esTecnico: false);
        }

        var solicitudArchivo = ParsearArchivoAdmision(
            request.Solicitud,
            "E-PER-SOLICITUD-REQUERIDA",
            "Debe adjuntar la solicitud de ingreso firmada del aspirante a socio.");
        if (solicitudArchivo.CodigoError is not null)
        {
            return RespuestaAdmitirSocioError(solicitudArchivo.CodigoError, solicitudArchivo.MensajeError!, esTecnico: false);
        }

        var evidenciaArchivo = ParsearArchivoAdmision(
            request.Evidencia,
            "E-PER-EVIDENCIA-REQUERIDA",
            "Debe adjuntar la evidencia del vínculo común del aspirante a socio.");
        if (evidenciaArchivo.CodigoError is not null)
        {
            return RespuestaAdmitirSocioError(evidenciaArchivo.CodigoError, evidenciaArchivo.MensajeError!, esTecnico: false);
        }

        var comando = new AdmitirSocioComando(
            comandoId,
            personaId,
            solicitudArchivo.Archivo,
            evidenciaArchivo.Archivo,
            resolucionId,
            vinculoId,
            certificadoPorId,
            string.IsNullOrWhiteSpace(request.DescripcionEvidencia) ? null : request.DescripcionEvidencia,
            fechaSolicitud,
            request.EsFundador);

        var respuesta = await servicio
            .AdmitirParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            var codigo = respuesta.Error?.Codigo ?? "E-PER-ADMISION";
            var mensaje = respuesta.Error?.Mensaje ?? "No se pudo admitir al socio.";
            var esTecnico = respuesta.Error?.EsTecnico ?? false;

            return new AdmitirSocioRespuesta
            {
                Exito = false,
                AvisoOficialCumplimiento = ServicioAdmitirSocio.ObtenerAvisoOficialCumplimiento(codigo) ?? string.Empty,
                Error = CrearError(codigo, mensaje, esTecnico),
            };
        }

        var s = respuesta.Datos;
        return new AdmitirSocioRespuesta
        {
            Exito = true,
            Socio = new SocioResumen
            {
                SocioId = s.SocioId.ToString("D"),
                PersonaId = s.PersonaId.ToString("D"),
                NumeroSocio = s.NumeroSocio,
                FechaIngreso = s.FechaIngreso.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Estado = s.Estado,
                EsFundador = s.EsFundador,
                HistId = s.HistId.ToString("D"),
                ResolucionId = s.ResolucionId.ToString("D"),
                VerificacionVinculo = new VerificacionVinculoResumen
                {
                    VerificacionVinculoId = s.VerificacionVinculo.VerificacionVinculoId.ToString("D"),
                    VinculoId = s.VerificacionVinculo.VinculoId.ToString("D"),
                    TipoVinculo = s.VerificacionVinculo.TipoVinculo,
                    Evidencia = s.VerificacionVinculo.Evidencia,
                    ArchivoEvidenciaId = s.VerificacionVinculo.ArchivoEvidenciaId.ToString("D"),
                    ArchivoSolicitudId = s.VerificacionVinculo.ArchivoSolicitudId.ToString("D"),
                    CertificadoPor = s.VerificacionVinculo.CertificadoPor.ToString("D"),
                    Fecha = s.VerificacionVinculo.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                    ProximaRevision = s.VerificacionVinculo.ProximaRevision.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                },
            },
        };
    }

    public override async Task<ListarOfertasAhorroRespuesta> ListarOfertasAhorro(
        ListarOfertasAhorroSolicitud request, ServerCallContext context)
    {
        var respuesta = await ResolverServicioAbrirCuentaDeAhorro(context)
            .ListarOfertasParaServicio(context.CancellationToken).ConfigureAwait(false);
        if (respuesta.EsFallo)
        {
            return new ListarOfertasAhorroRespuesta
            {
                Error = CrearError(respuesta.Error.Codigo, respuesta.Error.Mensaje, respuesta.Error.EsTecnico),
            };
        }

        var resultado = new ListarOfertasAhorroRespuesta();
        resultado.Ofertas.AddRange(respuesta.Datos!.Select(o => new OfertaAhorroDatos
        {
            ProductoId = o.ProductoId.ToString("D"),
            VersionProductoId = o.VersionProductoId.ToString("D"),
            Codigo = o.Codigo,
            Nombre = o.Nombre,
            SaldoMinimoCentavos = o.SaldoMinimoCentavos,
            Retirable = o.Retirable,
        }));
        return resultado;
    }

    /// <summary>Abre una cuenta de ahorro a la vista para un socio activo.</summary>
    public override async Task<AbrirCuentaDeAhorroRespuesta> AbrirCuentaDeAhorro(
        AbrirCuentaDeAhorroSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverServicioAbrirCuentaDeAhorro(context);

        if (!Guid.TryParseExact(request.ComandoId?.Valor?.Trim(), "D", out var comandoId))
        {
            return RespuestaAbrirCuentaError("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!Guid.TryParseExact(request.SocioId?.Trim(), "D", out var socioId))
        {
            return RespuestaAbrirCuentaError("E-PER-SOCIO-REQUERIDO", "El identificador del socio no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!TryParsearGuidOpcional(request.TurnoId, out var turnoId))
        {
            return RespuestaAbrirCuentaError("E-TES-TURNO-REQUERIDO", "El identificador del turno de caja no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!TryParsearGuidOpcional(request.ProductoId, out var productoId) ||
            !TryParsearGuidOpcional(request.VersionEsperadaId, out var versionEsperadaId))
        {
            return RespuestaAbrirCuentaError("E-AHO-PRODUCTO", "Seleccione un producto de ahorro válido.", esTecnico: false);
        }

        var comando = new AbrirCuentaDeAhorroComando(
            comandoId,
            socioId,
            request.HasDepositoInicialCentavos ? request.DepositoInicialCentavos : null,
            turnoId,
            string.IsNullOrWhiteSpace(request.DocumentoSoporte) ? null : request.DocumentoSoporte,
            productoId, versionEsperadaId);

        var respuesta = await servicio
            .AbrirCuentaParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return RespuestaAbrirCuentaError(
                respuesta.Error?.Codigo ?? "E-AHO-APERTURA",
                respuesta.Error?.Mensaje ?? "No se pudo abrir la cuenta de ahorro.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var datos = respuesta.Datos;
        var c = datos.Cuenta;
        var salida = new AbrirCuentaDeAhorroRespuesta
        {
            Exito = true,
            YaExistia = datos.YaExistia,
            Cuenta = new CuentaAhorroResumen
            {
                CuentaAhorroId = c.CuentaAhorroId.ToString("D"),
                SocioId = c.SocioId.ToString("D"),
                NumeroCuenta = c.NumeroCuenta,
                TipoCuenta = c.TipoCuenta,
                TipoDeposito = c.TipoDeposito,
                FechaApertura = c.FechaApertura.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                SaldoContableCentavos = c.SaldoContableCentavos,
                SaldoBloqueadoCentavos = c.SaldoBloqueadoCentavos,
                SaldoDisponibleCentavos = c.SaldoDisponibleCentavos,
                Estado = c.Estado,
                ProductoId = c.ProductoId?.ToString("D") ?? string.Empty,
            },
        };

        if (datos.DepositoInicial is { } dep)
        {
            salida.DepositoInicial = new DepositoInicialResumen
            {
                MovimientoId = dep.MovimientoId.ToString("D"),
                TransaccionId = dep.TransaccionId.ToString("D"),
                Comprobante = dep.Comprobante,
                AsientoId = dep.AsientoId.ToString("D"),
                NumeroAsiento = dep.NumeroAsiento,
                MontoCentavos = dep.MontoCentavos,
                RequiereFormularioLicitud = dep.RequiereFormularioLicitud,
            };
        }

        return salida;
    }

    /// <summary>Registra un empleado o proveedor sobre una persona existente.</summary>
    public override async Task<RolEmpleadoOProveedorRespuesta> RegistrarRolEmpleadoOProveedor(
        RegistrarRolEmpleadoOProveedorSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverServicioRegistrarEmpleadoOProveedor(context);

        if (!Guid.TryParseExact(request.ComandoId?.Valor?.Trim(), "D", out var comandoId))
        {
            return RespuestaRolEmpleadoOProveedorError("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!Guid.TryParseExact(request.PersonaId?.Trim(), "D", out var personaId))
        {
            return RespuestaRolEmpleadoOProveedorError("E-PER-PERSONA-REQUERIDA", "El identificador de la persona no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!TryParsearFechaOpcional(request.FechaIngreso, out var fechaIngreso))
        {
            return RespuestaRolEmpleadoOProveedorError("E-PER-EMPLEADO-FECHA-INGRESO", "La fecha de ingreso debe expresarse en formato AAAA-MM-DD.", esTecnico: false);
        }

        var comando = new RegistrarRolComando(
            comandoId,
            personaId,
            request.TipoRol,
            string.IsNullOrWhiteSpace(request.Cargo) ? null : request.Cargo,
            request.HasSueldoMensualCentavos ? request.SueldoMensualCentavos : null,
            request.AfiliadoIess,
            fechaIngreso,
            string.IsNullOrWhiteSpace(request.BienOServicio) ? null : request.BienOServicio,
            request.EsFondeador);

        var respuesta = await servicio
            .RegistrarRolParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        return MapearRespuestaRolEmpleadoOProveedor(respuesta, "E-PER-ROL-REGISTRO", "No se pudo registrar el rol solicitado.");
    }

    /// <summary>Desvincula un empleado o cambia el estado de un proveedor (Flujo 1a).</summary>
    public override async Task<RolEmpleadoOProveedorRespuesta> TerminarRolEmpleadoOProveedor(
        TerminarRolEmpleadoOProveedorSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverServicioRegistrarEmpleadoOProveedor(context);

        if (!Guid.TryParseExact(request.ComandoId?.Valor?.Trim(), "D", out var comandoId))
        {
            return RespuestaRolEmpleadoOProveedorError("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!Guid.TryParseExact(request.RolId?.Trim(), "D", out var rolId))
        {
            return RespuestaRolEmpleadoOProveedorError("E-PER-ROL-ID", "El identificador del rol no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!TryParsearFechaOpcional(request.FechaSalida, out var fechaSalida))
        {
            return RespuestaRolEmpleadoOProveedorError("E-PER-EMPLEADO-FECHA-SALIDA", "La fecha de salida debe expresarse en formato AAAA-MM-DD.", esTecnico: false);
        }

        var comando = new TerminarRolComando(
            comandoId,
            request.TipoRol,
            rolId,
            fechaSalida,
            string.IsNullOrWhiteSpace(request.NuevoEstadoProveedor) ? null : request.NuevoEstadoProveedor);

        var respuesta = await servicio
            .TerminarRolParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        return MapearRespuestaRolEmpleadoOProveedor(respuesta, "E-PER-ROL-TERMINACION", "No se pudo actualizar el estado del rol solicitado.");
    }

    /// <summary>Da de baja a un socio activo por retiro, exclusión o fallecimiento.</summary>
    public override async Task<DarDeBajaSocioRespuesta> DarDeBajaSocio(
        DarDeBajaSocioSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverServicioDarDeBajaSocio(context);

        if (!Guid.TryParseExact(request.ComandoId?.Valor?.Trim(), "D", out var comandoId))
        {
            return RespuestaDarDeBajaError("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!Guid.TryParseExact(request.SocioId?.Trim(), "D", out var socioId))
        {
            return RespuestaDarDeBajaError("E-PER-SOCIO-REQUERIDO", "El identificador del socio no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!TryParsearFechaOpcional(request.FechaSolicitud, out var fechaSolicitud))
        {
            return RespuestaDarDeBajaError("E-PER-FECHA-SOLICITUD", "La fecha de solicitud debe expresarse en formato AAAA-MM-DD.", esTecnico: false);
        }

        if (!TryParsearGuidOpcional(request.ResolucionId, out var resolucionId))
        {
            return RespuestaDarDeBajaError("E-PER-RESOLUCION-REQUERIDA", "El identificador de la resolución no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!TryParsearGuidOpcional(request.ArchivoRespaldoId, out var archivoRespaldoId))
        {
            return RespuestaDarDeBajaError("E-CMP-ARCHIVO-ID", "El identificador del archivo de respaldo no tiene el formato UUID requerido.", esTecnico: false);
        }

        ArchivoAdmisionEntrada? documentoRespaldo = null;
        if (request.DocumentoRespaldo is not null)
        {
            var doc = ParsearArchivoAdmision(
                request.DocumentoRespaldo,
                "E-CMP-ARCHIVO-ID",
                "El documento de respaldo adjunto es inválido.");
            if (doc.CodigoError is not null)
            {
                return RespuestaDarDeBajaError(doc.CodigoError, doc.MensajeError!, esTecnico: false);
            }

            documentoRespaldo = doc.Archivo;
        }

        var comando = new DarDeBajaSocioComando(
            comandoId,
            socioId,
            request.Causa,
            fechaSolicitud,
            string.IsNullOrWhiteSpace(request.MotivoSalida) ? null : request.MotivoSalida,
            resolucionId,
            archivoRespaldoId,
            documentoRespaldo);

        var respuesta = await servicio
            .DarDeBajaParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return RespuestaDarDeBajaError(
                respuesta.Error?.Codigo ?? "E-PER-BAJA-SOCIO",
                respuesta.Error?.Mensaje ?? "No se pudo dar de baja al socio.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var b = respuesta.Datos;
        return new DarDeBajaSocioRespuesta
        {
            Exito = true,
            Baja = new SocioBajaResumen
            {
                SocioId = b.SocioId.ToString("D"),
                PersonaId = b.PersonaId.ToString("D"),
                NumeroSocio = b.NumeroSocio,
                EstadoAnterior = b.EstadoAnterior,
                EstadoNuevo = b.EstadoNuevo,
                Causa = b.Causa,
                FechaSolicitud = b.FechaSolicitud.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                FechaSalida = b.FechaSalida.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                MotivoSalida = b.MotivoSalida,
                HistId = b.HistId.ToString("D"),
                ResolucionId = b.ResolucionId?.ToString("D") ?? string.Empty,
                ArchivoRespaldoId = b.ArchivoRespaldoId?.ToString("D") ?? string.Empty,
                LiquidacionPendiente = b.LiquidacionPendiente,
                EsGaranteCreditoVigente = b.EsGaranteCreditoVigente,
                CreditosGarantizadosVigentes = b.CreditosGarantizadosVigentes,
                ReglaSocioGaranteAplicada = b.ReglaSocioGaranteAplicada,
                AvisoGarante = b.AvisoGarante ?? string.Empty,
                AlertaMinimoSocios = b.AlertaMinimoSocios,
                SociosActivosRestantes = b.SociosActivosRestantes,
                MinimoSociosNormativo = b.MinimoSociosNormativo,
                MensajeAlertaMinimoSocios = b.MensajeAlertaMinimoSocios ?? string.Empty,
            },
        };
    }

    /// <summary>Calcula, capitaliza intereses y registra la liquidación de haberes de un socio dado de baja.</summary>
    public override async Task<LiquidarHaberesRespuesta> LiquidarHaberes(
        LiquidarHaberesSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverServicioLiquidarHaberes(context);

        if (!Guid.TryParseExact(request.ComandoId?.Valor?.Trim(), "D", out var comandoId))
        {
            return RespuestaLiquidarError("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!Guid.TryParseExact(request.SocioId?.Trim(), "D", out var socioId))
        {
            return RespuestaLiquidarError("E-PER-SOCIO-REQUERIDO", "El identificador del socio no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!TryParsearGuidOpcional(request.SolicitudCompensacionId, out var firmaId))
        {
            return RespuestaLiquidarError("E-TES-013", "El identificador de la firma de compensación no es válido.", esTecnico: false);
        }

        var comando = new LiquidarHaberesComando(
            comandoId,
            socioId,
            request.HasPlazoDiasEstatuto ? request.PlazoDiasEstatuto : null)
        {
            AdmiteFirmaCompensacion = request.AdmiteFirmaCompensacion,
            SolicitudCompensacionId = firmaId,
        };

        var respuesta = await servicio
            .LiquidarParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return RespuestaLiquidarError(
                respuesta.Error?.Codigo ?? "E-PER-LIQ",
                respuesta.Error?.Mensaje ?? "No se pudo liquidar los haberes del socio.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var l = respuesta.Datos;
        return new LiquidarHaberesRespuesta
        {
            Exito = true,
            Liquidacion = new LiquidacionHaberesResumen
            {
                SolicitudCompensacionPendienteId = l.SolicitudCompensacionPendienteId?.ToString("D") ?? string.Empty,
                LiquidacionId = l.SolicitudCompensacionPendienteId.HasValue ? string.Empty : l.LiquidacionId.ToString("D"),
                SocioId = l.SocioId.ToString("D"),
                CuentaAhorroId = l.CuentaAhorroId.ToString("D"),
                NumeroCuenta = l.NumeroCuenta,
                FechaPerdidaCalidad = l.FechaPerdidaCalidad.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                SaldoAhorroCentavos = l.SaldoAhorroCentavos,
                InteresCapitalizadoCentavos = l.InteresCapitalizadoCentavos,
                HaberesBrutosCentavos = l.HaberesBrutosCentavos,
                RetencionGarantiaCentavos = l.RetencionGarantiaCentavos,
                DeudaCreditosCentavos = l.DeudaCreditosCentavos,
                DeudaCargosCentavos = l.DeudaCargosCentavos,
                DeudasCompensadasCentavos = l.DeudasCompensadasCentavos,
                SaldoDeudaEnCobranzaCentavos = l.SaldoDeudaEnCobranzaCentavos,
                ValorNetoCentavos = l.ValorNetoCentavos,
                FechaLimite = l.FechaLimite.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                Estado = l.Estado,
                TransaccionCapitalizacionId = l.TransaccionCapitalizacionId?.ToString("D") ?? string.Empty,
                AsientoCapitalizacionId = l.AsientoCapitalizacionId?.ToString("D") ?? string.Empty,
            },
        };
    }

    /// <summary>Paga la liquidación de haberes y cierra la cuenta de ahorro en estado CANCELADA.</summary>
    public override async Task<PagarLiquidacionHaberesRespuesta> PagarLiquidacionHaberes(
        PagarLiquidacionHaberesSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverServicioLiquidarHaberes(context);

        if (!Guid.TryParseExact(request.ComandoId?.Valor?.Trim(), "D", out var comandoId))
        {
            return RespuestaPagarLiquidacionError("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!Guid.TryParseExact(request.LiquidacionId?.Trim(), "D", out var liquidacionId))
        {
            return RespuestaPagarLiquidacionError("E-PER-LIQ-ID", "El identificador de la liquidación no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!TryParsearGuidOpcional(request.TurnoId, out var turnoId))
        {
            return RespuestaPagarLiquidacionError("E-TES-TURNO-ID-INVALIDO", "El identificador del turno de caja no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!TryParsearGuidOpcional(request.SolicitudAprobacionId, out var solicitudAprobacionId))
        {
            return RespuestaPagarLiquidacionError("E-TES-013", "El identificador de la solicitud de aprobación no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!TryParsearGuidOpcional(request.AprobadoPor, out var aprobadoPor))
        {
            return RespuestaPagarLiquidacionError("E-TES-013", "El identificador del aprobador no tiene el formato UUID requerido.", esTecnico: false);
        }

        SICAFIN.Aplicacion.PrevencionLavado.DatosFormularioLicitudEntrada? licitud = null;
        if (request.FormularioLicitud is { } fl)
        {
            if (!TryParsearGuidOpcional(fl.ArchivoId, out var archivoId))
            {
                return RespuestaPagarLiquidacionError("E-CMP-ARCHIVO-ID", "El identificador del archivo del formulario de licitud no es válido.", esTecnico: false);
            }

            licitud = new SICAFIN.Aplicacion.PrevencionLavado.DatosFormularioLicitudEntrada(
                fl.BeneficiarioFinal,
                fl.OrigenFondos,
                fl.DestinoFondos,
                fl.Forma,
                archivoId);
        }

        var comando = new PagarLiquidacionHaberesComando(
            comandoId,
            liquidacionId,
            string.IsNullOrWhiteSpace(request.MedioPago) ? "EFECTIVO" : request.MedioPago,
            turnoId,
            string.IsNullOrWhiteSpace(request.DocumentoSoporte) ? null : request.DocumentoSoporte,
            solicitudAprobacionId,
            aprobadoPor,
            licitud);

        var respuesta = await servicio
            .PagarLiquidacionParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return RespuestaPagarLiquidacionError(
                respuesta.Error?.Codigo ?? "E-PER-LIQ-PAGO",
                respuesta.Error?.Mensaje ?? "No se pudo pagar la liquidación de haberes.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var p = respuesta.Datos;
        return new PagarLiquidacionHaberesRespuesta
        {
            Exito = true,
            Pago = new PagoLiquidacionHaberesResumen
            {
                PendienteDobleFirma = p.PendienteDobleFirma,
                SolicitudAprobacionId = p.SolicitudAprobacionId?.ToString("D") ?? string.Empty,
                IntencionFinancieraId = p.IntencionFinancieraId?.ToString("D") ?? string.Empty,
                LiquidacionId = p.LiquidacionId.ToString("D"),
                SocioId = p.SocioId.ToString("D"),
                CuentaAhorroId = p.CuentaAhorroId.ToString("D"),
                NumeroCuenta = p.NumeroCuenta,
                EstadoCuenta = p.EstadoCuenta,
                CausalCierre = p.CausalCierre ?? string.Empty,
                FechaPago = p.FechaPago?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
                MedioPago = p.MedioPago,
                ValorNetoPagadoCentavos = p.ValorNetoPagadoCentavos,
                TransaccionId = p.TransaccionId?.ToString("D") ?? string.Empty,
                Comprobante = p.Comprobante ?? string.Empty,
                AsientoId = p.AsientoId?.ToString("D") ?? string.Empty,
                NumeroAsiento = p.NumeroAsiento ?? string.Empty,
                FormularioLicitudId = p.FormularioLicitudId?.ToString("D") ?? string.Empty,
            },
        };
    }

    private ServicioLiquidarHaberes ResolverServicioLiquidarHaberes(ServerCallContext context) =>
        servicioLiquidarHaberes
            ?? context.GetHttpContext().RequestServices.GetRequiredService<ServicioLiquidarHaberes>();

    /// <summary>Aplica una orden judicial o de la UAFE sobre una cuenta de ahorro.</summary>
    public override async Task<OrdenJudicialRespuesta> AplicarOrdenJudicial(
        AplicarOrdenJudicialSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverServicioOrdenJudicial(context);

        if (!Guid.TryParseExact(request.ComandoId?.Valor?.Trim(), "D", out var comandoId))
        {
            return RespuestaOrdenJudicialError("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!TryParsearGuidOpcional(request.CuentaAhorroId, out var cuentaAhorroId))
        {
            return RespuestaOrdenJudicialError("E-AHO-CUENTA-ID", "El identificador de la cuenta de ahorro no tiene el formato UUID requerido.", esTecnico: false);
        }

        DateTimeOffset? ordenRecibidaEnUtc = null;
        if (!string.IsNullOrWhiteSpace(request.OrdenRecibidaEnUtc))
        {
            if (!DateTimeOffset.TryParse(
                request.OrdenRecibidaEnUtc.Trim(),
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var fechaRecibida))
            {
                return RespuestaOrdenJudicialError("E-AHO-ORDEN-RECEPCION-REQUERIDA", "La fecha y hora de recepción de la orden debe expresarse en formato UTC ISO-8601.", esTecnico: false);
            }

            ordenRecibidaEnUtc = fechaRecibida;
        }

        var oficio = ParsearOficioOpcional(request.OficioDigital);
        if (oficio.CodigoError is not null)
        {
            return RespuestaOrdenJudicialError(oficio.CodigoError, oficio.MensajeError!, esTecnico: false);
        }

        var comando = new AplicarOrdenJudicialComando(
            comandoId,
            cuentaAhorroId,
            string.IsNullOrWhiteSpace(request.NumeroCuenta) ? null : request.NumeroCuenta.Trim(),
            request.TipoMedida,
            request.HasMontoCentavos ? request.MontoCentavos : null,
            request.OrdenNumero,
            request.OrdenAutoridad,
            ordenRecibidaEnUtc,
            oficio.Oficio);

        var respuesta = await servicio
            .AplicarOrdenParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        return MapearOrdenJudicialRespuesta(respuesta, "E-AHO-ORDEN-JUDICIAL", "No se pudo aplicar la orden judicial sobre la cuenta.");
    }

    /// <summary>Levanta una retención o inmovilización judicial/UAFE con orden escrita.</summary>
    public override async Task<OrdenJudicialRespuesta> LevantarOrdenJudicial(
        LevantarOrdenJudicialSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverServicioOrdenJudicial(context);

        if (!Guid.TryParseExact(request.ComandoId?.Valor?.Trim(), "D", out var comandoId))
        {
            return RespuestaOrdenJudicialError("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!Guid.TryParseExact(request.BloqueoId?.Trim(), "D", out var bloqueoId))
        {
            return RespuestaOrdenJudicialError("E-AHO-BLOQUEO-ID", "El identificador del bloqueo no tiene el formato UUID requerido.", esTecnico: false);
        }

        var oficio = ParsearOficioOpcional(request.OficioDigital);
        if (oficio.CodigoError is not null)
        {
            return RespuestaOrdenJudicialError(oficio.CodigoError, oficio.MensajeError!, esTecnico: false);
        }

        var comando = new LevantarOrdenJudicialComando(
            comandoId,
            bloqueoId,
            request.LevantamientoNumero,
            oficio.Oficio);

        var respuesta = await servicio
            .LevantarOrdenParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        return MapearOrdenJudicialRespuesta(respuesta, "E-AHO-LEVANTAMIENTO", "No se pudo levantar la orden judicial.");
    }

    /// <summary>Ratifica o modifica una retención RETENCION_PLA de la UAFE mediante orden judicial.</summary>
    public override async Task<OrdenJudicialRespuesta> RatificarOrdenUafe(
        RatificarOrdenUafeSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverServicioOrdenJudicial(context);

        if (!Guid.TryParseExact(request.ComandoId?.Valor?.Trim(), "D", out var comandoId))
        {
            return RespuestaOrdenJudicialError("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!Guid.TryParseExact(request.BloqueoId?.Trim(), "D", out var bloqueoId))
        {
            return RespuestaOrdenJudicialError("E-AHO-BLOQUEO-ID", "El identificador del bloqueo no tiene el formato UUID requerido.", esTecnico: false);
        }

        var oficio = ParsearOficioOpcional(request.OficioDigital);
        if (oficio.CodigoError is not null)
        {
            return RespuestaOrdenJudicialError(oficio.CodigoError, oficio.MensajeError!, esTecnico: false);
        }

        var comando = new RatificarOrdenUafeComando(
            comandoId,
            bloqueoId,
            request.RatificacionNumero,
            request.HasNuevoMontoCentavos ? request.NuevoMontoCentavos : null,
            oficio.Oficio);

        var respuesta = await servicio
            .RatificarOrdenParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        return MapearOrdenJudicialRespuesta(respuesta, "E-AHO-RATIFICACION", "No se pudo ratificar la retención UAFE.");
    }

    /// <summary>Traslada fondos retenidos a la cuenta única del BCE con registro contable.</summary>
    public override async Task<TrasladarFondosOrdenJudicialRespuesta> TrasladarFondosOrdenJudicial(
        TrasladarFondosOrdenJudicialSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverServicioOrdenJudicial(context);

        if (!Guid.TryParseExact(request.ComandoId?.Valor?.Trim(), "D", out var comandoId))
        {
            return RespuestaTrasladoError("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!Guid.TryParseExact(request.BloqueoId?.Trim(), "D", out var bloqueoId))
        {
            return RespuestaTrasladoError("E-AHO-BLOQUEO-ID", "El identificador del bloqueo no tiene el formato UUID requerido.", esTecnico: false);
        }

        var oficio = ParsearOficioOpcional(request.OficioDigital);
        if (oficio.CodigoError is not null)
        {
            return RespuestaTrasladoError(oficio.CodigoError, oficio.MensajeError!, esTecnico: false);
        }

        var comando = new TrasladarFondosOrdenJudicialComando(
            comandoId,
            bloqueoId,
            request.OrdenNumero,
            request.HasMontoCentavos ? request.MontoCentavos : null,
            oficio.Oficio);

        var respuesta = await servicio
            .TrasladarFondosParaServicio(comando, context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return RespuestaTrasladoError(
                respuesta.Error?.Codigo ?? "E-AHO-TRASLADO-BCE",
                respuesta.Error?.Mensaje ?? "No se pudo trasladar los fondos retenidos a la cuenta única del BCE.",
                respuesta.Error?.EsTecnico ?? false);
        }

        var t = respuesta.Datos;
        return new TrasladarFondosOrdenJudicialRespuesta
        {
            Exito = true,
            Traslado = new TrasladoFondosJudicialResumen
            {
                BloqueoId = t.BloqueoId.ToString("D"),
                CuentaAhorroId = t.CuentaAhorroId.ToString("D"),
                NumeroCuenta = t.NumeroCuenta,
                LevantamientoNumero = t.LevantamientoNumero,
                MontoTrasladadoCentavos = t.MontoTrasladadoCentavos,
                MovimientoId = t.MovimientoId.ToString("D"),
                TransaccionId = t.TransaccionId.ToString("D"),
                Comprobante = t.Comprobante,
                AsientoId = t.AsientoId.ToString("D"),
                NumeroAsiento = t.NumeroAsiento,
                FechaContable = t.FechaContable.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                FechaLimiteTransferenciaBce = t.FechaLimiteTransferenciaBce.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                PlazoDiasTerminoBce = t.PlazoDiasTerminoBce,
                AvisoPlazoTransferencia = t.AvisoPlazoTransferencia,
                EstadoBloqueo = t.EstadoBloqueo,
                EstadoCuenta = t.EstadoCuenta,
                SaldoContableResultanteCentavos = t.SaldoContableResultanteCentavos,
                SaldoBloqueadoResultanteCentavos = t.SaldoBloqueadoResultanteCentavos,
                SaldoDisponibleResultanteCentavos = t.SaldoDisponibleResultanteCentavos,
                ArchivoOficioId = t.ArchivoOficioId?.ToString("D") ?? string.Empty,
                HuellaOficioSha256 = t.HuellaOficioSha256 ?? string.Empty,
            },
        };
    }

    /// <summary>Consulta las medidas judiciales o UAFE vigentes e históricas de una cuenta.</summary>
    public override async Task<ConsultarBloqueosCuentaRespuesta> ConsultarBloqueosCuenta(
        ConsultarBloqueosCuentaSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        var servicio = ResolverServicioOrdenJudicial(context);

        if (!TryParsearGuidOpcional(request.CuentaAhorroId, out var cuentaAhorroId))
        {
            return new ConsultarBloqueosCuentaRespuesta
            {
                Exito = false,
                Error = CrearError("E-AHO-CUENTA-ID", "El identificador de la cuenta de ahorro no tiene el formato UUID requerido.", esTecnico: false),
            };
        }

        var respuesta = await servicio
            .ConsultarBloqueosCuentaParaServicio(
                new ConsultarBloqueosCuentaConsulta(
                    cuentaAhorroId,
                    string.IsNullOrWhiteSpace(request.NumeroCuenta) ? null : request.NumeroCuenta.Trim()),
                context.CancellationToken)
            .ConfigureAwait(false);

        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return new ConsultarBloqueosCuentaRespuesta
            {
                Exito = false,
                Error = CrearError(
                    respuesta.Error?.Codigo ?? "E-AHO-BLOQUEOS-CONSULTA",
                    respuesta.Error?.Mensaje ?? "No se pudieron consultar los bloqueos de la cuenta.",
                    respuesta.Error?.EsTecnico ?? false),
            };
        }

        var d = respuesta.Datos;
        var salida = new ConsultarBloqueosCuentaRespuesta
        {
            Exito = true,
            CuentaAhorroId = d.CuentaAhorroId.ToString("D"),
            NumeroCuenta = d.NumeroCuenta,
            EstadoCuenta = d.EstadoCuenta,
            SaldoContableCentavos = d.SaldoContableCentavos,
            SaldoBloqueadoCentavos = d.SaldoBloqueadoCentavos,
            SaldoDisponibleCentavos = d.SaldoDisponibleCentavos,
        };

        foreach (var b in d.Bloqueos)
        {
            salida.Bloqueos.Add(MapearBloqueoResumen(b));
        }

        return salida;
    }

    private ServicioAplicarOrdenJudicialACuenta ResolverServicioOrdenJudicial(ServerCallContext context)
    {
        if (servicioOrdenJudicial is not null)
        {
            return servicioOrdenJudicial;
        }

        try
        {
            var resuelto = context.GetHttpContext()?.RequestServices?.GetService<ServicioAplicarOrdenJudicialACuenta>();
            if (resuelto is not null)
            {
                return resuelto;
            }
        }
        catch (InvalidOperationException)
        {
            // Invocación directa sin HttpContext en pruebas unitarias.
        }

        throw new InvalidOperationException("El servicio ServicioAplicarOrdenJudicialACuenta no está configurado.");
    }

    private static OrdenJudicialRespuesta RespuestaOrdenJudicialError(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static TrasladarFondosOrdenJudicialRespuesta RespuestaTrasladoError(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static OrdenJudicialRespuesta MapearOrdenJudicialRespuesta(
        SICAFIN.Aplicacion.Comun.RespuestaAplicacion<BloqueoAhorroDto> respuesta,
        string codigoDefecto,
        string mensajeDefecto)
    {
        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return RespuestaOrdenJudicialError(
                respuesta.Error?.Codigo ?? codigoDefecto,
                respuesta.Error?.Mensaje ?? mensajeDefecto,
                respuesta.Error?.EsTecnico ?? false);
        }

        return new OrdenJudicialRespuesta
        {
            Exito = true,
            Bloqueo = MapearBloqueoResumen(respuesta.Datos),
        };
    }

    private static BloqueoAhorroResumen MapearBloqueoResumen(BloqueoAhorroDto b) =>
        new()
        {
            BloqueoId = b.BloqueoId.ToString("D"),
            CuentaAhorroId = b.CuentaAhorroId.ToString("D"),
            NumeroCuenta = b.NumeroCuenta,
            Tipo = b.Tipo,
            Modalidad = b.Modalidad,
            MontoOrdenadoCentavos = b.MontoOrdenadoCentavos,
            ValorRetenidoCentavos = b.ValorRetenidoCentavos,
            LimitadoAlDisponible = b.LimitadoAlDisponible,
            AvisoSaldoDisponible = b.AvisoSaldoDisponible ?? string.Empty,
            Desde = b.Desde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Hasta = b.Hasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            Estado = b.Estado,
            OrdenNumero = b.OrdenNumero ?? string.Empty,
            OrdenAutoridad = b.OrdenAutoridad ?? string.Empty,
            OrdenRecibidaEnUtc = b.OrdenRecibidaEnUtc?.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture) ?? string.Empty,
            RatificacionNumero = b.RatificacionNumero ?? string.Empty,
            LevantamientoNumero = b.LevantamientoNumero ?? string.Empty,
            EstadoCuenta = b.EstadoCuenta,
            SaldoContableCentavos = b.SaldoContableCentavos,
            SaldoBloqueadoCentavos = b.SaldoBloqueadoCentavos,
            SaldoDisponibleCentavos = b.SaldoDisponibleCentavos,
            VencimientoEjecucionUafeUtc = b.VencimientoEjecucionUafeUtc?.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture) ?? string.Empty,
            VencimientoVigenciaUafeUtc = b.VencimientoVigenciaUafeUtc?.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture) ?? string.Empty,
            VencidaSinRatificacion = b.VencidaSinRatificacion,
            AvisoVencimiento = b.AvisoVencimiento ?? string.Empty,
            ArchivoOficioId = b.ArchivoOficioId?.ToString("D") ?? string.Empty,
            HuellaOficioSha256 = b.HuellaOficioSha256 ?? string.Empty,
        };

    private static (OficioDigitalEntrada? Oficio, string? CodigoError, string? MensajeError) ParsearOficioOpcional(
        ArchivoRespaldoSolicitud? proto)
    {
        if (proto is null)
        {
            return (null, null, null);
        }

        var respaldo = ParsearRespaldoProto(proto);
        if (respaldo.CodigoError is not null || respaldo.Respaldo is null)
        {
            return (null, respaldo.CodigoError ?? "E-CMP-ARCHIVO-ID", respaldo.MensajeError ?? "El oficio digital adjunto es inválido.");
        }

        var r = respaldo.Respaldo;
        return (
            new OficioDigitalEntrada(
                r.Nombre,
                r.Clasificacion,
                r.Contenido ?? ReadOnlyMemory<byte>.Empty,
                r.PoliticaRetencionId,
                string.IsNullOrWhiteSpace(r.Huella) ? null : r.Huella,
                r.TamanoBytes > 0 ? r.TamanoBytes : null,
                r.ConservarHasta,
                string.IsNullOrWhiteSpace(r.TipoDocumental) ? null : r.TipoDocumental),
            null,
            null);
    }

    private static LiquidarHaberesRespuesta RespuestaLiquidarError(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static PagarLiquidacionHaberesRespuesta RespuestaPagarLiquidacionError(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static async Task<ConsentimientoDatosRespuesta> EjecutarAsync(
        string? comandoIdTexto,
        string? personaIdTexto,
        ArchivoRespaldoSolicitud? respaldoProto,
        Func<Guid, Guid, DatosArchivoRespaldo?, Task<RespuestaConsentimientoDatos>> invocacion)
    {
        if (!Guid.TryParseExact(comandoIdTexto?.Trim(), "D", out var comandoId))
        {
            return RespuestaError("E-COM-COMANDO-ID", "El identificador del comando no tiene el formato UUID requerido.", esTecnico: false);
        }

        if (!Guid.TryParseExact(personaIdTexto?.Trim(), "D", out var personaId))
        {
            return RespuestaError("E-PER-PERSONA-REQUERIDA", "El identificador de la persona no tiene el formato UUID requerido.", esTecnico: false);
        }

        var respaldoParseado = ParsearRespaldoProto(respaldoProto);
        if (respaldoParseado.CodigoError is not null)
        {
            return RespuestaError(respaldoParseado.CodigoError, respaldoParseado.MensajeError!, esTecnico: false);
        }

        var respaldo = respaldoParseado.Respaldo;

        var resultado = await invocacion(comandoId, personaId, respaldo).ConfigureAwait(false);
        if (!resultado.Exito || resultado.Registro is null)
        {
            return RespuestaError(
                resultado.CodigoError ?? "E-PER-CONSENTIMIENTO",
                resultado.MensajeError ?? "No se pudo registrar el consentimiento de datos.",
                resultado.EsErrorTecnico);
        }

        var registro = resultado.Registro;
        return new ConsentimientoDatosRespuesta
        {
            Exito = true,
            ConsentimientoId = registro.ConsentimientoId.ToString("D"),
            PersonaId = registro.PersonaId.ToString("D"),
            Finalidad = registro.Finalidad,
            Otorgado = registro.Otorgado,
            FechaUtc = registro.FechaUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            ArchivoId = registro.ArchivoId?.ToString("D") ?? string.Empty,
        };
    }

    private static ConsentimientoDatosRespuesta RespuestaError(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static RegistrarPersonaRespuesta RespuestaPersonaError(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static ActualizarContactosPersonaRespuesta RespuestaContactosError(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static AdmitirSocioRespuesta RespuestaAdmitirSocioError(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static AbrirCuentaDeAhorroRespuesta RespuestaAbrirCuentaError(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private ServicioAdmitirSocio ResolverServicioAdmitirSocio(ServerCallContext context)
    {
        if (servicioAdmitirSocio is not null)
        {
            return servicioAdmitirSocio;
        }

        try
        {
            var resuelto = context.GetHttpContext()?.RequestServices?.GetService<ServicioAdmitirSocio>();
            if (resuelto is not null)
            {
                return resuelto;
            }
        }
        catch (InvalidOperationException)
        {
            // Invocación directa sin HttpContext en pruebas unitarias.
        }

        throw new InvalidOperationException("El servicio ServicioAdmitirSocio no está configurado.");
    }

    private ServicioAbrirCuentaDeAhorro ResolverServicioAbrirCuentaDeAhorro(ServerCallContext context)
    {
        if (servicioAbrirCuentaDeAhorro is not null)
        {
            return servicioAbrirCuentaDeAhorro;
        }

        try
        {
            var resuelto = context.GetHttpContext()?.RequestServices?.GetService<ServicioAbrirCuentaDeAhorro>();
            if (resuelto is not null)
            {
                return resuelto;
            }
        }
        catch (InvalidOperationException)
        {
            // Invocación directa sin HttpContext en pruebas unitarias.
        }

        throw new InvalidOperationException("El servicio ServicioAbrirCuentaDeAhorro no está configurado.");
    }

    private ServicioRegistrarEmpleadoOProveedor ResolverServicioRegistrarEmpleadoOProveedor(ServerCallContext context)
    {
        if (servicioRegistrarEmpleadoOProveedor is not null)
        {
            return servicioRegistrarEmpleadoOProveedor;
        }

        try
        {
            var resuelto = context.GetHttpContext()?.RequestServices?.GetService<ServicioRegistrarEmpleadoOProveedor>();
            if (resuelto is not null)
            {
                return resuelto;
            }
        }
        catch (InvalidOperationException)
        {
            // Invocación directa sin HttpContext en pruebas unitarias.
        }

        throw new InvalidOperationException("El servicio ServicioRegistrarEmpleadoOProveedor no está configurado.");
    }

    private ServicioDarDeBajaSocio ResolverServicioDarDeBajaSocio(ServerCallContext context)
    {
        if (servicioDarDeBajaSocio is not null)
        {
            return servicioDarDeBajaSocio;
        }

        try
        {
            var resuelto = context.GetHttpContext()?.RequestServices?.GetService<ServicioDarDeBajaSocio>();
            if (resuelto is not null)
            {
                return resuelto;
            }
        }
        catch (InvalidOperationException)
        {
            // Invocación directa sin HttpContext en pruebas unitarias.
        }

        throw new InvalidOperationException("El servicio ServicioDarDeBajaSocio no está configurado.");
    }

    private static DarDeBajaSocioRespuesta RespuestaDarDeBajaError(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static RolEmpleadoOProveedorRespuesta RespuestaRolEmpleadoOProveedorError(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Exito = false,
            Error = CrearError(codigo, mensaje, esTecnico),
        };

    private static RolEmpleadoOProveedorRespuesta MapearRespuestaRolEmpleadoOProveedor(
        SICAFIN.Aplicacion.Comun.RespuestaAplicacion<RolEmpleadoOProveedorDto> respuesta,
        string codigoDefecto,
        string mensajeDefecto)
    {
        if (respuesta.EsFallo || respuesta.Datos is null)
        {
            return RespuestaRolEmpleadoOProveedorError(
                respuesta.Error?.Codigo ?? codigoDefecto,
                respuesta.Error?.Mensaje ?? mensajeDefecto,
                respuesta.Error?.EsTecnico ?? false);
        }

        var d = respuesta.Datos;
        var salida = new RolEmpleadoOProveedorRespuesta
        {
            Exito = true,
            TipoRol = d.TipoRol,
            PendienteDebidaDiligencia = d.PendienteDebidaDiligencia,
            AvisoOficialCumplimiento = d.AvisoOficialCumplimiento,
        };

        if (d.Empleado is { } e)
        {
            salida.Empleado = new EmpleadoResumen
            {
                EmpleadoId = e.EmpleadoId.ToString("D"),
                PersonaId = e.PersonaId.ToString("D"),
                Cargo = e.Cargo,
                SueldoMensualCentavos = e.SueldoMensualCentavos,
                AfiliadoIess = e.AfiliadoIess,
                FechaIngreso = e.FechaIngreso.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                FechaSalida = e.FechaSalida?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
                Activo = e.Activo,
            };
        }

        if (d.Proveedor is { } p)
        {
            salida.Proveedor = new ProveedorResumen
            {
                ProveedorId = p.ProveedorId.ToString("D"),
                PersonaId = p.PersonaId.ToString("D"),
                BienOServicio = p.BienOServicio,
                EsFondeador = p.EsFondeador,
                Estado = p.Estado,
            };
        }

        return salida;
    }

    private static (ArchivoAdmisionEntrada? Archivo, string? CodigoError, string? MensajeError) ParsearArchivoAdmision(
        ArchivoRespaldoSolicitud? proto,
        string codigoFaltante,
        string mensajeFaltante)
    {
        if (proto is null)
        {
            return (null, codigoFaltante, mensajeFaltante);
        }

        var respaldo = ParsearRespaldoProto(proto);
        if (respaldo.CodigoError is not null || respaldo.Respaldo is null)
        {
            return (null, respaldo.CodigoError ?? codigoFaltante, respaldo.MensajeError ?? mensajeFaltante);
        }

        var r = respaldo.Respaldo;
        return (
            new ArchivoAdmisionEntrada(
                r.Nombre,
                r.Clasificacion,
                r.Contenido ?? ReadOnlyMemory<byte>.Empty,
                r.PoliticaRetencionId,
                string.IsNullOrWhiteSpace(r.Huella) ? null : r.Huella,
                r.TamanoBytes > 0 ? r.TamanoBytes : null,
                r.ConservarHasta,
                string.IsNullOrWhiteSpace(r.TipoDocumental) ? null : r.TipoDocumental),
            null,
            null);
    }

    private static bool TryParsearGuidOpcional(string? texto, out Guid? valor)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            valor = null;
            return true;
        }

        var ok = Guid.TryParseExact(texto.Trim(), "D", out var parsed) && parsed != Guid.Empty;
        valor = ok ? parsed : null;
        return ok;
    }

    private static Error CrearError(string codigo, string mensaje, bool esTecnico) =>
        new()
        {
            Codigo = codigo,
            Mensaje = mensaje,
            Tipo = esTecnico ? TipoError.Tecnico : TipoError.Funcional,
        };

    private static ConsentimientoResumen MapearConsentimientoResumen(ConsentimientoConsultado item) =>
        new()
        {
            ConsentimientoId = item.ConsentimientoId.ToString("D"),
            PersonaId = item.PersonaId.ToString("D"),
            Finalidad = item.Finalidad,
            Otorgado = item.Otorgado,
            FechaUtc = item.FechaUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            ArchivoId = item.ArchivoId?.ToString("D") ?? string.Empty,
            NombreArchivo = item.NombreArchivo ?? string.Empty,
            Huella = item.Huella ?? string.Empty,
            TamanoBytes = item.TamanoBytes ?? 0,
        };

    private static PersonaResumen MapearPersonaResumen(PersonaRegistradaDto persona)
    {
        var dto = new PersonaResumen
        {
            PersonaId = persona.PersonaId.ToString("D"),
            TipoPersona = persona.TipoPersona,
            TipoIdentificacion = persona.TipoIdentificacion,
            Identificacion = persona.Identificacion,
            Nombres = persona.Nombres,
            Apellidos = persona.Apellidos ?? string.Empty,
            RazonSocial = persona.RazonSocial ?? string.Empty,
            FechaNacimiento = persona.FechaNacimiento.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Genero = persona.Genero,
            EstadoCivil = persona.EstadoCivil,
            Nacionalidad = persona.Nacionalidad,
            PaisNacimiento = persona.PaisNacimiento,
            NivelInstruccion = persona.NivelInstruccion,
            ActividadSujeto = persona.ActividadSujeto,
            ActividadEconomica = persona.ActividadEconomica,
            IngresoMensualCentavos = persona.IngresoMensualCentavos,
            OrigenFondos = persona.OrigenFondos ?? string.Empty,
            RucPersonaNatural = persona.RucPersonaNatural ?? string.Empty,
            EnRegistroEmprendimiento = persona.EnRegistroEmprendimiento,
            RegistradoEnUtc = persona.RegistradoEnUtc.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffZ", CultureInfo.InvariantCulture),
            SocioId = persona.SocioId?.ToString("D") ?? string.Empty,
            NumeroSocio = persona.NumeroSocio ?? string.Empty,
            EstadoSocio = persona.EstadoSocio ?? string.Empty,
        };

        if (persona.EsPep is { } esPep)
        {
            dto.EsPep = esPep;
        }

        foreach (var d in persona.Direcciones)
        {
            dto.Direcciones.Add(new DireccionPersonaResumen
            {
                DireccionId = d.DireccionId.ToString("D"),
                ParroquiaId = d.ParroquiaId,
                Tipo = d.Tipo,
                Direccion = d.Direccion,
                Referencia = d.Referencia ?? string.Empty,
                VigenteDesde = d.VigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                VigenteHasta = d.VigenteHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            });
        }

        foreach (var c in persona.Contactos)
        {
            dto.Contactos.Add(new ContactoPersonaResumen
            {
                ContactoId = c.ContactoId.ToString("D"),
                Tipo = c.Tipo,
                Valor = c.Valor,
                Principal = c.Principal,
            });
        }

        foreach (var r in persona.Relaciones)
        {
            var rel = new RelacionPersonaResumen
            {
                RelacionId = r.RelacionId.ToString("D"),
                PersonaOrigenId = r.PersonaOrigenId.ToString("D"),
                PersonaDestinoId = r.PersonaDestinoId.ToString("D"),
                TipoRelacionId = r.TipoRelacionId.ToString("D"),
                VigenteDesde = r.VigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                VigenteHasta = r.VigenteHasta?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty,
            };
            if (r.Grado is { } g)
            {
                rel.Grado = g;
            }

            if (r.PorcentajeMillonesimas is { } pct)
            {
                rel.PorcentajeMillonesimas = pct;
            }

            dto.Relaciones.Add(rel);
        }

        return dto;
    }

    private static (DatosArchivoRespaldo? Respaldo, string? CodigoError, string? MensajeError) ParsearRespaldoProto(
        ArchivoRespaldoSolicitud? respaldoProto)
    {
        if (respaldoProto is null)
        {
            return (null, null, null);
        }

        if (!Guid.TryParseExact(respaldoProto.PoliticaRetencionId?.Trim(), "D", out var politicaId))
        {
            return (null, "E-CMP-POLITICA-RETENCION", "La política de retención documental no tiene el formato UUID requerido.");
        }

        DateOnly? conservarHasta = null;
        if (!string.IsNullOrWhiteSpace(respaldoProto.ConservarHasta))
        {
            if (!TryParsearFecha(respaldoProto.ConservarHasta, out var fecha))
            {
                return (null, "E-CMP-FECHA-INVALIDA", "La fecha de conservación debe expresarse en formato AAAA-MM-DD.");
            }

            conservarHasta = fecha;
        }

        return (
            new DatosArchivoRespaldo(
                respaldoProto.Nombre,
                respaldoProto.TipoDocumental,
                respaldoProto.Clasificacion,
                respaldoProto.Huella,
                respaldoProto.TamanoBytes,
                politicaId,
                conservarHasta,
                respaldoProto.Contenido.IsEmpty ? null : respaldoProto.Contenido.Memory),
            null,
            null);
    }

    private static bool TryParsearFecha(string? texto, out DateOnly fecha) =>
        DateOnly.TryParseExact(
            texto?.Trim(),
            "yyyy-MM-dd",
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out fecha);

    private static bool TryParsearFechaOpcional(string? texto, out DateOnly? fecha)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            fecha = null;
            return true;
        }

        var ok = TryParsearFecha(texto, out var parsed);
        fecha = ok ? parsed : null;
        return ok;
    }
}
