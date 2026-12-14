using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Registro, desvinculación y cambio de estado de empleados y proveedores.</summary>
public sealed partial class PantallaEmpleadosProveedoresViewModel(CanalServicio canal)
    : PantallaEscrituraViewModel(canal), IPantalla
{
    /// <inheritdoc />
    public string Titulo => "Empleados y proveedores";

    /// <inheritdoc />
    public string Modulo => "Socios";

    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.RegistrarEmpleadoOProveedor];


    public IReadOnlyList<OpcionTexto> TiposIdentificacion { get; } =
        [new("C", "Cédula"), new("R", "RUC"), new("P", "Pasaporte"), new("F", "Refugiado")];

    public IReadOnlyList<OpcionTexto> TiposRol { get; } =
        [new("EMPLEADO", "Empleado"), new("PROVEEDOR", "Proveedor")];

    public IReadOnlyList<OpcionTexto> EstadosProveedor { get; } =
        [new("INACTIVO", "Inactivo"), new("BLOQUEADO", "Bloqueado"), new("SUSPENDIDO", "Suspendido")];

    [ObservableProperty] public partial OpcionTexto? TipoIdentificacionBusqueda { get; set; }
    [ObservableProperty] public partial string IdentificacionBusqueda { get; set; } = string.Empty;
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPersonaSeleccionada))]
    public partial string PersonaEncontradaResumen { get; private set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenPersonaSeleccionada))]
    public partial string PersonaId { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(EsEmpleado), nameof(EsProveedor))]
    public partial OpcionTexto? TipoRolRegistro { get; set; }

    public bool EsEmpleado => TipoRolRegistro?.Codigo == "EMPLEADO";
    public bool EsProveedor => TipoRolRegistro?.Codigo == "PROVEEDOR";

    [ObservableProperty] public partial string Cargo { get; set; } = string.Empty;
    [ObservableProperty] public partial string SueldoMensualTexto { get; set; } = string.Empty;
    [ObservableProperty] public partial bool AfiliadoIess { get; set; }
    [ObservableProperty] public partial string FechaIngreso { get; set; } = DateOnly.FromDateTime(canal.Reloj.GetLocalNow().DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    [ObservableProperty] public partial string BienOServicio { get; set; } = string.Empty;
    [ObservableProperty] public partial bool EsFondeador { get; set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenRolTerminacion))]
    public partial string ResumenRolRegistrado { get; private set; } = string.Empty;

    [ObservableProperty] public partial OpcionTexto? TipoRolTerminacion { get; set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenRolTerminacion))]
    public partial string RolIdTerminacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaSalida { get; set; } = DateOnly.FromDateTime(canal.Reloj.GetLocalNow().DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    [ObservableProperty] public partial OpcionTexto? NuevoEstadoProveedor { get; set; }

    public string ResumenPersonaSeleccionada => !string.IsNullOrWhiteSpace(PersonaEncontradaResumen)
        ? PersonaEncontradaResumen
        : !string.IsNullOrWhiteSpace(PersonaId)
            ? "Persona vinculada desde la sesión."
            : "Busque arriba a la persona por documento de identificación.";

    public string ResumenRolTerminacion => !string.IsNullOrWhiteSpace(ResumenRolRegistrado)
        ? ResumenRolRegistrado
        : !string.IsNullOrWhiteSpace(RolIdTerminacion)
            ? "Rol seleccionado desde la sesión."
            : "Registre el rol arriba para seleccionarlo en esta sesión.";

    [RelayCommand]
    private Task BuscarPersonaAsync(CancellationToken ct)
    {
        if (!PuedeEditar || TipoIdentificacionBusqueda is not { } tipo || string.IsNullOrWhiteSpace(IdentificacionBusqueda))
        {
            PublicarAviso(TipoNotificacion.Error, "Seleccione el tipo e ingrese el número de identificación para buscar a la persona.");
            return Task.CompletedTask;
        }

        return EjecutarConsultaAsync(
            () => UsuarioActualId is not null && PuedeEditar,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>()
                    .BuscarPersonaAsync(
                        new BuscarPersonaSolicitud { TipoIdentificacion = tipo.Codigo, Identificacion = IdentificacionBusqueda.Trim() },
                        deadline: Plazo(),
                        cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            r =>
            {
                if (!r.Encontrada || r.Persona is null)
                {
                    PersonaEncontradaResumen = string.Empty;
                    PublicarAviso(TipoNotificacion.Informacion, "No se encontró una persona con esa identificación.");
                    return;
                }

                var p = r.Persona;
                PersonaId = p.PersonaId;
                var nombre = string.IsNullOrWhiteSpace(p.RazonSocial) ? $"{p.Nombres} {p.Apellidos}".Trim() : p.RazonSocial;
                PersonaEncontradaResumen = $"{nombre} · ID {p.PersonaId}";
            },
            () => PersonaEncontradaResumen = string.Empty,
            static () => false,
            "No se pudo buscar a la persona.",
            ct);
    }

    [RelayCommand]
    private Task RegistrarRolAsync(CancellationToken ct)
    {
        if (!PuedeEditar || !FormatosOperativos.TryParseUuid(PersonaId, out var personaId) || TipoRolRegistro is not { } tipo)
        {
            PublicarAviso(TipoNotificacion.Error, "Ingrese el identificador de la persona y seleccione el tipo de rol.");
            return Task.CompletedTask;
        }

        var solicitud = new RegistrarRolEmpleadoOProveedorSolicitud
        {
            PersonaId = personaId.ToString("D"),
            TipoRol = tipo.Codigo,
        };
        if (tipo.Codigo == "EMPLEADO")
        {
            if (string.IsNullOrWhiteSpace(Cargo)
                || !FormatosOperativos.TryParseCentavos(SueldoMensualTexto, out var sueldoCentavos)
                || !DateOnly.TryParseExact(FechaIngreso.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var ingreso))
            {
                PublicarAviso(TipoNotificacion.Error, "Para empleado ingrese cargo, sueldo mensual positivo y fecha de ingreso DD/MM/AAAA.");
                return Task.CompletedTask;
            }

            solicitud.Cargo = Cargo.Trim();
            solicitud.SueldoMensualCentavos = sueldoCentavos;
            solicitud.AfiliadoIess = AfiliadoIess;
            solicitud.FechaIngreso = ingreso.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
        else
        {
            if (string.IsNullOrWhiteSpace(BienOServicio))
            {
                PublicarAviso(TipoNotificacion.Error, "Para proveedor indique el bien o servicio provisto.");
                return Task.CompletedTask;
            }

            solicitud.BienOServicio = BienOServicio.Trim();
            solicitud.EsFondeador = EsFondeador;
        }

        return EjecutarEscrituraAsync(
            OperacionesIdempotentes.RegistrarRolEmpleadoOProveedor,
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>()
                    .RegistrarRolEmpleadoOProveedorAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo registrar el rol." },
            r =>
            {
                var rolId = r.Empleado?.EmpleadoId ?? r.Proveedor?.ProveedorId ?? string.Empty;
                RolIdTerminacion = rolId;
                TipoRolTerminacion = TiposRol.FirstOrDefault(t => t.Codigo == r.TipoRol);
                var alertaDd = r.PendienteDebidaDiligencia ? $" · Debida diligencia pendiente: {r.AvisoOficialCumplimiento}" : string.Empty;
                ResumenRolRegistrado = $"{r.TipoRol} registrado · ID {rolId}{alertaDd}";
                PublicarAviso(TipoNotificacion.Exito, $"Rol {r.TipoRol} registrado correctamente.");
            },
            ct);
    }

    [RelayCommand]
    private Task TerminarRolAsync(CancellationToken ct)
    {
        if (!PuedeEditar || TipoRolTerminacion is not { } tipo || !FormatosOperativos.TryParseUuid(RolIdTerminacion, out var rolId))
        {
            PublicarAviso(TipoNotificacion.Error, "Indique el tipo de rol y el identificador del empleado o proveedor.");
            return Task.CompletedTask;
        }

        var solicitud = new TerminarRolEmpleadoOProveedorSolicitud
        {
            TipoRol = tipo.Codigo,
            RolId = rolId.ToString("D"),
        };
        if (tipo.Codigo == "EMPLEADO")
        {
            if (!DateOnly.TryParseExact(FechaSalida.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var salida))
            {
                PublicarAviso(TipoNotificacion.Error, "Ingrese la fecha de salida del empleado en formato DD/MM/AAAA.");
                return Task.CompletedTask;
            }

            solicitud.FechaSalida = salida.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }
        else
        {
            if (NuevoEstadoProveedor is not { } nuevoEstado)
            {
                PublicarAviso(TipoNotificacion.Error, "Seleccione el nuevo estado del proveedor.");
                return Task.CompletedTask;
            }

            solicitud.NuevoEstadoProveedor = nuevoEstado.Codigo;
        }

        return EjecutarEscrituraAsync(
            OperacionesIdempotentes.TerminarRolEmpleadoOProveedor,
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSocios.ServicioSociosClient>()
                    .TerminarRolEmpleadoOProveedorAsync(solicitud, deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito ? null : r.Error ?? new Error { Mensaje = "No se pudo actualizar el rol." },
            r => PublicarAviso(TipoNotificacion.Exito, $"Rol {r.TipoRol} actualizado."),
            ct);
    }

    protected override void AlLiberar()
    {
        CancelarConsultaActiva(BuscarPersonaCommand);
        base.AlLiberar();
    }

    protected override void LimpiarFormulario()
    {
        TipoIdentificacionBusqueda = TipoRolRegistro = TipoRolTerminacion = NuevoEstadoProveedor = null;
        IdentificacionBusqueda = PersonaEncontradaResumen = PersonaId = Cargo = SueldoMensualTexto =
            BienOServicio = ResumenRolRegistrado = RolIdTerminacion = string.Empty;
        AfiliadoIess = EsFondeador = false;
        FechaIngreso = FechaSalida = DateOnly.FromDateTime(Canal.Reloj.GetLocalNow().DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
    }

    public sealed record OpcionTexto(string Codigo, string Etiqueta);
}
