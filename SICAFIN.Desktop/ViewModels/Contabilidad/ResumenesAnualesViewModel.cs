using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Common;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Messages;
using SICAFIN.Desktop.Presentation.Pagination;
using SICAFIN.Desktop.Services;
using SICAFIN.Domain.Seguridad;

namespace SICAFIN.Desktop.ViewModels.Contabilidad;

public sealed partial class ResumenesAnualesViewModel : ViewModelBase
{
    private Func<bool> CapturarContexto()
    {
        var vida = TokenVida; var version = _sesion.Version; var revision = _revision; var anio = Anio;
        return () => !vida.IsCancellationRequested && version == _sesion.Version && revision == _revision && anio == Anio;
    }

    private Task<T> EnviarAsync<T>(IRequest<T> solicitud, CancellationToken ct)
        => SolicitudVigente.EnviarAsync(_mediador, solicitud, _sesion, CapturarContexto(), TokenVida, ct);

    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private readonly NavigationStore _navigation;
    private IReadOnlyList<ResumenAnualDto> _filas = [];
    private int _revision;
    private int? _anioConsultado;
    [ObservableProperty] private int _anio;
    [ObservableProperty] private string _busqueda = string.Empty;
    [ObservableProperty] private string? _errorConsulta;
    public PaginadorLista<ResumenAnualDto> Paginador { get; } = new(8);
    public bool HayError => !string.IsNullOrWhiteSpace(ErrorConsulta);
    public bool HayConsulta => _anioConsultado == Anio && !HayError;
    public bool MostrarVacio => HayConsulta && Paginador.Vacio && !Ocupado;
    public bool MostrarResultados => HayConsulta && Paginador.HayResultados;
    public string Contexto => HayConsulta ? $"Registros guardados del año {_anioConsultado}. Los importes conservan su moneda y oficina originales." : "Seleccione un año y consulte los registros guardados.";

    public ResumenesAnualesViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigation, IFechaOperativa fecha)
    {
        _mediador = mediador; _sesion = sesion; _navigation = navigation;
        Anio = fecha.Hoy.Year;
        IniciarCarga(ConsultarAsync, _navigation.MostrarErrorInesperado);
    }
    partial void OnAnioChanged(int value)
    {
        ++_revision; _anioConsultado = null; _filas = [];
        Filtrar();
    }
    partial void OnBusquedaChanged(string value) => Filtrar();
    partial void OnErrorConsultaChanged(string? value) => NotificarEstado();
    private void Filtrar()
    {
        var texto = Busqueda.Trim();
        Paginador.RefrescarFuente(_filas.Where(f => texto.Length == 0 ||
            f.CuentaCodigo.Contains(texto, StringComparison.OrdinalIgnoreCase) ||
            f.OficinaCodigo.Contains(texto, StringComparison.OrdinalIgnoreCase) ||
            f.MonedaCodigo.Contains(texto, StringComparison.OrdinalIgnoreCase)));
        NotificarEstado();
    }
    private void NotificarEstado()
    {
        OnPropertyChanged(nameof(HayError)); OnPropertyChanged(nameof(HayConsulta));
        OnPropertyChanged(nameof(MostrarVacio)); OnPropertyChanged(nameof(MostrarResultados)); OnPropertyChanged(nameof(Contexto));
    }
    [RelayCommand]
    private void Volver() => _navigation.SolicitarNavegacion(Rutas.Contabilidad);
    [RelayCommand]
    private async Task ConsultarAsync(CancellationToken ct)
    {
        var revision = ++_revision; var anio = Anio;
        ErrorConsulta = null; _anioConsultado = null; NotificarEstado();
        if (!_sesion.Tiene(Permisos.ContabilidadConsultar)) { ErrorConsulta = "No tiene permiso para consultar resúmenes anuales."; return; }
        if (anio is < 2000 or > 2100) { ErrorConsulta = "Seleccione un año entre 2000 y 2100."; return; }
        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenVida);
        var token = ligada.Token;
        var sesion = new SesionDeOperacion(_sesion, token);
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new ListarResumenesAnuales(anio), token);
            if (revision != _revision || !sesion.SigueVigente(Permisos.ContabilidadConsultar)) return;
            if (!r.EsExitoso) { ErrorConsulta = MensajesError.Unir(r.Errores); return; }
            _filas = r.Valor.OrderBy(f => f.OficinaCodigo).ThenBy(f => f.CuentaCodigo).ThenBy(f => f.MonedaCodigo).ToArray();
            _anioConsultado = anio;
            var pagina = Paginador.CurrentPage;
            Filtrar(); Paginador.GoToPageCommand.Execute(pagina);
        }, ex =>
        {
            if (revision != _revision || !sesion.SigueVigente(Permisos.ContabilidadConsultar)) return;
            ErrorConsulta = "No se pudieron consultar los resúmenes anuales. Intente de nuevo.";
            _navigation.MostrarErrorInesperado(ex);
        }, mensaje: "Consultando resúmenes anuales...", sigueVigente: () => revision == _revision && sesion.SigueVigente(Permisos.ContabilidadConsultar));
        NotificarEstado();
    }
}
