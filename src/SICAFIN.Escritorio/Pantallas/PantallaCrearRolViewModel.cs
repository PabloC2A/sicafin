using System.Globalization;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D13;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Captura de un rol institucional y sus permisos.</summary>
public sealed partial class PantallaCrearRolViewModel(CanalServicio canal) : PantallaEscrituraViewModel(canal), IPantalla
{
    /// <inheritdoc />
    public string Titulo => "Crear rol";
    /// <inheritdoc />
    public string Modulo => "Seguridad y administración";
    /// <inheritdoc />
    public IReadOnlyList<string> Permisos { get; } = ["d13.administrar_usuarios_y_roles", "d13.administrar_usuarios"];
    /// <summary>Nombre del rol.</summary>
    [ObservableProperty]
    public partial string Nombre { get; set; } = string.Empty;
    /// <summary>Permisos y topes, uno por línea.</summary>
    [ObservableProperty]
    public partial string PermisosTexto { get; set; } = string.Empty;
    /// <summary>Identificadores de roles incompatibles, uno por línea.</summary>
    [ObservableProperty]
    public partial string IncompatiblesTexto { get; set; } = string.Empty;
    [RelayCommand]
    private Task CrearAsync(CancellationToken ct)
    {
        if (!PuedeEditar)
        {
            return Task.CompletedTask;
        }
        var solicitud = new CrearRolSolicitud { Nombre = Nombre.Trim() };
        if (solicitud.Nombre.Length is 0 or > 200)
        {
            Mensaje = "Ingrese un nombre de hasta 200 caracteres.";
            return Task.CompletedTask;
        }

        var codigos = new HashSet<string>(StringComparer.Ordinal);
        foreach (var linea in Lineas(PermisosTexto))
        {
            var partes = linea.Split(';');
            if (partes.Length != 2 || string.IsNullOrWhiteSpace(partes[0]) || partes[0].Trim().Length > 200
                || !long.TryParse(partes[1].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var centavos)
                || centavos > 999_999_999_999_999L || !codigos.Add(partes[0].Trim()))
            {
                Mensaje = "Ingrese cada permiso una sola vez como código;centavos, con un tope entero entre 0 y 999999999999999.";
                return Task.CompletedTask;
            }
            solicitud.Permisos.Add(new PermisoRolContrato { Permiso = partes[0].Trim(), MontoLimite = new Dinero { Centavos = centavos } });
        }
        if (solicitud.Permisos.Count == 0)
        {
            Mensaje = "Ingrese al menos un permiso con su tope en centavos.";
            return Task.CompletedTask;
        }
        var ids = new HashSet<Guid>();
        foreach (var linea in Lineas(IncompatiblesTexto))
        {
            if (!Guid.TryParseExact(linea, "D", out var id) || id == Guid.Empty || !ids.Add(id))
            {
                Mensaje = "Ingrese cada identificador de rol incompatible una sola vez en formato UUID.";
                return Task.CompletedTask;
            }
            solicitud.RolesIncompatiblesId.Add(id.ToString("D"));
        }

        return EjecutarEscrituraAsync(
            "D13.CrearRol",
            async (id, token) =>
            {
                solicitud.ComandoId = new ComandoId { Valor = id.ToString("D") };
                using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                    .CrearRolAsync(solicitud, deadline: Canal.CalcularPlazoUtc(TimeSpan.FromSeconds(15)), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            respuesta => respuesta.Exito ? null : respuesta.Error ?? new Error { Mensaje = "No se pudo crear el rol." },
            respuesta =>
            {
                LimpiarFormulario();
                Mensaje = $"Rol creado. Identificador: {respuesta.RolId}";
            },
            ct);
    }

    /// <inheritdoc />
    protected override void LimpiarFormulario() => Nombre = PermisosTexto = IncompatiblesTexto = string.Empty;

    private static string[] Lineas(string texto) =>
        texto.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
