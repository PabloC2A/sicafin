using System.Globalization;
using Google.Protobuf;
using Grpc.Core;
using SICAFIN.Aplicacion.D3;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D3;

namespace SICAFIN.Servicio.Modulos.D3;

/// <summary>
/// Adaptador gRPC del módulo D3 Socios (<c>SCRUM-39 / CU-D3.1</c> y <c>SCRUM-40 / CU-D3.2</c>);
/// valida la sintaxis de transporte y delega la lógica transaccional en la capa de Aplicación.
/// </summary>
public sealed class SociosGrpc(
    ServicioRegistrarConsentimientoDeDatos servicioConsentimientos,
    ServicioRegistrarPersona servicioPersonas) : ServicioSocios.ServicioSociosBase
{
    /// <summary>Registra el otorgamiento de consentimiento con respaldo digital firmado (CA-1).</summary>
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

    /// <summary>Registra una revocatoria inmutable sin eliminar el otorgamiento previo (CA-2).</summary>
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

    /// <summary>Consulta el historial cronológico de consentimientos de una persona (CA-1, CA-2).</summary>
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

    /// <summary>Busca una persona por su identificación para editar sus contactos (SCRUM-39 / CA-2).</summary>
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

    /// <summary>Registra una persona única con dirección, contactos, relaciones y consentimiento inicial (SCRUM-39).</summary>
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

    /// <summary>Agrega nuevos contactos a una persona ya registrada (SCRUM-39 / Flujo 2a, CA-2).</summary>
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
