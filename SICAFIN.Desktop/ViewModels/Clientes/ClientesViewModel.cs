using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;
using SICAFIN.Desktop.ViewModels.Dialogs;

namespace SICAFIN.Desktop.ViewModels.Clientes;

/// <summary>
/// Gestión corporativa de Clientes: padrón paginado, alta con validación matemática de cédula
/// en el dominio, aprobación cooperativa, actualización de datos y consulta de ficha integral con selector modal.
/// </summary>
public sealed partial class ClientesViewModel : ViewModelBase
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    private string? _busqueda;

    [ObservableProperty]
    private string _estadoFiltro = "Todos";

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
    private bool _mostrarFormularioRegistro;

    [ObservableProperty]
    private bool _mostrarFormularioEdicion;

    [ObservableProperty]
    private bool _mostrarFichaDetalle;

    // Búsqueda accesible de Ficha
    [ObservableProperty]
    private string _busquedaFicha = string.Empty;

    // Búsqueda accesible de Edición
    [ObservableProperty]
    private string _busquedaEdicion = string.Empty;

    // Paginación
    [ObservableProperty]
    private int _paginaActual = 1;

    [ObservableProperty]
    private int _totalPaginas = 1;

    [ObservableProperty]
    private int _totalRegistros;

    [ObservableProperty]
    private int _tamanoPagina = 12;

    // Campos de Formulario de Registro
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
    private string? _telefono;

    [ObservableProperty]
    private string? _email;

    [ObservableProperty]
    private string? _ciudad;

    [ObservableProperty]
    private string? _calle;

    [ObservableProperty]
    private string _motivo = string.Empty;

    [ObservableProperty]
    private Guid _sucursalId;

    // Campos de Formulario de Edición
    [ObservableProperty]
    private Guid? _editarClienteId;

    [ObservableProperty]
    private string _editarNumeroCliente = string.Empty;

    [ObservableProperty]
    private string _editarDocumento = string.Empty;

    [ObservableProperty]
    private string _editarNombres = string.Empty;

    [ObservableProperty]
    private string _editarApellidos = string.Empty;

    [ObservableProperty]
    private string? _editarCalle;

    [ObservableProperty]
    private string? _editarNumeroCalle;

    [ObservableProperty]
    private string? _editarCiudad;

    [ObservableProperty]
    private string? _editarProvincia;

    [ObservableProperty]
    private string? _editarTelefono;

    [ObservableProperty]
    private string? _editarEmail;

    [ObservableProperty]
    private string? _editarCelular;

    [ObservableProperty]
    private string? _editarGenero;

    [ObservableProperty]
    private DateOnly? _editarFechaNacimiento;

    [ObservableProperty]
    private string? _editarObservaciones;

    public ObservableCollection<ClienteDto> Clientes { get; } = [];
    public ObservableCollection<SucursalDto> Sucursales { get; } = [];
    public string[] TiposDocumento { get; } = ["Cedula", "RUC", "Pasaporte"];
    public string[] EstadosFiltro { get; } = ["Todos", "Pendiente", "Aprobado", "Rechazado", "Suspendido"];
    public string[] GenerosDisponibles { get; } = ["Masculino", "Femenino", "Otro"];

    public bool PuedeAprobarSeleccionado => Seleccionado != null && Seleccionado.Estado == "Pendiente";
    public bool PuedeAprobarDetalle => Detalle != null && Detalle.Estado == "Pendiente";

    partial void OnSeleccionadoChanged(ClienteDto? value)
    {
        OnPropertyChanged(nameof(PuedeAprobarSeleccionado));
    }

    partial void OnDetalleChanged(ClienteDto? value)
    {
        OnPropertyChanged(nameof(PuedeAprobarDetalle));
    }

    public ClientesViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
        if (_mediador != null)
        {
            _ = BuscarAsync(CancellationToken.None);
        }
    }

    public ClientesViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

    [RelayCommand]
    public void AlternarFormularioRegistro()
    {
        MostrarFormularioRegistro = !MostrarFormularioRegistro;
        if (MostrarFormularioRegistro)
        {
            MostrarFichaDetalle = false;
            MostrarFormularioEdicion = false;
            Error = null;
            Aviso = null;
        }
        else
        {
            LimpiarFormulario();
        }
    }

    [RelayCommand]
    public void CerrarDetalle()
    {
        MostrarFichaDetalle = false;
    }

    [RelayCommand]
    public void CerrarEdicion()
    {
        MostrarFormularioEdicion = false;
    }

    public void CargarParaEdicion(ClienteDto cliente)
    {
        EditarClienteId = cliente.Id;
        EditarNumeroCliente = cliente.NumeroCliente;
        EditarDocumento = cliente.NumeroDocumento;
        EditarNombres = cliente.Nombres;
        EditarApellidos = cliente.Apellidos;
        EditarCalle = cliente.Calle;
        EditarNumeroCalle = cliente.Numero;
        EditarCiudad = cliente.Ciudad;
        EditarProvincia = cliente.Provincia;
        EditarTelefono = cliente.Telefono;
        EditarEmail = cliente.Email;
        EditarCelular = cliente.Celular;
        EditarGenero = cliente.Genero;
        EditarFechaNacimiento = cliente.FechaNacimiento;
        EditarObservaciones = cliente.Observaciones;
        BusquedaEdicion = cliente.NumeroCliente;

        MostrarFormularioEdicion = true;
        MostrarFormularioRegistro = false;
        MostrarFichaDetalle = false;
    }

    [RelayCommand]
    public void AbrirEdicion(ClienteDto? cliente)
    {
        var target = cliente ?? Seleccionado ?? Detalle;
        if (target != null)
        {
            CargarParaEdicion(target);
        }
        else
        {
            EditarClienteId = null;
            EditarNumeroCliente = string.Empty;
            EditarDocumento = string.Empty;
            EditarNombres = string.Empty;
            EditarApellidos = string.Empty;
            EditarCalle = null;
            EditarNumeroCalle = null;
            EditarCiudad = null;
            EditarProvincia = null;
            EditarTelefono = null;
            EditarEmail = null;
            EditarCelular = null;
            EditarGenero = null;
            EditarFechaNacimiento = null;
            EditarObservaciones = null;
            BusquedaEdicion = string.Empty;

            MostrarFormularioEdicion = true;
            MostrarFormularioRegistro = false;
            MostrarFichaDetalle = false;
        }
    }

    [RelayCommand]
    private void AbrirSelectorClienteEdicionModal()
    {
        if (_navigationStore is null || _mediador is null) return;

        _navigationStore.ShowModal(new ClienteSelectorDialogViewModel(
            _mediador,
            _navigationStore,
            cliente =>
            {
                CargarParaEdicion(cliente);
            },
            BusquedaEdicion));
    }

    [RelayCommand]
    private async Task BuscarClienteEdicionAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(BusquedaEdicion))
        {
            _navigationStore?.ShowError("Ingrese un número de cliente, documento o apellido para buscar.");
            return;
        }

        try
        {
            Ocupado = true;
            var termino = BusquedaEdicion.Trim();
            var r = await _mediador.Send(new ListarClientes(Busqueda: termino, Estado: null, Pagina: 1, TamanoPagina: 10), ct);
            if (!r.EsExitoso || r.Valor.Items.Count == 0)
            {
                _navigationStore?.ShowError($"No se encontró ningún cliente con '{termino}'. Puede usar la lupa.");
                return;
            }

            var exacto = r.Valor.Items.FirstOrDefault(c =>
                c.NumeroCliente.Equals(termino, StringComparison.OrdinalIgnoreCase) ||
                c.NumeroDocumento.Equals(termino, StringComparison.OrdinalIgnoreCase))
                ?? r.Valor.Items[0];

            CargarParaEdicion(exacto);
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
    private async Task GuardarEdicionAsync(CancellationToken ct)
    {
        if (EditarClienteId is null || EditarClienteId == Guid.Empty)
        {
            _navigationStore?.ShowError("Seleccione primero un cliente para actualizar.");
            return;
        }

        if (string.IsNullOrWhiteSpace(EditarNombres) || string.IsNullOrWhiteSpace(EditarApellidos))
        {
            _navigationStore?.ShowError("Nombres y apellidos son obligatorios.");
            return;
        }

        try
        {
            Ocupado = true;
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new ActualizarCliente(
                ClienteId: EditarClienteId.Value,
                UsuarioId: usuarioId,
                Nombres: EditarNombres.Trim(),
                Apellidos: EditarApellidos.Trim(),
                Calle: string.IsNullOrWhiteSpace(EditarCalle) ? null : EditarCalle.Trim(),
                NumeroCalle: string.IsNullOrWhiteSpace(EditarNumeroCalle) ? null : EditarNumeroCalle.Trim(),
                Ciudad: string.IsNullOrWhiteSpace(EditarCiudad) ? null : EditarCiudad.Trim(),
                Provincia: string.IsNullOrWhiteSpace(EditarProvincia) ? null : EditarProvincia.Trim(),
                FechaNacimiento: EditarFechaNacimiento,
                Genero: EditarGenero,
                Telefono: string.IsNullOrWhiteSpace(EditarTelefono) ? null : EditarTelefono.Trim(),
                Email: string.IsNullOrWhiteSpace(EditarEmail) ? null : EditarEmail.Trim(),
                Celular: string.IsNullOrWhiteSpace(EditarCelular) ? null : EditarCelular.Trim(),
                Observaciones: string.IsNullOrWhiteSpace(EditarObservaciones) ? null : EditarObservaciones.Trim()), ct);

            if (!r.EsExitoso)
            {
                var msg = string.Join(" ", r.Errores.Select(e => e.Mensaje));
                _navigationStore?.ShowError(msg);
                return;
            }

            _navigationStore?.ShowSuccess($"Cliente {EditarNumeroCliente} actualizado correctamente.");
            MostrarFormularioEdicion = false;
            await CargarClientesAsync(ct);

            if (Detalle?.Id == EditarClienteId.Value)
            {
                await CargarDetalleAsync(EditarClienteId.Value, ct);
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

    [RelayCommand]
    private void AbrirSelectorClienteModal()
    {
        if (_navigationStore is null || _mediador is null) return;

        _navigationStore.ShowModal(new ClienteSelectorDialogViewModel(
            _mediador,
            _navigationStore,
            async cliente =>
            {
                BusquedaFicha = cliente.NumeroCliente;
                await CargarDetalleAsync(cliente.Id, CancellationToken.None);
                MostrarFichaDetalle = true;
                MostrarFormularioRegistro = false;
                MostrarFormularioEdicion = false;
            },
            BusquedaFicha));
    }

    [RelayCommand]
    private async Task ConsultarFichaAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(BusquedaFicha))
        {
            _navigationStore?.ShowError("Ingrese un número de cliente, documento o apellidos para consultar.");
            return;
        }

        try
        {
            Ocupado = true;
            var termino = BusquedaFicha.Trim();
            var r = await _mediador.Send(new ListarClientes(Busqueda: termino, Estado: null, Pagina: 1, TamanoPagina: 10), ct);
            if (!r.EsExitoso || r.Valor.Items.Count == 0)
            {
                _navigationStore?.ShowError($"No se encontró ningún cliente con '{termino}'. Puede usar la lupa.");
                return;
            }

            var exacto = r.Valor.Items.FirstOrDefault(c =>
                c.NumeroCliente.Equals(termino, StringComparison.OrdinalIgnoreCase) ||
                c.NumeroDocumento.Equals(termino, StringComparison.OrdinalIgnoreCase))
                ?? r.Valor.Items[0];

            BusquedaFicha = exacto.NumeroCliente;
            await CargarDetalleAsync(exacto.Id, ct);
            MostrarFichaDetalle = true;
            MostrarFormularioRegistro = false;
            MostrarFormularioEdicion = false;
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
    private void LimpiarFicha()
    {
        BusquedaFicha = string.Empty;
        Detalle = null;
    }

    [RelayCommand]
    private async Task SiguientePaginaAsync(CancellationToken ct)
    {
        if (PaginaActual < TotalPaginas)
        {
            PaginaActual++;
            await CargarClientesAsync(ct);
        }
    }

    [RelayCommand]
    private async Task AnteriorPaginaAsync(CancellationToken ct)
    {
        if (PaginaActual > 1)
        {
            PaginaActual--;
            await CargarClientesAsync(ct);
        }
    }

    [RelayCommand]
    private async Task BuscarAsync(CancellationToken ct)
    {
        PaginaActual = 1;
        await CargarSucursalesAsync(ct);
        await CargarClientesAsync(ct);
    }

    private async Task CargarSucursalesAsync(CancellationToken ct)
    {
        if (Sucursales.Count > 0) return;

        try
        {
            var sucs = await _mediador.Send(new ListarSucursales(), ct);
            if (sucs.EsExitoso)
            {
                Sucursales.Clear();
                foreach (var s in sucs.Valor) Sucursales.Add(s);
                if (SucursalId == Guid.Empty)
                {
                    var matriz = Sucursales.FirstOrDefault(x => x.EsMatriz)?.Id
                        ?? Sucursales.FirstOrDefault(x => x.Codigo == "01")?.Id
                        ?? Sucursales.FirstOrDefault()?.Id;
                    if (matriz.HasValue) SucursalId = matriz.Value;
                }
            }
        }
        catch { }
    }

    private async Task CargarClientesAsync(CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            string? filtroEstado = EstadoFiltro == "Todos" ? null : EstadoFiltro;
            var r = await _mediador.Send(new ListarClientes(Busqueda, filtroEstado, PaginaActual, TamanoPagina), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            Clientes.Clear();
            foreach (var s in r.Valor.Items)
                Clientes.Add(s);

            TotalRegistros = r.Valor.Total;
            TotalPaginas = r.Valor.TotalPaginas > 0 ? r.Valor.TotalPaginas : 1;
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
    private async Task VerDetalleAsync(CancellationToken ct)
    {
        if (Seleccionado is null)
        {
            _navigationStore?.ShowError("Seleccione un cliente del padrón.");
            return;
        }

        BusquedaFicha = Seleccionado.NumeroCliente;
        await CargarDetalleAsync(Seleccionado.Id, ct);
        MostrarFichaDetalle = true;
        MostrarFormularioRegistro = false;
        MostrarFormularioEdicion = false;
    }

    private async Task CargarDetalleAsync(Guid clienteId, CancellationToken ct)
    {
        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ConsultarCliente(clienteId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }
            Detalle = r.Valor;
            OnPropertyChanged(nameof(PuedeAprobarDetalle));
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
    private async Task RegistrarAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(NumeroDocumento) || string.IsNullOrWhiteSpace(Nombres) || string.IsNullOrWhiteSpace(Apellidos))
        {
            _navigationStore?.ShowError("Documento de identificación, nombres y apellidos son obligatorios.");
            return;
        }
        if (SucursalId == Guid.Empty)
        {
            _navigationStore?.ShowError("Debe seleccionar una agencia o sucursal.");
            return;
        }

        try
        {
            Ocupado = true;
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new RegistrarCliente(
                NumeroDocumento.Trim(), TipoDocumento, Nombres.Trim(), Apellidos.Trim(),
                SucursalId, usuarioId,
                Calle: string.IsNullOrWhiteSpace(Calle) ? null : Calle.Trim(),
                Ciudad: string.IsNullOrWhiteSpace(Ciudad) ? null : Ciudad.Trim(),
                Telefono: string.IsNullOrWhiteSpace(Telefono) ? null : Telefono.Trim(),
                Email: string.IsNullOrWhiteSpace(Email) ? null : Email.Trim(),
                Celular: string.IsNullOrWhiteSpace(Celular) ? null : Celular.Trim()), ct);

            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess("Cliente registrado exitosamente con estado Pendiente.");
            MostrarFormularioRegistro = false;
            LimpiarFormulario();
            await CargarClientesAsync(ct);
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
    private async Task AprobarAsync(CancellationToken ct)
    {
        var cliente = Detalle ?? Seleccionado;
        if (cliente is null)
        {
            _navigationStore?.ShowError("Seleccione un cliente para aprobar.");
            return;
        }

        try
        {
            Ocupado = true;
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new AprobarCliente(cliente.Id, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Cliente {cliente.NumeroCliente} aprobado correctamente.");
            await CargarClientesAsync(ct);

            if (Detalle?.Id == cliente.Id)
            {
                await CargarDetalleAsync(cliente.Id, ct);
            }

            OnPropertyChanged(nameof(PuedeAprobarDetalle));
            OnPropertyChanged(nameof(PuedeAprobarSeleccionado));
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
    private async Task RechazarAsync(CancellationToken ct)
    {
        var cliente = Detalle ?? Seleccionado;
        if (cliente is null)
        {
            _navigationStore?.ShowError("Seleccione un cliente.");
            return;
        }
        if (string.IsNullOrWhiteSpace(Motivo))
        {
            _navigationStore?.ShowError("El motivo de rechazo es obligatorio.");
            return;
        }

        try
        {
            Ocupado = true;
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new RechazarCliente(cliente.Id, usuarioId, Motivo.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Cliente {cliente.NumeroCliente} rechazado.");
            Motivo = string.Empty;
            await CargarClientesAsync(ct);

            if (Detalle?.Id == cliente.Id)
            {
                await CargarDetalleAsync(cliente.Id, ct);
            }

            OnPropertyChanged(nameof(PuedeAprobarDetalle));
            OnPropertyChanged(nameof(PuedeAprobarSeleccionado));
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

    private void LimpiarFormulario()
    {
        NumeroDocumento = string.Empty;
        Nombres = string.Empty;
        Apellidos = string.Empty;
        Celular = null;
        Telefono = null;
        Email = null;
        Ciudad = null;
        Calle = null;
    }
}
