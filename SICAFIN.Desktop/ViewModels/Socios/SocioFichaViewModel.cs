using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Personal.Consultas;
using SICAFIN.Application.Personal.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>
/// Ficha del socio con tabs (equivale a clients-view de Mifos):
/// General, Direcciones, Familiares, Identificadores, Cargos e Historial.
/// Dividido en partials por tab (ver archivos adjuntos); este archivo cubre
/// General: identidad, búsqueda, ciclo de vida y asignación de oficial.
/// </summary>
public sealed partial class SocioFichaViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private readonly NavigationStore _navigationStore = null!;

    [ObservableProperty]
    private ClienteDto? _detalle;

    [ObservableProperty]
    private string _busquedaSocio = string.Empty;

    [ObservableProperty]
    private string _motivo = string.Empty;

    [ObservableProperty]
    private int _selectedTabIndex;

    public ObservableCollection<CargoClienteDto> Cargos { get; } = [];

    public string Iniciales
    {
        get
        {
            if (Detalle is null)
            {
                return "--";
            }

            var n = string.IsNullOrWhiteSpace(Detalle.Nombres) ? "?" : Detalle.Nombres[..1].ToUpperInvariant();
            var a = string.IsNullOrWhiteSpace(Detalle.Apellidos) ? string.Empty : Detalle.Apellidos[..1].ToUpperInvariant();
            return n + a;
        }
    }

    public bool PuedeAprobar => Detalle != null && Detalle.Estado == "Pendiente";
    public bool PuedeSuspender => Detalle != null && Detalle.Estado == "Aprobado";
    public bool PuedeReactivar => Detalle != null && Detalle.Estado == "Suspendido";
    public bool PuedeCerrar => Detalle != null && Detalle.Estado == "Aprobado";
    public bool PuedeRetirar => Detalle != null && (Detalle.Estado == "Aprobado" || Detalle.Estado == "Suspendido");

    public string DocumentoFicha =>
        Detalle is null ? string.Empty : $"{Detalle.TipoDocumento}: {Detalle.NumeroDocumento}";

    public string BadgeKind => Detalle?.Estado switch
    {
        "Pendiente" => "pending",
        "Aprobado" => "success",
        "Rechazado" => "error",
        "Suspendido" => "warning",
        "Cerrado" => "cancelled",
        "Retirado" => "cancelled",
        _ => "active",
    };

    public string NombreOficial
    {
        get
        {
            if (Detalle is null || Detalle.OficialId == Guid.Empty)
            {
                return "Sin asignar";
            }

            return Personales.FirstOrDefault(p => p.Id == Detalle.OficialId)?.NombreCompleto
                ?? "Asignado";
        }
    }

    public SocioFichaViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore)
    {
        BusyMessage = "Cargando ficha del socio...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
    }

    public SocioFichaViewModel() : this(
        null!,
        null!,
        null!) { }

    partial void OnDetalleChanged(ClienteDto? value)
    {
        OnPropertyChanged(nameof(Iniciales));
        OnPropertyChanged(nameof(PuedeAprobar));
        OnPropertyChanged(nameof(PuedeSuspender));
        OnPropertyChanged(nameof(PuedeReactivar));
        OnPropertyChanged(nameof(PuedeCerrar));
        OnPropertyChanged(nameof(PuedeRetirar));
        OnPropertyChanged(nameof(BadgeKind));
        OnPropertyChanged(nameof(DocumentoFicha));
        OnPropertyChanged(nameof(NombreOficial));
    }

    public void CargarAsync(Guid clienteId, CancellationToken ct)
    {
        _ = CargarDetalleAsync(clienteId, ct);
    }

    [RelayCommand]
    private async Task ConsultarAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(BusquedaSocio))
        {
            _navigationStore.ShowError("Ingrese número de socio, documento o apellidos para consultar.");
            return;
        }

        try
        {
            Ocupado = true;
            var termino = BusquedaSocio.Trim();
            var r = await _mediador.Send(new ListarClientes(Busqueda: termino, Estado: null, Pagina: 1, TamanoPagina: 10), ct);
            if (!r.EsExitoso || r.Valor.Items.Count == 0)
            {
                _navigationStore.ShowError($"No se encontró ningún socio con '{termino}'.");
                return;
            }

            var exacto = r.Valor.Items.FirstOrDefault(c =>
                c.NumeroCliente.Equals(termino, StringComparison.OrdinalIgnoreCase) ||
                c.NumeroDocumento.Equals(termino, StringComparison.OrdinalIgnoreCase))
                ?? r.Valor.Items[0];

            BusquedaSocio = exacto.NumeroCliente;
            await CargarDetalleAsync(exacto.Id, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task AprobarAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            _navigationStore.ShowError("Consulte primero la ficha de un socio.");
            return;
        }

        try
        {
            Ocupado = true;
            var usuarioId = UsuarioActual();
            var r = await _mediador.Send(new AprobarCliente(Detalle.Id, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore.ShowSuccess($"Socio {Detalle.NumeroCliente} aprobado correctamente.");
            await CargarDetalleAsync(Detalle.Id, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private async Task RechazarAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            _navigationStore.ShowError("Consulte primero la ficha de un socio.");
            return;
        }

        if (string.IsNullOrWhiteSpace(Motivo))
        {
            _navigationStore.ShowError("El motivo de rechazo es obligatorio.");
            return;
        }

        try
        {
            Ocupado = true;
            var usuarioId = UsuarioActual();
            var numero = Detalle.NumeroCliente;
            var r = await _mediador.Send(new RechazarCliente(Detalle.Id, usuarioId, Motivo.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore.ShowSuccess($"Socio {numero} rechazado.");
            Motivo = string.Empty;
            await CargarDetalleAsync(Detalle.Id, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    [RelayCommand]
    private void Editar()
    {
        if (Detalle is null)
        {
            _navigationStore.ShowError("Consulte primero la ficha de un socio.");
            return;
        }

        _navigationStore.SolicitarNavegacion("EditarSocio", Detalle.Id);
    }

    [RelayCommand]
    private void Volver()
    {
        _navigationStore.SolicitarNavegacion("Socios");
    }

    private async Task CargarDetalleAsync(Guid clienteId, CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ConsultarCliente(clienteId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            Detalle = r.Valor;
            await CargarCargosAsync(clienteId, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    private async Task CargarCargosAsync(Guid clienteId, CancellationToken ct)
    {
        try
        {
            var r = await _mediador.Send(new ListarCargosCliente(clienteId), ct);
            Cargos.Clear();
            if (r.EsExitoso)
            {
                foreach (var c in r.Valor)
                {
                    Cargos.Add(c);
                }
            }
        }
        catch (OperationCanceledException) { }
        catch
        {
            Cargos.Clear();
        }
    }

    private string UsuarioActual() => _sesion?.UsuarioId ?? "admin";

    [RelayCommand]
    private void CancelarDialogo()
    {
        _navigationStore.CloseModal();
    }

    private async Task RecargarFichaAsync(CancellationToken ct)
    {
        if (Detalle is not null)
        {
            await CargarDetalleAsync(Detalle.Id, ct);
        }
    }

    // ── Ciclo de vida ────────────────────────────────────────
    [RelayCommand]
    private void Suspender()
    {
        ConfirmarCambioEstado(
            "Suspender socio", "Se suspenderá temporalmente al socio.",
            "Suspender", true,
            (id, usuario) => new SuspenderCliente(id, usuario, null),
            "Socio suspendido.");
    }

    [RelayCommand]
    private void Reactivar()
    {
        ConfirmarCambioEstado(
            "Reactivar socio", "El socio volverá a estado Aprobado.",
            "Reactivar", false,
            (id, usuario) => new ReactivarCliente(id, usuario, null),
            "Socio reactivado.");
    }

    [RelayCommand]
    private void Cerrar()
    {
        ConfirmarCambioEstado(
            "Cerrar socio", "Se cerrará la ficha del socio.",
            "Cerrar", true,
            (id, usuario) => new CerrarCliente(id, usuario, null),
            "Socio cerrado.");
    }

    [RelayCommand]
    private void Retirar()
    {
        ConfirmarCambioEstado(
            "Retirar socio", "Se marcará al socio como retirado.",
            "Retirar", true,
            (id, usuario) => new RetirarCliente(id, usuario, null),
            "Socio retirado.");
    }

    private void ConfirmarCambioEstado<T>(
        string titulo, string mensaje, string textoConfirmar, bool esPeligroso,
        Func<Guid, string, T> fabrica, string mensajeExito)
        where T : IComando<Guid>
    {
        if (Detalle is null)
        {
            return;
        }

        var id = Detalle.Id;
        var usuario = UsuarioActual();
        _navigationStore.ShowConfirmation(
            titulo, mensaje, textoConfirmar,
            new AsyncRelayCommand(async ct => await EjecutarCambioEstadoAsync(
                fabrica(id, usuario), mensajeExito, ct)),
            isDanger: esPeligroso);
    }

    private async Task EjecutarCambioEstadoAsync<T>(T comando, string mensajeExito, CancellationToken ct)
        where T : IComando<Guid>
    {
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(comando, ct);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.ShowSuccess(mensajeExito);
            await RecargarFichaAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    // ── Asignar oficial ──────────────────────────────────────
    public ObservableCollection<PersonalDto> Personales { get; } = [];

    [ObservableProperty] private Guid? _dlgOficialId;

    [RelayCommand]
    private async Task AbrirAsignarOficialAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            return;
        }

        await CargarPersonalesAsync(ct);
        DlgOficialId = Detalle.OficialId;
        _navigationStore.ShowModal(new SocioDialogViewModel(
            this, "Asignar oficial", "Encargado del socio.",
            "Oficial", ConfirmarAsignarOficialCommand, CancelarDialogoCommand));
    }

    [RelayCommand]
    private async Task ConfirmarAsignarOficialAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            return;
        }

        try
        {
            Ocupado = true;
            var oficialId = DlgOficialId is { } seleccionado && seleccionado != Guid.Empty
                ? seleccionado
                : (Guid?)null;
            var r = await _mediador.Send(new AsignarOficialCliente(
                Detalle.Id, oficialId, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.ShowSuccess("Oficial asignado correctamente.");
            await RecargarFichaAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore.ShowError(ex.Message);
        }
        finally
        {
            Ocupado = false;
        }
    }

    private async Task CargarPersonalesAsync(CancellationToken ct)
    {
        if (Personales.Count > 0)
        {
            return;
        }

        try
        {
            var r = await _mediador.Send(new ListarPersonal(SoloActivos: true, SoloOficiales: true), ct);
            Personales.Clear();
            Personales.Add(new PersonalDto(
                Guid.Empty, "Sin asignar", string.Empty, "Sin asignar",
                string.Empty, string.Empty, null, Guid.Empty, false, null, null, null, true));
            if (r.EsExitoso)
            {
                foreach (var p in r.Valor)
                {
                    Personales.Add(p);
                }
            }

            OnPropertyChanged(nameof(NombreOficial));
        }
        catch (OperationCanceledException) { }
        catch
        {
        }
    }
}
