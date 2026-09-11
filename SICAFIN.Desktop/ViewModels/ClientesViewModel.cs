using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Services;
using SICAFIN.Infrastructure;

namespace SICAFIN.Desktop.ViewModels;

/// <summary>
/// Padrón de socios: búsqueda paginada, alta con validación de cédula en el
/// dominio y aprobación/rechazo con auditoría. Una consulta y un comando por acción.
/// </summary>
public sealed partial class ClientesViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;

    [ObservableProperty]
    private string? _busqueda;

    [ObservableProperty]
    private bool _ocupado;

    [ObservableProperty]
    private string? _error;

    [ObservableProperty]
    private string? _aviso;

    [ObservableProperty]
    private ClienteDto? _detalle;

    [ObservableProperty]
    private ClienteDto? _seleccionado;

    [ObservableProperty]
    private string _tipoDocumento = "Cedula";

    [ObservableProperty]
    private string _numeroDocumento = string.Empty;

    [ObservableProperty]
    private string _nombres = string.Empty;

    [ObservableProperty]
    private string _apellidos = string.Empty;

    [ObservableProperty]
    private string? _celular;

    [ObservableProperty]
    private string? _ciudad;

    [ObservableProperty]
    private string _motivo = string.Empty;

    [ObservableProperty]
    private Guid _sucursalId;

    public ObservableCollection<ClienteDto> Socios { get; } = [];
    public ObservableCollection<SucursalDto> Sucursales { get; } = [];
    public string[] TiposDocumento { get; } = ["Cedula", "RUC", "Pasaporte"];

    public ClientesViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
    }

    public ClientesViewModel() : this(null!, null!) { }

    [RelayCommand]
    private async Task BuscarAsync(CancellationToken ct)
    {
        Error = null;
        try
        {
            Ocupado = true;
            var sucs = await _mediador.Send(new ListarSucursales(), ct);
            if (sucs.EsExitoso)
            {
                Sucursales.Clear();
                foreach (var s in sucs.Valor) Sucursales.Add(s);
                if (SucursalId == Guid.Empty)
                {
                    var matriz = Sucursales.FirstOrDefault(x => x.EsMatriz)?.Id
                        ?? Sucursales.FirstOrDefault(x => x.Codigo == InicializadorBaseDatos.CodigoSucursalUnica)?.Id
                        ?? Sucursales.FirstOrDefault()?.Id;
                    if (matriz.HasValue) SucursalId = matriz.Value;
                }
            }
            var r = await _mediador.Send(new ListarClientes(Busqueda, null, 1, 20), ct);
            if (!r.EsExitoso)
            {
                Error = string.Join(" ", r.Errores.Select(e => e.Mensaje));
                return;
            }
            Socios.Clear();
            foreach (var s in r.Valor.Items)
                Socios.Add(s);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task VerDetalleAsync(CancellationToken ct)
    {
        Error = null;
        if (Seleccionado is null) { Error = "Seleccione un socio del padrón."; return; }
        await CargarDetalleAsync(Seleccionado.Id, ct);
    }

    private async Task CargarDetalleAsync(Guid clienteId, CancellationToken ct)
    {
        Error = null;
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ConsultarCliente(clienteId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Detalle = r.Valor;
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task RegistrarAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (string.IsNullOrWhiteSpace(NumeroDocumento) || string.IsNullOrWhiteSpace(Nombres)
            || string.IsNullOrWhiteSpace(Apellidos))
        {
            Error = "Documento, nombres y apellidos son obligatorios.";
            return;
        }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new RegistrarCliente(
                NumeroDocumento.Trim(), TipoDocumento, Nombres.Trim(), Apellidos.Trim(),
                SucursalId, _sesion.UsuarioId,
                Ciudad: string.IsNullOrWhiteSpace(Ciudad) ? null : Ciudad.Trim(),
                Celular: string.IsNullOrWhiteSpace(Celular) ? null : Celular.Trim()), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = "Socio registrado en estado Pendiente.";
            await CargarDetalleAsync(r.Valor, ct);
            await BuscarAsync(ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task AprobarAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (Detalle is null) { Error = "Seleccione un socio."; return; }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new AprobarCliente(Detalle.Id, _sesion.UsuarioId), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = $"Socio {Detalle.NumeroCliente} aprobado.";
            await CargarDetalleAsync(Detalle.Id, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }

    [RelayCommand]
    private async Task RechazarAsync(CancellationToken ct)
    {
        Error = null; Aviso = null;
        if (Detalle is null) { Error = "Seleccione un socio."; return; }
        if (string.IsNullOrWhiteSpace(Motivo)) { Error = "El motivo es obligatorio."; return; }
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new RechazarCliente(Detalle.Id, _sesion.UsuarioId, Motivo.Trim()), ct);
            if (!r.EsExitoso) { Error = string.Join(" ", r.Errores.Select(e => e.Mensaje)); return; }
            Aviso = $"Socio {Detalle.NumeroCliente} rechazado.";
            await CargarDetalleAsync(Detalle.Id, ct);
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { Error = ex.Message; }
        finally { Ocupado = false; }
    }
}
