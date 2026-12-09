using System.Globalization;
using Grpc.Core;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.PrevencionLavado;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D11;
using SICAFIN.Servicio.Modulos.Comun;

namespace SICAFIN.Servicio.Modulos.PrevencionLavado;

public sealed partial class PrevencionDeLavadoGrpc
{
    private static readonly string[] RolesConsultaLavado =
        ["OFICIAL_CUMPLIMIENTO", "ADMINISTRADOR_SISTEMA", "AUDITOR"];

    private static readonly string[] PermisosConsultaLavado =
    [
        ServicioMantenerListasFactoresYSenalesDeAlerta.PermisoMantener,
        "d11.analizar_alerta",
        "d11.aplicar_debida_diligencia",
    ];

    /// <summary>
    /// Consulta las listas de control, factores de riesgo y señales de alerta registradas en prevención de lavado.
    /// </summary>
    public override async Task<ConsultarElementosDeLavadoRespuesta> ConsultarElementosDeLavado(
        ConsultarElementosDeLavadoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (ejecutorConsultas is not null)
        {
            var autorizacion = await ejecutorConsultas.AutorizarParaServicioAsync(
                EjecutorConsultaAutorizada.PoliticaAlgunoDe(
                    "No cuenta con autorización vigente para consultar elementos de prevención de lavado.",
                    RolesConsultaLavado,
                    PermisosConsultaLavado),
                context.CancellationToken).ConfigureAwait(false);
            if (autorizacion.EsFallo)
            {
                return new ConsultarElementosDeLavadoRespuesta
                {
                    Exito = false,
                    Error = new Error
                    {
                        Codigo = autorizacion.Error!.Codigo,
                        Mensaje = autorizacion.Error.Mensaje,
                        Tipo = autorizacion.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional,
                    },
                };
            }
        }

        string? dimensionTexto = null;
        if (request.Dimension != DimensionFactorRiesgoContrato.DimensionFactorRiesgoNoEspecificada)
        {
            dimensionTexto = TraducirDimension(request.Dimension);
            if (dimensionTexto is null)
            {
                return new ConsultarElementosDeLavadoRespuesta
                {
                    Exito = false,
                    Error = new Error
                    {
                        Codigo = "E-PLA-FACTOR-DIMENSION",
                        Mensaje = "La dimensión indicada para el filtro no es válida.",
                        Tipo = TipoError.Funcional,
                    },
                };
            }
        }

        DateOnly? fechaDesde = null;
        if (!string.IsNullOrWhiteSpace(request.FechaVersionDesde))
        {
            if (!DateOnly.TryParseExact(
                request.FechaVersionDesde.Trim(),
                "yyyy-MM-dd",
                CultureInfo.InvariantCulture,
                DateTimeStyles.None,
                out var fechaParseada))
            {
                return new ConsultarElementosDeLavadoRespuesta
                {
                    Exito = false,
                    Error = new Error
                    {
                        Codigo = "E-PLA-LISTA-VERSION",
                        Mensaje = "La fecha de versión desde debe tener formato yyyy-MM-dd.",
                        Tipo = TipoError.Funcional,
                    },
                };
            }

            fechaDesde = fechaParseada;
        }

        var ejecutor = ConsultasGrpcComun.ResolverConsultas(consultas, context);
        if (ejecutor is null)
        {
            return new ConsultarElementosDeLavadoRespuesta { Exito = true };
        }

        var patron = ConsultasGrpcComun.NormalizarFiltroLike(request.FiltroTexto);

        var listas = await ejecutor.Consultar<FilaListaControl>(
            """
            SELECT lista_id AS ListaId,
                   fuente AS Fuente,
                   fecha_version AS FechaVersion
            FROM pla_lista_control
            WHERE (@fechaDesde IS NULL OR fecha_version >= @fechaDesde)
              AND (@patron IS NULL OR fuente LIKE @patron ESCAPE '\')
            ORDER BY fecha_version DESC, fuente ASC
            LIMIT @limite;
            """,
            new
            {
                fechaDesde,
                patron,
                limite = ConsultasGrpcComun.LimiteConsultaFilas,
            },
            context.CancellationToken).ConfigureAwait(false);

        var factores = await ejecutor.Consultar<FilaFactorRiesgo>(
            """
            SELECT factor_id AS FactorId,
                   dimension AS Dimension,
                   descripcion AS Descripcion,
                   peso AS PesoMillonesimas,
                   metodologia_version AS MetodologiaVersion
            FROM pla_factor_riesgo
            WHERE (@dimension IS NULL OR dimension = @dimension)
              AND (@patron IS NULL OR dimension LIKE @patron ESCAPE '\' OR descripcion LIKE @patron ESCAPE '\')
            ORDER BY metodologia_version DESC, dimension ASC, descripcion ASC
            LIMIT @limite;
            """,
            new
            {
                dimension = dimensionTexto,
                patron,
                limite = ConsultasGrpcComun.LimiteConsultaFilas,
            },
            context.CancellationToken).ConfigureAwait(false);

        var senales = await ejecutor.Consultar<FilaSenalAlerta>(
            """
            SELECT senal_id AS SenalId,
                   codigo AS Codigo,
                   descripcion AS Descripcion,
                   tipologia AS Tipologia
            FROM pla_senal_alerta
            WHERE (@patron IS NULL
                   OR codigo LIKE @patron ESCAPE '\'
                   OR descripcion LIKE @patron ESCAPE '\'
                   OR tipologia LIKE @patron ESCAPE '\')
            ORDER BY codigo ASC
            LIMIT @limite;
            """,
            new
            {
                patron,
                limite = ConsultasGrpcComun.LimiteConsultaFilas,
            },
            context.CancellationToken).ConfigureAwait(false);

        var respuesta = new ConsultarElementosDeLavadoRespuesta { Exito = true };
        respuesta.ListasControl.AddRange(listas.Select(l => new ListaControlResumen
        {
            ListaId = l.ListaId.ToString("D"),
            Fuente = l.Fuente,
            FechaVersion = l.FechaVersion.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        }));
        respuesta.FactoresRiesgo.AddRange(factores.Select(f => new FactorRiesgoResumen
        {
            FactorId = f.FactorId.ToString("D"),
            Dimension = TraducirDimensionAContrato(f.Dimension),
            Descripcion = f.Descripcion,
            Peso = new Tasa { Millonesimas = f.PesoMillonesimas },
            MetodologiaVersion = f.MetodologiaVersion,
        }));
        respuesta.SenalesAlerta.AddRange(senales.Select(s => new SenalAlertaResumen
        {
            SenalId = s.SenalId.ToString("D"),
            Codigo = s.Codigo,
            Descripcion = s.Descripcion,
            Tipologia = s.Tipologia,
        }));
        return respuesta;
    }

    private static DimensionFactorRiesgoContrato TraducirDimensionAContrato(string dimension) => dimension switch
    {
        "CONTRAPARTE" => DimensionFactorRiesgoContrato.DimensionFactorRiesgoContraparte,
        "PRODUCTO" => DimensionFactorRiesgoContrato.DimensionFactorRiesgoProducto,
        "CANAL" => DimensionFactorRiesgoContrato.DimensionFactorRiesgoCanal,
        "GEOGRAFIA" => DimensionFactorRiesgoContrato.DimensionFactorRiesgoGeografia,
        _ => DimensionFactorRiesgoContrato.DimensionFactorRiesgoNoEspecificada,
    };

    private sealed class FilaListaControl
    {
        public Guid ListaId { get; init; }
        public string Fuente { get; init; } = string.Empty;
        public DateOnly FechaVersion { get; init; }
    }

    private sealed class FilaFactorRiesgo
    {
        public Guid FactorId { get; init; }
        public string Dimension { get; init; } = string.Empty;
        public string Descripcion { get; init; } = string.Empty;
        public long PesoMillonesimas { get; init; }
        public int MetodologiaVersion { get; init; }
    }

    private sealed class FilaSenalAlerta
    {
        public Guid SenalId { get; init; }
        public string Codigo { get; init; } = string.Empty;
        public string Descripcion { get; init; } = string.Empty;
        public string Tipologia { get; init; } = string.Empty;
    }
}
