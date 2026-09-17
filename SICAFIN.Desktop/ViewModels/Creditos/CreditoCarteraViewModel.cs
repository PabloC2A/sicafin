using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Application.Personal.Consultas;
using SICAFIN.Application.Personal.Dtos;
using SICAFIN.Application.Reporting;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Desktop.ViewModels.Creditos;

/// <summary>
/// Cartera vencida, reestructuración con cuatro ojos y ejecución de garantes.
/// </summary>
public sealed partial class CreditoCarteraViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private readonly IServicioReportes _reportes = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Cargando cartera...";

    [ObservableProperty]
    private CreditoDto? _credito;

    [ObservableProperty]
    private int _mesesExtra = 3;

    [ObservableProperty]
    private int _mesesGracia;

    [ObservableProperty]
    private string _motivoReestructura = string.Empty;

    [ObservableProperty]
    private string _motivoRechazo = string.Empty;

    // ── Gestión de cartera: cargos, pausas, buró, oficial ──
    [ObservableProperty]
    private GestionCarteraDto? _gestion;

    public ObservableCollection<PersonalDto> Oficiales { get; } = [];
    public ObservableCollection<CargoDto> CargosCatalogo { get; } = [];

    [ObservableProperty] private DateOnly? _pausaDesde;
    [ObservableProperty] private DateOnly? _pausaHasta;
    [ObservableProperty] private string _motivoPausa = string.Empty;

    [ObservableProperty] private Guid _cargoCreditoCatalogoId;
    [ObservableProperty] private string _cargoCreditoTipo = "GastoCobranza";
    [ObservableProperty] private string _cargoCreditoMomento = "Vencimiento";
    [ObservableProperty] private decimal? _cargoCreditoMonto;
    [ObservableProperty] private int _cargoCreditoCuota;

    [ObservableProperty] private string _buroFuente = string.Empty;
    [ObservableProperty] private int _buroScore = 700;
    [ObservableProperty] private int _buroScoreMinimo = 650;
    [ObservableProperty] private string? _buroRespuesta;

    [ObservableProperty] private Guid? _nuevoOficialId;
    [ObservableProperty] private string _motivoReasignacion = string.Empty;
    [ObservableProperty] private Guid? _carteraOrigenId;
    [ObservableProperty] private Guid? _carteraDestinoId;
    [ObservableProperty] private string _motivoReasignacionCartera = string.Empty;

    public string[] TiposCargoCredito { get; } = ["Apertura", "SeguroDesgravamen", "MoraCuota", "GastoCobranza"];
    public string[] MomentosCargoCredito { get; } = ["Desembolso", "Cuota", "Vencimiento"];

    public DateTime? PausaDesdeFecha
    {
        get => PausaDesde?.ToDateTime(TimeOnly.MinValue);
        set => PausaDesde = value.HasValue ? DateOnly.FromDateTime(value.Value) : null;
    }

    public DateTime? PausaHastaFecha
    {
        get => PausaHasta?.ToDateTime(TimeOnly.MinValue);
        set => PausaHasta = value.HasValue ? DateOnly.FromDateTime(value.Value) : null;
    }

    public string OficialActualTexto => Gestion?.NombreOficial ?? "Sin oficial asignado";

    [ObservableProperty]
    private decimal? _montoEjecucionGarante;

    [ObservableProperty]
    private int _indiceGarante;

    [ObservableProperty]
    private TurnoCajaDto? _turnoActivo;

    public ObservableCollection<MedioPagoDto> MediosPago { get; } = [];
    public ObservableCollection<FilaCarteraDto> CarteraVencida { get; } = [];
    public ObservableCollection<SolicitudReestructuraDto> Solicitudes { get; } = [];

    public bool PuedeReestructurar => Credito != null && Credito.Estado == "Activo";
    public bool TieneGarantes => Credito != null && Credito.Garantes.Count > 0;

    public CreditoCarteraViewModel(IMediator mediador, SesionActual sesion, IServicioReportes reportes)
    {
        _mediador = mediador;
        _sesion = sesion;
        _reportes = reportes;
        _ = CargarAsync(null, CancellationToken.None);
    }

    public CreditoCarteraViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<IServicioReportes>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    partial void OnCreditoChanged(CreditoDto? value)
    {
        OnPropertyChanged(nameof(PuedeReestructurar));
        OnPropertyChanged(nameof(TieneGarantes));
    }

    partial void OnGestionChanged(GestionCarteraDto? value) => OnPropertyChanged(nameof(OficialActualTexto));
    partial void OnPausaDesdeChanged(DateOnly? value) => OnPropertyChanged(nameof(PausaDesdeFecha));
    partial void OnPausaHastaChanged(DateOnly? value) => OnPropertyChanged(nameof(PausaHastaFecha));

    public void Inicializar(CreditoParams? parametros)
    {
        _ = CargarAsync(parametros?.CreditoId, CancellationToken.None);
    }

    [RelayCommand]
    private void Volver()
    {
        if (Credito is null)
        {
            _navigationStore?.SolicitarNavegacion("Prestamos");
            return;
        }

        _navigationStore?.SolicitarNavegacion("Prestamos", new CreditoParams(Credito.Id));
    }

    [RelayCommand]
    private async Task ExportarCarteraPdfAsync(CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            BusyMessage = "Generando reporte de cartera en mora...";
            if (CarteraVencida.Count == 0)
            {
                await CargarCarteraVencidaAsync(ct);
            }

            var pdf = _reportes.CarteraVencidaPdf([.. CarteraVencida], "Reporte de Cartera Vencida al Corte");
            var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Sicafin", "reportes");
            Directory.CreateDirectory(dir);
            var ruta = Path.Combine(dir, $"cartera-vencida-{DateTime.Now:yyyyMMdd-HHmmss}.pdf");
            await File.WriteAllBytesAsync(ruta, pdf, ct);
            _navigationStore?.ShowSuccess($"Reporte de cartera vencida exportado en:\n{ruta}", "Reporte Generado");
        }
        catch (Exception ex)
        {
            _navigationStore?.ShowError($"Error al generar reporte: {ex.Message}");
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task SolicitarReestructuraAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore?.ShowError("Consulte un crédito activo primero.");
            return;
        }

        if (Credito.Estado != "Activo")
        {
            _navigationStore?.ShowError($"El crédito está en estado '{Credito.Estado}'. Solo se reestructuran créditos activos con saldo.");
            return;
        }

        if (string.IsNullOrWhiteSpace(MotivoReestructura))
        {
            _navigationStore?.ShowError("Debe ingresar la justificación técnica de la reestructuración.");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Enviando solicitud de reestructura a gerencia...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new SolicitarReestructura(
                Credito.Id, TipoReestructura.ExtensionPlazo, MesesExtra, MesesGracia,
                null, MotivoReestructura.Trim(), usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("Solicitud de reestructuración registrada y enviada a revisión (principio de cuatro ojos).");
            MotivoReestructura = string.Empty;
            await CargarSolicitudesAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task AprobarSolicitudAsync(Guid solicitudId)
    {
        try
        {
            Ocupado = true;
            BusyMessage = "Aprobando solicitud de reestructura...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new AprobarReestructura(solicitudId, usuarioId), CancellationToken.None);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("Solicitud aprobada. Ahora puede presionar 'Aplicar' para recalcular las cuotas sobre el saldo.");
            await CargarSolicitudesAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task RechazarSolicitudAsync(Guid solicitudId)
    {
        if (string.IsNullOrWhiteSpace(MotivoRechazo))
        {
            _navigationStore?.ShowError("Escriba el motivo del rechazo antes de rechazar la solicitud.");
            return;
        }

        var motivo = MotivoRechazo.Trim();
        _navigationStore?.ShowConfirmation(
            title: "Rechazar reestructura",
            message: "¿Confirma rechazar la solicitud de reestructuración? Esta decisión es definitiva.",
            confirmText: "Rechazar",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarRechazoAsync(solicitudId, motivo, token)),
            isDanger: true,
            details:
            [
                ("Motivo:", motivo),
            ]);
        await Task.CompletedTask;
    }

    private async Task EjecutarRechazoAsync(Guid solicitudId, string motivo, CancellationToken ct)
    {
        _navigationStore?.CloseModal();

        try
        {
            Ocupado = true;
            BusyMessage = "Rechazando solicitud de reestructura...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new RechazarReestructura(solicitudId, motivo, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("Solicitud de reestructuración rechazada.");
            MotivoRechazo = string.Empty;
            await CargarSolicitudesAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task AplicarSolicitudAsync(Guid solicitudId)
    {
        try
        {
            Ocupado = true;
            BusyMessage = "Regenerando tabla de amortización sobre el saldo de capital...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new AplicarReestructura(solicitudId, usuarioId), CancellationToken.None);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("¡Reestructuración aplicada exitosamente! Se generaron las nuevas cuotas y se preservó el histórico.");
            if (Credito != null)
            {
                var recarga = await _mediador.Send(new ObtenerCredito(Credito.Id), CancellationToken.None);
                if (recarga.EsExitoso)
                {
                    Credito = recarga.Valor;
                }
            }

            await CargarSolicitudesAsync(CancellationToken.None);
            await CargarGestionAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    // ── Gestión de cartera ───────────────────────────────────
    [RelayCommand]
    private async Task RegistrarPausaAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore?.ShowError("Consulte un crédito primero.");
            return;
        }

        if (PausaDesde is null || PausaHasta is null)
        {
            _navigationStore?.ShowError("Seleccione el rango de fechas de la pausa.");
            return;
        }

        if (PausaHasta < PausaDesde)
        {
            _navigationStore?.ShowError("La fecha fin no puede ser anterior al inicio.");
            return;
        }

        if (string.IsNullOrWhiteSpace(MotivoPausa))
        {
            _navigationStore?.ShowError("El motivo de la pausa es obligatorio.");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Registrando pausa de mora...";
            var r = await _mediador.Send(new RegistrarPausaMora(
                Credito.Id, PausaDesde.Value, PausaHasta.Value,
                MotivoPausa.Trim(), UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("Pausa de mora registrada. El proceso diario no subirá el peldaño en ese rango.");
            MotivoPausa = string.Empty;
            await CargarGestionAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task AplicarCargoCreditoAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore?.ShowError("Consulte un crédito primero.");
            return;
        }

        var catalogo = CargosCatalogo.FirstOrDefault(c => c.Id == CargoCreditoCatalogoId);
        if (catalogo is null)
        {
            _navigationStore?.ShowError("Seleccione un cargo del catálogo.");
            return;
        }

        if (CargoCreditoMonto is null or <= 0)
        {
            _navigationStore?.ShowError("El monto del cargo debe ser mayor a $ 0.00.");
            return;
        }

        if (!Enum.TryParse<TipoCargoCredito>(CargoCreditoTipo, out var tipo))
        {
            _navigationStore?.ShowError("Tipo de cargo inválido.");
            return;
        }

        if (!Enum.TryParse<MomentoCargoCredito>(CargoCreditoMomento, out var momento))
        {
            _navigationStore?.ShowError("Momento del cargo inválido.");
            return;
        }

        if (momento == MomentoCargoCredito.Cuota && CargoCreditoCuota <= 0)
        {
            _navigationStore?.ShowError("El cargo por cuota exige número de cuota.");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Aplicando cargo al crédito...";
            var r = await _mediador.Send(new AplicarCargoCredito(
                Credito.Id, catalogo.Id, catalogo.Nombre, tipo, momento,
                CargoCreditoMonto.Value, UsuarioActual(),
                momento == MomentoCargoCredito.Cuota ? CargoCreditoCuota : null), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Cargo '{catalogo.Nombre}' aplicado al crédito.");
            CargoCreditoMonto = null;
            await CargarGestionAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task AnularCargoCreditoAsync(int indice, CancellationToken ct)
    {
        if (Credito is null)
        {
            return;
        }

        var creditoId = Credito.Id;
        _navigationStore?.ShowConfirmation(
            title: "Anular cargo del crédito",
            message: "¿Confirma anular el cargo? Solo cargos pendientes.",
            confirmText: "Anular",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarAnularCargoCreditoAsync(creditoId, indice, token)),
            isDanger: true);
        await Task.CompletedTask;
    }

    private async Task EjecutarAnularCargoCreditoAsync(Guid creditoId, int indice, CancellationToken ct)
    {
        _navigationStore?.CloseModal();

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new AnularCargoCredito(creditoId, indice, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("Cargo del crédito anulado.");
            await CargarGestionAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task ExonerarCargoCreditoAsync(int indice, CancellationToken ct)
    {
        if (Credito is null)
        {
            return;
        }

        var creditoId = Credito.Id;
        _navigationStore?.ShowConfirmation(
            title: "Exonerar cargo del crédito",
            message: "¿Confirma exonerar el cargo? Solo cargos pendientes.",
            confirmText: "Exonerar",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarExonerarCargoCreditoAsync(creditoId, indice, token)),
            isDanger: false);
        await Task.CompletedTask;
    }

    private async Task EjecutarExonerarCargoCreditoAsync(Guid creditoId, int indice, CancellationToken ct)
    {
        _navigationStore?.CloseModal();

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ExonerarCargoCredito(creditoId, indice, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("Cargo del crédito exonerado.");
            await CargarGestionAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task RegistrarBuroAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore?.ShowError("Consulte un crédito primero.");
            return;
        }

        if (string.IsNullOrWhiteSpace(BuroFuente))
        {
            _navigationStore?.ShowError("Indique la fuente (central de riesgo).");
            return;
        }

        if (BuroScore is < 0 or > 1000)
        {
            _navigationStore?.ShowError("El score debe estar entre 0 y 1000.");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Registrando verificación de buró...";
            var r = await _mediador.Send(new RegistrarVerificacionBuro(
                Credito.Id, BuroFuente.Trim(), BuroScore, BuroRespuesta, BuroScoreMinimo, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("Verificación de buró registrada.");
            BuroRespuesta = null;
            await CargarGestionAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task ReasignarOficialAsync(CancellationToken ct)
    {
        if (Credito is null)
        {
            _navigationStore?.ShowError("Consulte un crédito primero.");
            return;
        }

        if (NuevoOficialId is null || NuevoOficialId == Guid.Empty)
        {
            _navigationStore?.ShowError("Seleccione el nuevo oficial.");
            return;
        }

        if (string.IsNullOrWhiteSpace(MotivoReasignacion))
        {
            _navigationStore?.ShowError("El motivo de la reasignación es obligatorio.");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Reasignando oficial...";
            var r = await _mediador.Send(new ReasignarOficial(
                Credito.Id, NuevoOficialId, MotivoReasignacion.Trim(), UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("Oficial del crédito reasignado.");
            MotivoReasignacion = string.Empty;
            await CargarGestionAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task ReasignarCarteraAsync(CancellationToken ct)
    {
        if (CarteraOrigenId is null || CarteraOrigenId == Guid.Empty)
        {
            _navigationStore?.ShowError("Seleccione el oficial origen.");
            return;
        }

        if (CarteraDestinoId is null || CarteraDestinoId == Guid.Empty)
        {
            _navigationStore?.ShowError("Seleccione el oficial destino.");
            return;
        }

        if (string.IsNullOrWhiteSpace(MotivoReasignacionCartera))
        {
            _navigationStore?.ShowError("El motivo del traspaso de cartera es obligatorio.");
            return;
        }

        var origen = CarteraOrigenId.Value;
        var destino = CarteraDestinoId.Value;
        var motivo = MotivoReasignacionCartera.Trim();
        _navigationStore?.ShowConfirmation(
            title: "Traspasar cartera",
            message: "¿Confirma mover todos los créditos activos del oficial origen al destino?",
            confirmText: "Traspasar",
            confirmCommand: new AsyncRelayCommand(async token => await EjecutarReasignacionCarteraAsync(origen, destino, motivo, token)),
            isDanger: true);
        await Task.CompletedTask;
    }

    private async Task EjecutarReasignacionCarteraAsync(Guid origen, Guid destino, string motivo, CancellationToken ct)
    {
        _navigationStore?.CloseModal();

        try
        {
            Ocupado = true;
            BusyMessage = "Traspasando cartera...";
            var r = await _mediador.Send(new ReasignarCartera(origen, destino, motivo, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Cartera traspasada: {r.Valor} crédito(s) movidos.");
            MotivoReasignacionCartera = string.Empty;
            await CargarCarteraVencidaAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    private string UsuarioActual() => _sesion?.UsuarioId ?? "admin";

    private async Task CargarGestionAsync(CancellationToken ct)
    {
        Gestion = null;
        if (Credito is null)
        {
            return;
        }

        var g = await _mediador.Send(new ObtenerGestionCartera(Credito.Id), ct);
        if (g.EsExitoso)
        {
            Gestion = g.Valor;
        }

        var p = await _mediador.Send(new ListarPersonal(SoloActivos: true, SoloOficiales: true), ct);
        if (p.EsExitoso)
        {
            Oficiales.Clear();
            foreach (var o in p.Valor)
            {
                Oficiales.Add(o);
            }
        }

        var c = await _mediador.Send(new ListarCargos(SoloActivos: true), ct);
        if (c.EsExitoso)
        {
            CargosCatalogo.Clear();
            foreach (var cargo in c.Valor)
            {
                CargosCatalogo.Add(cargo);
            }

            if (CargoCreditoCatalogoId == Guid.Empty && CargosCatalogo.Count > 0)
            {
                CargoCreditoCatalogoId = CargosCatalogo[0].Id;
            }
        }
    }

    [RelayCommand]
    private async Task EjecutarGaranteAsync(CancellationToken ct)
    {
        if (Credito is null || Credito.Garantes.Count == 0)
        {
            _navigationStore?.ShowError("El crédito no posee garantes solidarios para ejecutar.");
            return;
        }

        if (MontoEjecucionGarante is null or <= 0)
        {
            _navigationStore?.ShowError("El monto a ejecutar debe ser mayor a $ 0.00.");
            return;
        }

        if (IndiceGarante < 0 || IndiceGarante >= Credito.Garantes.Count)
        {
            _navigationStore?.ShowError("Seleccione un garante válido de la lista.");
            return;
        }

        var medio = MediosPago.FirstOrDefault(m => m.EsEfectivo) ?? MediosPago.FirstOrDefault();
        if (medio is null)
        {
            _navigationStore?.ShowError("No hay medios de pago disponibles.");
            return;
        }

        if (medio.EsEfectivo && TurnoActivo is null)
        {
            _navigationStore?.ShowError("La ejecución en efectivo exige turno de caja abierto.");
            return;
        }

        try
        {
            Ocupado = true;
            BusyMessage = "Ejecutando cobro al garante solidario...";
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var turnoId = medio.EsEfectivo ? TurnoActivo?.Id : null;
            var monto = MontoEjecucionGarante.Value;

            var r = await _mediador.Send(new EjecutarGarante(
                Credito.Id, IndiceGarante, monto, medio.Id, usuarioId, turnoId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Garante ejecutado por $ {monto:N2} y aplicado a la deuda del crédito.");
            MontoEjecucionGarante = null;
            var recarga = await _mediador.Send(new ObtenerCredito(Credito.Id), ct);
            if (recarga.EsExitoso)
            {
                Credito = recarga.Valor;
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    private async Task CargarAsync(Guid? creditoId, CancellationToken ct)
    {
        try
        {
            Ocupado = true;

            var m = await _mediador.Send(new ListarMediosPago(SoloActivos: true), ct);
            if (m.EsExitoso)
            {
                MediosPago.Clear();
                foreach (var medio in m.Valor)
                {
                    MediosPago.Add(medio);
                }
            }

            var t = await _mediador.Send(new ListarTurnos(SoloAbiertos: true), ct);
            if (t.EsExitoso)
            {
                TurnoActivo = t.Valor.FirstOrDefault(x => x.Estado == "Abierto");
            }

            if (creditoId.HasValue)
            {
                var r = await _mediador.Send(new ObtenerCredito(creditoId.Value), ct);
                if (r.EsExitoso)
                {
                    Credito = r.Valor;
                }
            }

            await CargarCarteraVencidaAsync(ct);
            await CargarSolicitudesAsync(ct);
            await CargarGestionAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    private async Task CargarCarteraVencidaAsync(CancellationToken ct)
    {
        var r = await _mediador.Send(new ListarCarteraVencida(), ct);
        if (!r.EsExitoso)
        {
            _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
            return;
        }

        CarteraVencida.Clear();
        foreach (var fila in r.Valor)
        {
            CarteraVencida.Add(fila);
        }
    }

    private async Task CargarSolicitudesAsync(CancellationToken ct)
    {
        Solicitudes.Clear();
        if (Credito is null)
        {
            return;
        }

        var s = await _mediador.Send(new ListarSolicitudesReestructura(Credito.Id), ct);
        if (s.EsExitoso)
        {
            foreach (var sol in s.Valor)
            {
                Solicitudes.Add(sol);
            }
        }
    }
}
