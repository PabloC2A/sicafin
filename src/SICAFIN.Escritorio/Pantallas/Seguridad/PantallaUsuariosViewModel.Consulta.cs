using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.D13;
using SICAFIN.Escritorio.Navegacion;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaUsuariosViewModel
{
    private int _generacionConsultaUsuarios;
    private bool _consultandoUsuarios;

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

    protected override void AlLiberar() => CancelarConsultaUsuarios();

    private bool PuedeConsultarUsuarios() =>
        UsuarioActualId is not null && PuedeEditar && !MostrarModalNuevoUsuario && !MostrarPanelRoles;

    private async Task ConsultarUsuariosAsync(string filtro, CancellationToken ct)
    {
        if (!PuedeConsultarUsuarios())
        {
            return;
        }

        var generacion = _generacionConsultaUsuarios;
        _consultandoUsuarios = true;
        Ocupado = true;
        Mensaje = null;
        UsuarioSeleccionado = null;
        UsuarioId = UsuarioAccesoId = FechaBajaAcceso = string.Empty;
        CancelarGestionAcceso();
        _usuariosEnTabla.Clear();
        PaginadorUsuarios.RefrescarFuente(_usuariosEnTabla);
        try
        {
            using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                .ConsultarUsuariosAsync(new ConsultarUsuariosSolicitud { FiltroTexto = filtro },
                    deadline: Plazo(), cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync;
            if (ct.IsCancellationRequested || generacion != _generacionConsultaUsuarios)
            {
                return;
            }

            if (!respuesta.Exito || respuesta.Error is not null)
            {
                InformarErrorConsultaUsuarios(respuesta.Error?.Codigo, respuesta.Error?.Mensaje);
                return;
            }

            _usuariosEnTabla.AddRange(respuesta.Usuarios.Select(MapearUsuario));
            PaginadorUsuarios.RefrescarFuente(_usuariosEnTabla);
        }
        catch (RpcException error)
        {
            if (!ct.IsCancellationRequested && generacion == _generacionConsultaUsuarios)
            {
                InformarErrorConsultaUsuarios(error.Trailers.GetValue("codigo-error"), null);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // El listado anterior no se reutiliza al cambiar de sesión.
        }
        finally
        {
            if (generacion == _generacionConsultaUsuarios)
            {
                _consultandoUsuarios = false;
                Ocupado = false;
            }
        }
    }

    private void InformarErrorConsultaUsuarios(string? codigo, string? mensaje)
    {
        PublicarAviso(TipoNotificacion.Error,
            string.IsNullOrWhiteSpace(mensaje) ? "No se pudieron consultar las cuentas. Intente nuevamente." : mensaje,
            codigo);
        NotificarErrorSesion(codigo);
    }

    private void CancelarConsultaUsuarios()
    {
        _generacionConsultaUsuarios++;
        AplicarFiltroCommand.Cancel();
        LimpiarFiltrosCommand.Cancel();
        if (_consultandoUsuarios)
        {
            _consultandoUsuarios = false;
            Ocupado = false;
        }
    }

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
