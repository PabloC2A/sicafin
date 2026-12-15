using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.CajaOperativa;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.CajaOperativa;

using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.ControlAcceso;


namespace SICAFIN.Aplicacion.CajaOperativa;

/// <summary>Datos declarados por el cajero; la sesión y la fecha operativa no provienen del cliente.</summary>
public sealed record AbrirTurnoComando(Guid ComandoId, Guid CajaId, long SaldoInicialCentavos);

/// <summary>Proyección persistida para devolver el mismo resultado cuando se reintenta el comando.</summary>
public sealed record TurnoAbiertoDto(
    Guid TurnoId,
    Guid CajaId,
    Guid CajeroId,
    DateOnly Fecha,
    long SaldoInicialCentavos,
    long SaldoSistemaCentavos,
    string Estado);

/// <summary>Abre un turno para el cajero autorizado en una sola unidad de trabajo.</summary>
public sealed class ServicioAbrirTurno(
    EjecutorComandoIdempotente ejecutor,
    ICajaRepositorio cajas,
    ITurnoCajaRepositorio turnos,
    IUsuarioAccesoRepositorio usuarios,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion)
{
    /// <summary>Permiso requerido para abrir turno de ventanilla.</summary>
    public const string PermisoAbrirTurno = "d1.abrir_turno";
    private const string RolCajero = "CAJERO";

    /// <summary>Valida la sesión y ejecuta la apertura o devuelve su resultado original.</summary>
    public Task<RespuestaAplicacion<TurnoAbiertoDto>> AbrirTurno(
        AbrirTurnoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!sesion.Autenticada || sesion.EsSistema ||
            sesion.UsuarioId is not { } cajeroId || cajeroId == Guid.Empty ||
            sesion.SesionId is not { } sesionId || sesionId == Guid.Empty)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<TurnoAbiertoDto>(
                "E-SEG-SESION", "Debe iniciar sesión para abrir un turno."));
        }

        return ejecutor.EjecutarParaServicio(new Apertura(this, comando, cajeroId), ct);
    }

    private async Task<Resultado<Usuario>> AutorizarCajero(
        ITransaccionUnidadDeTrabajo tx,
        Guid cajeroId,
        CancellationToken ct)
    {
        var cajero = await usuarios.ObtenerPorId(tx, cajeroId, ct).ConfigureAwait(false);
        var permisos = await sesiones.ObtenerRolesYPermisos(tx, cajeroId, ct).ConfigureAwait(false);
        if (cajero is null || cajero.Estado != EstadoUsuario.Activo)
        {
            return Error.Funcional("E-SEG-PERMISO-DENEGADO", "Su usuario no tiene permiso para abrir un turno de ventanilla.");
        }

        var evaluacion = PoliticaAutorizacion
            .PermisoEfectivo(PermisoAbrirTurno, "Su usuario no tiene permiso para abrir un turno de ventanilla.")
            .Evaluar(permisos);
        if (evaluacion.EsFallo)
        {
            return evaluacion.Error;
        }

        return cajero;
    }

    private async Task<Resultado<SalidaComando<TurnoAbiertoDto>>> PersistirApertura(
        ITransaccionUnidadDeTrabajo tx,
        AbrirTurnoComando comando,
        Usuario cajero,
        CancellationToken ct)
    {
        var caja = await cajas.ObtenerPorId(tx, comando.CajaId, ct).ConfigureAwait(false);
        if (caja is null)
        {
            return Error.Funcional("E-TES-TURNO-CAJA-NO-ENCONTRADA", "La caja seleccionada no existe.");
        }

        var fecha = await usuarios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
        if (fecha is null)
        {
            return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta para abrir el turno.");
        }

        var apertura = caja.AbrirTurno(cajero, Dinero.DeCentavos(comando.SaldoInicialCentavos), fecha.Value);
        if (apertura.EsFallo)
        {
            return apertura.Error;
        }

        var ocupacion = await turnos.ConsultarOcupacion(tx, caja.CajaId, cajero.UsuarioId, ct).ConfigureAwait(false);
        var disponibilidad = TurnoCaja.ValidarDisponibilidad(ocupacion.CajaOcupada, ocupacion.CajeroOcupado);
        if (disponibilidad.EsFallo)
        {
            return disponibilidad.Error;
        }

        var turno = apertura.Valor;
        await turnos.Insertar(tx, turno, ct).ConfigureAwait(false);
        return new SalidaComando<TurnoAbiertoDto>(turno.TurnoId.ToString("D"), new TurnoAbiertoDto(
            turno.TurnoId, turno.CajaId, turno.CajeroId, turno.Fecha,
            turno.SaldoInicial.Centavos, turno.SaldoSistema.Centavos, "ABIERTO"));
    }

    private sealed class Apertura(
        ServicioAbrirTurno servicio,
        AbrirTurnoComando comando,
        Guid cajeroId) : IEstrategiaComandoIdempotente<TurnoAbiertoDto>
    {
        private Usuario? _cajero;

        public Guid ComandoId => comando.ComandoId;

        public string Operacion => "D1.AbrirTurno";

        public string EntidadTabla => "tes_turno_caja";

        // El ejecutor verifica el permiso vigente antes de consultar incluso un resultado ya confirmado.
        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar => AutorizarAsync;

        public Task<Resultado<SalidaComando<TurnoAbiertoDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            _cajero is { } cajero
                ? servicio.PersistirApertura(transaccion, comando, cajero, ct)
                : Task.FromResult<Resultado<SalidaComando<TurnoAbiertoDto>>>(
                    Error.Funcional("E-SEG-PERMISO-DENEGADO", "El cajero no está autorizado para abrir el turno."));

        private async Task<Resultado> AutorizarAsync(ITransaccionUnidadDeTrabajo tx, CancellationToken ct)
        {
            var autorizacion = await servicio.AutorizarCajero(tx, cajeroId, ct).ConfigureAwait(false);
            if (autorizacion.EsFallo)
            {
                return autorizacion.Error;
            }

            _cajero = autorizacion.Valor;
            return Resultado.Exito();
        }
    }
}
