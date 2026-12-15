using System.Security.Cryptography;
using System.Text;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Dominio.Comun;

using SICAFIN.Dominio.Contabilidad;

using SICAFIN.Dominio.Nomina;


namespace SICAFIN.Aplicacion.Contabilidad;

public sealed record CuentaPlan(string Codigo, string Nombre, int Nivel, string CodigoPadre, string Naturaleza,
    bool Movimiento, bool ReportableSeps, bool UsadaPorCaja, DateOnly VigenteDesde);

public sealed record FilaCuentaContable(long Numero, CuentaPlan Cuenta);
public sealed record ErrorFilaPlan(long Fila, Error Error);
public sealed record LotePlanCuentas(IReadOnlyList<FilaCuentaContable> Filas, IReadOnlyList<ErrorFilaPlan> Errores);
public sealed record AprobacionPlanCuentas(Guid ResolucionId, Guid ActaId, DateOnly Fecha);
public sealed record ResultadoContable(Guid[] RegistrosId, ErrorFilaPlan[] Errores, AprobacionPlanCuentas? Aprobacion = null);
public sealed record CuentaPlanPersistida(Guid CuentaId, Guid? PadreId, CuentaPlan Cuenta, bool TieneSubcuentas);
public sealed record EscrituraCuentaPlan(Guid CuentaId, Guid? PadreId, CuentaPlan Cuenta, CuentaPlanPersistida? Previa);

public sealed record DatosReglaContable(Guid TipoId, string? Componente, Guid? ProductoId, Guid? SegmentoId,
    string? EstadoCartera, Guid CuentaDebeId, Guid CuentaHaberId, DateOnly VigenteDesde);

public sealed record DatosConceptoContable(string Codigo, string Nombre, string Tipo, string Calculo, long? Porcentaje,
    Guid CuentaDebeId, Guid CuentaHaberId, Guid? ArticuloId, DateOnly VigenteDesde);

public sealed record RechazoContable(string Codigo, string Mensaje, bool EsTecnico);
public sealed record RechazoFilaContable(long Fila, RechazoContable Rechazo);
public sealed record RespuestaContableServicio(Guid[] RegistrosId, RechazoFilaContable[] Errores,
    AprobacionPlanCuentas? Aprobacion, RechazoContable? Rechazo);

public interface ILectorPlanCuentas
{
    LotePlanCuentas LeerPlanCuentas(ReadOnlyMemory<byte> csv, CancellationToken ct);
}

public interface ICuentaContableRepositorio
{
    Task<IReadOnlyList<CuentaPlanPersistida>> ListarVigentes(ITransaccionUnidadDeTrabajo tx, CancellationToken ct);
    Task<AprobacionPlanCuentas?> BuscarAprobacion(ITransaccionUnidadDeTrabajo tx, Guid resolucionId, string marca, CancellationToken ct);
    Task<Resultado> Guardar(ITransaccionUnidadDeTrabajo tx, EscrituraCuentaPlan escritura, CancellationToken ct);
}

public interface IMatrizContableRepositorio
{
    Task<Resultado<Guid>> Guardar(ITransaccionUnidadDeTrabajo tx, MatrizContable regla, CancellationToken ct);
}

public interface IConceptoNominaRepositorio
{
    Task<Resultado<Guid>> Guardar(ITransaccionUnidadDeTrabajo tx, ConceptoNomina concepto, CancellationToken ct);
}

/// <summary>Mantiene el catálogo y registra sus cambios mediante comandos atómicos e idempotentes.</summary>
public sealed class ServicioMantenerPlanDeCuentasYMatrizContable(
    IUnidadDeTrabajo unidad, ISesion sesion, ITraductorErrores traductor,
    ICuentaContableRepositorio cuentas, IMatrizContableRepositorio matrices, IConceptoNominaRepositorio conceptos,
    ILectorPlanCuentas lector, ISesionUsuarioRepositorio sesiones)
{
    public const string PermisoMantenerPlanDeCuentas = "d8.mantener_plan_de_cuentas_y_matriz_contable";

    public Task<Resultado<ResultadoContable>> Mantener(
        Guid comandoId, Guid? resolucionId, CuentaPlan cuenta, CancellationToken ct = default) =>
        Ejecutar(comandoId, "MantenerCuentaContable", "con_plan_cuenta",
            (tx, token) => RegistrarCuentas(tx, new([new(1, cuenta)], []), resolucionId, token), ct);

    public Task<Resultado<ResultadoContable>> Mantener(Guid comandoId, MatrizContable regla, CancellationToken ct = default) =>
        Ejecutar(comandoId, "MantenerMatrizContable", "con_matriz_contable",
            async (tx, token) => Envolver(await matrices.Guardar(tx, regla, token).ConfigureAwait(false)), ct);

    public Task<Resultado<ResultadoContable>> Mantener(Guid comandoId, ConceptoNomina concepto, CancellationToken ct = default) =>
        Ejecutar(comandoId, "MantenerConceptoNomina", "con_concepto_nomina",
            async (tx, token) => Envolver(await conceptos.Guardar(tx, concepto, token).ConfigureAwait(false)), ct);

    public Task<Resultado<ResultadoContable>> CargarPlanCuentas(
        Guid comandoId, Guid? resolucionId, ReadOnlyMemory<byte> csv, CancellationToken ct = default) =>
        Ejecutar(comandoId, "CargarPlanCuentas", "con_plan_cuenta",
            (tx, token) => RegistrarCuentas(tx, lector.LeerPlanCuentas(csv, token), resolucionId, token), ct);

    public async Task<RespuestaContableServicio> MantenerParaServicio(
        Guid comandoId, Guid? resolucionId, CuentaPlan cuenta, CancellationToken ct) =>
        Proyectar(await Mantener(comandoId, resolucionId, cuenta, ct).ConfigureAwait(false));

    public async Task<RespuestaContableServicio> MantenerParaServicio(
        Guid comandoId, DatosReglaContable regla, CancellationToken ct) =>
        Proyectar(await Mantener(comandoId,
            new MatrizContable(regla.TipoId, regla.Componente, regla.ProductoId, regla.SegmentoId,
                regla.EstadoCartera, regla.CuentaDebeId, regla.CuentaHaberId, regla.VigenteDesde), ct).ConfigureAwait(false));

    public async Task<RespuestaContableServicio> MantenerParaServicio(
        Guid comandoId, DatosConceptoContable concepto, CancellationToken ct) =>
        Proyectar(await Mantener(comandoId,
            new ConceptoNomina(concepto.Codigo, concepto.Nombre, concepto.Tipo, concepto.Calculo, concepto.Porcentaje,
                concepto.CuentaDebeId, concepto.CuentaHaberId, concepto.ArticuloId, concepto.VigenteDesde), ct).ConfigureAwait(false));

    public async Task<RespuestaContableServicio> CargarPlanCuentasParaServicio(
        Guid comandoId, Guid? resolucionId, ReadOnlyMemory<byte> csv, CancellationToken ct) =>
        Proyectar(await CargarPlanCuentas(comandoId, resolucionId, csv, ct).ConfigureAwait(false));

    private static RespuestaContableServicio Proyectar(Resultado<ResultadoContable> resultado)
    {
        if (resultado.EsFallo)
        {
            return new([], [], null, Proyectar(resultado.Error));
        }

        return new(resultado.Valor.RegistrosId,
            [.. resultado.Valor.Errores.Select(fila => new RechazoFilaContable(fila.Fila, Proyectar(fila.Error)))],
            resultado.Valor.Aprobacion, null);
    }

    private static RechazoContable Proyectar(Error error) => new(error.Codigo, error.Mensaje, error.Tipo == TipoError.Tecnico);

    private async Task<Resultado<ResultadoContable>> Ejecutar(
        Guid comandoId, string operacion, string tabla,
        Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado<ResultadoContable>>> registrar,
        CancellationToken ct)
    {
        if (!sesion.Autenticada || sesion.EsSistema || sesion.UsuarioId is not { } actorId)
        {
            return Error.Funcional("E-SEG-PERMISO", "Debe iniciar sesión para mantener el catálogo contable.");
        }

        if (comandoId == Guid.Empty || comandoId.Version != 7)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "Ingrese un identificador de comando UUIDv7.");
        }

        try
        {
            await using var tx = await unidad.Iniciar(ct).ConfigureAwait(false);
            var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
            var autorizacion = PoliticaAutorizacion
                .PermisoEfectivo(
                    PermisoMantenerPlanDeCuentas,
                    "Se requiere el permiso vigente para mantener el catálogo contable y las matrices.")
                .Evaluar(rolesYPermisos);
            if (autorizacion.EsFallo)
            {
                return Error.Funcional("E-SEG-PERMISO", autorizacion.Error.Mensaje);
            }

            var procesado = await tx.YaProcesado(comandoId, operacion, tabla, ct).ConfigureAwait(false);
            if (procesado.EsFallo)
            {
                return procesado.Error;
            }

            if (procesado.Valor is { } anterior)
            {
                return anterior.Como<ResultadoContable>();
            }

            var resultado = await registrar(tx, ct).ConfigureAwait(false);
            if (resultado.EsFallo || resultado.Valor.Errores.Length > 0)
            {
                return resultado;
            }

            return await tx.Confirmar(comandoId, operacion, tabla, resultado.Valor.RegistrosId[0].ToString("D"),
                resultado.Valor, ct).ConfigureAwait(false);
        }
        catch (Exception excepcion) when (excepcion is not OperationCanceledException)
        {
            return traductor.Traducir(excepcion);
        }
    }

    private async Task<Resultado<ResultadoContable>> RegistrarCuentas(
        ITransaccionUnidadDeTrabajo tx, LotePlanCuentas lote, Guid? resolucionId, CancellationToken ct)
    {
        var errores = new List<ErrorFilaPlan>(lote.Errores);
        var previaPorCodigo = (await cuentas.ListarVigentes(tx, ct).ConfigureAwait(false))
            .ToDictionary(cuenta => cuenta.Cuenta.Codigo, StringComparer.Ordinal);
        var duplicados = lote.Filas.GroupBy(fila => fila.Cuenta.Codigo, StringComparer.Ordinal)
            .Where(grupo => grupo.Count() > 1).Select(grupo => grupo.Key).ToHashSet(StringComparer.Ordinal);
        var padresDelLote = lote.Filas.Select(fila => fila.Cuenta.CodigoPadre).ToHashSet(StringComparer.Ordinal);
        var planPorCodigo = new Dictionary<string, EscrituraCuentaPlan>(StringComparer.Ordinal);
        foreach (var fila in lote.Filas.OrderBy(fila => fila.Cuenta.Nivel))
        {
            ct.ThrowIfCancellationRequested();
            var validacion = PrepararCuenta(fila.Cuenta, previaPorCodigo, planPorCodigo, duplicados, padresDelLote);
            if (validacion.EsFallo)
            {
                errores.Add(new(fila.Numero, validacion.Error));
            }
            else
            {
                planPorCodigo.Add(fila.Cuenta.Codigo, validacion.Valor);
            }
        }

        var activas = planPorCodigo.Values.Select(escritura => escritura.Cuenta)
            .Where(cuenta => cuenta.UsadaPorCaja).OrderBy(cuenta => cuenta.Codigo, StringComparer.Ordinal).ToArray();
        AprobacionPlanCuentas? aprobacion = null;
        if (activas.Length != 0)
        {
            aprobacion = resolucionId is { } id
                ? await cuentas.BuscarAprobacion(tx, id, MarcaAprobacion(activas), ct).ConfigureAwait(false)
                : null;
            if (aprobacion is null)
            {
                return Error.Funcional("E-CON-ACTA", "Seleccione la resolución con acta que aprueba estas cuentas activas.");
            }
        }

        // Una fila inválida no impide ensayar las filas que sí pasaron la validación de dominio.
        foreach (var fila in lote.Filas.OrderBy(fila => fila.Cuenta.Nivel))
        {
            if (!planPorCodigo.TryGetValue(fila.Cuenta.Codigo, out var escritura))
            {
                continue;
            }

            var guardado = await cuentas.Guardar(tx, escritura, ct).ConfigureAwait(false);
            if (guardado.EsFallo)
            {
                errores.Add(new(fila.Numero, guardado.Error));
            }
        }

        if (errores.Count != 0)
        {
            return new ResultadoContable([], [.. errores.OrderBy(error => error.Fila)]);
        }

        return new ResultadoContable([.. lote.Filas.Select(fila => planPorCodigo[fila.Cuenta.Codigo].CuentaId)], [], aprobacion);
    }

    private static string MarcaAprobacion(CuentaPlan[] activas)
    {
        var alcance = string.Join('\n', activas.Select(c =>
            FormattableString.Invariant(
                $"{c.Codigo},{c.Nivel},{c.CodigoPadre},{c.Naturaleza},{(c.Movimiento ? 1 : 0)},{(c.ReportableSeps ? 1 : 0)},{c.VigenteDesde:yyyy-MM-dd}")));
        return "PLAN_CUENTAS_SHA256=" + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(alcance)));
    }

    private static Resultado<EscrituraCuentaPlan> PrepararCuenta(
        CuentaPlan cuenta,
        Dictionary<string, CuentaPlanPersistida> previas,
        Dictionary<string, EscrituraCuentaPlan> plan,
        HashSet<string> duplicados,
        HashSet<string> padresDelLote)
    {
        if (string.IsNullOrWhiteSpace(cuenta.Nombre) || cuenta.Nombre.Length > 200 || cuenta.Nivel is < 1 or > 9 ||
            cuenta.Naturaleza is not ("D" or "A") || duplicados.Contains(cuenta.Codigo))
        {
            return Error.Funcional("E-CON-CUENTA", "Revise los datos de la cuenta y retire los códigos duplicados.");
        }

        previas.TryGetValue(cuenta.Codigo, out var previa);
        var movimiento = CuentaContable.ValidarCodigoYMovimiento(cuenta.Codigo, cuenta.Movimiento,
            previa?.TieneSubcuentas == true || padresDelLote.Contains(cuenta.Codigo));
        if (movimiento.EsFallo)
        {
            return movimiento.Error;
        }

        Guid? padreId = null;
        if (cuenta.Nivel != 1)
        {
            plan.TryGetValue(cuenta.CodigoPadre, out var padrePlan);
            previas.TryGetValue(cuenta.CodigoPadre, out var padrePrevio);
            var padre = padrePlan?.Cuenta ?? padrePrevio?.Cuenta;
            padreId = padrePlan?.CuentaId ?? padrePrevio?.CuentaId;
            if (duplicados.Contains(cuenta.CodigoPadre) || padre is null || padre.Nivel != cuenta.Nivel - 1 ||
                padre.Movimiento || padre.VigenteDesde > cuenta.VigenteDesde ||
                cuenta.Codigo.Length <= padre.Codigo.Length || !cuenta.Codigo.StartsWith(padre.Codigo, StringComparison.Ordinal))
            {
                return Error.Funcional("E-CON-011", "Seleccione una cuenta de grupo del nivel anterior con el mismo prefijo.");
            }
        }
        else if (cuenta.CodigoPadre.Length != 0)
        {
            return Error.Funcional("E-CON-011", "Las cuentas de primer nivel no tienen cuenta superior.");
        }

        var nuevaVersion = previa is not null && previa.Cuenta.Movimiento != cuenta.Movimiento;
        if (previa is not null &&
            (previa.PadreId != padreId || previa.Cuenta.Nivel != cuenta.Nivel || previa.Cuenta.Naturaleza != cuenta.Naturaleza ||
             (nuevaVersion ? cuenta.VigenteDesde <= previa.Cuenta.VigenteDesde : cuenta.VigenteDesde != previa.Cuenta.VigenteDesde)))
        {
            return Error.Funcional("E-DAT-003", "Conserve la jerarquía y la naturaleza de la cuenta. Un cambio de movimiento requiere una nueva fecha de vigencia.");
        }

        return new EscrituraCuentaPlan(nuevaVersion || previa is null ? Guid.CreateVersion7() : previa.CuentaId,
            padreId, cuenta, previa);
    }

    private static Resultado<ResultadoContable> Envolver(Resultado<Guid> resultado) =>
        resultado.EsExito ? new ResultadoContable([resultado.Valor], []) : resultado.Error;
}
