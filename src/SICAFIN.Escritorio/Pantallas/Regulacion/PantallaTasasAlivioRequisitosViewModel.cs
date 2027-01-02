using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Formulario modal centrado para fijar una tasa efectiva máxima por segmento.</summary>
public sealed record FormularioFijarTasaMaxima(PantallaTasasAlivioRequisitosViewModel Pantalla);

/// <summary>Formulario modal centrado para registrar una medida de alivio financiero.</summary>
public sealed record FormularioRegistrarMedidaAlivio(PantallaTasasAlivioRequisitosViewModel Pantalla);

/// <summary>Formulario modal centrado para versionar un requisito de cargo.</summary>
public sealed record FormularioVersionarRequisitoCargo(PantallaTasasAlivioRequisitosViewModel Pantalla);

/// <summary>Fila visible de tasa efectiva máxima por segmento.</summary>
public sealed record FilaTasaMaximaTabla(
    string Segmento,
    string Tasa,
    string Norma,
    string Desde,
    string Hasta);

/// <summary>Fila visible de medida de alivio financiero.</summary>
public sealed record FilaMedidaAlivioTabla(
    string CodigoReporte,
    string Norma,
    string Vigencia,
    string ReportarHasta,
    string Territorios);

/// <summary>Fila visible de requisito de cargo por grupo.</summary>
public sealed record FilaRequisitoCargoTabla(
    string Grupo,
    string Cargo,
    string Requisito,
    string Respaldo,
    string Vigencia);

/// <summary>Pantalla independiente para tasas máximas, medidas de alivio y requisitos de cargo.</summary>
public sealed partial class PantallaTasasAlivioRequisitosViewModel(CanalServicio canal)
    : PantallaParametrosYFeriadosViewModel(canal), IPantalla
{
    /// <inheritdoc />
    public override string Titulo => "Tasas, alivio y requisitos";

    /// <summary>Paginador local de tasas máximas (8 filas por página).</summary>
    public PaginadorLista<FilaTasaMaximaTabla> PaginadorTasasMaximas { get; } = new(8);

    /// <summary>Paginador local de medidas de alivio (8 filas por página).</summary>
    public PaginadorLista<FilaMedidaAlivioTabla> PaginadorMedidasAlivio { get; } = new(8);

    /// <summary>Paginador local de requisitos de cargo (8 filas por página).</summary>
    public PaginadorLista<FilaRequisitoCargoTabla> PaginadorRequisitosCargo { get; } = new(8);

    [ObservableProperty] public partial string FechaConsultaTasasAlivio { get; set; } = string.Empty;
    [ObservableProperty] public partial bool SoloVigentesTasasAlivio { get; set; } = true;
    [ObservableProperty] public partial int TotalTasasMaximas { get; private set; }
    [ObservableProperty] public partial int TotalMedidasAlivio { get; private set; }
    [ObservableProperty] public partial int TotalRequisitosCargo { get; private set; }

    private ServicioNormasYParametros.ServicioNormasYParametrosClient ClienteTasas =>
        Canal.Cliente<ServicioNormasYParametros.ServicioNormasYParametrosClient>();

    /// <inheritdoc />
    protected override async Task CargarInicialAlAbrirAsync(CancellationToken ct)
    {
        await CargarReferenciasYNormasAsync(cargarReferencias: true, ct);
        if (!ct.IsCancellationRequested)
        {
            await ConsultarTasasAlivioYRequisitosAsync(ct);
        }
    }

    /// <inheritdoc />
    protected override Task RecargarTrasGuardarAsync(CancellationToken ct) =>
        ConsultarTasasAlivioYRequisitosAsync(ct);

    [RelayCommand]
    private void AbrirFijarTasa()
    {
        if (!PuedeEscribir)
        {
            return;
        }

        AbrirModalFlotante(new FormularioFijarTasaMaxima(this), anchoPreferido: 640);
    }

    [RelayCommand]
    private void AbrirRegistrarAlivio()
    {
        if (!PuedeEscribir)
        {
            return;
        }

        AbrirModalFlotante(new FormularioRegistrarMedidaAlivio(this), anchoPreferido: 640);
    }

    [RelayCommand]
    private void AbrirVersionarRequisito()
    {
        if (!PuedeEscribir)
        {
            return;
        }

        AbrirModalFlotante(new FormularioVersionarRequisitoCargo(this), anchoPreferido: 640);
    }

    [RelayCommand]
    private Task ConsultarTasasAlivioYRequisitosAsync(CancellationToken ct)
    {
        if (!FormatosOperativos.TryParseFechaIsoOpcional(FechaConsultaTasasAlivio, out var fecha))
        {
            AvisarError("La fecha de referencia debe usar formato DD/MM/AAAA.");
            return Task.CompletedTask;
        }

        return LeerAsync(
            token => ClienteTasas.ConsultarTasasAlivioYRequisitosAsync(
                new ConsultarTasasAlivioYRequisitosSolicitud
                {
                    FechaReferencia = fecha,
                    SoloVigentes = SoloVigentesTasasAlivio,
                },
                deadline: Plazo(),
                cancellationToken: token),
            static r => r.Exito,
            static r => r.Error,
            AplicarConsultaTasasAlivioYRequisitos,
            "No se pudo consultar la configuración vigente de tasas, alivio y requisitos.",
            ct,
            LimpiarTablasTasasAlivio);
    }

    private void AplicarConsultaTasasAlivioYRequisitos(ConsultarTasasAlivioYRequisitosRespuesta respuesta)
    {
        var tasas = respuesta.TasasMaximas
            .Select(t => new FilaTasaMaximaTabla(
                string.IsNullOrWhiteSpace(t.NombreSegmento) ? t.CodigoSegmento : $"{t.CodigoSegmento} · {t.NombreSegmento}",
                FormatosOperativos.FormatearPorcentaje(t.TasaEfectivaMaximaMillonesimas),
                string.IsNullOrWhiteSpace(t.TituloNorma) ? t.NumeroNorma : $"{t.NumeroNorma} · {t.TituloNorma}",
                FechaVisible.Formatear(t.VigenteDesde),
                FechaVisible.Formatear(t.VigenteHasta)))
            .ToArray();

        var medidas = respuesta.MedidasAlivio
            .Select(m => new FilaMedidaAlivioTabla(
                m.CodigoReporte,
                string.IsNullOrWhiteSpace(m.TituloNorma) ? m.NumeroNorma : $"{m.NumeroNorma} · {m.TituloNorma}",
                $"{FechaVisible.Formatear(m.AplicableDesde)} – {FechaVisible.Formatear(m.AplicableHasta)}",
                FechaVisible.Formatear(m.ReportarHasta),
                m.CantidadTerritorios > 0
                    ? $"{m.CantidadTerritorios.ToString(CultureInfo.InvariantCulture)} ({m.TerritoriosResumen})"
                    : "Nacional"))
            .ToArray();

        var requisitos = respuesta.RequisitosCargo
            .Select(r => new FilaRequisitoCargoTabla(
                r.CodigoGrupo,
                FormatosOperativos.HumanizarCodigo(r.Cargo),
                FormatosOperativos.HumanizarCodigo(r.Requisito),
                $"{r.NumeroNorma} · {r.NumeroArticulo}",
                $"{FechaVisible.Formatear(r.VigenteDesde)} – {FechaVisible.Formatear(r.VigenteHasta)}"))
            .ToArray();

        PaginadorTasasMaximas.EstablecerFuente(tasas);
        PaginadorMedidasAlivio.EstablecerFuente(medidas);
        PaginadorRequisitosCargo.EstablecerFuente(requisitos);
        TotalTasasMaximas = tasas.Length;
        TotalMedidasAlivio = medidas.Length;
        TotalRequisitosCargo = requisitos.Length;
    }

    private void LimpiarTablasTasasAlivio()
    {
        PaginadorTasasMaximas.EstablecerFuente([]);
        PaginadorMedidasAlivio.EstablecerFuente([]);
        PaginadorRequisitosCargo.EstablecerFuente([]);
        TotalTasasMaximas = 0;
        TotalMedidasAlivio = 0;
        TotalRequisitosCargo = 0;
    }

    protected override void LimpiarFormulario()
    {
        FechaConsultaTasasAlivio = string.Empty;
        SoloVigentesTasasAlivio = true;
        LimpiarTablasTasasAlivio();
        base.LimpiarFormulario();
    }
}
