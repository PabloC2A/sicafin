using System.ComponentModel;
using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Material.Icons;
using SICAFIN.Application.Notificaciones;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Presentation.Notificaciones;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.Shell;

namespace SICAFIN.Desktop.ViewModels.Notificaciones;

public sealed partial class CentroNotificacionesViewModel(
    MainShellViewModel buzon, NavigationStore navegacion) : ViewModelBase
{
    private Guid? _avisoSolicitado;
    private CancellationTokenSource? _consultaHistorial;
    private bool _ajustandoFiltros;
    private bool _cargandoHistorial;
    private bool _haySiguiente;
    private int _pagina = 1;
    private string _errorHistorial = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EnPendientes))]
    private bool _enHistorial;

    public IReadOnlyList<string> Categorias { get; } = ["Todos", "Requieren revisión", "Informativos"];
    public IReadOnlyList<string> Tipos { get; } =
        ["Todos los tipos", "Créditos por aprobar", "Cuotas vencidas", "Caja y cierres", "Otros avisos"];

    [ObservableProperty] private int _categoria;
    [ObservableProperty] private int _tipo;
    [ObservableProperty] private DateTime? _desde;
    [ObservableProperty] private DateTime? _hasta;
    [ObservableProperty] private int _reinicioFechas;
    [ObservableProperty] private bool _desdeInvalida;
    [ObservableProperty] private bool _hastaInvalida;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayAviso))]
    [NotifyPropertyChangedFor(nameof(PuedeAbrirOperacion))]
    [NotifyPropertyChangedFor(nameof(MostrarOperacion))]
    [NotifyPropertyChangedFor(nameof(PuedeMarcar))]
    [NotifyPropertyChangedFor(nameof(MostrarMarcar))]
    private CentroAviso? _aviso;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HayResultados))]
    [NotifyPropertyChangedFor(nameof(TextoResultados))]
    [NotifyPropertyChangedFor(nameof(MostrarVacio))]
    private IReadOnlyList<CentroAviso> _resultados = [];

    public bool EnPendientes => !EnHistorial;
    public bool Cargando => EnHistorial ? _cargandoHistorial || buzon.AbriendoNotificacion : buzon.NotificacionesOcupadas;
    public string Error => EnHistorial ? _errorHistorial : buzon.ErrorNotificaciones;
    public bool HayError => !string.IsNullOrEmpty(Error);
    public bool RangoInvalido => DesdeInvalida || HastaInvalida ||
        (Desde is { } inicio && Hasta is { } fin && inicio.Date > fin.Date);
    public bool HayFiltros => Categoria > 0 || Tipo > 0 || Desde.HasValue || Hasta.HasValue || DesdeInvalida || HastaInvalida;
    public bool HayAviso => Aviso is not null;
    public bool HayResultados => Resultados.Count > 0;
    public bool MostrarVacio => !HayResultados && !Cargando && !HayError && !RangoInvalido;
    public bool MostrarMarcar => EnPendientes && Aviso is { EsLeido: false };
    public bool PuedeMarcar => MostrarMarcar && !Cargando && !RangoInvalido;
    public bool MostrarOperacion => Aviso is { } actual &&
        ResolvedorDestinoNotificacion.PuedeMostrarDestino(actual.Dato, buzon.PuedeNavegarA);
    public bool PuedeAbrirOperacion => MostrarOperacion && !Cargando && !RangoInvalido;
    public bool PuedeMarcarTodos => EnPendientes && buzon.Notificaciones.Count > 0 && !Cargando;
    public bool HayPaginaAnterior => EnHistorial && !Cargando && !RangoInvalido && _pagina > 1;
    public bool HayPaginaSiguiente => EnHistorial && !Cargando && !RangoInvalido && _haySiguiente;
    public string PaginaHistorialTexto => $"Página {_pagina}";
    public string TextoResultados => EnHistorial
        ? Resultados.Count == 1 ? "1 aviso leído en esta página" : $"{Resultados.Count} avisos leídos en esta página"
        : HayFiltros
        ? $"{Resultados.Count} de {buzon.Notificaciones.Count} pendientes"
        : buzon.Notificaciones.Count == 1 ? "1 aviso pendiente" : $"{buzon.Notificaciones.Count} avisos pendientes";
    public string TituloVacio => HayFiltros ? "Sin coincidencias" : EnHistorial ? "Sin avisos leídos" : "Estás al día";
    public string MensajeVacio => HayFiltros ? "Cambia los filtros para ver otros avisos."
        : EnHistorial ? "Los avisos marcados como leídos se conservan aquí." : "Los avisos nuevos aparecerán aquí.";

    protected override void AlActivar()
    {
        buzon.PropertyChanged -= BuzonCambio;
        buzon.PropertyChanged += BuzonCambio;
        if (EnPendientes) AplicarFiltros();
        IniciarCarga(ActualizarAsync,
            ex => navegacion.RegistrarErrorInesperado(ex, "Centro de notificaciones"));
    }

    protected override void AlDesactivar()
    {
        buzon.PropertyChanged -= BuzonCambio;
        CancelarHistorial();
        Aviso = null;
        Resultados = [];
    }

    internal void Mostrar(Guid id)
    {
        if (!buzon.Notificaciones.Any(n => n.Id == id)) return;
        VerPendientes();
        LimpiarFiltros();
        _avisoSolicitado = id;
        AplicarFiltros();
    }

    internal void Preseleccionar(Guid id) => _avisoSolicitado = id;

    partial void OnCategoriaChanged(int value) => CambiaronFiltros();
    partial void OnTipoChanged(int value) => CambiaronFiltros();
    partial void OnDesdeChanged(DateTime? value) => CambiaronFiltros();
    partial void OnHastaChanged(DateTime? value) => CambiaronFiltros();
    partial void OnDesdeInvalidaChanged(bool value) => CambiaronFiltros();
    partial void OnHastaInvalidaChanged(bool value) => CambiaronFiltros();

    private void CambiaronFiltros()
    {
        if (_ajustandoFiltros) return;
        if (EnPendientes) AplicarFiltros();
        else IniciarCarga(ct => CargarHistorialAsync(1, ct), ex =>
            navegacion.RegistrarErrorInesperado(ex, "Filtros del historial de notificaciones"));
    }

    private void BuzonCambio(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainShellViewModel.Notificaciones) && EnPendientes) AplicarFiltros();
        if (e.PropertyName is nameof(MainShellViewModel.NotificacionesOcupadas) or nameof(MainShellViewModel.ErrorNotificaciones))
            NotificarEstado();
    }

    private void AplicarFiltros()
    {
        PublicarResultados(RangoInvalido ? [] : buzon.Notificaciones.Where(Coincide).Select(n => new CentroAviso(n)).ToArray());
    }

    private void PublicarResultados(IReadOnlyList<CentroAviso> lista)
    {
        var buscada = _avisoSolicitado ?? Aviso?.Dato.Id;
        if (!Resultados.SequenceEqual(lista)) Resultados = lista;
        if (buscada.HasValue && Resultados.FirstOrDefault(n => n.Dato.Id == buscada) is { } seleccion)
        {
            Aviso = seleccion;
            _avisoSolicitado = null;
        }
        else Aviso = Resultados.Count > 0 ? Resultados[0] : null;

        NotificarEstado();
    }

    private void NotificarEstado()
    {
        OnPropertyChanged(nameof(Cargando));
        OnPropertyChanged(nameof(Error));
        OnPropertyChanged(nameof(HayError));
        OnPropertyChanged(nameof(RangoInvalido));
        OnPropertyChanged(nameof(HayFiltros));
        OnPropertyChanged(nameof(TextoResultados));
        OnPropertyChanged(nameof(TituloVacio));
        OnPropertyChanged(nameof(MensajeVacio));
        OnPropertyChanged(nameof(MostrarVacio));
        OnPropertyChanged(nameof(PuedeMarcarTodos));
        OnPropertyChanged(nameof(MostrarMarcar));
        OnPropertyChanged(nameof(PuedeMarcar));
        OnPropertyChanged(nameof(PuedeAbrirOperacion));
        OnPropertyChanged(nameof(HayPaginaAnterior));
        OnPropertyChanged(nameof(HayPaginaSiguiente));
        OnPropertyChanged(nameof(PaginaHistorialTexto));
    }

    private bool Coincide(NotificacionDto dto)
    {
        if (Desde is { } inicio && dto.Fecha < DateOnly.FromDateTime(inicio.Date)) return false;
        if (Hasta is { } fin && dto.Fecha > DateOnly.FromDateTime(fin.Date)) return false;
        return CoincideTipo(dto.Tipo);
    }

    private bool CoincideTipo(string tipo)
    {
        var revision = PresentacionAviso.RequiereRevision(tipo);
        if ((Categoria == 1 && !revision) || (Categoria == 2 && revision)) return false;
        return Tipo switch
        {
            1 => tipo == "CreditoPorAprobar",
            2 => tipo == "CuotaVencida",
            3 => tipo is "TurnoSinCerrar" or "CierrePendiente",
            4 => !revision,
            _ => true,
        };
    }

    [RelayCommand]
    private void LimpiarFiltros()
    {
        _ajustandoFiltros = true;
        try
        {
            Categoria = 0;
            Tipo = 0;
            Desde = null;
            Hasta = null;
            DesdeInvalida = false;
            HastaInvalida = false;
            ReinicioFechas++;
        }
        finally { _ajustandoFiltros = false; }
        CambiaronFiltros();
    }

    [RelayCommand]
    private void VerPendientes()
    {
        if (EnPendientes) return;
        CancelarHistorial();
        EnHistorial = false;
        AplicarFiltros();
    }

    [RelayCommand]
    private Task VerHistorialAsync(CancellationToken ct)
    {
        if (EnHistorial) return Task.CompletedTask;
        EnHistorial = true;
        _avisoSolicitado = null;
        return CargarHistorialAsync(1, ct);
    }

    [RelayCommand]
    private Task ActualizarAsync(CancellationToken ct) => EnHistorial
        ? CargarHistorialAsync(_pagina, ct)
        : buzon.ActualizarNotificacionesCommand.ExecuteAsync(null).WaitAsync(ct);

    [RelayCommand]
    private Task PaginaAnteriorAsync(CancellationToken ct) =>
        HayPaginaAnterior ? CargarHistorialAsync(_pagina - 1, ct) : Task.CompletedTask;

    [RelayCommand]
    private Task PaginaSiguienteAsync(CancellationToken ct) =>
        HayPaginaSiguiente ? CargarHistorialAsync(_pagina + 1, ct) : Task.CompletedTask;

    private void CancelarHistorial()
    {
        _consultaHistorial?.Cancel();
        _consultaHistorial = null;
        _cargandoHistorial = false;
    }

    private async Task CargarHistorialAsync(int pagina, CancellationToken ct)
    {
        CancelarHistorial();
        _errorHistorial = string.Empty;
        _pagina = pagina;
        _haySiguiente = false;
        if (TokenVida.IsCancellationRequested || RangoInvalido)
        {
            PublicarResultados([]);
            return;
        }

        using var consulta = CancellationTokenSource.CreateLinkedTokenSource(TokenVida, ct);
        _consultaHistorial = consulta;
        _cargandoHistorial = true;
        PublicarResultados([]);
        try
        {
            var tipos = Enum.GetValues<SICAFIN.Domain.Notificaciones.TipoNotificacion>()
                .Where(tipo => CoincideTipo(tipo.ToString())).ToArray();
            var resultado = await buzon.ConsultarHistorialAsync(new(pagina,
                Desde is { } inicio ? DateOnly.FromDateTime(inicio) : null,
                Hasta is { } fin ? DateOnly.FromDateTime(fin) : null, tipos), consulta.Token);
            if (!ReferenceEquals(_consultaHistorial, consulta) || consulta.IsCancellationRequested) return;
            if (!resultado.EsExitoso)
            {
                _errorHistorial = resultado.Errores[0].Mensaje;
                return;
            }

            _haySiguiente = resultado.Valor.HaySiguiente;
            PublicarResultados(resultado.Valor.Avisos.Select(n => new CentroAviso(n)).ToArray());
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            if (!ReferenceEquals(_consultaHistorial, consulta) || consulta.IsCancellationRequested) return;
            navegacion.RegistrarErrorInesperado(ex, "Historial de notificaciones");
            _errorHistorial = "No se pudo consultar el historial. Intente actualizar.";
        }
        finally
        {
            if (ReferenceEquals(_consultaHistorial, consulta))
            {
                _consultaHistorial = null;
                _cargandoHistorial = false;
                NotificarEstado();
            }
        }
    }

    [RelayCommand]
    private Task MarcarAsync() => PuedeMarcar && Aviso is { } actual
        ? buzon.MarcarUnaLeidaCommand.ExecuteAsync(actual.Dato)
        : Task.CompletedTask;

    [RelayCommand]
    private async Task AbrirOperacionAsync()
    {
        if (!PuedeAbrirOperacion || Aviso is not { } actual) return;
        await buzon.AbrirNotificacionCommand.ExecuteAsync(actual.Dato);
        if (!EnHistorial || TokenVida.IsCancellationRequested) return;
        _errorHistorial = buzon.ErrorNotificaciones;
        NotificarEstado();
    }

    [RelayCommand]
    private void RevisarMarcarTodos()
    {
        if (!PuedeMarcarTodos) return;
        var revisados = buzon.Notificaciones.Select(n => n.Id).ToHashSet();
        var confirmar = new AsyncRelayCommand(async () =>
        {
            if (TokenVida.IsCancellationRequested || !ReferenceEquals(buzon.CurrentViewModel, this)) return;
            if (!revisados.SetEquals(buzon.Notificaciones.Select(n => n.Id)))
            {
                navegacion.MostrarAdvertencia("La lista de avisos cambió. Revisa los pendientes antes de marcar todos.");
                return;
            }
            await buzon.MarcarTodasLeidasCommand.ExecuteAsync(null);
        });
        navegacion.ShowConfirmation("Marcar todos los avisos como leídos",
            "Todos los avisos pendientes pasarán al historial, incluidos los que estén fuera de los filtros actuales. "
            + "La lectura de un aviso de agencia es compartida.",
            "Marcar todos", confirmar, false,
            ("Avisos pendientes", revisados.Count.ToString(CultureInfo.CurrentCulture)));
    }
}

public sealed record CentroAviso(NotificacionDto Dato)
{
    public string Titulo => PresentacionAviso.Titulo(Dato.Tipo);
    public bool RequiereRevision => PresentacionAviso.RequiereRevision(Dato.Tipo);
    public string Categoria => RequiereRevision ? "Requiere revisión" : "Informativo";
    public string Agencia => string.IsNullOrWhiteSpace(Dato.SucursalNombre) ? "Agencia sin identificar" : Dato.SucursalNombre;
    public string Fecha => Dato.Fecha.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture);
    public string Contexto => $"{Agencia} · {Fecha}";
    public string Mensaje => Dato.Mensaje;
    public bool EsLeido => Dato.Leida;
    public string Estado => EsLeido ? "Leído" : "Pendiente";
    public string Alcance => Dato.Compartida ? "Aviso de agencia" : "Aviso personal";
    public string Lectura
    {
        get
        {
            var momento = Dato.LeidaEn is { } fecha
                ? $"Leído el {DateTime.SpecifyKind(fecha, DateTimeKind.Utc).ToLocalTime().ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)}"
                : "Leído · fecha de lectura sin registrar";
            return string.IsNullOrWhiteSpace(Dato.LeidaPor) ? momento : $"{momento} · por {Dato.LeidaPor}";
        }
    }
    public MaterialIconKind Icono => RequiereRevision ? MaterialIconKind.AlertCircleOutline : MaterialIconKind.InformationOutline;
    public override string ToString() => $"{Titulo}, {Estado}, {Categoria}, {Agencia}, {Fecha}";
}
