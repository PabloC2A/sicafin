using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Common;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Application.Caja.Consultas;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Personal.Consultas;
using SICAFIN.Application.Personal.Dtos;
using SICAFIN.Desktop.Navigation;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>
/// Ficha del socio con tabs (equivale a clients-view de Mifos):
/// General, Direcciones, Familiares, Identificadores, Cargos e Historial.
/// </summary>
public sealed partial class SocioFichaViewModel : ViewModelBase, IBusyState
{
    private readonly IMediator _mediador = null!;
    private readonly SesionActual _sesion = null!;
    private NavigationStore? _navigationStore;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusy))]
    private bool _ocupado;

    public bool IsBusy => Ocupado;

    [ObservableProperty]
    private string _busyMessage = "Cargando ficha del socio...";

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

    public SocioFichaViewModel(IMediator mediador, SesionActual sesion)
    {
        _mediador = mediador;
        _sesion = sesion;
    }

    public SocioFichaViewModel() : this(
        App.Servicios != null ? App.Servicios.GetService<IMediator>()! : null!,
        App.Servicios != null ? App.Servicios.GetService<SesionActual>()! : null!) { }

    public void SetNavigationStore(NavigationStore navigationStore)
    {
        _navigationStore = navigationStore;
    }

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
            _navigationStore?.ShowError("Ingrese número de socio, documento o apellidos para consultar.");
            return;
        }

        try
        {
            Ocupado = true;
            var termino = BusquedaSocio.Trim();
            var r = await _mediador.Send(new ListarClientes(Busqueda: termino, Estado: null, Pagina: 1, TamanoPagina: 10), ct);
            if (!r.EsExitoso || r.Valor.Items.Count == 0)
            {
                _navigationStore?.ShowError($"No se encontró ningún socio con '{termino}'.");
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
        if (Detalle is null)
        {
            _navigationStore?.ShowError("Consulte primero la ficha de un socio.");
            return;
        }

        try
        {
            Ocupado = true;
            var usuarioId = _sesion?.UsuarioId ?? "admin";
            var r = await _mediador.Send(new AprobarCliente(Detalle.Id, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Socio {Detalle.NumeroCliente} aprobado correctamente.");
            await CargarDetalleAsync(Detalle.Id, ct);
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
        if (Detalle is null)
        {
            _navigationStore?.ShowError("Consulte primero la ficha de un socio.");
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
            var numero = Detalle.NumeroCliente;
            var r = await _mediador.Send(new RechazarCliente(Detalle.Id, usuarioId, Motivo.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.ShowSuccess($"Socio {numero} rechazado.");
            Motivo = string.Empty;
            await CargarDetalleAsync(Detalle.Id, ct);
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
    private void Editar()
    {
        if (Detalle is null)
        {
            _navigationStore?.ShowError("Consulte primero la ficha de un socio.");
            return;
        }

        _navigationStore?.SolicitarNavegacion("EditarSocio", Detalle.Id);
    }

    [RelayCommand]
    private void Volver()
    {
        _navigationStore?.SolicitarNavegacion("Socios");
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
            await CargarCargosAsync(clienteId, ct);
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

    // ── Catálogos para diálogos ──────────────────────────────
    public ObservableCollection<PersonalDto> Personales { get; } = [];
    public ObservableCollection<CargoDto> CargosCatalogo { get; } = [];
    public string[] TiposDireccion { get; } = ["Domicilio", "Trabajo", "Negocio", "Otra"];
    public string[] TiposIdentificador { get; } = ["Cédula", "RUC", "Pasaporte", "Licencia de conducir", "Planilla de servicio", "Otro"];
    public string[] Parentescos { get; } = ["Padre", "Madre", "Hijo/a", "Hermano/a", "Cónyuge", "Otro familiar", "Garante", "Referencia"];
    public string[] GenerosDisponibles { get; } = ["Masculino", "Femenino", "Otro"];

    // ── Campos de diálogo: dirección ─────────────────────────
    [ObservableProperty] private string _dlgDirTipo = "Domicilio";
    [ObservableProperty] private string _dlgDirCiudad = string.Empty;
    [ObservableProperty] private string _dlgDirProvincia = string.Empty;
    [ObservableProperty] private string? _dlgDirCalle;
    [ObservableProperty] private string? _dlgDirRecinto;
    [ObservableProperty] private string? _dlgDirPais;
    [ObservableProperty] private string? _dlgDirPostal;
    [ObservableProperty] private string? _dlgDirObservacion;

    // ── Campos de diálogo: familiar ──────────────────────────
    [ObservableProperty] private string _dlgFamNombres = string.Empty;
    [ObservableProperty] private string? _dlgFamApellidos;
    [ObservableProperty] private string _dlgFamParentesco = "Referencia";
    [ObservableProperty] private string? _dlgFamTelefono;
    [ObservableProperty] private DateOnly? _dlgFamFechaNac;
    [ObservableProperty] private string? _dlgFamGenero;
    [ObservableProperty] private bool _dlgFamEsDependiente;
    [ObservableProperty] private string? _dlgFamOcupacion;

    public DateTime? DlgFamFechaNacFecha
    {
        get => DlgFamFechaNac?.ToDateTime(TimeOnly.MinValue);
        set => DlgFamFechaNac = value.HasValue ? DateOnly.FromDateTime(value.Value) : null;
    }

    // ── Campos de diálogo: identificador ─────────────────────
    [ObservableProperty] private string _dlgIdTipo = "Cédula";
    [ObservableProperty] private string _dlgIdNumero = string.Empty;
    [ObservableProperty] private string? _dlgIdDescripcion;
    [ObservableProperty] private DateOnly? _dlgIdEmision;
    [ObservableProperty] private DateOnly? _dlgIdVencimiento;

    public DateTime? DlgIdEmisionFecha
    {
        get => DlgIdEmision?.ToDateTime(TimeOnly.MinValue);
        set => DlgIdEmision = value.HasValue ? DateOnly.FromDateTime(value.Value) : null;
    }

    public DateTime? DlgIdVencimientoFecha
    {
        get => DlgIdVencimiento?.ToDateTime(TimeOnly.MinValue);
        set => DlgIdVencimiento = value.HasValue ? DateOnly.FromDateTime(value.Value) : null;
    }

    // ── Campos de diálogo: cargo y oficial ───────────────────
    [ObservableProperty] private Guid _dlgCargoId;
    [ObservableProperty] private DateOnly? _dlgCargoVencimiento;
    [ObservableProperty] private Guid? _dlgOficialId;

    // ── Campos de diálogo: cobro / exoneración / anulación ────
    [ObservableProperty] private Guid _dlgCobroCargoId;
    [ObservableProperty] private string _dlgCobroCargoNombre = string.Empty;
    [ObservableProperty] private decimal _dlgCobroSaldo;
    [ObservableProperty] private decimal? _dlgCobroMonto;
    [ObservableProperty] private Guid _dlgCobroMedioId;
    [ObservableProperty] private string? _dlgCobroReferencia;
    [ObservableProperty] private string? _dlgCobroBanco;
    [ObservableProperty] private string _dlgCobroMotivo = string.Empty;
    [ObservableProperty] private TurnoCajaDto? _turnoCobro;

    public ObservableCollection<MedioPagoDto> MediosPagoCobro { get; } = [];

    public bool CobroRequiereBancoYReferencia =>
        MediosPagoCobro.FirstOrDefault(m => m.Id == DlgCobroMedioId) is { EsEfectivo: false };

    public string TurnoCobroTexto => TurnoCobro is null
        ? "Sin turno abierto (solo medios no efectivos)"
        : "Turno de caja abierto";

    public DateTime? DlgCargoVencimientoFecha
    {
        get => DlgCargoVencimiento?.ToDateTime(TimeOnly.MinValue);
        set => DlgCargoVencimiento = value.HasValue ? DateOnly.FromDateTime(value.Value) : null;
    }

    partial void OnDlgFamFechaNacChanged(DateOnly? value) => OnPropertyChanged(nameof(DlgFamFechaNacFecha));
    partial void OnDlgIdEmisionChanged(DateOnly? value) => OnPropertyChanged(nameof(DlgIdEmisionFecha));
    partial void OnDlgIdVencimientoChanged(DateOnly? value) => OnPropertyChanged(nameof(DlgIdVencimientoFecha));
    partial void OnDlgCargoVencimientoChanged(DateOnly? value) => OnPropertyChanged(nameof(DlgCargoVencimientoFecha));
    partial void OnDlgCobroMedioIdChanged(Guid value) => OnPropertyChanged(nameof(CobroRequiereBancoYReferencia));
    partial void OnTurnoCobroChanged(TurnoCajaDto? value) => OnPropertyChanged(nameof(TurnoCobroTexto));

    private string UsuarioActual() => _sesion?.UsuarioId ?? "admin";

    [RelayCommand]
    private void CancelarDialogo()
    {
        _navigationStore?.CloseModal();
    }

    private async Task RecargarFichaAsync(CancellationToken ct)
    {
        if (Detalle is not null)
        {
            await CargarDetalleAsync(Detalle.Id, ct);
        }
    }

    // ── Dirección ────────────────────────────────────────────
    [RelayCommand]
    private void AbrirDireccion()
    {
        if (Detalle is null)
        {
            return;
        }

        DlgDirTipo = "Domicilio";
        DlgDirCiudad = Detalle.Ciudad ?? string.Empty;
        DlgDirProvincia = Detalle.Provincia ?? string.Empty;
        DlgDirCalle = Detalle.Calle;
        DlgDirRecinto = null;
        DlgDirPais = "Ecuador";
        DlgDirPostal = null;
        DlgDirObservacion = null;
        _navigationStore?.ShowModal(new SocioDialogViewModel(
            this, "Agregar dirección", "Dirección adicional del socio.",
            "Direccion", ConfirmarDireccionCommand, CancelarDialogoCommand));
    }

    [RelayCommand]
    private async Task ConfirmarDireccionAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(DlgDirCiudad) || string.IsNullOrWhiteSpace(DlgDirProvincia))
        {
            _navigationStore?.ShowError("Ciudad y provincia son obligatorias.");
            return;
        }

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new AgregarDireccion(
                Detalle.Id, DlgDirTipo, DlgDirCiudad.Trim(), DlgDirProvincia.Trim(), UsuarioActual(),
                Calle: string.IsNullOrWhiteSpace(DlgDirCalle) ? null : DlgDirCalle.Trim(),
                Recinto: string.IsNullOrWhiteSpace(DlgDirRecinto) ? null : DlgDirRecinto.Trim(),
                Pais: string.IsNullOrWhiteSpace(DlgDirPais) ? null : DlgDirPais.Trim(),
                CodigoPostal: string.IsNullOrWhiteSpace(DlgDirPostal) ? null : DlgDirPostal.Trim(),
                Observacion: string.IsNullOrWhiteSpace(DlgDirObservacion) ? null : DlgDirObservacion.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.CloseModal();
            _navigationStore?.ShowSuccess("Dirección agregada correctamente.");
            await RecargarFichaAsync(ct);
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
    private void DesactivarDireccion(Guid direccionId)
    {
        if (Detalle is null)
        {
            return;
        }

        var id = Detalle.Id;
        _navigationStore?.ShowConfirmation(
            "Desactivar dirección",
            "La dirección quedará inactiva en la ficha del socio.",
            "Desactivar",
            new AsyncRelayCommand(async ct => await EjecutarCambioEstadoAsync(
                new DesactivarDireccion(id, direccionId, UsuarioActual()),
                "Dirección desactivada.", ct)),
            isDanger: true);
    }

    // ── Familiar ─────────────────────────────────────────────
    [RelayCommand]
    private void AbrirFamiliar()
    {
        if (Detalle is null)
        {
            return;
        }

        DlgFamNombres = string.Empty;
        DlgFamApellidos = null;
        DlgFamParentesco = "Referencia";
        DlgFamTelefono = null;
        DlgFamFechaNac = null;
        DlgFamGenero = null;
        DlgFamEsDependiente = false;
        DlgFamOcupacion = null;
        _navigationStore?.ShowModal(new SocioDialogViewModel(
            this, "Agregar familiar", "Familiar, garante o referencia del socio.",
            "Familiar", ConfirmarFamiliarCommand, CancelarDialogoCommand));
    }

    [RelayCommand]
    private async Task ConfirmarFamiliarAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(DlgFamNombres))
        {
            _navigationStore?.ShowError("Los nombres del familiar son obligatorios.");
            return;
        }

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new AgregarFamiliar(
                Detalle.Id, DlgFamNombres.Trim(), DlgFamParentesco, UsuarioActual(),
                Apellidos: string.IsNullOrWhiteSpace(DlgFamApellidos) ? null : DlgFamApellidos.Trim(),
                Telefono: string.IsNullOrWhiteSpace(DlgFamTelefono) ? null : DlgFamTelefono.Trim(),
                FechaNacimiento: DlgFamFechaNac,
                Genero: DlgFamGenero,
                EsDependiente: DlgFamEsDependiente,
                Ocupacion: string.IsNullOrWhiteSpace(DlgFamOcupacion) ? null : DlgFamOcupacion.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.CloseModal();
            _navigationStore?.ShowSuccess("Familiar agregado correctamente.");
            await RecargarFichaAsync(ct);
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
    private void EliminarFamiliar(Guid familiarId)
    {
        if (Detalle is null)
        {
            return;
        }

        var id = Detalle.Id;
        _navigationStore?.ShowConfirmation(
            "Eliminar familiar",
            "Se quitará al familiar de la ficha del socio.",
            "Eliminar",
            new AsyncRelayCommand(async ct => await EjecutarCambioEstadoAsync(
                new EliminarFamiliar(id, familiarId, UsuarioActual()),
                "Familiar eliminado.", ct)),
            isDanger: true);
    }

    // ── Identificador ────────────────────────────────────────
    [RelayCommand]
    private void AbrirIdentificador()
    {
        if (Detalle is null)
        {
            return;
        }

        DlgIdTipo = "Cédula";
        DlgIdNumero = string.Empty;
        DlgIdDescripcion = null;
        DlgIdEmision = null;
        DlgIdVencimiento = null;
        _navigationStore?.ShowModal(new SocioDialogViewModel(
            this, "Agregar identificador", "Documento adicional del socio.",
            "Identificador", ConfirmarIdentificadorCommand, CancelarDialogoCommand));
    }

    [RelayCommand]
    private async Task ConfirmarIdentificadorAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(DlgIdNumero))
        {
            _navigationStore?.ShowError("El número del identificador es obligatorio.");
            return;
        }

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new AgregarIdentificador(
                Detalle.Id, DlgIdTipo, DlgIdNumero.Trim(), UsuarioActual(),
                Descripcion: string.IsNullOrWhiteSpace(DlgIdDescripcion) ? null : DlgIdDescripcion.Trim(),
                FechaEmision: DlgIdEmision,
                FechaVencimiento: DlgIdVencimiento), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.CloseModal();
            _navigationStore?.ShowSuccess("Identificador agregado correctamente.");
            await RecargarFichaAsync(ct);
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
    private void DesactivarIdentificador(Guid identificadorId)
    {
        if (Detalle is null)
        {
            return;
        }

        var id = Detalle.Id;
        _navigationStore?.ShowConfirmation(
            "Desactivar identificador",
            "El identificador quedará inactivo en la ficha del socio.",
            "Desactivar",
            new AsyncRelayCommand(async ct => await EjecutarCambioEstadoAsync(
                new DesactivarIdentificador(id, identificadorId, UsuarioActual()),
                "Identificador desactivado.", ct)),
            isDanger: true);
    }

    // ── Aplicar cargo ────────────────────────────────────────
    [RelayCommand]
    private async Task AbrirAplicarCargoAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            return;
        }

        await CargarCatalogoCargosAsync(ct);
        DlgCargoId = Guid.Empty;
        DlgCargoVencimiento = null;
        _navigationStore?.ShowModal(new SocioDialogViewModel(
            this, "Aplicar cargo", "Cargo al socio. El cobro se realiza en Ventanilla.",
            "Cargo", ConfirmarAplicarCargoCommand, CancelarDialogoCommand));
    }

    [RelayCommand]
    private async Task ConfirmarAplicarCargoAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            return;
        }

        if (DlgCargoId == Guid.Empty)
        {
            _navigationStore?.ShowError("Debe seleccionar un cargo del catálogo.");
            return;
        }

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new AplicarCargo(
                Detalle.Id, DlgCargoId, UsuarioActual(), DlgCargoVencimiento), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.CloseModal();
            _navigationStore?.ShowSuccess("Cargo aplicado correctamente.");
            await CargarCargosAsync(Detalle.Id, ct);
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

    // ── Cobro / exoneración / anulación de cargos ────────────
    [RelayCommand]
    private async Task AbrirCobroCargoAsync(Guid cargoClienteId, CancellationToken ct)
    {
        var cargo = Cargos.FirstOrDefault(c => c.Id == cargoClienteId);
        if (cargo is null || cargo.Estado != "Pendiente" || cargo.SaldoPendiente <= 0)
        {
            _navigationStore?.ShowError("El cargo no admite cobros.");
            return;
        }

        await CargarMediosCobroAsync(ct);
        DlgCobroCargoId = cargo.Id;
        DlgCobroCargoNombre = cargo.Nombre;
        DlgCobroSaldo = cargo.SaldoPendiente;
        DlgCobroMonto = cargo.SaldoPendiente;
        DlgCobroReferencia = null;
        DlgCobroBanco = null;
        DlgCobroMotivo = string.Empty;
        _navigationStore?.ShowModal(new SocioDialogViewModel(
            this, "Cobrar cargo", $"$ {cargo.SaldoPendiente:N2} pendientes · {cargo.Nombre}",
            "CobroCargo", ConfirmarCobroCargoCommand, CancelarDialogoCommand, "Cobrar"));
    }

    [RelayCommand]
    private async Task ConfirmarCobroCargoAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            return;
        }

        if (DlgCobroMonto is null or <= 0)
        {
            _navigationStore?.ShowError("El monto a cobrar debe ser mayor a $ 0.00.");
            return;
        }

        if (DlgCobroMonto > DlgCobroSaldo)
        {
            _navigationStore?.ShowError($"El cobro no puede superar el saldo pendiente ($ {DlgCobroSaldo:N2}).");
            return;
        }

        var medio = MediosPagoCobro.FirstOrDefault(m => m.Id == DlgCobroMedioId);
        if (medio is null)
        {
            _navigationStore?.ShowError("Seleccione la forma de pago.");
            return;
        }

        if (medio.EsEfectivo && TurnoCobro is null)
        {
            _navigationStore?.ShowError("Regla de Caja: El cobro en efectivo exige un turno de caja abierto.");
            return;
        }

        if (!medio.EsEfectivo && string.IsNullOrWhiteSpace(DlgCobroReferencia))
        {
            _navigationStore?.ShowError("Para cobros no en efectivo debe ingresar el número de referencia / comprobante.");
            return;
        }

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new PagarCargo(
                DlgCobroCargoId, DlgCobroMonto.Value, medio.Id, UsuarioActual(),
                medio.EsEfectivo ? TurnoCobro?.Id : null,
                string.IsNullOrWhiteSpace(DlgCobroReferencia) ? null : DlgCobroReferencia.Trim(),
                string.IsNullOrWhiteSpace(DlgCobroBanco) ? null : DlgCobroBanco.Trim()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.CloseModal();
            _navigationStore?.ShowSuccess($"Cargo cobrado por $ {DlgCobroMonto:N2}.");
            await CargarCargosAsync(Detalle.Id, ct);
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
    private async Task AbrirExonerarCargoAsync(Guid cargoClienteId, CancellationToken ct)
    {
        var cargo = Cargos.FirstOrDefault(c => c.Id == cargoClienteId);
        if (cargo is null || cargo.Estado != "Pendiente" || cargo.SaldoPendiente <= 0)
        {
            _navigationStore?.ShowError("El cargo no admite exoneración.");
            return;
        }

        await CargarMediosCobroAsync(ct);
        DlgCobroCargoId = cargo.Id;
        DlgCobroCargoNombre = cargo.Nombre;
        DlgCobroSaldo = cargo.SaldoPendiente;
        DlgCobroMonto = cargo.SaldoPendiente;
        DlgCobroMotivo = string.Empty;
        _navigationStore?.ShowModal(new SocioDialogViewModel(
            this, "Exonerar cargo", $"$ {cargo.SaldoPendiente:N2} pendientes · {cargo.Nombre}",
            "ExonerarCargo", ConfirmarExonerarCargoCommand, CancelarDialogoCommand, "Exonerar"));
    }

    [RelayCommand]
    private async Task ConfirmarExonerarCargoAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            return;
        }

        if (DlgCobroMonto is null or <= 0)
        {
            _navigationStore?.ShowError("El monto a exonerar debe ser mayor a $ 0.00.");
            return;
        }

        if (DlgCobroMonto > DlgCobroSaldo)
        {
            _navigationStore?.ShowError($"La exoneración no puede superar el saldo pendiente ($ {DlgCobroSaldo:N2}).");
            return;
        }

        if (string.IsNullOrWhiteSpace(DlgCobroMotivo))
        {
            _navigationStore?.ShowError("La exoneración exige motivo (auditoría).");
            return;
        }

        var medio = MediosPagoCobro.FirstOrDefault(m => m.Id == DlgCobroMedioId);
        if (medio is null)
        {
            _navigationStore?.ShowError("Seleccione la forma de pago asociada.");
            return;
        }

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new ExonerarCargo(
                DlgCobroCargoId, DlgCobroMonto.Value, DlgCobroMotivo.Trim(), medio.Id, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.CloseModal();
            _navigationStore?.ShowSuccess($"Cargo exonerado por $ {DlgCobroMonto:N2}.");
            await CargarCargosAsync(Detalle.Id, ct);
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
    private void AbrirAnularCargo(Guid cargoClienteId)
    {
        var cargo = Cargos.FirstOrDefault(c => c.Id == cargoClienteId);
        if (cargo is null || cargo.Estado != "Pendiente")
        {
            _navigationStore?.ShowError("El cargo no se puede anular.");
            return;
        }

        if (cargo.MontoPagado > 0 || cargo.MontoExonerado > 0)
        {
            _navigationStore?.ShowError("El cargo tiene abonos; no se puede anular.");
            return;
        }

        DlgCobroCargoId = cargo.Id;
        DlgCobroCargoNombre = cargo.Nombre;
        DlgCobroSaldo = cargo.SaldoPendiente;
        DlgCobroMotivo = string.Empty;
        _navigationStore?.ShowModal(new SocioDialogViewModel(
            this, "Anular cargo", cargo.Nombre,
            "AnularCargo", ConfirmarAnularCargoCommand, CancelarDialogoCommand, "Anular"));
    }

    [RelayCommand]
    private async Task ConfirmarAnularCargoAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(DlgCobroMotivo))
        {
            _navigationStore?.ShowError("La anulación exige motivo.");
            return;
        }

        try
        {
            Ocupado = true;
            var r = await _mediador.Send(new AnularCargo(
                DlgCobroCargoId, DlgCobroMotivo.Trim(), UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.CloseModal();
            _navigationStore?.ShowSuccess("Cargo anulado.");
            await CargarCargosAsync(Detalle.Id, ct);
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

    private async Task CargarMediosCobroAsync(CancellationToken ct)
    {
        try
        {
            var m = await _mediador.Send(new ListarMediosPago(SoloActivos: true), ct);
            if (m.EsExitoso)
            {
                MediosPagoCobro.Clear();
                foreach (var medio in m.Valor)
                {
                    MediosPagoCobro.Add(medio);
                }

                DlgCobroMedioId = MediosPagoCobro.FirstOrDefault(x => x.EsEfectivo)?.Id
                    ?? MediosPagoCobro.FirstOrDefault()?.Id ?? Guid.Empty;
            }

            var t = await _mediador.Send(new ListarTurnos(SoloAbiertos: true), ct);
            if (t.EsExitoso)
            {
                TurnoCobro = t.Valor.FirstOrDefault(x => x.Estado == "Abierto");
            }
        }
        catch (OperationCanceledException) { }
        catch (Exception ex)
        {
            _navigationStore?.ShowError(ex.Message);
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
        _navigationStore?.ShowConfirmation(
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
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.CloseModal();
            _navigationStore?.ShowSuccess(mensajeExito);
            await RecargarFichaAsync(ct);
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

    // ── Asignar oficial ──────────────────────────────────────
    [RelayCommand]
    private async Task AbrirAsignarOficialAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            return;
        }

        await CargarPersonalesAsync(ct);
        DlgOficialId = Detalle.OficialId;
        _navigationStore?.ShowModal(new SocioDialogViewModel(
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
                _navigationStore?.ShowError(string.Join(" ", r.Errores.Select(e => e.Mensaje)));
                return;
            }

            _navigationStore?.CloseModal();
            _navigationStore?.ShowSuccess("Oficial asignado correctamente.");
            await RecargarFichaAsync(ct);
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

    private async Task CargarCatalogoCargosAsync(CancellationToken ct)
    {
        if (CargosCatalogo.Count > 0)
        {
            return;
        }

        try
        {
            var r = await _mediador.Send(new ListarCargos(SoloActivos: true), ct);
            if (r.EsExitoso)
            {
                CargosCatalogo.Clear();
                foreach (var c in r.Valor)
                {
                    CargosCatalogo.Add(c);
                }
            }
        }
        catch (OperationCanceledException) { }
        catch
        {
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
