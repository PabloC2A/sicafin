using System.Data.Common;
using System.Globalization;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Aportaciones;
using SICAFIN.Aplicacion.Puertos.ControlAcceso;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.Aportaciones;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Socios;

namespace SICAFIN.Aplicacion.Aportaciones;

/// <summary>Comando idempotente para crear un producto de aportación patrimonial y su versión inicial.</summary>
public sealed record DefinirProductoAportacionComando(
    Guid ComandoId,
    string Codigo,
    string Nombre,
    long ValorNominalCentavos,
    long? AportePeriodicoCentavos = null,
    string? Periodicidad = null,
    bool PermiteTransferencia = true,
    bool PermiteAplicacionCredito = false,
    Guid? ResolucionId = null);

/// <summary>Comando idempotente para abrir una cuenta patrimonial de aportaciones para un socio activo.</summary>
public sealed record AbrirCuentaAportacionesComando(
    Guid ComandoId,
    Guid SocioId,
    Guid ProductoAportacionId);

/// <summary>Comando idempotente para registrar una aportación patrimonial y emitir certificados nominativos.</summary>
public sealed record RegistrarAportacionPatrimonialComando(
    Guid ComandoId,
    Guid SocioId,
    Guid TipoTransaccionId,
    long MontoCentavos,
    Guid? TurnoId = null,
    string? DocumentoSoporte = null);

/// <summary>Comando idempotente para liquidar íntegramente la cuenta de aportaciones de un socio.</summary>
public sealed record LiquidarCuentaAportacionesComando(
    Guid ComandoId,
    Guid SocioId,
    Guid TipoTransaccionId,
    Guid? TurnoId = null,
    string? DocumentoSoporte = null);

/// <summary>Proyección DTO de una cuenta patrimonial de aportaciones.</summary>
public sealed record CuentaAportacionesDto(
    Guid CuentaAportacionId,
    Guid SocioId,
    Guid VersionProductoId,
    string NumeroCuenta,
    DateOnly FechaApertura,
    long CapitalAportadoCentavos,
    int CertificadosEmitidos,
    long RemanentePendienteCentavos,
    string Estado,
    DateOnly? FechaCierre);

/// <summary>Proyección DTO de una aportación patrimonial registrada y los certificados emitidos.</summary>
public sealed record AportacionRegistradaDto(
    Guid MovimientoId,
    Guid TransaccionId,
    Guid AsientoId,
    CuentaAportacionesDto Cuenta,
    int CertificadosEmitidosEnOperacion,
    IReadOnlyList<string> NumerosCertificadosEmitidos,
    long MontoCentavos = 0L);

/// <summary>Proyección DTO de una liquidación patrimonial de aportaciones.</summary>
public sealed record LiquidacionAportacionesDto(
    Guid? MovimientoId,
    Guid? TransaccionId,
    Guid? AsientoId,
    long CapitalLiquidadoCentavos,
    CuentaAportacionesDto Cuenta);

/// <summary>
/// Servicio de aplicación para el ciclo completo de aportaciones patrimoniales y certificados nominativos
/// (<c>apo_producto_aportacion</c>, <c>apo_version_producto</c>, <c>apo_cuenta_aportacion</c>,
/// <c>apo_movimiento_aportacion</c>, <c>apo_certificado_aportacion</c>).
/// </summary>
public sealed class ServicioAportacionesPatrimoniales(
    IUnidadDeTrabajo unidadDeTrabajo,
    ICuentaAportacionRepositorio aportaciones,
    ISocioRepositorio socios,
    Contabilizar contabilizar,
    ITraductorErrores traductorErrores,
    ISesion sesion,
    ISesionUsuarioRepositorio sesiones,
    ControlAcceso.EvaluadorCapacidadInstitucional? evaluadorCapacidades = null)
{
    public const string PermisoGestionarAportaciones = "d15.gestionar_aportaciones";

    private const string TablaProducto = "apo_producto_aportacion";
    private const string TablaCuenta = "apo_cuenta_aportacion";
    private const string TablaMovimiento = "apo_movimiento_aportacion";

    private async Task<Resultado> AutorizarEscrituraAsync(
        ITransaccionUnidadDeTrabajo tx,
        long? montoCentavos,
        CancellationToken ct)
    {
        if (evaluadorCapacidades is not null)
        {
            var capacidad = await evaluadorCapacidades
                .ExigirOperacionPermitida(Dominio.Institucion.CodigosCapacidad.Aportaciones, ct)
                .ConfigureAwait(false);
            if (capacidad.EsFallo)
            {
                return capacidad.Error;
            }
        }

        if (!sesion.Autenticada || sesion.UsuarioId is not { } actorId || actorId == Guid.Empty)
        {
            return Error.Funcional("E-SEG-SESION", "Se requiere una sesión autenticada para gestionar aportaciones.");
        }

        if (sesion.EsSistema)
        {
            return Resultado.Exito();
        }

        var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        return PoliticaAutorizacion
            .PermisoEfectivo(
                PermisoGestionarAportaciones,
                $"Se requiere el permiso {PermisoGestionarAportaciones} para gestionar aportaciones patrimoniales.",
                excluirAuditor: true,
                montoCentavos: montoCentavos)
            .Evaluar(rolesYPermisos);
    }

    public async Task<Resultado<ProductoAportacionResumen>> DefinirProducto(
        DefinirProductoAportacionComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comando.ComandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(comando.Codigo) || string.IsNullOrWhiteSpace(comando.Nombre))
        {
            return Error.Funcional("E-APO-PRODUCTO", "El código y nombre del producto de aportación son obligatorios.");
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

            var fecha = await socios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (fecha is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta.");
            }

            var productoId = Guid.CreateVersion7();
            var versionId = Guid.CreateVersion7();
            var condRes = CondicionesAportacion.Crear(
                versionId,
                productoId,
                numeroVersion: 1,
                comando.Codigo,
                activo: true,
                Dinero.DeCentavos(comando.ValorNominalCentavos),
                comando.AportePeriodicoCentavos.HasValue ? Dinero.DeCentavos(comando.AportePeriodicoCentavos.Value) : null,
                comando.Periodicidad,
                comando.PermiteTransferencia,
                comando.PermiteAplicacionCredito,
                comando.ResolucionId);
            if (condRes.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return condRes.Error;
            }

            await aportaciones.InsertarProductoYVersion(
                tx,
                productoId,
                comando.Codigo,
                comando.Nombre,
                fecha.Value,
                comando.ResolucionId,
                condRes.Valor,
                ct).ConfigureAwait(false);

            var dto = new ProductoAportacionResumen(
                productoId,
                versionId,
                comando.Codigo.Trim(),
                comando.Nombre.Trim(),
                "ACTIVO",
                fecha.Value,
                condRes.Valor.ValorNominalCertificado.Centavos,
                condRes.Valor.AportePeriodico?.Centavos,
                condRes.Valor.Periodicidad,
                condRes.Valor.PermiteTransferencia,
                condRes.Valor.PermiteAplicacionCredito);

            return await tx.Confirmar(
                comando.ComandoId,
                "APO.DefinirProducto",
                TablaProducto,
                productoId.ToString("D"),
                dto,
                ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    public async Task<Resultado<CuentaAportacionesDto>> AbrirCuenta(
        AbrirCuentaAportacionesComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comando.ComandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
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

            var fecha = await socios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (fecha is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta.");
            }

            var socio = await socios.ObtenerPorId(tx, comando.SocioId, ct).ConfigureAwait(false);
            if (socio is null || socio.Estado != EstadoSocio.Activo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-PER-SOCIO-NO-ACTIVO", "Solo un socio ACTIVO puede abrir una cuenta de aportaciones patrimoniales.");
            }

            var existente = await aportaciones.ObtenerPorSocioId(tx, comando.SocioId, ct).ConfigureAwait(false);
            if (existente is not null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return MapearCuenta(existente);
            }

            var condiciones = await aportaciones.ObtenerCondicionesActivas(tx, comando.ProductoAportacionId, ct).ConfigureAwait(false);
            if (condiciones is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-APO-PRODUCTO-NO-VIGENTE", "El producto de aportaciones indicado no tiene una versión activa.");
            }

            var correlativo = await aportaciones.CalcularSiguienteCorrelativoCuenta(tx, ct).ConfigureAwait(false);
            var numeroCuenta = string.Create(CultureInfo.InvariantCulture, $"APO-{correlativo:D6}");
            var cuentaRes = CuentaAportaciones.Abrir(
                Guid.CreateVersion7(),
                comando.SocioId,
                condiciones,
                numeroCuenta,
                fecha.Value);
            if (cuentaRes.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return cuentaRes.Error;
            }

            await aportaciones.InsertarCuenta(tx, cuentaRes.Valor, ct).ConfigureAwait(false);
            var dto = MapearCuenta(cuentaRes.Valor);

            return await tx.Confirmar(
                comando.ComandoId,
                "APO.AbrirCuenta",
                TablaCuenta,
                cuentaRes.Valor.CuentaAportacionId.ToString("D"),
                dto,
                ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    public async Task<Resultado<AportacionRegistradaDto>> RegistrarAportacion(
        RegistrarAportacionPatrimonialComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comando.ComandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
        }

        var montoRes = Dinero.Crear(comando.MontoCentavos, "E-APO-MONTO-INVALIDO");
        if (montoRes.EsFallo || montoRes.Valor.Centavos <= 0)
        {
            return Error.Funcional("E-APO-MONTO-INVALIDO", "El monto de la aportación debe ser mayor que cero.");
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

            var previoRes = await tx.YaProcesado(comando.ComandoId, "APO.RegistrarAportacion", TablaMovimiento, ct).ConfigureAwait(false);
            if (previoRes.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return previoRes.Error;
            }

            if (previoRes.Valor is { } previo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                var anterior = previo.Como<AportacionRegistradaDto>();
                if (anterior.Cuenta.SocioId != comando.SocioId || anterior.MontoCentavos != comando.MontoCentavos)
                {
                    return Error.Funcional(
                        "E-COM-IDEMPOTENCIA-CONFLICTO",
                        "El identificador del comando ya fue procesado con parámetros o importe distintos.");
                }

                return Resultado<AportacionRegistradaDto>.Exito(anterior);
            }

            var fecha = await socios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (fecha is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta.");
            }

            var cuenta = await aportaciones.ObtenerPorSocioId(tx, comando.SocioId, ct).ConfigureAwait(false);
            if (cuenta is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-APO-CUENTA-NO-ENCONTRADA", "El socio no posee una cuenta de aportaciones abierta.");
            }

            var condiciones = await aportaciones.ObtenerCondicionesPorVersion(tx, cuenta.VersionProductoId, ct).ConfigureAwait(false);
            if (condiciones is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-APO-VERSION-INACTIVA", "No se encontraron las condiciones de la versión contratada.");
            }

            var contRes = await contabilizar.EjecutarEnTransaccion(
                tx,
                new SolicitudContabilizacion(
                    TipoId: comando.TipoTransaccionId,
                    Valor: montoRes.Valor,
                    Glosa: $"Aportación patrimonial cuenta {cuenta.NumeroCuenta}",
                    TurnoId: comando.TurnoId,
                    SocioId: comando.SocioId,
                    DocumentoSoporte: comando.DocumentoSoporte,
                    FechaContable: fecha.Value),
                ct).ConfigureAwait(false);
            if (contRes.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return contRes.Error;
            }

            var correlativoCert = await aportaciones.CalcularSiguienteCorrelativoCertificado(tx, ct).ConfigureAwait(false);
            var movId = Guid.CreateVersion7();
            var regRes = cuenta.RegistrarAportacion(
                movId,
                contRes.Valor.TransaccionId,
                condiciones,
                montoRes.Valor,
                fecha.Value,
                correlativoCert);
            if (regRes.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return regRes.Error;
            }

            await aportaciones.RegistrarMovimientoYCertificados(
                tx,
                cuenta,
                regRes.Valor.Movimiento,
                regRes.Valor.CertificadosEmitidos,
                ct).ConfigureAwait(false);

            var dto = new AportacionRegistradaDto(
                movId,
                contRes.Valor.TransaccionId,
                contRes.Valor.AsientoId,
                MapearCuenta(cuenta),
                regRes.Valor.CertificadosEmitidos.Count,
                regRes.Valor.CertificadosEmitidos.Select(static c => c.NumeroCertificado).ToArray(),
                montoRes.Valor.Centavos);

            return await tx.Confirmar(
                comando.ComandoId,
                "APO.RegistrarAportacion",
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

    public async Task<Resultado<LiquidacionAportacionesDto>> LiquidarCuenta(
        LiquidarCuentaAportacionesComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);
        if (comando.ComandoId == Guid.Empty)
        {
            return Error.Funcional("E-COM-COMANDO-ID", "El identificador del comando es obligatorio.");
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

            var fecha = await socios.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (fecha is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta.");
            }

            var cuenta = await aportaciones.ObtenerPorSocioId(tx, comando.SocioId, ct).ConfigureAwait(false);
            if (cuenta is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-APO-CUENTA-NO-ENCONTRADA", "El socio no posee una cuenta de aportaciones.");
            }

            var condiciones = await aportaciones.ObtenerCondicionesPorVersion(tx, cuenta.VersionProductoId, ct).ConfigureAwait(false);
            if (condiciones is null)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return Error.Funcional("E-APO-VERSION-INACTIVA", "No se encontraron las condiciones contratadas.");
            }

            var capitalALiquidar = cuenta.CapitalAportado;
            if (capitalALiquidar.EsCero)
            {
                _ = cuenta.LiquidarPorSalida(Guid.CreateVersion7(), Guid.CreateVersion7(), condiciones, fecha.Value);
                await aportaciones.CerrarCuentaSinSaldo(tx, cuenta, ct).ConfigureAwait(false);
                var dtoCero = new LiquidacionAportacionesDto(null, null, null, 0L, MapearCuenta(cuenta));
                return await tx.Confirmar(
                    comando.ComandoId,
                    "APO.LiquidarCuenta",
                    TablaCuenta,
                    cuenta.CuentaAportacionId.ToString("D"),
                    dtoCero,
                    ct).ConfigureAwait(false);
            }

            var contRes = await contabilizar.EjecutarEnTransaccion(
                tx,
                new SolicitudContabilizacion(
                    TipoId: comando.TipoTransaccionId,
                    Valor: capitalALiquidar,
                    Glosa: $"Liquidación de aportaciones patrimoniales cuenta {cuenta.NumeroCuenta}",
                    TurnoId: comando.TurnoId,
                    SocioId: comando.SocioId,
                    DocumentoSoporte: comando.DocumentoSoporte,
                    FechaContable: fecha.Value),
                ct).ConfigureAwait(false);
            if (contRes.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return contRes.Error;
            }

            var movId = Guid.CreateVersion7();
            var liqRes = cuenta.LiquidarPorSalida(movId, contRes.Valor.TransaccionId, condiciones, fecha.Value);
            if (liqRes.EsFallo)
            {
                await tx.Deshacer(ct).ConfigureAwait(false);
                return liqRes.Error;
            }

            await aportaciones.RegistrarMovimientoYCertificados(tx, cuenta, liqRes.Valor, [], ct).ConfigureAwait(false);
            await aportaciones.LiquidarCertificadosVigentes(tx, cuenta.CuentaAportacionId, fecha.Value, ct).ConfigureAwait(false);

            var dto = new LiquidacionAportacionesDto(
                movId,
                contRes.Valor.TransaccionId,
                contRes.Valor.AsientoId,
                capitalALiquidar.Centavos,
                MapearCuenta(cuenta));

            return await tx.Confirmar(
                comando.ComandoId,
                "APO.LiquidarCuenta",
                TablaCuenta,
                cuenta.CuentaAportacionId.ToString("D"),
                dto,
                ct).ConfigureAwait(false);
        }
        catch (DbException ex)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    public async Task<Resultado<IReadOnlyList<ProductoAportacionResumen>>> ListarProductosActivos(CancellationToken ct = default)
    {
        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var lista = await aportaciones.ListarProductosActivos(tx, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);
            return Resultado<IReadOnlyList<ProductoAportacionResumen>>.Exito(lista);
        }
        catch (DbException ex)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    public async Task<Resultado<CuentaAportacionesDto?>> ObtenerCuentaPorSocio(Guid socioId, CancellationToken ct = default)
    {
        try
        {
            await using var tx = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var cuenta = await aportaciones.ObtenerPorSocioId(tx, socioId, ct).ConfigureAwait(false);
            await tx.Deshacer(ct).ConfigureAwait(false);
            return cuenta is null ? null : MapearCuenta(cuenta);
        }
        catch (DbException ex)
        {
            return traductorErrores.Traducir(ex);
        }
    }

    public async Task<RespuestaAplicacion<ProductoAportacionResumen>> DefinirProductoParaServicio(
        DefinirProductoAportacionComando comando, CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await DefinirProducto(comando, ct).ConfigureAwait(false));

    public async Task<RespuestaAplicacion<CuentaAportacionesDto>> AbrirCuentaParaServicio(
        AbrirCuentaAportacionesComando comando, CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await AbrirCuenta(comando, ct).ConfigureAwait(false));

    public async Task<RespuestaAplicacion<AportacionRegistradaDto>> RegistrarAportacionParaServicio(
        RegistrarAportacionPatrimonialComando comando, CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await RegistrarAportacion(comando, ct).ConfigureAwait(false));

    public async Task<RespuestaAplicacion<LiquidacionAportacionesDto>> LiquidarCuentaParaServicio(
        LiquidarCuentaAportacionesComando comando, CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await LiquidarCuenta(comando, ct).ConfigureAwait(false));

    public async Task<RespuestaAplicacion<CuentaAportacionesDto?>> ObtenerCuentaPorSocioParaServicio(
        Guid socioId, CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await ObtenerCuentaPorSocio(socioId, ct).ConfigureAwait(false));

    public async Task<RespuestaAplicacion<IReadOnlyList<ProductoAportacionResumen>>> ListarProductosActivosParaServicio(
        CancellationToken ct = default) =>
        RespuestaAplicacion.Desde(await ListarProductosActivos(ct).ConfigureAwait(false));

    internal static CuentaAportacionesDto MapearCuenta(CuentaAportaciones c) => new(
        c.CuentaAportacionId,
        c.SocioId,
        c.VersionProductoId,
        c.NumeroCuenta,
        c.FechaApertura,
        c.CapitalAportado.Centavos,
        c.CertificadosEmitidos,
        c.RemanentePendiente.Centavos,
        c.EstadoComoTexto(),
        c.FechaCierre);
}
