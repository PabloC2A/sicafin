using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D13;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Captura de usuarios y asignaciones de roles.</summary>
public sealed partial class PantallaUsuariosViewModel(CanalServicio canal) : PantallaEscrituraViewModel(canal), IPantalla
{
    /// <inheritdoc />
    public string Titulo => "Usuarios y asignaciones";
    /// <inheritdoc />
    public string Modulo => "Seguridad y administración";
    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = ["d13.administrar_usuarios_y_roles", "d13.administrar_usuarios"];

    /// <summary>Identificador de la persona existente.</summary>
    [ObservableProperty]
    public partial string PersonaId { get; set; } = string.Empty;
    /// <summary>Nombre de usuario.</summary>
    [ObservableProperty]
    public partial string NombreUsuario { get; set; } = string.Empty;
    /// <summary>Clave inicial.</summary>
    [ObservableProperty]
    public partial string ContraseniaInicial { get; set; } = string.Empty;
    /// <summary>Segundo factor activo.</summary>
    [ObservableProperty]
    public partial bool SegundoFactorActivo { get; set; }
    /// <summary>Fecha de alta ISO.</summary>
    [ObservableProperty]
    public partial string FechaAlta { get; set; } = string.Empty;
    /// <summary>Roles iniciales con vigencias.</summary>
    [ObservableProperty]
    public partial string RolesInicialesTexto { get; set; } = string.Empty;
    /// <summary>Identificador de usuario existente.</summary>
    [ObservableProperty]
    public partial string UsuarioId { get; set; } = string.Empty;
    /// <summary>Identificador del rol.</summary>
    [ObservableProperty]
    public partial string RolId { get; set; } = string.Empty;
    /// <summary>Inicio de vigencia ISO.</summary>
    [ObservableProperty]
    public partial string Desde { get; set; } = string.Empty;
    /// <summary>Fin de vigencia ISO opcional.</summary>
    [ObservableProperty]
    public partial string Hasta { get; set; } = string.Empty;
    /// <summary>Fecha de retiro ISO.</summary>
    [ObservableProperty]
    public partial string FechaRetiro { get; set; } = string.Empty;

    [RelayCommand]
    private async Task CrearUsuarioAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!Id(PersonaId, out var persona) || string.IsNullOrWhiteSpace(NombreUsuario)
            || string.IsNullOrEmpty(ContraseniaInicial) || !Fecha(FechaAlta, out var alta))
        {
            Mensaje = "Ingrese el UUID de la persona, nombre, clave inicial y fecha de alta válida (aaaa-MM-dd).";
            return;
        }
        var solicitud = new CrearUsuarioSolicitud
        {
            PersonaId = persona,
            NombreUsuario = NombreUsuario.Trim(),
            SegundoFactorActivo = SegundoFactorActivo,
            FechaAlta = alta,
        };
        var ids = new HashSet<string>(StringComparer.Ordinal);
        foreach (var linea in RolesInicialesTexto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var partes = linea.Split(';', StringSplitOptions.TrimEntries);
            if (partes.Length != 3 || !Id(partes[0], out var rol) || !ids.Add(rol) || !Vigencia(partes[1], partes[2], out var desde, out var hasta))
            {
                Mensaje = "Ingrese cada rol una sola vez como UUID;aaaa-MM-dd;aaaa-MM-dd. La fecha final puede quedar vacía y debe ser posterior o igual al inicio.";
                return;
            }
            solicitud.Roles.Add(new AsignacionRolSolicitudItem { RolId = rol, Desde = desde, Hasta = hasta });
        }
        if (solicitud.Roles.Count == 0)
        {
            Mensaje = "Ingrese al menos un rol inicial con su vigencia.";
            return;
        }
        solicitud.ContraseniaInicial = ContraseniaInicial;
        try
        {
            await EjecutarEscrituraAsync("D13.CrearUsuario", async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                    .CrearUsuarioAsync(solicitud, deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            r => r.Exito ? null : r.Error ?? new Error { Mensaje = "El servidor no confirmó la operación." },
            r =>
            {
                LimpiarFormulario();
                UsuarioId = r.UsuarioId;
                Mensaje = $"Usuario creado. Identificador: {r.UsuarioId}";
            },
            ct,
            () => ContraseniaInicial = string.Empty);
        }
        finally
        {
            solicitud.ContraseniaInicial = string.Empty;
        }
    }

    [RelayCommand]
    private async Task AsignarRolAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!Id(UsuarioId, out var usuario) || !Id(RolId, out var rol) || !Vigencia(Desde, Hasta, out var desde, out var hasta))
        {
            Mensaje = "Ingrese los UUID de usuario y rol y una vigencia válida (aaaa-MM-dd). La fecha final es opcional.";
            return;
        }
        var solicitud = new AsignarRolSolicitud { UsuarioId = usuario, RolId = rol, Desde = desde, Hasta = hasta };
        await EjecutarEscrituraAsync("D13.AsignarRol", async (id, token) =>
        {
            solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
            using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                .AsignarRolAsync(solicitud, deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: token);
            return await llamada.ResponseAsync.ConfigureAwait(false);
        },
        r => r.Exito ? null : r.Error ?? new Error { Mensaje = "El servidor no confirmó la operación." },
        _ => Mensaje = "Rol asignado al usuario.",
        ct);
    }

    [RelayCommand]
    private async Task RetirarRolAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return;
        }

        if (!Id(UsuarioId, out var usuario) || !Id(RolId, out var rol) || !Fecha(FechaRetiro, out var fecha))
        {
            Mensaje = "Ingrese los UUID de usuario y rol y una fecha de retiro válida (aaaa-MM-dd).";
            return;
        }
        var solicitud = new RetirarRolSolicitud { UsuarioId = usuario, RolId = rol, FechaRetiro = fecha };
        await EjecutarEscrituraAsync("D13.RetirarRol", async (id, token) =>
        {
            solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
            using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                .RetirarRolAsync(solicitud, deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: token);
            return await llamada.ResponseAsync.ConfigureAwait(false);
        },
        r => r.Exito ? null : r.Error ?? new Error { Mensaje = "El servidor no confirmó la operación." },
        _ => Mensaje = "Retiro de rol registrado.",
        ct);
    }

    /// <inheritdoc />
    protected override void LimpiarFormulario()
    {
        PersonaId = NombreUsuario = ContraseniaInicial = FechaAlta = RolesInicialesTexto = string.Empty;
        UsuarioId = RolId = Desde = Hasta = FechaRetiro = string.Empty;
        SegundoFactorActivo = false;
    }

    private static bool Id(string texto, out string id)
    {
        var valido = Guid.TryParseExact(texto.Trim(), "D", out var valor) && valor != Guid.Empty;
        id = valido ? valor.ToString("D") : string.Empty;
        return valido;
    }
    private static bool Fecha(string texto, out string fecha)
    {
        var valido = DateOnly.TryParseExact(texto.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var valor);
        fecha = valido ? valor.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) : string.Empty;
        return valido;
    }
    private static bool Vigencia(string inicio, string fin, out string desde, out string hasta)
    {
        hasta = string.Empty;
        if (!Fecha(inicio, out desde))
        {
            return false;
        }

        return string.IsNullOrWhiteSpace(fin) || (Fecha(fin, out hasta) && string.CompareOrdinal(hasta, desde) >= 0);
    }
}
