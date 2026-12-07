using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.D13;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.PersonasSociosYOrganos;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Aplicacion.Puertos.Socios;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PersonasSociosYOrganos;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;

namespace SICAFIN.Aplicacion.D3;

/// <summary>Comando idempotente para registrar un rol de empleado o proveedor (<c>CU-D3.7</c>).</summary>
public sealed record RegistrarRolComando(
    Guid ComandoId,
    Guid PersonaId,
    string TipoRol,
    string? Cargo = null,
    long? SueldoMensualCentavos = null,
    bool AfiliadoIess = true,
    DateOnly? FechaIngreso = null,
    string? BienOServicio = null,
    bool EsFondeador = false);

/// <summary>
/// Comando idempotente para terminar el rol de un empleado (desvinculación) o cambiar el estado de
/// un proveedor (<c>CU-D3.7</c> Flujo 1a, CA-2).
/// </summary>
public sealed record TerminarRolComando(
    Guid ComandoId,
    string TipoRol,
    Guid RolId,
    DateOnly? FechaSalida = null,
    string? NuevoEstadoProveedor = null);

/// <summary>Proyección DTO de un empleado (<c>per_empleado</c>).</summary>
public sealed record EmpleadoRegistradoDto(
    Guid EmpleadoId,
    Guid PersonaId,
    string Cargo,
    long SueldoMensualCentavos,
    bool AfiliadoIess,
    DateOnly FechaIngreso,
    DateOnly? FechaSalida,
    bool Activo);

/// <summary>Proyección DTO de un proveedor (<c>per_proveedor</c>).</summary>
public sealed record ProveedorRegistradoDto(
    Guid ProveedorId,
    Guid PersonaId,
    string BienOServicio,
    bool EsFondeador,
    string Estado);

/// <summary>Resultado confirmado de registro o terminación de rol de empleado o proveedor (<c>SCRUM-109</c>).</summary>
public sealed record RolEmpleadoOProveedorDto(
    string TipoRol,
    EmpleadoRegistradoDto? Empleado,
    ProveedorRegistradoDto? Proveedor,
    bool PendienteDebidaDiligencia,
    string AvisoOficialCumplimiento,
    string HuellaSolicitud);

/// <summary>
/// Caso de uso <c>CU-D3.7 Registrar empleado o proveedor</c> (<c>SD-D3.7</c>, <c>SCRUM-109</c>):
/// registra el rol de empleado (solo persona natural) o proveedor (persona natural o jurídica) sobre
/// una persona ya registrada (CU-D3.1) dejándolo pendiente de debida diligencia ante el oficial de
/// cumplimiento (CU-D11.1, SEPS-2025-0174 Art. 4; CA-1), y permite terminar el rol mediante
/// desvinculación del empleado o cambio de estado del proveedor (CA-2), con idempotencia (CA-3) y
/// bitácora encadenada (CA-4).
/// </summary>
public sealed class ServicioRegistrarEmpleadoOProveedor
{
    /// <summary>Permiso funcional requerido en <c>aud_rol_permiso</c> (<c>SCRUM-109</c>).</summary>
    public const string PermisoRegistrarEmpleadoOProveedor = "d3.registrar_empleado_o_proveedor";

    /// <summary>Valor canónico de tipo de rol para empleado.</summary>
    public const string RolEmpleado = "EMPLEADO";

    /// <summary>Valor canónico de tipo de rol para proveedor.</summary>
    public const string RolProveedor = "PROVEEDOR";

    private const string RolSecretario = "SECRETARIO";
    private const string OperacionRegistrarRol = "D3.RegistrarEmpleadoOProveedor.RegistrarRol";
    private const string OperacionTerminarRol = "D3.RegistrarEmpleadoOProveedor.TerminarRol";
    private const string TablaEmpleado = "per_empleado";
    private const string TablaProveedor = "per_proveedor";

    private readonly EjecutorComandoIdempotente _ejecutor;
    private readonly ISesion _sesion;
    private readonly ISesionUsuarioRepositorio _sesiones;
    private readonly IUsuarioAccesoRepositorio _usuarios;
    private readonly IPersonaRepositorio _personas;
    private readonly IEmpleadoRepositorio _empleados;
    private readonly IProveedorRepositorio _proveedores;

    /// <summary>Inicializa el servicio transaccional de registro y terminación de empleados y proveedores.</summary>
    public ServicioRegistrarEmpleadoOProveedor(
        EjecutorComandoIdempotente ejecutor,
        ISesion sesion,
        ISesionUsuarioRepositorio sesiones,
        IUsuarioAccesoRepositorio usuarios,
        IPersonaRepositorio personas,
        IEmpleadoRepositorio empleados,
        IProveedorRepositorio proveedores)
    {
        ArgumentNullException.ThrowIfNull(ejecutor);
        ArgumentNullException.ThrowIfNull(sesion);
        ArgumentNullException.ThrowIfNull(sesiones);
        ArgumentNullException.ThrowIfNull(usuarios);
        ArgumentNullException.ThrowIfNull(personas);
        ArgumentNullException.ThrowIfNull(empleados);
        ArgumentNullException.ThrowIfNull(proveedores);

        _ejecutor = ejecutor;
        _sesion = sesion;
        _sesiones = sesiones;
        _usuarios = usuarios;
        _personas = personas;
        _empleados = empleados;
        _proveedores = proveedores;
    }

    /// <summary>Registra un empleado o proveedor devolviendo <see cref="RespuestaAplicacion{T}"/> libre de tipos de dominio.</summary>
    public Task<RespuestaAplicacion<RolEmpleadoOProveedorDto>> RegistrarRolParaServicio(
        RegistrarRolComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<RolEmpleadoOProveedorDto>(
                actor.Error.Codigo,
                actor.Error.Mensaje,
                actor.Error.Tipo == TipoError.Tecnico));
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<RolEmpleadoOProveedorDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio."));
        }

        var tipoRolRes = NormalizarTipoRol(comando.TipoRol);
        if (tipoRolRes.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<RolEmpleadoOProveedorDto>(
                tipoRolRes.Error.Codigo,
                tipoRolRes.Error.Mensaje));
        }

        var tipoRol = tipoRolRes.Valor;
        var tabla = tipoRol == RolEmpleado ? TablaEmpleado : TablaProveedor;
        var huella = CalcularHuellaRegistrar(comando, tipoRol);
        var estrategia = new EstrategiaRegistrarRol(this, comando, tipoRol, tabla, actor.Valor, huella);
        return _ejecutor.EjecutarParaServicio(estrategia, ct);
    }

    /// <summary>Registra un empleado o proveedor devolviendo <see cref="Resultado{T}"/> (<c>ServicioRegistrarEmpleadoOProveedor.registrarRol</c>).</summary>
    public async Task<Resultado<RolEmpleadoOProveedorDto>> RegistrarRol(
        RegistrarRolComando comando,
        CancellationToken ct = default)
    {
        var respuesta = await RegistrarRolParaServicio(comando, ct).ConfigureAwait(false);
        return ConvertirAResultado(respuesta);
    }

    /// <summary>Termina un rol de empleado o cambia el estado de un proveedor devolviendo <see cref="RespuestaAplicacion{T}"/>.</summary>
    public Task<RespuestaAplicacion<RolEmpleadoOProveedorDto>> TerminarRolParaServicio(
        TerminarRolComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        var actor = ValidarSesionBasica();
        if (actor.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<RolEmpleadoOProveedorDto>(
                actor.Error.Codigo,
                actor.Error.Mensaje,
                actor.Error.Tipo == TipoError.Tecnico));
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<RolEmpleadoOProveedorDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio."));
        }

        var tipoRolRes = NormalizarTipoRol(comando.TipoRol);
        if (tipoRolRes.EsFallo)
        {
            return Task.FromResult(RespuestaAplicacion.Fallo<RolEmpleadoOProveedorDto>(
                tipoRolRes.Error.Codigo,
                tipoRolRes.Error.Mensaje));
        }

        var tipoRol = tipoRolRes.Valor;
        var tabla = tipoRol == RolEmpleado ? TablaEmpleado : TablaProveedor;
        var huella = CalcularHuellaTerminar(comando, tipoRol);
        var estrategia = new EstrategiaTerminarRol(this, comando, tipoRol, tabla, actor.Valor, huella);
        return _ejecutor.EjecutarParaServicio(estrategia, ct);
    }

    /// <summary>Termina un rol de empleado o cambia el estado de un proveedor devolviendo <see cref="Resultado{T}"/> (<c>ServicioRegistrarEmpleadoOProveedor.terminarRol</c>).</summary>
    public async Task<Resultado<RolEmpleadoOProveedorDto>> TerminarRol(
        TerminarRolComando comando,
        CancellationToken ct = default)
    {
        var respuesta = await TerminarRolParaServicio(comando, ct).ConfigureAwait(false);
        return ConvertirAResultado(respuesta);
    }

    private Resultado<Guid> ValidarSesionBasica() =>
        !_sesion.Autenticada || _sesion.EsSistema || _sesion.UsuarioId is not { Version: 7 } actorId
            ? Error.Funcional(
                "E-SEG-SESION",
                "Se requiere una sesión de usuario autenticada para gestionar empleados o proveedores.")
            : actorId;

    private async Task<Resultado> AutorizarActorEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Guid actorId,
        CancellationToken ct)
    {
        var usuario = await _usuarios.ObtenerPorId(tx, actorId, ct).ConfigureAwait(false);
        if (usuario is null || usuario.Estado != EstadoUsuario.Activo)
        {
            return Error.Funcional(
                "E-SEG-SESION",
                "El usuario de la sesión no se encuentra activo para gestionar empleados o proveedores.");
        }

        var rolesYPermisos = await _sesiones.ObtenerRolesYPermisos(tx, actorId, ct).ConfigureAwait(false);
        if (!rolesYPermisos.Roles.Contains(RolSecretario, StringComparer.Ordinal)
            || !rolesYPermisos.Permisos.Contains(PermisoRegistrarEmpleadoOProveedor, StringComparer.Ordinal))
        {
            return Error.Funcional(
                "E-SEG-PERMISO-DENEGADO",
                "Solo un Secretario vigente con el permiso d3.registrar_empleado_o_proveedor puede registrar o terminar empleados y proveedores.");
        }

        return Resultado.Exito();
    }

    private async Task<Resultado<SalidaComando<RolEmpleadoOProveedorDto>>> EjecutarRegistrarRolEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        RegistrarRolComando comando,
        string tipoRol,
        string huellaSolicitud,
        CancellationToken ct)
    {
        if (comando.PersonaId == Guid.Empty)
        {
            return Error.Funcional("E-PER-PERSONA-REQUERIDA", "El identificador de la persona es obligatorio.");
        }

        var persona = await _personas.ObtenerPorId(tx, comando.PersonaId, ct).ConfigureAwait(false);
        if (persona is null)
        {
            return Error.Funcional(
                "E-PER-NO-ENCONTRADA",
                "La persona indicada no existe en el registro institucional (precondición CU-D3.1).");
        }

        if (tipoRol == RolEmpleado)
        {
            return await RegistrarEmpleadoEnTransaccionAsync(tx, persona, comando, huellaSolicitud, ct).ConfigureAwait(false);
        }

        return await RegistrarProveedorEnTransaccionAsync(tx, persona, comando, huellaSolicitud, ct).ConfigureAwait(false);
    }

    private async Task<Resultado<SalidaComando<RolEmpleadoOProveedorDto>>> RegistrarEmpleadoEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Persona persona,
        RegistrarRolComando comando,
        string huellaSolicitud,
        CancellationToken ct)
    {
        var empleadoActivo = await _empleados.ObtenerActivoPorPersonaId(tx, persona.PersonaId, ct).ConfigureAwait(false);
        if (empleadoActivo is not null)
        {
            return Error.Funcional(
                "E-PER-EMPLEADO-ACTIVO-DUPLICADO",
                "La persona ya registra un rol de empleado activo en la institución.");
        }

        if (comando.SueldoMensualCentavos is not { } sueldoCentavos)
        {
            return Error.Funcional(
                "E-PER-EMPLEADO-SUELDO",
                "El sueldo mensual en centavos es obligatorio para registrar un empleado.");
        }

        DateOnly fechaIngreso;
        if (comando.FechaIngreso is { } fechaIndicada && fechaIndicada != default)
        {
            fechaIngreso = fechaIndicada;
        }
        else
        {
            var fechaOperativa = await _empleados.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
            if (!fechaOperativa.HasValue)
            {
                return Error.Funcional(
                    "E-OP-FECHA-NO-ABIERTA",
                    "No existe una fecha operativa abierta para registrar el ingreso del empleado.");
            }

            fechaIngreso = fechaOperativa.Value;
        }

        var empleadoRes = Empleado.Registrar(
            Guid.CreateVersion7(),
            persona,
            comando.Cargo ?? string.Empty,
            Dinero.DeCentavos(sueldoCentavos),
            comando.AfiliadoIess,
            fechaIngreso);
        if (empleadoRes.EsFallo)
        {
            return empleadoRes.Error;
        }

        var empleado = empleadoRes.Valor;
        await _empleados.Insertar(tx, empleado, ct).ConfigureAwait(false);

        var dto = new RolEmpleadoOProveedorDto(
            RolEmpleado,
            MapearEmpleado(empleado),
            Proveedor: null,
            PendienteDebidaDiligencia: true,
            AvisoOficialCumplimiento: ConstruirAvisoDebidaDiligencia(RolEmpleado),
            HuellaSolicitud: huellaSolicitud);

        return new SalidaComando<RolEmpleadoOProveedorDto>(empleado.EmpleadoId.ToString("D"), dto);
    }

    private async Task<Resultado<SalidaComando<RolEmpleadoOProveedorDto>>> RegistrarProveedorEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        Persona persona,
        RegistrarRolComando comando,
        string huellaSolicitud,
        CancellationToken ct)
    {
        var proveedorActivo = await _proveedores.ObtenerActivoPorPersonaId(tx, persona.PersonaId, ct).ConfigureAwait(false);
        if (proveedorActivo is not null)
        {
            return Error.Funcional(
                "E-PER-PROVEEDOR-ACTIVO-DUPLICADO",
                "La persona ya registra un rol de proveedor activo en la institución.");
        }

        var proveedorRes = Proveedor.Registrar(
            Guid.CreateVersion7(),
            persona,
            comando.BienOServicio ?? string.Empty,
            comando.EsFondeador);
        if (proveedorRes.EsFallo)
        {
            return proveedorRes.Error;
        }

        var proveedor = proveedorRes.Valor;
        await _proveedores.Insertar(tx, proveedor, ct).ConfigureAwait(false);

        var dto = new RolEmpleadoOProveedorDto(
            RolProveedor,
            Empleado: null,
            MapearProveedor(proveedor),
            PendienteDebidaDiligencia: true,
            AvisoOficialCumplimiento: ConstruirAvisoDebidaDiligencia(RolProveedor),
            HuellaSolicitud: huellaSolicitud);

        return new SalidaComando<RolEmpleadoOProveedorDto>(proveedor.ProveedorId.ToString("D"), dto);
    }

    private async Task<Resultado<SalidaComando<RolEmpleadoOProveedorDto>>> EjecutarTerminarRolEnTransaccionAsync(
        ITransaccionUnidadDeTrabajo tx,
        TerminarRolComando comando,
        string tipoRol,
        string huellaSolicitud,
        CancellationToken ct)
    {
        if (comando.RolId == Guid.Empty)
        {
            return Error.Funcional(
                tipoRol == RolEmpleado ? "E-PER-EMPLEADO-ID" : "E-PER-PROVEEDOR-ID",
                "El identificador del rol a actualizar es obligatorio.");
        }

        if (tipoRol == RolEmpleado)
        {
            var empleado = await _empleados.ObtenerPorId(tx, comando.RolId, ct).ConfigureAwait(false);
            if (empleado is null)
            {
                return Error.Funcional(
                    "E-PER-EMPLEADO-NO-ENCONTRADO",
                    "El empleado indicado no existe en el registro institucional.");
            }

            DateOnly fechaSalida;
            if (comando.FechaSalida is { } fechaIndicada && fechaIndicada != default)
            {
                fechaSalida = fechaIndicada;
            }
            else
            {
                var fechaOperativa = await _empleados.ObtenerFechaOperativaAbierta(tx, ct).ConfigureAwait(false);
                if (!fechaOperativa.HasValue)
                {
                    return Error.Funcional(
                        "E-OP-FECHA-NO-ABIERTA",
                        "No existe una fecha operativa abierta para registrar la desvinculación del empleado.");
                }

                fechaSalida = fechaOperativa.Value;
            }

            var desvRes = empleado.Desvincular(fechaSalida);
            if (desvRes.EsFallo)
            {
                return desvRes.Error;
            }

            await _empleados.ActualizarDesvinculacion(tx, empleado, ct).ConfigureAwait(false);

            var dtoEmp = new RolEmpleadoOProveedorDto(
                RolEmpleado,
                MapearEmpleado(empleado),
                Proveedor: null,
                PendienteDebidaDiligencia: false,
                AvisoOficialCumplimiento: string.Empty,
                HuellaSolicitud: huellaSolicitud);

            return new SalidaComando<RolEmpleadoOProveedorDto>(empleado.EmpleadoId.ToString("D"), dtoEmp);
        }

        var proveedor = await _proveedores.ObtenerPorId(tx, comando.RolId, ct).ConfigureAwait(false);
        if (proveedor is null)
        {
            return Error.Funcional(
                "E-PER-PROVEEDOR-NO-ENCONTRADO",
                "El proveedor indicado no existe en el registro institucional.");
        }

        var textoEstado = string.IsNullOrWhiteSpace(comando.NuevoEstadoProveedor)
            ? Proveedor.EstadoComoTexto(EstadoProveedor.Inactivo)
            : comando.NuevoEstadoProveedor;
        var estadoRes = Proveedor.ParsearEstado(textoEstado);
        if (estadoRes.EsFallo)
        {
            return estadoRes.Error;
        }

        var cambioRes = proveedor.CambiarEstado(estadoRes.Valor);
        if (cambioRes.EsFallo)
        {
            return cambioRes.Error;
        }

        await _proveedores.ActualizarEstado(tx, proveedor, ct).ConfigureAwait(false);

        var dtoProv = new RolEmpleadoOProveedorDto(
            RolProveedor,
            Empleado: null,
            MapearProveedor(proveedor),
            PendienteDebidaDiligencia: false,
            AvisoOficialCumplimiento: string.Empty,
            HuellaSolicitud: huellaSolicitud);

        return new SalidaComando<RolEmpleadoOProveedorDto>(proveedor.ProveedorId.ToString("D"), dtoProv);
    }

    private static Resultado<string> NormalizarTipoRol(string? tipoRol) =>
        (tipoRol?.Trim().ToUpperInvariant()) switch
        {
            RolEmpleado => RolEmpleado,
            RolProveedor => RolProveedor,
            _ => Error.Funcional(
                "E-PER-TIPO-ROL-INVALIDO",
                "El tipo de rol debe ser EMPLEADO o PROVEEDOR."),
        };

    private static string ConstruirAvisoDebidaDiligencia(string tipoRol) =>
        $"El rol {tipoRol} quedó registrado y pendiente de debida diligencia por el Oficial de Cumplimiento (CU-D11.1, SEPS-2025-0174 Art. 4).";

    private static EmpleadoRegistradoDto MapearEmpleado(Empleado empleado) =>
        new(
            empleado.EmpleadoId,
            empleado.PersonaId,
            empleado.Cargo,
            empleado.SueldoMensual.Centavos,
            empleado.AfiliadoIess,
            empleado.FechaIngreso,
            empleado.FechaSalida,
            empleado.EstaActivo);

    private static ProveedorRegistradoDto MapearProveedor(Proveedor proveedor) =>
        new(
            proveedor.ProveedorId,
            proveedor.PersonaId,
            proveedor.BienOServicio,
            proveedor.EsFondeador,
            proveedor.EstadoComoTexto());

    private static Resultado<RolEmpleadoOProveedorDto> ConvertirAResultado(RespuestaAplicacion<RolEmpleadoOProveedorDto> respuesta)
    {
        if (respuesta.Exito)
        {
            return respuesta.Datos!;
        }

        return respuesta.Error.EsTecnico
            ? Error.Tecnico(respuesta.Error.Codigo, respuesta.Error.Mensaje)
            : Error.Funcional(respuesta.Error.Codigo, respuesta.Error.Mensaje);
    }

    private static string CalcularHuellaRegistrar(RegistrarRolComando comando, string tipoRol)
    {
        var carga = new
        {
            Accion = "REGISTRAR",
            comando.PersonaId,
            TipoRol = tipoRol,
            Cargo = string.IsNullOrWhiteSpace(comando.Cargo) ? null : comando.Cargo.Trim(),
            comando.SueldoMensualCentavos,
            comando.AfiliadoIess,
            comando.FechaIngreso,
            BienOServicio = string.IsNullOrWhiteSpace(comando.BienOServicio) ? null : comando.BienOServicio.Trim(),
            comando.EsFondeador,
        };

        var json = JsonSerializer.Serialize(carga);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    private static string CalcularHuellaTerminar(TerminarRolComando comando, string tipoRol)
    {
        var carga = new
        {
            Accion = "TERMINAR",
            TipoRol = tipoRol,
            comando.RolId,
            comando.FechaSalida,
            NuevoEstadoProveedor = string.IsNullOrWhiteSpace(comando.NuevoEstadoProveedor)
                ? "INACTIVO"
                : comando.NuevoEstadoProveedor.Trim().ToUpperInvariant(),
        };

        var json = JsonSerializer.Serialize(carga);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(json)));
    }

    private sealed class EstrategiaRegistrarRol(
        ServicioRegistrarEmpleadoOProveedor propietario,
        RegistrarRolComando comando,
        string tipoRol,
        string tabla,
        Guid actorId,
        string huellaSolicitud) : IEstrategiaComandoIdempotente<RolEmpleadoOProveedorDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionRegistrarRol;

        public string EntidadTabla => tabla;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => propietario.AutorizarActorEnTransaccionAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<RolEmpleadoOProveedorDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            propietario.EjecutarRegistrarRolEnTransaccionAsync(transaccion, comando, tipoRol, huellaSolicitud, ct);

        public Resultado<RolEmpleadoOProveedorDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var previo = existente.Como<RolEmpleadoOProveedorDto>();
            return string.Equals(previo.HuellaSolicitud, huellaSolicitud, StringComparison.Ordinal)
                ? previo
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con una solicitud de registro de rol distinta.");
        }
    }

    private sealed class EstrategiaTerminarRol(
        ServicioRegistrarEmpleadoOProveedor propietario,
        TerminarRolComando comando,
        string tipoRol,
        string tabla,
        Guid actorId,
        string huellaSolicitud) : IEstrategiaComandoIdempotente<RolEmpleadoOProveedorDto>
    {
        public Guid ComandoId => comando.ComandoId;

        public string Operacion => OperacionTerminarRol;

        public string EntidadTabla => tabla;

        public Func<ITransaccionUnidadDeTrabajo, CancellationToken, Task<Resultado>> Autorizar =>
            (tx, ct) => propietario.AutorizarActorEnTransaccionAsync(tx, actorId, ct);

        public Task<Resultado<SalidaComando<RolEmpleadoOProveedorDto>>> Ejecutar(
            ITransaccionUnidadDeTrabajo transaccion,
            CancellationToken ct = default) =>
            propietario.EjecutarTerminarRolEnTransaccionAsync(transaccion, comando, tipoRol, huellaSolicitud, ct);

        public Resultado<RolEmpleadoOProveedorDto> ResolverIdempotencia(ComandoProcesado existente)
        {
            ArgumentNullException.ThrowIfNull(existente);
            var previo = existente.Como<RolEmpleadoOProveedorDto>();
            return string.Equals(previo.HuellaSolicitud, huellaSolicitud, StringComparison.Ordinal)
                ? previo
                : Error.Funcional(
                    "E-COM-IDEMPOTENCIA-CONFLICTO",
                    "El identificador del comando ya fue utilizado con una solicitud de terminación de rol distinta.");
        }
    }
}
