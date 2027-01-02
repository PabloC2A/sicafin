using System.Windows.Input;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.Cobranza;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Paginacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaCobranzaYPrecancelacionViewModel : IPaginable
{
    private const int TamanoPaginaMora = 8;
    private CancellationTokenSource? _consultaMora;
    public PantallaCobranzaYPrecancelacionViewModel PaginadorMora => this;
    [ObservableProperty] public partial bool CargandoMora { get; private set; }
    [ObservableProperty] public partial bool MostrarMoraVacia { get; private set; }
    public int PaginaActual { get; private set; } = 1;
    public int TotalRegistros { get; private set; }
    public int TotalPaginas => Math.Max(1, (int)((TotalRegistros + (long)TamanoPaginaMora - 1) / TamanoPaginaMora));
    public int MostrandoDesde => Vacio ? 0 : (PaginaActual - 1) * TamanoPaginaMora + 1;
    public int MostrandoHasta => Vacio ? 0 : MostrandoDesde + Elementos.Count - 1;
    public IReadOnlyList<FilaCreditoMoraTabla> Elementos { get; private set; } = [];
    public bool Vacio => Elementos.Count == 0;
    public IEnumerable<int> NumerosPagina
    {
        get
        {
            var fin = Math.Min(TotalPaginas, Math.Max(PaginaActual + 2, 5));
            var inicio = Math.Max(1, fin - 4);
            return Enumerable.Range(inicio, fin - inicio + 1);
        }
    }

    ICommand IPaginable.PaginaAnteriorCommand => PaginaAnteriorCommand;
    ICommand IPaginable.PaginaSiguienteCommand => PaginaSiguienteCommand;
    ICommand IPaginable.IrAPaginaCommand => IrAPaginaCommand;

    partial void OnBusquedaMoraChanged(string value)
    {
        CancelarConsultaMora();
        LimpiarResultadosMora();
    }

    [RelayCommand(AllowConcurrentExecutions = true)]
    private Task ConsultarMoraAsync(CancellationToken ct) => ConsultarPaginaMoraAsync(1, ct);

    [RelayCommand]
    private Task PaginaAnteriorAsync(CancellationToken ct) => IrAPaginaAsync(PaginaActual - 1, ct);

    [RelayCommand]
    private Task PaginaSiguienteAsync(CancellationToken ct) => IrAPaginaAsync(PaginaActual + 1, ct);

    [RelayCommand]
    private Task IrAPaginaAsync(int pagina, CancellationToken ct) =>
        !CargandoMora && pagina > 0 && pagina <= TotalPaginas && pagina != PaginaActual
            ? ConsultarPaginaMoraAsync(pagina, ct) : Task.CompletedTask;

    [RelayCommand]
    private Task LimpiarMoraAsync(CancellationToken ct)
    {
        BusquedaMora = string.Empty;
        return ConsultarPaginaMoraAsync(1, ct);
    }

    [RelayCommand]
    private void AbrirPrecancelacionDeFila(FilaCreditoMoraTabla? fila)
    {
        if (fila is null || Ocupado || !PuedeVerPrecancelacion || !FilaPerteneceACarteraVigente(fila))
        {
            return;
        }

        CreditoMoraSeleccionado = fila;
        NumeroOperacionPrecancelacion = fila.NumeroOperacion;
        CreditoPrecancelacion = fila.CreditoId;
        IndicePestana = 1;
    }

    private async Task ConsultarPaginaMoraAsync(int pagina, CancellationToken ct)
    {
        if (UsuarioActualId is null || !PuedeConsultarMora || Ocupado)
        {
            return;
        }

        CancelarConsultaMora();
        LimpiarResultadosMora();
        using var origen = CancellationTokenSource.CreateLinkedTokenSource(ct);
        _consultaMora = origen;
        var version = VersionSesion;
        CargandoMora = true;
        try
        {
            var respuesta = await SolicitarPaginaMoraAsync(pagina, origen.Token);
            if (!EsConsultaVigente())
            {
                return;
            }

            if (respuesta.Exito && respuesta.Creditos.Count == 0 && respuesta.TotalRegistros > 0 && pagina > 1)
            {
                var totalSeguro = (int)Math.Min(respuesta.TotalRegistros, int.MaxValue);
                var ultimaPagina = Math.Max(1, (int)((totalSeguro + (long)TamanoPaginaMora - 1) / TamanoPaginaMora));
                respuesta = await SolicitarPaginaMoraAsync(ultimaPagina, origen.Token);
                if (!EsConsultaVigente())
                {
                    return;
                }
            }

            if (!respuesta.Exito)
            {
                ErrorCargaMora = respuesta.Error?.Mensaje ?? "No se pudo consultar la cartera en mora.";
                NotificarErrorSesion(respuesta.Error?.Codigo);
                return;
            }

            var filas = respuesta.Creditos.Select(item => new FilaCreditoMoraTabla(
                item.CreditoId, item.NumeroOperacion, item.SocioId, item.NumeroSocio, item.NombreSocio,
                FormatosOperativos.FormatearDolares(item.SaldoCapital?.Centavos ?? 0),
                FormatosOperativos.FormatearDolares(item.CapitalVencido?.Centavos ?? 0),
                item.DiasMora, item.CuotasVencidas, item.EstadoCartera, item.EtapaSugerida,
                item.ElegibleEtapaJudicial ? "Sí" : "No", item.FechaVencimientoMasAntigua)).ToArray();
            EstablecerPaginaMora(respuesta.Pagina, respuesta.TotalRegistros, filas);
            TotalEtapaJudicial = (int)Math.Min(respuesta.TotalEtapaJudicial, int.MaxValue);
            MaximoDiasMora = respuesta.MaximoDiasMora;
            ResumenCorteMora = $"Fecha de corte: {FechaVisible.Formatear(respuesta.FechaCorte)} · Umbral etapa judicial: {respuesta.DiasMoraJudicialVigente} días · Créditos en mora: {respuesta.TotalRegistros}";
            MostrarMoraVacia = Vacio;
        }
        catch (OperationCanceledException) when (origen.IsCancellationRequested)
        {
        }
        catch (InvalidOperationException) when (Canal.SesionBloqueada)
        {
        }
        catch (RpcException ex) when (!origen.IsCancellationRequested)
        {
            if (EsConsultaVigente())
            {
                ErrorCargaMora = "No se pudo consultar la cartera en mora. Revise la conexión e intente nuevamente.";
                NotificarErrorSesion(ex.Trailers.GetValue("codigo-error"));
            }
        }
        catch (RpcException) when (origen.IsCancellationRequested)
        {
        }
        catch (ObjectDisposedException)
        {
            if (EsConsultaVigente())
            {
                ErrorCargaMora = "La conexión ya no está disponible.";
            }
        }
        finally
        {
            var esActual = ReferenceEquals(_consultaMora, origen);
            if (esActual)
            {
                _consultaMora = null;
            }
            if (esActual && EsSesionVigente(version))
            {
                CargandoMora = false;
            }
        }

        async Task<ListarCreditosEnMoraRespuesta> SolicitarPaginaMoraAsync(int paginaSolicitada, CancellationToken token)
        {
            using var llamada = Canal.ClienteConSesionFijada<ServicioCobranzaYGarantias.ServicioCobranzaYGarantiasClient>()
                .ListarCreditosEnMoraAsync(new ListarCreditosEnMoraSolicitud
                {
                    Busqueda = BusquedaMora.Trim(),
                    Pagina = paginaSolicitada,
                    TamanoPagina = TamanoPaginaMora,
                }, deadline: Plazo(), cancellationToken: token);
            return await llamada.ResponseAsync;
        }

        bool EsConsultaVigente() =>
            ReferenceEquals(_consultaMora, origen) && !origen.IsCancellationRequested && EsSesionVigente(version) && PuedeConsultarMora;
    }

    private void CancelarConsultaMora()
    {
        var anterior = _consultaMora;
        _consultaMora = null;
        anterior?.Cancel();
        CargandoMora = false;
    }

    private void LimpiarResultadosMora()
    {
        CreditoMoraSeleccionado = null;
        ErrorCargaMora = null;
        MostrarMoraVacia = false;
        TotalEtapaJudicial = MaximoDiasMora = 0;
        ResumenCorteMora = string.Empty;
        EstablecerPaginaMora(1, 0, []);
    }

    internal void RefrescarFuente(IReadOnlyList<FilaCreditoMoraTabla> filas) => EstablecerPaginaMora(1, filas.Count, filas);

    private void EstablecerPaginaMora(int pagina, long total, IReadOnlyList<FilaCreditoMoraTabla> filas)
    {
        TotalRegistros = (int)Math.Min(total, int.MaxValue);
        PaginaActual = TotalRegistros == 0 ? 1 : Math.Clamp(pagina, 1, TotalPaginas);
        Elementos = filas;
        OnPropertyChanged(nameof(PaginaActual));
        OnPropertyChanged(nameof(TotalRegistros));
        OnPropertyChanged(nameof(TotalPaginas));
        OnPropertyChanged(nameof(MostrandoDesde));
        OnPropertyChanged(nameof(MostrandoHasta));
        OnPropertyChanged(nameof(Vacio));
        OnPropertyChanged(nameof(Elementos));
        OnPropertyChanged(nameof(NumerosPagina));
        TotalCreditosEnMora = TotalRegistros;
    }
}
