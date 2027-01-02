using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.ControlAcceso;

namespace SICAFIN.Aplicacion.ControlAcceso;

internal static class IntentosSesion
{
    internal static async Task<Resultado<T>> RegistrarFalloOBloqueo<T>(
        IUsuarioRepositorio usuarios, ISesionUsuarioRepositorio sesiones, TimeProvider reloj, int maxIntentosFallidos,
        string nombreUsuario, string ip, string dispositivo,
        Error errorCredenciales,
        ITransaccionUnidadDeTrabajo txSecuencial,
        CancellationToken ctSecuencial,
        Action<int>? informarRestantes = null,
        IRepositorioDesbloqueoSesion? repositorioSesiones = null,
        Action<IReadOnlyList<Guid>>? informarSesionesCerradas = null)
    {
        var usuarioActual = await usuarios.ObtenerPorNombreUsuario(
            txSecuencial,
            nombreUsuario,
            ctSecuencial).ConfigureAwait(false);
        if (usuarioActual is null)
        {
            await txSecuencial.Deshacer(ctSecuencial).ConfigureAwait(false);
            return errorCredenciales;
        }

        if (usuarioActual.EsCuentaTecnica || usuarioActual.Estado != EstadoUsuario.Activo || usuarioActual.FechaBaja is not null)
        {
            await txSecuencial.Deshacer(ctSecuencial).ConfigureAwait(false);
            return usuarioActual.IniciarSesion(claveValida: false).Error;
        }

        var fallosPrevios = await sesiones.ContarIntentosFallidosRecientes(
            txSecuencial,
            usuarioActual.UsuarioId,
            ctSecuencial).ConfigureAwait(false);

        informarRestantes?.Invoke(Math.Max(0, maxIntentosFallidos - fallosPrevios - 1));
        var ahora = reloj.GetUtcNow();
        var eventoId = Guid.CreateVersion7();

        if (fallosPrevios + 1 >= maxIntentosFallidos)
        {
            var bloqueo = usuarioActual.Bloquear();
            if (bloqueo.EsFallo)
            {
                await txSecuencial.Deshacer(ctSecuencial).ConfigureAwait(false);
                return bloqueo.Error;
            }

            await usuarios.ActualizarEstado(txSecuencial, usuarioActual, ctSecuencial).ConfigureAwait(false);
            var sesionBloqueo = SesionUsuario.CrearBloqueo(eventoId, usuarioActual.UsuarioId, ahora, ip, dispositivo);
            if (sesionBloqueo.EsFallo)
            {
                await txSecuencial.Deshacer(ctSecuencial).ConfigureAwait(false);
                return sesionBloqueo.Error;
            }

            await sesiones.Insertar(txSecuencial, sesionBloqueo.Valor, ctSecuencial).ConfigureAwait(false);
            IReadOnlyList<Guid> cerradas = [];
            if (repositorioSesiones is not null)
            {
                cerradas = await repositorioSesiones
                    .CerrarSesionesAbiertasDeUsuario(txSecuencial, usuarioActual.UsuarioId, ahora, ctSecuencial)
                    .ConfigureAwait(false);
            }

            var confirmadoBloqueo = await txSecuencial.Confirmar(ctSecuencial).ConfigureAwait(false);
            if (confirmadoBloqueo.EsFallo)
            {
                return confirmadoBloqueo.Error;
            }

            informarSesionesCerradas?.Invoke(cerradas);
            return Error.Funcional(
                "E-SEG-USUARIO-BLOQUEADO",
                "El usuario fue bloqueado tras superar el número máximo de intentos fallidos.");
        }

        var sesionFallo = SesionUsuario.CrearFallida(eventoId, usuarioActual.UsuarioId, ahora, ip, dispositivo);
        if (sesionFallo.EsFallo)
        {
            await txSecuencial.Deshacer(ctSecuencial).ConfigureAwait(false);
            return sesionFallo.Error;
        }

        await sesiones.Insertar(txSecuencial, sesionFallo.Valor, ctSecuencial).ConfigureAwait(false);
        var confirmadoFallo = await txSecuencial.Confirmar(ctSecuencial).ConfigureAwait(false);
        return confirmadoFallo.EsFallo ? confirmadoFallo.Error : errorCredenciales;
    }
}
