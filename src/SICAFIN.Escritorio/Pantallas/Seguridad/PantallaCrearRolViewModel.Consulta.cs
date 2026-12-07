using CommunityToolkit.Mvvm.Input;
using Grpc.Core;
using SICAFIN.Contratos.D13;
using SICAFIN.Escritorio.Navegacion;

namespace SICAFIN.Escritorio.Pantallas;

public sealed partial class PantallaCrearRolViewModel
{
    private int _generacionConsultaRoles;
    private bool _consultandoRoles;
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

    protected override void AlLiberar() => CancelarConsultaRoles();

    private bool PuedeConsultarRoles() => UsuarioActualId is not null && PuedeEditar && !MostrarFormulario;

    private async Task ConsultarRolesAsync(string filtro, CancellationToken ct)
    {
        if (!PuedeConsultarRoles())
        {
            return;
        }

        var generacion = _generacionConsultaRoles;
        _consultandoRoles = true;
        Ocupado = true;
        Mensaje = null;
        try
        {
            using var llamada = Canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                .ConsultarRolesAsync(new ConsultarRolesSolicitud { FiltroTexto = filtro },
                    deadline: Plazo(), cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync;
            if (ct.IsCancellationRequested || generacion != _generacionConsultaRoles)
            {
                return;
            }

            if (!respuesta.Exito || respuesta.Error is not null)
            {
                InformarErrorConsultaRoles(respuesta.Error?.Codigo, respuesta.Error?.Mensaje);
                return;
            }

            RolSeleccionado = null;
            _filtroRolesAplicado = filtro;
            _rolesEnTabla.Clear();
            _rolesEnTabla.AddRange(respuesta.Roles.Select(MapearRol));
            ActualizarListaRoles();
        }
        catch (RpcException error)
        {
            if (!ct.IsCancellationRequested && generacion == _generacionConsultaRoles)
            {
                InformarErrorConsultaRoles(error.Trailers.GetValue("codigo-error"), null,
                    error.StatusCode is StatusCode.PermissionDenied or StatusCode.Unauthenticated);
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // No se reutiliza una respuesta de otra sesión.
        }
        finally
        {
            if (generacion == _generacionConsultaRoles)
            {
                _consultandoRoles = false;
                Ocupado = false;
            }
        }
    }

    private void InformarErrorConsultaRoles(string? codigo, string? mensaje, bool accesoDenegado = false)
    {
        if (accesoDenegado || codigo is "E-SEG-PERMISO-DENEGADO" or "E-SEG-SESION")
        {
            RolSeleccionado = null;
            _rolesEnTabla.Clear();
            ActualizarListaRoles();
        }

        var detalle = string.IsNullOrWhiteSpace(mensaje) ? "No se pudieron consultar los perfiles. Intente nuevamente." : mensaje;
        if (_rolesEnTabla.Count > 0)
        {
            detalle += " Se conservan los resultados anteriores.";
        }

        PublicarAviso(TipoNotificacion.Error, detalle, codigo);
        NotificarErrorSesion(codigo);
    }

    private void CancelarConsultaRoles()
    {
        _generacionConsultaRoles++;
        BuscarRolesCommand.Cancel();
        LimpiarBusquedaRolesCommand.Cancel();
        if (_consultandoRoles)
        {
            _consultandoRoles = false;
            Ocupado = false;
        }
    }

    private static FilaRolTabla MapearRol(RolResumenContrato rol)
    {
        var permisos = rol.Permisos.Select(FormatearPermisoRol).ToArray();
        return new FilaRolTabla(rol.RolId, rol.Nombre, permisos.Length, permisos)
        {
            Incompatibilidades = string.Join(", ", rol.RolesIncompatiblesId),
        };
    }

    private static string FormatearPermisoRol(PermisoRolContrato permiso) => permiso.MontoLimite is { } tope
        ? $"{permiso.Permiso} ({tope.Centavos} ct)"
        : $"{permiso.Permiso} (tope no informado)";
}
