using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.D13;
using SICAFIN.Escritorio.Navegacion;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaUsuariosViewModel
{
    private int _generacionConsultaUsuarios;
    private bool _consultandoUsuarios;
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

    protected override void AlLiberar() => CancelarConsultaUsuarios();

    private bool PuedeConsultarUsuarios() =>
        UsuarioActualId is not null && PuedeEditar && !MostrarModalNuevoUsuario && !MostrarPanelRoles;

    private async Task ConsultarUsuariosAsync(string filtro, CancellationToken ct, string? usuarioCreado = null)
    {
        if (!PuedeConsultarUsuarios())
        {
            return;
        }

        var generacion = _generacionConsultaUsuarios;
        _consultandoUsuarios = true;
        Ocupado = true;
        var confirmacionAlta = usuarioCreado is null ? null : Mensaje;
        Mensaje = confirmacionAlta;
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
                InformarErrorConsultaUsuarios(respuesta.Error?.Codigo, respuesta.Error?.Mensaje, confirmacionAlta);
                return;
            }

            LimpiarListadoConsultaUsuarios();
            _filtroUsuariosAplicado = filtro;
            _usuariosEnTabla.AddRange(respuesta.Usuarios.Select(MapearUsuario));
            PaginadorUsuarios.RefrescarFuente(_usuariosEnTabla);
            if (usuarioCreado is not null)
            {
                UsuarioSeleccionado = PaginadorUsuarios.Elementos.FirstOrDefault(fila => fila.UsuarioId == usuarioCreado);
                UsuarioId = usuarioCreado;
            }
        }
        catch (RpcException error)
        {
            if (!ct.IsCancellationRequested && generacion == _generacionConsultaUsuarios)
            {
                if (error.StatusCode is StatusCode.PermissionDenied or StatusCode.Unauthenticated)
                {
                    LimpiarListadoConsultaUsuarios();
                    PaginadorUsuarios.RefrescarFuente(_usuariosEnTabla);
                }

                InformarErrorConsultaUsuarios(error.Trailers.GetValue("codigo-error"), null, confirmacionAlta);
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

    private void InformarErrorConsultaUsuarios(string? codigo, string? mensaje, string? confirmacionAlta)
    {
        if (codigo is "E-SEG-PERMISO-DENEGADO" or "E-SEG-SESION")
        {
            LimpiarListadoConsultaUsuarios();
            PaginadorUsuarios.RefrescarFuente(_usuariosEnTabla);
        }

        var detalle = string.IsNullOrWhiteSpace(mensaje) ? "No se pudieron consultar las cuentas. Intente nuevamente." : mensaje;
        if (_usuariosEnTabla.Count > 0)
        {
            detalle += " Se conservan los resultados anteriores.";
        }

        if (!string.IsNullOrWhiteSpace(confirmacionAlta))
        {
            detalle = $"{confirmacionAlta} {detalle}";
        }

        PublicarAviso(TipoNotificacion.Error, detalle, codigo);
        NotificarErrorSesion(codigo);
    }

    private void LimpiarListadoConsultaUsuarios()
    {
        UsuarioSeleccionado = null;
        UsuarioId = UsuarioAccesoId = FechaBajaAcceso = string.Empty;
        CancelarGestionAcceso();
        _usuariosEnTabla.Clear();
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
