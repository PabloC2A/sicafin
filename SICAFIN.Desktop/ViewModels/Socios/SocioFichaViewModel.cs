using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Threading;
using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MediatR;
using SICAFIN.Application.Ahorros.Consultas;
using SICAFIN.Application.Ahorros.Dtos;
using SICAFIN.Application.Aportes.Consultas;
using SICAFIN.Application.Aportes.Dtos;
using SICAFIN.Application.Clientes.Comandos;
using SICAFIN.Application.Clientes.Consultas;
using SICAFIN.Application.Clientes.Dtos;
using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Consultas;
using SICAFIN.Application.Creditos.Dtos;
using SICAFIN.Application.Personal.Consultas;
using SICAFIN.Application.Personal.Dtos;
using SICAFIN.Desktop.Navigation.Models;
using SICAFIN.Desktop.Navigation.Routes;
using SICAFIN.Desktop.Navigation.Services;
using SICAFIN.Desktop.Presentation.Lifecycle;
using SICAFIN.Desktop.Services;
using SICAFIN.Domain.Clientes;

namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>
/// Ficha del socio con tabs (equivale a clients-view de Mifos):
/// General, Cuentas, Direcciones, Familiares, Identificadores, Cargos e Historial.
/// Dividido en partials por tab (ver archivos adjuntos); este archivo cubre
/// General: identidad, búsqueda, ciclo de vida y asignación de oficial.
/// </summary>
public sealed partial class SocioFichaViewModel : ViewModelBase
{
    private readonly IMediator _mediador;
    private readonly SesionActual _sesion;
    private SociosPadronContext? _padronAnterior;
    private readonly NavigationStore _navigationStore;
    private readonly IDialogService _dialogos;

    [ObservableProperty]
    private ClienteDto? _detalle;

    [ObservableProperty]
    private string _busquedaSocio = string.Empty;

    [ObservableProperty]
    private string _motivo = string.Empty;

    [ObservableProperty]
    private int _selectedTabIndex;

    [ObservableProperty]
    private bool _mostrarDatosSensibles;

    public ObservableCollection<CargoClienteDto> Cargos { get; } = [];

    /// <summary>Cuentas del socio para la pestaña Cuentas (solo lectura).</summary>
    public ObservableCollection<CuentaAhorroDto> CuentasAhorro { get; } = [];

    public ObservableCollection<CuentaAporteDto> CuentasAporte { get; } = [];

    public ObservableCollection<CreditoDto> CreditosSocio { get; } = [];

    public string InicialAvatar => string.IsNullOrWhiteSpace(Detalle?.NombreCompleto) ? "?" : Detalle.NombreCompleto.Trim()[..1].ToUpperInvariant();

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

    public bool PuedeAprobar => Detalle?.PuedeAprobarse == true && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.ClientesAprobar);
    public bool PuedeSuspender => Detalle?.PuedeSuspenderse == true && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.ClientesAprobar);
    public bool PuedeReactivar => Detalle?.PuedeReactivarse == true && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.ClientesAprobar);
    public bool PuedeCerrar => Detalle?.PuedeCerrarse == true && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.ClientesCerrar);
    public bool PuedeRetirar => Detalle?.PuedeRetirarse == true && _sesion.Tiene(SICAFIN.Domain.Seguridad.Permisos.ClientesCerrar);

    public string DocumentoFicha =>
        Detalle is null
            ? string.Empty
            : MostrarDatosSensibles
                ? $"{Detalle.TipoDocumento}: {Detalle.NumeroDocumento}"
                : $"{Detalle.TipoDocumento}: {EnmascararFinal(Detalle.NumeroDocumento)}";

    public string CiudadResumen => string.IsNullOrWhiteSpace(Detalle?.Ciudad) ? "No indicado" : Detalle.Ciudad;
    public string CalleResumen => string.IsNullOrWhiteSpace(Detalle?.Calle) ? "No indicado" : Detalle.Calle;
    public string GeneroResumen => string.IsNullOrWhiteSpace(Detalle?.Genero) ? "No indicado" : Detalle.Genero;
    public string ObservacionesResumen => string.IsNullOrWhiteSpace(Detalle?.Observaciones) ? "No indicado" : Detalle.Observaciones;
    public string FechaNacimientoResumen => Detalle?.FechaNacimiento?.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture) ?? "No indicada";

    /// <summary>
    /// Datos sensibles enmascarados por defecto (privacidad en ventanilla):
    /// el ojo los revela solo mientras se mira la ficha.
    /// </summary>
    public string DocumentoVisible => VerOSensible(Detalle?.NumeroDocumento, EnmascararFinal);

    public string CelularVisible => VerOSensible(Detalle?.Celular, EnmascararFinal);

    public string CorreoVisible => VerOSensible(Detalle?.Email, EnmascararCorreo);

    [RelayCommand]
    private void AlternarDatosSensibles() => MostrarDatosSensibles = !MostrarDatosSensibles;

    partial void OnMostrarDatosSensiblesChanged(bool value) => NotificarSensibles();

    private string VerOSensible(string? valor, Func<string, string> enmascarar) =>
        string.IsNullOrWhiteSpace(valor) ? "-" : MostrarDatosSensibles ? valor : enmascarar(valor);

    private static string EnmascararFinal(string valor)
    {
        var visibles = Math.Min(4, valor.Length);
        return new string('•', Math.Max(0, valor.Length - visibles)) + valor[^visibles..];
    }

    private static string EnmascararCorreo(string correo)
    {
        var partes = correo.Split('@');
        if (partes.Length != 2 || partes[0].Length == 0)
        {
            return EnmascararFinal(correo);
        }

        var local = partes[0];
        var visible = local.Length == 1 ? local : local[..1] + new string('•', local.Length - 1);
        return visible + "@" + partes[1];
    }

    private void NotificarSensibles()
    {
        OnPropertyChanged(nameof(DocumentoFicha));
        OnPropertyChanged(nameof(DocumentoVisible));
        OnPropertyChanged(nameof(CelularVisible));
        OnPropertyChanged(nameof(CorreoVisible));
    }

    public string BadgeKind => Detalle?.Estado switch
    {
        nameof(EstadoCliente.Pendiente) => "pending",
        nameof(EstadoCliente.Activo) => "success",
        nameof(EstadoCliente.Rechazado) => "error",
        nameof(EstadoCliente.Suspendido) => "warning",
        nameof(EstadoCliente.Cerrado) => "cancelled",
        nameof(EstadoCliente.Retirado) => "cancelled",
        _ => "active",
    };

    public string NombreOficial
    {
        get
        {
            if (Detalle is null || Detalle.OficialId is null || Detalle.OficialId == Guid.Empty)
            {
                return "Sin asignar";
            }

            return Personales.FirstOrDefault(p => p.Id == Detalle.OficialId)?.NombreCompleto
                ?? "Asignado";
        }
    }

    public SocioFichaViewModel(IMediator mediador, SesionActual sesion, NavigationStore navigationStore, IDialogService dialogos)
    {
        BusyMessage = "Cargando ficha del socio...";
        _mediador = mediador;
        _sesion = sesion;
        _navigationStore = navigationStore;
        _dialogos = dialogos;
        Cargos.CollectionChanged += (_, _) => NotificarListasFicha();
        CuentasAhorro.CollectionChanged += (_, _) => NotificarListasFicha();
        CuentasAporte.CollectionChanged += (_, _) => NotificarListasFicha();
        CreditosSocio.CollectionChanged += (_, _) => NotificarListasFicha();
    }

    partial void OnDetalleChanged(ClienteDto? value)
    {
        OnPropertyChanged(nameof(TieneAhorroPreparado));
        OnPropertyChanged(nameof(PuedeCompletarAhorro));
        OnPropertyChanged(nameof(PuedeEditarDatos));
        OnPropertyChanged(nameof(MostrarDomicilioAnterior));
        OnPropertyChanged(nameof(DireccionesFicha));
        OnPropertyChanged(nameof(SinDirecciones));
        OnPropertyChanged(nameof(SinFamiliares));
        OnPropertyChanged(nameof(SinIdentificadores));
        OnPropertyChanged(nameof(FechaIngresoIdentidad));
        OnPropertyChanged(nameof(PuedeAbrirProductos));
        OnPropertyChanged(nameof(Iniciales));
        OnPropertyChanged(nameof(InicialAvatar));
        OnPropertyChanged(nameof(PuedeAprobar));
        OnPropertyChanged(nameof(PuedeSuspender));
        OnPropertyChanged(nameof(PuedeReactivar));
        OnPropertyChanged(nameof(PuedeCerrar));
        OnPropertyChanged(nameof(PuedeRetirar));
        OnPropertyChanged(nameof(BadgeKind));
        OnPropertyChanged(nameof(DocumentoFicha));
        OnPropertyChanged(nameof(NombreOficial));
        OnPropertyChanged(nameof(CiudadResumen));
        OnPropertyChanged(nameof(CalleResumen));
        OnPropertyChanged(nameof(GeneroResumen));
        OnPropertyChanged(nameof(ObservacionesResumen));
        OnPropertyChanged(nameof(FechaNacimientoResumen));
        NotificarSensibles();
    }

    public void CargarDesdeContexto(SocioFichaContext contexto)
    {
        _padronAnterior = contexto.Padron;
        MostrarDatosSensibles = false;
        IniciarContextoFicha(contexto.SocioId, TokenVida);
        var vigente = CapturarContextoFicha();
        IniciarCarga(async ct =>
        {
            await CargarDetalleAsync(contexto.SocioId, ct);
            if (vigente() && Detalle?.Id == contexto.SocioId)
                SelectedTabIndex = Math.Clamp(contexto.TabIndex, 0, 6);
        }, _navigationStore.MostrarErrorInesperado);
    }

    public void Cargar(Guid socioId)
    {
        _padronAnterior = null;
        MostrarDatosSensibles = false;
        IniciarContextoFicha(socioId, TokenVida);
        IniciarCarga(ct => CargarDetalleAsync(socioId, ct), _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private async Task ConsultarAsync(CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(BusquedaSocio))
        {
            _navigationStore.MostrarError("Ingrese número de socio, documento o apellidos para consultar.");
            return;
        }

        ErrorConsulta = null;
        await EjecutarOperacionAsync(async () =>
        {
            var termino = BusquedaSocio.Trim();
            var r = await EnviarAsync(new ListarClientes(Busqueda: termino, Estado: null, Pagina: 1, TamanoPagina: 10), ct);
            if (!r.EsExitoso)
            {
                ErrorConsulta = "No se pudo buscar al socio. Intente consultar de nuevo.";
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }
            if (r.Valor.Items.Count == 0)
            {
                ErrorConsulta = $"No se encontró ningún socio con '{termino}'.";
                _navigationStore.MostrarError($"No se encontró ningún socio con '{termino}'.");
                return;
            }

            var exacto = r.Valor.Items.FirstOrDefault(c =>
                c.NumeroCliente.Equals(termino, StringComparison.OrdinalIgnoreCase) ||
                c.NumeroDocumento.Equals(termino, StringComparison.OrdinalIgnoreCase))
                ?? r.Valor.Items[0];

            BusquedaSocio = exacto.NumeroCliente;
            await CargarDetalleAsync(exacto.Id, ct);
        }, ex => { ErrorConsulta = "No se pudo buscar al socio. Intente consultar de nuevo."; _navigationStore.MostrarErrorInesperado(ex); });
    }

    [RelayCommand]
    private async Task AprobarAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            _navigationStore.MostrarError("Consulte primero la ficha de un socio.");
            return;
        }

        if (!PuedeAprobar || !PuedeUsarFicha) return;
        var id = Detalle.Id;
        var numero = Detalle.NumeroCliente;
        var nombre = Detalle.NombreCompleto;
        _navigationStore.ShowConfirmation(
            title: "Confirmar aprobación del socio",
            message: $"¿Aprobar a {nombre} y habilitar su estado activo?",
            confirmText: "Aprobar socio",
            confirmCommand: CrearConfirmacionSocio(async token => await EjecutarAprobacionSocioAsync(id, numero, token)),
            isDanger: false,
            details: [("N.º de socio:", numero), ("Nombre:", nombre)]);
        await Task.CompletedTask;
    }

    private async Task EjecutarAprobacionSocioAsync(Guid id, string numero, CancellationToken ct)
    {
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = UsuarioActual();
            var r = await EnviarAsync(new AprobarCliente(id, usuarioId), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito($"Socio {numero} aprobado correctamente.");
            await CargarDetalleAsync(id, ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private async Task RechazarAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            _navigationStore.MostrarError("Consulte primero la ficha de un socio.");
            return;
        }

        if (!PuedeAprobar || !PuedeUsarFicha) return;
        if (string.IsNullOrWhiteSpace(Motivo))
        {
            _navigationStore.MostrarError("Indique por qué se rechaza.");
            return;
        }

        var id = Detalle.Id;
        var numero = Detalle.NumeroCliente;
        var motivo = Motivo.Trim();
        _navigationStore.ShowConfirmation(
            title: "Confirmar rechazo del socio",
            message: $"¿Rechazar el registro {numero}? El motivo quedará en su historial.",
            confirmText: "Rechazar socio",
            confirmCommand: CrearConfirmacionSocio(async token => await EjecutarRechazoSocioAsync(id, numero, motivo, token)),
            isDanger: true,
            details: [("N.º de socio:", numero), ("Motivo:", motivo)]);
        await Task.CompletedTask;
    }

    private async Task EjecutarRechazoSocioAsync(Guid id, string numero, string motivo, CancellationToken ct)
    {
        _navigationStore.CloseModal();
        await EjecutarOperacionAsync(async () =>
        {
            var usuarioId = UsuarioActual();
            var r = await EnviarAsync(new RechazarCliente(id, usuarioId, motivo), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.MostrarExito($"Socio {numero} rechazado.");
            Motivo = string.Empty;
            await CargarDetalleAsync(id, ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    [RelayCommand]
    private void Editar()
    {
        if (!PuedeEditarDatos || TokenVida.IsCancellationRequested) return;
        if (Detalle is null)
        {
            _navigationStore.MostrarError("Consulte primero la ficha de un socio.");
            return;
        }

        _navigationStore.SolicitarNavegacion(Rutas.EditarSocio, Detalle.Id);
    }

    [RelayCommand]
    private void Volver()
    {
        var contexto = _padronAnterior?.VersionSesion == _sesion.Version ? _padronAnterior : null;
        _navigationStore.IrASocios(contexto);
    }

    private async Task CargarDetalleAsync(Guid socioId, CancellationToken ct)
    {
        if (_contextoFicha is null || _socioContexto != socioId) IniciarContextoFicha(socioId, ct);
        using var ligada = CancellationTokenSource.CreateLinkedTokenSource(ct, TokenFicha);
        ct = ligada.Token;
        var vigente = CapturarContextoFicha();
        if (Detalle is not null && Detalle.Id != socioId)
        {
            Detalle = null;
            Cargos.Clear(); CuentasAhorro.Clear(); CuentasAporte.Clear(); CreditosSocio.Clear();
            _historial?.ReiniciarParaSocio();
            MostrarDatosSensibles = false;
        }
        ErrorConsulta = null;
        var detalleCargado = false;
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(new ConsultarCliente(socioId), ct);
            if (!r.EsExitoso)
            {
                ErrorConsulta = "No se pudo actualizar la ficha. Intente consultar de nuevo.";
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }
            if (Detalle?.Id != socioId)
            {
                // Never mix secondary data or a revealed document from two members.
                Cargos.Clear(); CuentasAhorro.Clear(); CuentasAporte.Clear(); CreditosSocio.Clear();
                Historial.ReiniciarParaSocio();
                MostrarDatosSensibles = false;
                Motivo = string.Empty;
                SelectedTabIndex = 0;
            }
            Detalle = r.Valor;
            detalleCargado = true;
        }, ex => { ErrorConsulta = "No se pudo actualizar la ficha. Intente consultar de nuevo."; _navigationStore.MostrarErrorInesperado(ex); });

        // La identidad ya puede mostrarse y el bloqueo global desaparece. Los datos
        // relacionados se completan después sin congelar toda la ficha.
        try
        {
            if (!detalleCargado || !vigente()) return;
            if (Detalle?.OficialId is not null) await CargarPersonalesAsync(ct);
            if (!vigente()) return;
            await CargarCargosAsync(socioId, ct);
            if (!vigente()) return;
            await CargarCuentasAsync(socioId, ct);
            if (!vigente()) return;
            if (SelectedTabIndex == 6) await Historial.CargarHistorialAsync();
        }
        catch (OperationCanceledException) { }
    }

    private async Task CargarCargosAsync(Guid socioId, CancellationToken ct)
    {
        ErrorCargos = null;
        await CargaAdministracion.CargarAsync(Cargos,
            token => EnviarAsync(new ListarCargosCliente(socioId), token), _navigationStore,
            mensaje => ErrorCargos = "No se pudieron actualizar los cargos del socio. Consulte de nuevo.", ct);
    }

    private async Task CargarCuentasAsync(Guid socioId, CancellationToken ct)
    {
        ErrorCuentas = null;
        ErrorCreditos = null;
        await CargaAdministracion.CargarAsync(CuentasAhorro,
            token => EnviarAsync(new ListarCuentasAhorro(socioId), token), _navigationStore,
            mensaje => ErrorCuentas = "No se pudieron actualizar todas las cuentas del socio. Consulte de nuevo.", ct);
        await CargaAdministracion.CargarAsync(CuentasAporte,
            token => EnviarAsync(new ListarCuentasAporte(socioId), token), _navigationStore,
            mensaje => ErrorCuentas = "No se pudieron actualizar todas las cuentas del socio. Consulte de nuevo.", ct);
        await CargaAdministracion.CargarAsync(CreditosSocio,
            token => EnviarAsync(new ListarCreditos(socioId), token), _navigationStore,
            mensaje => ErrorCreditos = "No se pudieron consultar los créditos. Consulte de nuevo; la lista anterior se conserva si existe.", ct);
        if (CreditosSocio.Count > 0) await CargarNombresProductosAsync(ct);
    }

    private async Task CargarNombresProductosAsync(CancellationToken ct)
    {
        try
        {
            var productos = await EnviarAsync(new SICAFIN.Application.Productos.Consultas.ListarProductosCredito(SoloActivos: false), ct);
            if (!productos.EsExitoso) return;
            _nombresProductos.Clear();
            foreach (var producto in productos.Valor) _nombresProductos[producto.Id] = producto.Nombre;
            OnPropertyChanged(nameof(CreditosVinculados));
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception ex)
        {
            // El catálogo enriquece la presentación; su fallo no invalida la consulta financiera.
            _navigationStore.RegistrarErrorInesperado(ex, "Nombres de productos en la ficha del socio");
        }
    }

    [RelayCommand]
    private void VerAhorro(string? numeroCuenta)
    {
        if (!string.IsNullOrWhiteSpace(numeroCuenta))
        {
            _navigationStore.IrAAhorros(numeroCuenta);
        }
    }

    [RelayCommand]
    private void OperarAhorro(string? accion)
    {
        if (Detalle is null || accion is not ("depositar" or "retirar")) return;
        var cuentas = CuentasAhorro.Where(c => c.EstaActiva).ToArray();
        if (cuentas.Length == 0)
        {
            _navigationStore.MostrarError("El socio no tiene una libreta de ahorro activa para operar.");
            return;
        }
        var deposito = accion == "depositar";
        var vigente = CapturarContextoFicha();
        void Abrir(CuentaAhorroDto cuenta)
        {
            if (!vigente()) return;
            _navigationStore.SolicitarNavegacion(deposito ? Rutas.DepositoAhorro : Rutas.RetiroAhorro,
                new SICAFIN.Desktop.ViewModels.Captaciones.Ahorros.AhorroOperacionParams(cuenta.NumeroCuenta, deposito));
        }
        if (cuentas.Length == 1) Abrir(cuentas[0]);
        else _dialogos.MostrarSelectorLibreta(cuentas, deposito, Abrir);
    }

    [RelayCommand]
    private void VerAporte(string? numeroCuenta)
    {
        if (!string.IsNullOrWhiteSpace(numeroCuenta))
        {
            _navigationStore.SolicitarNavegacion(Rutas.Aportes, numeroCuenta);
        }
    }

    [RelayCommand]
    private void VerCreditoSocio(Guid creditoId)
    {
        if (creditoId != Guid.Empty)
        {
            var origen = Detalle is null ? null : new SocioFichaContext(Detalle.Id, SelectedTabIndex, _padronAnterior);
            _navigationStore.SolicitarNavegacion(Rutas.Prestamos,
                new SICAFIN.Desktop.ViewModels.Creditos.CreditoParams(creditoId, OrigenSocio: origen));
        }
    }

    private string UsuarioActual() => _sesion.UsuarioId;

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
        if (!PuedeSuspender || !PuedeUsarFicha) return;
        ConfirmarCambioEstado(
            "Suspender socio", "Se suspenderá temporalmente al socio.",
            "Suspender", true,
            (id, usuario) => new SuspenderCliente(id, usuario, null),
            "Socio suspendido.");
    }

    [RelayCommand]
    private void Reactivar()
    {
        if (!PuedeReactivar || !PuedeUsarFicha) return;
        ConfirmarCambioEstado(
            "Reactivar socio", "El socio volverá a estado Activo.",
            "Reactivar", false,
            (id, usuario) => new ReactivarCliente(id, usuario, null),
            "Socio reactivado.");
    }

    [RelayCommand]
    private void Cerrar()
    {
        if (!PuedeCerrar || !PuedeUsarFicha) return;
        ConfirmarCambioEstado(
            "Cerrar socio", "Se cerrará la ficha del socio. Si tiene productos abiertos, solicitudes pendientes o saldo a favor por devolver, el cierre será rechazado y se indicarán los productos que debe resolver.",
            "Cerrar", true,
            (id, usuario) => new CerrarCliente(id, usuario, null),
            "Socio cerrado.");
    }

    [RelayCommand]
    private void Retirar()
    {
        if (!PuedeRetirar || !PuedeUsarFicha) return;
        ConfirmarCambioEstado(
            "Retirar socio", "Se terminará la membresía del socio. Si tiene productos abiertos, solicitudes pendientes o saldo a favor por devolver, el retiro será rechazado y se indicarán los productos que debe resolver.",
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
            CrearConfirmacionSocio(async ct => await EjecutarCambioEstadoAsync(
                fabrica(id, usuario), mensajeExito, ct)),
            isDanger: esPeligroso,
            details: [("N.º de socio:", Detalle.NumeroCliente), ("Socio:", Detalle.NombreCompleto)]);
    }

    private async Task EjecutarCambioEstadoAsync<T>(T comando, string mensajeExito, CancellationToken ct)
        where T : IComando<Guid>
    {
        await EjecutarOperacionAsync(async () =>
        {
            var r = await EnviarAsync(comando, ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito(mensajeExito);
            await RecargarFichaAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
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

        var vigente = CapturarContextoFicha();
        if (!await CargarPersonalesAsync(ct) || !vigente()) return;
        DlgOficialId = Detalle.OficialId;
        _dialogos.MostrarDialogoSocio(
            this, "Asignar oficial", "Encargado del socio.",
            ModoDialogoSocio.Oficial, ConfirmarAsignarOficialCommand, CancelarDialogoCommand);
    }

    [RelayCommand]
    private async Task ConfirmarAsignarOficialAsync(CancellationToken ct)
    {
        if (Detalle is null)
        {
            return;
        }

        await EjecutarOperacionAsync(async () =>
        {
            var oficialId = DlgOficialId is { } seleccionado && seleccionado != Guid.Empty
                ? seleccionado
                : (Guid?)null;
            var r = await EnviarAsync(new AsignarOficialCliente(
                Detalle.Id, oficialId, UsuarioActual()), ct);
            if (!r.EsExitoso)
            {
                _navigationStore.MostrarErrores(r.Errores);
                return;
            }

            _navigationStore.CloseModal();
            _navigationStore.MostrarExito("Oficial asignado correctamente.");
            await RecargarFichaAsync(ct);
        }, _navigationStore.MostrarErrorInesperado);
    }

    private async Task<bool> CargarPersonalesAsync(CancellationToken ct)
    {
        if (Personales.Count > 0)
        {
            return true;
        }

        try
        {
            var r = await EnviarAsync(new ListarPersonal(SoloActivos: true, SoloOficiales: true), ct);
            if (r is { EsExitoso: true })
            {
                Personales.Clear();
                Personales.Add(new PersonalDto(
                    Guid.Empty, "Sin asignar", string.Empty, "Sin asignar",
                    string.Empty, string.Empty, null, Guid.Empty, false, null, null, null, true));
                foreach (var p in r.Valor)
                {
                    Personales.Add(p);
                }
            }

            OnPropertyChanged(nameof(NombreOficial));
            if (r is { EsExitoso: false }) _navigationStore.MostrarErrores(r.Errores);
            return r is { EsExitoso: true };
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex)
        {
            _navigationStore.MostrarErrorInesperado(ex, "No se pudo cargar el personal");
            return false;
        }
    }
}
