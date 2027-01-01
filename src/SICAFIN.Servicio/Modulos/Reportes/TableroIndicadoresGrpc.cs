using System.Globalization;
using Grpc.Core;
using SICAFIN.Aplicacion.Puertos.Reportes;
using SICAFIN.Aplicacion.Reportes;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Reportes;

namespace SICAFIN.Servicio.Modulos.Reportes;

/// <summary>Expone consultas agregadas y autorizadas del tablero.</summary>
public sealed class TableroIndicadoresGrpc(ServicioObtenerResumenTableroPorRol? servicio) : ServicioTableroIndicadores.ServicioTableroIndicadoresBase
{
    public override async Task<ResumenTableroRespuesta> ObtenerResumenTableroPorRol(ResumenTableroSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        if (servicio is null)
        {
            return Fallo("E-REP-TABLERO-SERVICIO", "El servicio del tablero no está disponible.", esTecnico: true);
        }

        var resultado = await servicio.Consultar(request.FechaDesde, request.FechaHasta, request.Preset,
            request.BloquesSolicitados, context.CancellationToken).ConfigureAwait(false);
        if (resultado.EsFallo)
        {
            return Fallo(resultado.Error.Codigo, resultado.Error.Mensaje, resultado.Error.EsTecnico);
        }

        if (resultado.Datos is not { } datos)
        {
            return Fallo("E-REP-TABLERO-SERVICIO", "El servicio del tablero no devolvió datos.", esTecnico: true);
        }

        var respuesta = new ResumenTableroRespuesta
        {
            Exito = true,
            FechaDesde = datos.FechaDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            FechaHasta = datos.FechaHasta.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            Agrupacion = datos.Agrupacion,
            RolPrincipal = datos.RolPrincipal,
        };
        respuesta.Bloques.AddRange(datos.Bloques.Select(Mapear));
        respuesta.ErroresBloques.AddRange(datos.ErroresBloques.Select(e => new ErrorBloqueTablero { Clave = e.Clave, Mensaje = e.Mensaje }));
        respuesta.HayAlertas = respuesta.ErroresBloques.Count > 0;
        respuesta.ResumenAlertas = respuesta.HayAlertas ? "Hay bloques pendientes de actualizar." : string.Empty;
        return respuesta;
    }

    private static ResumenTableroRespuesta Fallo(string codigo, string mensaje, bool esTecnico) =>
        new() { Error = new Error { Codigo = codigo, Mensaje = mensaje, Tipo = esTecnico ? TipoError.Tecnico : TipoError.Funcional } };

    private static BloqueTableroDatos Mapear(BloqueTableroPorRolDto dto)
    {
        var bloque = new BloqueTableroDatos
        {
            Clave = dto.Clave,
            MostrarIrAVentanilla = dto.MostrarIrAVentanilla,
            Titulo = dto.Clave switch
            {
                "TURNO_Y_PROYECCION" => "Mi caja",
                "SUPERVISION_CAJA" => "Supervisión de caja",
                "SOCIOS" => "Socios",
                "RESUMEN_AHORROS" => "Ahorros",
                "RESUMEN_CARTERA" => "Análisis de cartera",
                "FLUJO_FINANCIERO" => "Movimiento financiero",
                "MORA_Y_VENCIMIENTOS" => "Seguimiento y vencimientos",
                "RANKING_AHORROS" => "Top 5 socios con mayor ahorro",
                "CONTABILIDAD_Y_TESORERIA" => "Contabilidad y Tesorería",
                "CUMPLIMIENTO_PLA" => "Prevención de lavado y cumplimiento",
                "GOBIERNO_Y_DERECHOS" => "Gobierno y protección de datos",
                "AUDITORIA_Y_SEGURIDAD" => "Auditoría y seguridad",
                _ => dto.Clave,
            },
        };
        bloque.Kpis.AddRange(dto.Datos.Indicadores.Select(i => new KpiTableroDatos
        {
            Clave = i.Clave,
            Etiqueta = i.Etiqueta,
            ValorNumerico = i.Valor,
            Unidad = i.Unidad,
            TextoValor = Formatear(i),
            Subtexto = SubtextoKpi(i.Clave),
            Acento = AcentoKpi(i.Clave),
        }));
        foreach (var origen in dto.Datos.Series)
        {
            var serie = new SerieTableroDatos
            {
                Clave = origen.Clave,
                Titulo = origen.Titulo,
                Subtitulo = SubtituloSerie(origen.Clave),
                Tipo = origen.Tipo,
                Unidad = origen.Unidad,
            };
            serie.Puntos.AddRange(origen.Puntos.Select(p => new PuntoTableroDatos
            {
                Etiqueta = origen.Tipo == "DONA" ? HumanizarEtiqueta(p.Etiqueta ?? string.Empty) : (p.Etiqueta ?? string.Empty),
                Valor = p.Valor,
                ValorSecundario = p.ValorSecundario,
                ValorTerciario = p.ValorTerciario,
                Cantidad = p.Cantidad,
                Categoria = string.IsNullOrWhiteSpace(p.Categoria) ? HumanizarEtiqueta(p.Etiqueta ?? string.Empty) : HumanizarEtiqueta(p.Categoria),
            }));
            if (origen.Tipo == "DONA")
            {
                var total = origen.Puntos.Sum(static p => Math.Max(0L, p.Valor));
                serie.TextoCentro = origen.Unidad == "USD"
                    ? FormatearDolares(total)
                    : total.ToString("N0", CultureInfo.InvariantCulture);
                serie.SubCentro = SubCentroDona(origen.Clave);
            }
            bloque.Series.Add(serie);
        }

        bloque.Ranking.AddRange(dto.Datos.Ranking.Select(f => new FilaRankingTablero
        {
            Posicion = f.Posicion,
            Nombre = f.Nombre,
            MontoCentavos = f.MontoCentavos,
        }));
        bloque.TramosMora.AddRange(dto.Datos.TramosMora.Select(f => new FilaMoraTramo
        {
            Rango = f.Rango,
            Creditos = f.Creditos,
            MontoCentavos = f.MontoCentavos,
            PorcentajeBps = f.PorcentajeBps,
            Severidad = f.Severidad,
        }));
        return bloque;
    }

    private static string SubtextoKpi(string clave) => clave switch
    {
        "SALDO_CAJA_ACTUAL" or "TURNOS_ABIERTOS" or "CIERRES_PENDIENTES" => "Estado del turno",
        "OPERACIONES_DIA" or "INGRESOS_DIA" or "SALIDAS_DIA" => "Movimiento de hoy",
        "PROYECCION_7_DIAS" => "Estimación próximos 7 días",
        "SOCIOS_ACTIVOS" or "AHORRO_ACTIVO" or "CAPITAL_PENDIENTE" or "USUARIOS_ACTIVOS" => "Estado actual",
        "ALTAS_PERIODO" or "ENTRADAS" or "SALIDAS" or "FLUJO_NETO" => "Período seleccionado",
        "CARTERA_VENCIDA" or "DEUDA_MORA" or "CREDITOS_MORA" or "DIAS_MORA_PROMEDIO" => "Requiere seguimiento",
        "SOCIOS_EN_MORA_BPS" => "Proporción del padrón",
        "VENCIMIENTOS_7_DIAS" or "INVERSIONES_POR_VENCER" => "Próximos vencimientos",
        "ALERTAS_CUMPLIMIENTO_ABIERTAS" or "ALERTAS_LAVADO_ABIERTAS" or "ROS_PENDIENTES" or "INCIDENTES_ABIERTOS" => "Atención requerida",
        "DERECHOS_PENDIENTES" or "HALLAZGOS_ABIERTOS" or "ASIENTOS_PENDIENTES" => "En gestión",
        _ => "Resumen vigente",
    };

    private static string AcentoKpi(string clave) => clave switch
    {
        "CARTERA_VENCIDA" or "DEUDA_MORA" or "CREDITOS_MORA" or "SALIDAS" or "SALIDAS_DIA"
            or "ALERTAS_CUMPLIMIENTO_ABIERTAS" or "ALERTAS_LAVADO_ABIERTAS" or "INCIDENTES_ABIERTOS" => "error",
        "AHORRO_ACTIVO" or "SOCIOS_ACTIVOS" or "ENTRADAS" or "INGRESOS_DIA" or "FLUJO_NETO" or "ALTAS_PERIODO" => "exito",
        "CIERRES_PENDIENTES" or "DOBLE_FIRMA_PENDIENTE" or "VENCIMIENTOS_7_DIAS" or "ROS_PENDIENTES"
            or "DERECHOS_PENDIENTES" or "HALLAZGOS_ABIERTOS" or "ASIENTOS_PENDIENTES" or "INVERSIONES_POR_VENCER" => "advertencia",
        _ => "primario",
    };

    private static string SubtituloSerie(string clave) => clave switch
    {
        "EVOLUCION_FLUJO" => "Flujo neto acumulado del período.",
        "FLUJO" => "Entradas, salidas y flujo neto por intervalo.",
        "ALTAS" => "Registros de socios en el período.",
        "COMPOSICION_SOCIOS" => "Distribución actual por estado.",
        "DESEMBOLSOS" => "Capital desembolsado en los últimos 12 meses.",
        "COMPOSICION_CARTERA" => "Capital pendiente según estado de cartera.",
        "CALIDAD_CARTERA" => "Créditos activos por condición de pago.",
        "CAPITAL_POR_PRODUCTO" => "Saldo de capital agrupado por producto.",
        "RECUPERACION_CRONOGRAMA" => "Capital pagado frente al pendiente.",
        "DISTRIBUCION_CALIFICACION" => "Último informe de calificación registrado.",
        "INGRESOS_GASTOS" => "Asientos aprobados en cuentas de resultado.",
        "ALERTAS_ESTADO" => "Distribución de alertas de cumplimiento.",
        _ => string.Empty,
    };

    private static string SubCentroDona(string clave) => clave switch
    {
        "COMPOSICION_CARTERA" => "Cartera total",
        "COMPOSICION_SOCIOS" => "Socios",
        "CALIDAD_CARTERA" => "Créditos",
        "RECUPERACION_CRONOGRAMA" => "Cronograma",
        "ALERTAS_ESTADO" => "Alertas",
        _ => "Total",
    };

    private static string HumanizarEtiqueta(string texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return "Sin clasificar";
        }

        var limpio = texto.Trim().Replace('_', ' ');
        if (limpio.Length <= 2)
        {
            return limpio.ToUpperInvariant();
        }

        var cultura = CultureInfo.GetCultureInfo("es-EC");
        return char.ToUpper(limpio[0], cultura) + limpio[1..].ToLower(cultura);
    }

    private static string FormatearDolares(long centavos) =>
        "$ " + (centavos / 100m).ToString("N2", CultureInfo.InvariantCulture);

    private static string Formatear(IndicadorTableroAgregado indicador) => indicador.Unidad switch
    {
        "USD" => FormatearDolares(indicador.Valor),
        "BPS" => (indicador.Valor / 100m).ToString("N2", CultureInfo.InvariantCulture) + " %",
        "DIAS" => indicador.Valor.ToString("N0", CultureInfo.InvariantCulture) + " días",
        _ => indicador.Valor.ToString("N0", CultureInfo.InvariantCulture),
    };
}
