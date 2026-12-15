using System.Data.Common;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Fondos;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Fondos;

namespace SICAFIN.Aplicacion.Fondos;

/// <summary>Comando idempotente para crear un fondo institucional y su política inicial.</summary>
public sealed record CrearFondoInstitucionalComando(
    Guid ComandoId,
    string Codigo,
    string Nombre,
    string Modalidad,
    long? ContribucionPeriodicaCentavos = null,
    string? Periodicidad = null,
    bool Devolutivo = false,
    Guid? ResolucionId = null);

/// <summary>Comando idempotente para registrar una contribución individual de socio o una provisión institucional a un fondo.</summary>
public sealed record RegistrarIngresoFondoComando(
    Guid ComandoId,
    Guid FondoId,
    Guid TipoTransaccionId,
    long MontoCentavos,
    Guid? SocioId = null,
    bool EsProvisionInstitucional = false,
    Guid? TurnoId = null,
    string? DocumentoSoporte = null);

/// <summary>Comando idempotente para reconocer y pagar un beneficio de un fondo institucional con control anti-doble-pago.</summary>
public sealed record PagarBeneficioFondoComando(
    Guid ComandoId,
    Guid FondoId,
    Guid SocioBeneficiarioId,
    Guid TipoTransaccionId,
    string EventoClave,
    long MontoCentavos,
    Guid? TurnoId = null,
    string? DocumentoSoporte = null);

/// <summary>Proyección DTO de un movimiento confirmado en un fondo institucional.</summary>
public sealed record MovimientoFondoRegistradoDto(
    Guid MovimientoFondoId,
    Guid FondoId,
    Guid TransaccionId,
    Guid AsientoId,
    string TipoMovimiento,
    string Naturaleza,
    long ValorCentavos,
    long SaldoResultanteCentavos,
    string? EventoClave,
    DateOnly FechaValor);

/// <summary>
/// Servicio de aplicación para la administración transaccional de fondos institucionales
/// (<c>fon_fondo_institucional</c>, <c>fon_politica_fondo</c>, <c>fon_movimiento_fondo</c>).
/// </summary>
public sealed class ServicioFondosInstitucionales(
    IUnidadDeTrabajo unidadDeTrabajo,
    IFondoInstitucionalRepositorio fondos,
    ISocioRepositorio socios,
    Contabilizar contabilizar,
    ITraductorErrores traductorErrores,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    ControlAcceso.EvaluadorCapacidadInstitucional? evaluadorCapacidades = null)
{
    public const string PermisoGestionarFondos = "d15.gestionar_fondos";

    private const string TablaFondo = "fon_fondo_institucional";
    private const string TablaMovimiento = "fon_movimiento_fondo";

    private async Task<Resultado> AutorizarEscrituraAsync(
        ITransaccionUnidadDeTrabajo tx,
        long? montoCentavos,
        CancellationToken ct)
    {
        if (evaluadorCapacidades is not null)
        {
            var capacidad = await evaluadorCapacidades
                .ExigirOperacionPermitida(Dominio.Institucion.CodigosCapacidad.FondosInstitucionales, ct)
                .ConfigureAwait(false);
            if (capacidad.EsFallo)
            {
                return capacidad.Error;
            }
        }

        if (!sesion.Autenticada || sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return Error.Funcional("E-SEG-SESION", "Se requiere una sesión autenticada para gestionar fondos institucionales.");
        }

        if (sesion.EsSistema)
        {
            return Resultado.Exito();
        }

        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        return PoliticaAutorizacion
            .PermisoEfectivo(
                PermisoGestionarFondos,
                $"Se requiere el permiso {PermisoGestionarFondos} para gestionar fondos institucionales.",
                excluirAuditor: true,
                montoCentavos: montoCentavos)
            .Evaluar(rolesYPermisos);
    }

    public async Task<Resultado<FondoInstitucionalResumen>> CrearFondo(
        CrearFondoInstitucionalComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comando.ComandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
        }

        var fondoId = Guid.CreateVersion7();
        var fondoRes = FondoInstitucional.Crear(fondoId, comando.Codigo, comando.Nombre);
        if (fondoRes.EsFallo)
        {
            return fondoRes.Error;
        }

        if (!IntentarParsearModalidad(comando.Modalidad, out var modalidad))
        {
            return Error.Funcional("E-FON-MODALIDAD", "Modalidad de financiamiento no reconocida.");
        }

        var politicaId = Guid.CreateVersion7();
        var polRes = PoliticaFondo.Crear(
            politicaId,
            fondoId,
            numeroVersion: 1,
            modalidad,
            comando.ContribucionPeriodicaCentavos.HasValue ? Dinero.DeCentavos(comando.ContribucionPeriodicaCentavos.Value) : null,
            comando.Periodicidad,
            comando.Devolutivo,
            activa: true,
            comando.ResolucionId);
        if (polRes.EsFallo)
        {
            return polRes.Error;
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var auth = await AutorizarEscrituraAsync(tx, montoCentavos: null, ct).ConfigureAwait(false);
            if (auth.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return auth.Error;
            }

            await fondos.InsertarFondoYPolitica(tx, fondoRes.Valor, polRes.Valor, comando.ResolucionId, ct).ConfigureAwait(false);

            var dto = new FondoInstitucionalResumen(
                fondoId,
                fondoRes.Valor.Codigo,
                fondoRes.Valor.Nombre,
                0L,
                true,
                politicaId,
                1,
                polRes.Valor.ModalidadComoTexto(),
                polRes.Valor.ContribucionPeriodica?.Centavos,
                polRes.Valor.Periodicidad,
                polRes.Valor.Devolutivo);

            return await tx.Confirmar(
                comando.ComandoId,
                "FON.CrearFondo",
                TablaFondo,
                fondoId.ToString("D"),
                dto,
                ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    public async Task<Resultado<MovimientoFondoRegistradoDto>> RegistrarIngreso(
        RegistrarIngresoFondoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comando.ComandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
        }

        var montoRes = Dinero.Crear(comando.MontoCentavos, "E-FON-MONTO");
        if (montoRes.EsFallo || montoRes.Valor.Centavos <= 0)
        {
            return Error.Funcional("E-FON-MONTO", "El monto del movimiento del fondo debe ser mayor que cero.");
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var auth = await AutorizarEscrituraAsync(tx, comando.MontoCentavos, ct).ConfigureAwait(false);
            if (auth.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return auth.Error;
            }

            var fecha = await socios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (fecha is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta.");
            }

            var fondo = await fondos.ObtenerPorId(tx, comando.FondoId, ct).ConfigureAwait(false);
            if (fondo is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-FON-NO-ENCONTRADO", "El fondo institucional indicado no existe.");
            }

            var politica = await fondos.ObtenerPoliticaActiva(tx, fondo.FondoId, ct).ConfigureAwait(false);
            if (politica is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-FON-INACTIVO", "El fondo institucional no tiene una política vigente.");
            }

            var contRes = await contabilizar.EjecutarEnTransaccion(
                tx,
                new SolicitudContabilizacion(
                    TipoId: comando.TipoTransaccionId,
                    Valor: montoRes.Valor,
                    Glosa: comando.EsProvisionInstitucional
                        ? $"Provisión institucional fondo {fondo.Codigo}"
                        : $"Contribución de socio a fondo {fondo.Codigo}",
                    TurnoId: comando.TurnoId,
                    SocioId: comando.EsProvisionInstitucional ? null : comando.SocioId,
                    DocumentoSoporte: comando.DocumentoSoporte,
                    FechaContable: fecha.Value),
                ct).ConfigureAwait(false);
            if (contRes.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return contRes.Error;
            }

            var movId = Guid.CreateVersion7();
            var movRes = comando.EsProvisionInstitucional
                ? fondo.RegistrarProvision(movId, contRes.Valor.TransaccionId, politica, montoRes.Valor, fecha.Value)
                : fondo.RegistrarContribucion(movId, contRes.Valor.TransaccionId, comando.SocioId ?? Guid.Empty, politica, montoRes.Valor, fecha.Value);
            if (movRes.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return movRes.Error;
            }

            await fondos.RegistrarMovimiento(tx, fondo, movRes.Valor, ct).ConfigureAwait(false);

            var dto = MapearMovimiento(movRes.Valor, contRes.Valor.AsientoId);
            return await tx.Confirmar(
                comando.ComandoId,
                "FON.RegistrarIngreso",
                TablaMovimiento,
                movId.ToString("D"),
                dto,
                ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    public async Task<Resultado<MovimientoFondoRegistradoDto>> PagarBeneficio(
        PagarBeneficioFondoComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comando.ComandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
        }

        var montoRes = Dinero.Crear(comando.MontoCentavos, "E-FON-MONTO");
        if (montoRes.EsFallo || montoRes.Valor.Centavos <= 0)
        {
            return Error.Funcional("E-FON-MONTO", "El monto del beneficio debe ser mayor que cero.");
        }

        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var auth = await AutorizarEscrituraAsync(tx, comando.MontoCentavos, ct).ConfigureAwait(false);
            if (auth.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return auth.Error;
            }

            var fecha = await socios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (fecha is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta.");
            }

            var fondo = await fondos.ObtenerPorId(tx, comando.FondoId, ct).ConfigureAwait(false);
            if (fondo is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-FON-NO-ENCONTRADO", "El fondo institucional indicado no existe.");
            }

            var movId = Guid.CreateVersion7();
            var pruebaPrevia = fondo.PagarBeneficio(
                movId,
                Guid.CreateVersion7(),
                comando.SocioBeneficiarioId,
                comando.EventoClave,
                montoRes.Valor,
                fecha.Value);
            if (pruebaPrevia.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return pruebaPrevia.Error;
            }

            // Releer limpio para que el movimiento quede vinculado a la transacción real contabilizada.
            var fondoReal = (await fondos.ObtenerPorId(tx, comando.FondoId, ct).ConfigureAwait(false))!;
            var contRes = await contabilizar.EjecutarEnTransaccion(
                tx,
                new SolicitudContabilizacion(
                    TipoId: comando.TipoTransaccionId,
                    Valor: montoRes.Valor,
                    Glosa: $"Pago de beneficio fondo {fondoReal.Codigo} ({comando.EventoClave.Trim()})",
                    TurnoId: comando.TurnoId,
                    SocioId: comando.SocioBeneficiarioId,
                    DocumentoSoporte: comando.DocumentoSoporte,
                    FechaContable: fecha.Value),
                ct).ConfigureAwait(false);
            if (contRes.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return contRes.Error;
            }

            var movRes = fondoReal.PagarBeneficio(
                movId,
                contRes.Valor.TransaccionId,
                comando.SocioBeneficiarioId,
                comando.EventoClave,
                montoRes.Valor,
                fecha.Value);
            if (movRes.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return movRes.Error;
            }

            await fondos.RegistrarMovimiento(tx, fondoReal, movRes.Valor, ct).ConfigureAwait(false);

            var dto = MapearMovimiento(movRes.Valor, contRes.Valor.AsientoId);
            return await tx.Confirmar(
                comando.ComandoId,
                "FON.PagarBeneficio",
                TablaMovimiento,
                movId.ToString("D"),
                dto,
                ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    public async Task<Resultado<IReadOnlyList<FondoInstitucionalResumen>>> ListarFondosActivos(CancellationToken ct = default)
    {
        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var lista = await fondos.ListarFondosActivos(tx, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);
            return Resultado<IReadOnlyList<FondoInstitucionalResumen>>.Exito(lista);
        }
        catch (DbException ex)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    public async Task<RespuestaAplicacion<FondoInstitucionalResumen>> CrearFondoParaServicio(
        CrearFondoInstitucionalComando comando, CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await CrearFondo(comando, ct).ConfigureAwait(false));

    public async Task<RespuestaAplicacion<MovimientoFondoRegistradoDto>> RegistrarIngresoParaServicio(
        RegistrarIngresoFondoComando comando, CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await RegistrarIngreso(comando, ct).ConfigureAwait(false));

    public async Task<RespuestaAplicacion<MovimientoFondoRegistradoDto>> PagarBeneficioParaServicio(
        PagarBeneficioFondoComando comando, CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await PagarBeneficio(comando, ct).ConfigureAwait(false));

    public async Task<RespuestaAplicacion<IReadOnlyList<FondoInstitucionalResumen>>> ListarFondosActivosParaServicio(
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await ListarFondosActivos(ct).ConfigureAwait(false));

    private static bool IntentarParsearModalidad(string? texto, out ModalidadFinanciamientoFondo modalidad)
    {
        switch (texto?.Trim().ToUpperInvariant())
        {
            case "CONTRIBUCION_SOCIO":
                modalidad = ModalidadFinanciamientoFondo.ContribucionSocio;
                return true;
            case "PROVISION_INSTITUCIONAL":
                modalidad = ModalidadFinanciamientoFondo.ProvisionInstitucional;
                return true;
            case "MIXTO":
                modalidad = ModalidadFinanciamientoFondo.Mixto;
                return true;
            default:
                modalidad = default;
                return false;
        }
    }

    private static MovimientoFondoRegistradoDto MapearMovimiento(MovimientoFondo m, Guid asientoId) => new(
        m.MovimientoFondoId,
        m.FondoId,
        m.TransaccionId,
        asientoId,
        m.TipoMovimiento,
        m.Naturaleza,
        m.Valor.Centavos,
        m.SaldoResultante.Centavos,
        m.EventoClave,
        m.FechaValor);
}
