using CommunityToolkit.Mvvm.Input;
using SICAFIN.Contratos.ControlAcceso;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaUsuariosViewModel
{
    private string _filtroUsuariosAplicado = string.Empty;

    [RelayCommand]
    private Task AplicarFiltroAsync(CancellationToken ct) => ConsultarUsuariosAsync(TextoBusqueda.Trim(), ct);

    [RelayCommand]
    private Task LimpiarFiltrosAsync(CancellationToken ct)
    {
        if (!PuedeConsultarUsuarios())
        {
            return Task.CompletedTask;
        }

        TextoBusqueda = string.Empty;
        return ConsultarUsuariosAsync(string.Empty, ct);
    }

    protected override Task CargarInicialAlAbrirAsync(CancellationToken ct) =>
        AplicarFiltroCommand.CanExecute(null) ? AplicarFiltroCommand.ExecuteAsync(null) : Task.CompletedTask;

    protected override void AlLiberar()
    {
        BuscadorPersonaNuevoUsuario.PropertyChanged -= AlCambiarBuscadorPersona;
        ContraseniaInicial = string.Empty;
        CancelarConsultaUsuarios();
        base.AlLiberar();
    }

    private bool PuedeConsultarUsuarios() =>
        UsuarioActualId is not null && PuedeEditar && !MostrarModalNuevoUsuario && !MostrarPanelRoles;

    private Task ConsultarUsuariosAsync(string filtro, CancellationToken ct, string? usuarioCreado = null) =>
        EjecutarConsultaAsync(
            PuedeConsultarUsuarios,
            async token =>
            {
                using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                    .ConsultarUsuariosAsync(new ConsultarUsuariosSolicitud { FiltroTexto = filtro },
                        deadline: Plazo(), cancellationToken: token);
                return await llamada.ResponseAsync.ConfigureAwait(false);
            },
            static r => r.Exito,
            static r => r.Error,
            respuesta =>
            {
                LimpiarListadoConsultaUsuarios();
                _filtroUsuariosAplicado = filtro;
                _usuariosEnTabla.AddRange(respuesta.Usuarios.Select(MapearUsuario));
                PaginadorUsuarios.RefrescarFuente(_usuariosEnTabla);
                if (usuarioCreado is not null)
                {
                    UsuarioSeleccionado = PaginadorUsuarios.Elementos.FirstOrDefault(fila => fila.UsuarioId == usuarioCreado);
                    UsuarioId = usuarioCreado;
                }
            },
            () =>
            {
                LimpiarListadoConsultaUsuarios();
                PaginadorUsuarios.RefrescarFuente(_usuariosEnTabla);
            },
            () => _usuariosEnTabla.Count > 0,
            "No se pudieron consultar las cuentas. Intente nuevamente.",
            ct,
            usuarioCreado is null ? null : Mensaje);

    private void LimpiarListadoConsultaUsuarios()
    {
        UsuarioSeleccionado = null;
        UsuarioId = UsuarioAccesoId = FechaBajaAcceso = string.Empty;
        CancelarGestionAcceso();
        _usuariosEnTabla.Clear();
    }

    private void CancelarConsultaUsuarios() => CancelarConsultaActiva(AplicarFiltroCommand, LimpiarFiltrosCommand);

    private static FilaUsuarioTabla MapearUsuario(UsuarioResumenContrato usuario) => new(
        usuario.UsuarioId,
        usuario.NombreUsuario,
        usuario.NombrePersona,
        string.Join(", ", usuario.Roles.Select(rol => rol.NombreRol).Distinct(StringComparer.OrdinalIgnoreCase)),
        UltimoAcceso: null,
        TextoEstadoCuenta(usuario.Estado),
        Activo: usuario.Estado == "ACTIVO",
        Bloqueado: usuario.Estado == "BLOQUEADO");
}
