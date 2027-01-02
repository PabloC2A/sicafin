using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Registro, desvinculación y cambio de estado de empleados y proveedores.</summary>
public sealed partial class PantallaEmpleadosProveedoresViewModel : PantallaPersonaBaseViewModel
{
    private string? _documentoConfirmado;

    public PantallaEmpleadosProveedoresViewModel(CanalServicio canal) : base(canal)
    {
        var fecha = FechaActual(canal);
        FechaIngreso = FechaSalida = fecha;
        Buscador.PropertyChanged += (_, cambio) =>
        {
            if (cambio.PropertyName == nameof(Buscador.Texto)
                && !string.Equals(Buscador.Texto, _documentoConfirmado, StringComparison.Ordinal))
            {
                LimpiarPersonaNoEncontrada();
            }
        };
    }

    public override string Titulo => "Empleados y proveedores";
    public override IReadOnlyList<string> Permisos { get; } = [CatalogoPermisos.RegistrarEmpleadoOProveedor];
    internal override DestinoSocios Destino => DestinoSocios.EmpleadosProveedores;

    public IReadOnlyList<OpcionTexto> TiposRol { get; } =
        [new("EMPLEADO", "Empleado"), new("PROVEEDOR", "Proveedor")];

    public IReadOnlyList<OpcionTexto> EstadosProveedor { get; } =
        [new("ACTIVO", "Activo"), new("INACTIVO", "Inactivo")];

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
    [ObservableProperty] public partial string FechaIngreso { get; set; } = string.Empty;
    [ObservableProperty] public partial string BienOServicio { get; set; } = string.Empty;
    [ObservableProperty] public partial bool EsFondeador { get; set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenRolTerminacion))]
    public partial string ResumenRolRegistrado { get; private set; } = string.Empty;

    [ObservableProperty] public partial OpcionTexto? TipoRolTerminacion { get; set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ResumenRolTerminacion))]
    public partial string RolIdTerminacion { get; set; } = string.Empty;
    [ObservableProperty] public partial string FechaSalida { get; set; } = string.Empty;
    [ObservableProperty] public partial OpcionTexto? NuevoEstadoProveedor { get; set; }

    public string ResumenPersonaSeleccionada => !string.IsNullOrWhiteSpace(PersonaEncontradaResumen)
        ? PersonaEncontradaResumen
        : !string.IsNullOrWhiteSpace(PersonaId)
            ? "Persona vinculada desde la sesión."
            : string.Empty;

    public string ResumenRolTerminacion => !string.IsNullOrWhiteSpace(ResumenRolRegistrado)
        ? ResumenRolRegistrado
        : !string.IsNullOrWhiteSpace(RolIdTerminacion)
            ? "Rol seleccionado desde la sesión."
            : "Registre el rol arriba para seleccionarlo en esta sesión.";

    protected override Task SeleccionarSocioAsync(OpcionBusquedaSocio opcion)
    {
        if (PuedeEditar && UsuarioActualId is not null && FormatosOperativos.TryParseUuid(opcion.PersonaId, out var personaId))
        {
            _documentoConfirmado = opcion.Identificacion;
            Buscador.Texto = opcion.Identificacion;
            PersonaId = personaId.ToString("D");
            PersonaEncontradaResumen = $"{opcion.NombreCompleto} · {opcion.Identificacion}";
            Mensaje = null;
        }

        return Task.CompletedTask;
    }

    protected override void LimpiarPersonaNoEncontrada()
    {
        _documentoConfirmado = null;
        PersonaEncontradaResumen = PersonaId = string.Empty;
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

    protected override void LimpiarFormulario()
    {
        Buscador.Texto = string.Empty;
        LimpiarPersonaNoEncontrada();
        TipoRolRegistro = TipoRolTerminacion = NuevoEstadoProveedor = null;
        Cargo = SueldoMensualTexto =
            BienOServicio = ResumenRolRegistrado = RolIdTerminacion = string.Empty;
        AfiliadoIess = EsFondeador = false;
        FechaIngreso = FechaSalida = FechaActual(Canal);
    }

    private static string FechaActual(CanalServicio canal) =>
        DateOnly.FromDateTime(canal.Reloj.GetLocalNow().DateTime).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    public sealed record OpcionTexto(string Codigo, string Etiqueta);
}
