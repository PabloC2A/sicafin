using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.ControlAcceso;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaCrearRolViewModel
{
    private string _filtroRolesAplicado = string.Empty;

    [RelayCommand]
    private Task BuscarRolesAsync(CancellationToken ct) => ConsultarRolesAsync(BusquedaRoles.Trim(), ct);

    [RelayCommand]
    private Task LimpiarBusquedaRolesAsync(CancellationToken ct)
    {
        if (!PuedeConsultarRoles())
        {
            return Task.CompletedTask;
        }

        BusquedaRoles = string.Empty;
        return ConsultarRolesAsync(string.Empty, ct);
    }

    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) =>
        BuscarRolesCommand.CanExecute(null) ? BuscarRolesCommand.ExecuteAsync(null) : Task.CompletedTask;

    protected override void AlLiberar() => CancelarConsultaRoles();

    private bool PuedeConsultarRoles() => UsuarioActualId is not null && PuedeEditar && !MostrarFormulario;

    private Task ConsultarRolesAsync(string filtro, CancellationToken ct) =>
        EjecutarConsultaAsync(
            PuedeConsultarRoles,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                    .ConsultarRolesAsync(new ConsultarRolesSolicitud { FiltroTexto = filtro },
                        deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            respuesta =>
            {
                RolSeleccionado = null;
                _filtroRolesAplicado = filtro;
                _rolesEnTabla.Clear();
                _rolesEnTabla.AddRange(respuesta.Roles.Select(rol => MapearRol(rol, respuesta.Roles)));
                ActualizarListaRoles();
            },
            () =>
            {
                RolSeleccionado = null;
                _rolesEnTabla.Clear();
                ActualizarListaRoles();
            },
            () => _rolesEnTabla.Count > 0,
            "No se pudieron consultar los perfiles. Intente nuevamente.",
            ct);

    private void CancelarConsultaRoles() => CancelarConsultaActiva(BuscarRolesCommand, LimpiarBusquedaRolesCommand);

    private static FilaRolTabla MapearRol(RolResumenContrato rol, Google.Protobuf.Collections.RepeatedField<RolResumenContrato> roles)
    {
        var permisos = rol.Permisos.Select(FormatearPermisoRol).ToArray();
        return new FilaRolTabla(rol.RolId, rol.Nombre, permisos.Length, permisos)
        {
            Incompatibilidades = string.Join(", ", rol.RolesIncompatiblesId.Select(id =>
                roles.FirstOrDefault(otro => string.Equals(otro.RolId, id, StringComparison.OrdinalIgnoreCase))?.Nombre
                    ?? "Rol fuera de la consulta")),
        };
    }

    private static string FormatearPermisoRol(PermisoRolContrato permiso) => permiso.MontoLimite is { } tope
        ? $"{permiso.Permiso} ({tope.Centavos} ct)"
        : $"{permiso.Permiso} (tope no informado)";
}
