using System.Globalization;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;

namespace SICAFIN.Escritorio.Pantallas;

public partial class PantallaParametrosYFeriadosViewModel
{
    [RelayCommand]
    private Task ConsultarParametrosAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseFechaIsoOpcional(FechaConsultaParametros, out var fecha))
        {
            AvisarError("La fecha de consulta debe usar formato DD/MM/AAAA.");
            return Task.CompletedTask;
        }

        return LeerAsync(
            token => Cliente.ConsultarParametrosNormativosAsync(
                new ConsultarParametrosNormativosSolicitud
                {
                    Codigo = FiltroCodigo.Trim(),
                    SoloVigentes = SoloVigentesParametros,
                    FechaConsulta = fecha,
                },
                deadline: Plazo(),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                TablaParametros.Cargar(r.Parametros.Select(p => new FilaTexto(
                    p.Codigo,
                    p.Valor.ToString(CultureInfo.InvariantCulture),
                    p.Unidad,
                    FechaVisible.Formatear(p.VigenteDesde),
                    FechaVisible.Formatear(p.VigenteHasta),
                    p.ParametroId)));
                OnPropertyChanged(nameof(CantidadNormativos));
                if (r.Parametros.FirstOrDefault() is { } primero)
                {
                    Canal.Operativo.UltimoParametroNormativoId = primero.ParametroId;
                }

                AvisarExito($"Se encontraron {r.Parametros.Count} parámetro(s) normativo(s).");
            },
            "No se pudieron consultar los parámetros normativos.",
            ct,
            TablaParametros.Limpiar);
    }

    [RelayCommand]
    private async Task VersionarParametroAsync(CancellationToken ct)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(CodigoParametro)
            || !FormatosOperativos.TryParseEnteroLargo(ValorParametroTexto, long.MinValue + 1, long.MaxValue, out var valor)
            || string.IsNullOrWhiteSpace(UnidadParametro)
            || !FormatosOperativos.TryParseFechaIso(VigenteDesdeParametro, out var desde)
            || !FormatosOperativos.TryParseUuid(ArticuloParametroId, out var articulo)
            || !FormatosOperativos.TryParseUuidOpcional(ParametroSuperiorId, out var superior))
        {
            AvisarError("Verifique código, valor entero, unidad, fecha vigente (DD/MM/AAAA) y identificador de artículo.");
            return;
        }

        var solicitud = new VersionarParametroNormativoSolicitud
        {
            Codigo = CodigoParametro.Trim(),
            Valor = valor,
            Unidad = UnidadParametro.Trim(),
            VigenteDesde = desde,
            ArticuloId = articulo.ToString("D"),
            ParametroSuperiorId = superior,
            SentidoValidacion = SentidoValidacion switch
            {
                "Máximo" => "MAXIMO",
                "Mínimo" => "MINIMO",
                _ => string.Empty,
            },
        };

        await EscribirAsync(
            "D12.VersionarParametroNormativo",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.VersionarParametroNormativoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Parametro is not null ? null : ErrorPorDefecto(r.Error, "No se pudo versionar el parámetro normativo."),
            r =>
            {
                Canal.Operativo.UltimoParametroNormativoId = r.Parametro.ParametroId;
                ResumenOperacion = $"Parámetro {r.Parametro.Codigo} = {r.Parametro.Valor} {r.Parametro.Unidad} desde {FechaVisible.Formatear(r.Parametro.VigenteDesde)}.";
                AvisarExito("Parámetro normativo versionado.");
                CerrarFormularioFlotanteAlExito();
            },
            ct);
    }

    [RelayCommand]
    private async Task FijarTasaMaximaAsync(CancellationToken ct)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(SegmentoId, out var segmento)
            || !FormatosOperativos.TryParsePorcentajeMillonesimas(TasaMaxTexto, out var tasa)
            || !FormatosOperativos.TryParseFechaIso(TasaMaxDesde, out var desde)
            || !FormatosOperativos.TryParseUuid(TasaMaxNormaId, out var norma)
            || !FormatosOperativos.TryParseUuidOpcional(TasaMaxArticuloId, out var articulo))
        {
            AvisarError("Verifique segmento, tasa (%), fecha (DD/MM/AAAA) y norma de respaldo.");
            return;
        }

        var solicitud = new FijarTasaMaximaSegmentoSolicitud
        {
            SegmentoId = segmento.ToString("D"),
            TasaEfectivaMaximaMillonesimas = tasa,
            VigenteDesde = desde,
            NormaId = norma.ToString("D"),
            ArticuloId = articulo,
        };

        var confirmado = false;
        await EscribirAsync(
            "D12.FijarTasaMaximaSegmento",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.FijarTasaMaximaSegmentoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.TasaMaxima is not null ? null : ErrorPorDefecto(r.Error, "No se pudo fijar la tasa máxima del segmento."),
            r =>
            {
                ResumenOperacion = $"Tasa máxima {FormatosOperativos.FormatearPorcentaje(r.TasaMaxima.TasaEfectivaMaximaMillonesimas)} para segmento {r.TasaMaxima.CodigoSegmento} desde {FechaVisible.Formatear(r.TasaMaxima.VigenteDesde)}.";
                AvisarExito("Tasa máxima fijada.");
                confirmado = true;
                CerrarFormularioFlotanteAlExito();
            },
            ct);

        if (confirmado && !ct.IsCancellationRequested)
        {
            await RecargarTrasGuardarAsync(ct);
        }
    }

    [RelayCommand]
    private async Task RegistrarMedidaAlivioAsync(CancellationToken ct)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(AlivioNormaId, out var norma)
            || string.IsNullOrWhiteSpace(AlivioCodigoReporte)
            || !FormatosOperativos.TryParseFechaIso(AlivioDesde, out var desde)
            || !FormatosOperativos.TryParseFechaIso(AlivioHasta, out var hasta)
            || !FormatosOperativos.TryParseFechaIso(AlivioReportarHasta, out var reportarHasta))
        {
            AvisarError("Verifique norma aplicable, código de reporte y fechas de la medida de alivio (DD/MM/AAAA).");
            return;
        }

        var solicitud = new RegistrarMedidaAlivioSolicitud
        {
            NormaId = norma.ToString("D"),
            CodigoReporte = AlivioCodigoReporte.Trim(),
            AplicableDesde = desde,
            AplicableHasta = hasta,
            ReportarHasta = reportarHasta,
        };
        if (!string.IsNullOrWhiteSpace(AlivioTerritoriosTexto))
        {
            foreach (var linea in AlivioTerritoriosTexto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                var partes = linea.Split('|', StringSplitOptions.TrimEntries);
                if (partes.Length != 3)
                {
                    AvisarError("Cada territorio de alivio debe usar formato: provincia_codigo|canton_codigo|parroquia_codigo");
                    return;
                }

                solicitud.Territorios.Add(new TerritorioAlivioDatos
                {
                    ProvinciaId = partes[0],
                    CantonId = partes[1],
                    ParroquiaId = partes[2],
                });
            }
        }

        var confirmado = false;
        await EscribirAsync(
            "D12.RegistrarMedidaAlivio",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.RegistrarMedidaAlivioAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Medida is not null ? null : ErrorPorDefecto(r.Error, "No se pudo registrar la medida de alivio."),
            r =>
            {
                ResumenOperacion = $"Medida de alivio {r.Medida.CodigoReporte} registrada ({r.Medida.AplicableDesde}..{r.Medida.AplicableHasta}).";
                AvisarExito("Medida de alivio registrada.");
                confirmado = true;
                CerrarFormularioFlotanteAlExito();
            },
            ct);

        if (confirmado && !ct.IsCancellationRequested)
        {
            await RecargarTrasGuardarAsync(ct);
        }
    }

    [RelayCommand]
    private async Task VersionarRequisitoCargoAsync(CancellationToken ct)
    {
        if (!PuedeEscribir)
        {
            return;
        }

        if (!FormatosOperativos.TryParseUuid(ReqGrupoId, out var grupo)
            || string.IsNullOrWhiteSpace(ReqCargo)
            || string.IsNullOrWhiteSpace(ReqTexto)
            || !FormatosOperativos.TryParseFechaIso(ReqDesde, out var desde)
            || !FormatosOperativos.TryParseUuid(ReqArticuloId, out var articulo))
        {
            AvisarError("Verifique grupo de caja, cargo, requisito, fecha (DD/MM/AAAA) y artículo normativo.");
            return;
        }

        var solicitud = new VersionarRequisitoCargoSolicitud
        {
            GrupoId = grupo.ToString("D"),
            Cargo = ReqCargo.Trim(),
            Requisito = ReqTexto.Trim(),
            VigenteDesde = desde,
            ArticuloId = articulo.ToString("D"),
        };

        var confirmado = false;
        await EscribirAsync(
            "D12.VersionarRequisitoCargo",
            (id, token) =>
            {
                solicitud.ComandoId = id;
                return Cliente.VersionarRequisitoCargoAsync(solicitud, deadline: Plazo(), cancellationToken: token);
            },
            static r => r.Exito && r.Requisito is not null ? null : ErrorPorDefecto(r.Error, "No se pudo versionar el requisito de cargo."),
            r =>
            {
                ResumenOperacion = $"Requisito para {r.Requisito.Cargo} vigente desde {FechaVisible.Formatear(r.Requisito.VigenteDesde)}.";
                AvisarExito("Requisito de cargo versionado.");
                confirmado = true;
                CerrarFormularioFlotanteAlExito();
            },
            ct);

        if (confirmado && !ct.IsCancellationRequested)
        {
            await RecargarTrasGuardarAsync(ct);
        }
    }


    partial void OnFiltroCodigoChanged(string value) => InvalidarParametros();
    partial void OnSoloVigentesParametrosChanged(bool value) => InvalidarParametros();
    partial void OnFiltroAnioFeriadosChanged(string value) => InvalidarFeriados();
    partial void OnSoloVigentesFeriadosChanged(bool value) => InvalidarFeriados();
    partial void OnFechaReferenciaFeriadosChanged(string value) => InvalidarFeriados();
}
