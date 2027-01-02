using System.Globalization;
using Grpc.Core;
using SICAFIN.Contratos.CajaOperativa;
using SICAFIN.Contratos.Contabilidad;
using SICAFIN.Contratos.ControlAcceso;
using SICAFIN.Contratos.Gobierno;
using SICAFIN.Contratos.Regulacion;
using SICAFIN.Contratos.Socios;
using SICAFIN.Escritorio.Pantallas;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Presentacion.Formatos;

namespace SICAFIN.Escritorio.Servicios;

/// <summary>Resultado resumido de búsqueda rápida de socio por identificación.</summary>
public sealed record SocioRapidoEncontrado(
    string PersonaId,
    string NombreCompleto,
    string Identificacion,
    string Iniciales,
    string? SocioId = null,
    string? NumeroSocio = null,
    string? EstadoSocio = null)
{
    /// <summary>Indica si la persona encontrada cuenta con registro vigente como socio.</summary>
    public bool EsSocio => !string.IsNullOrWhiteSpace(SocioId);
}

/// <summary>Resultado resumido de producto de crédito activo para selección en pantalla.</summary>
public sealed record OpcionProductoCreditoCatalogo(
    string ProductoId,
    string Codigo,
    string Nombre,
    string Metodo,
    long TasaNominalAnualMillonesimas,
    long MontoMinimoCentavos,
    long MontoMaximoCentavos,
    int PlazoMaxMeses,
    int GarantesRequeridos) : IOpcionEtiqueta
{
    /// <summary>Etiqueta legible para listas desplegables.</summary>
    public string Etiqueta =>
        $"{Nombre} ({ParseadorMontos.FormatearPorcentaje(TasaNominalAnualMillonesimas)} · {Metodo})";
}

/// <summary>Opción legible de caja o fondo disponible para selección en ventanilla y bóveda.</summary>
public sealed record OpcionCajaCatalogo(string CajaId, string Etiqueta, bool EsFondo);

/// <summary>Opción legible de usuario activo del sistema para selección de testigo o supervisor.</summary>
public sealed record OpcionUsuarioCatalogo(string UsuarioId, string Etiqueta) : IOpcionEtiqueta;

/// <summary>Opción legible de parroquia para destino territorial del crédito.</summary>
public sealed record OpcionParroquiaCatalogo(string ParroquiaId, string Etiqueta);

/// <summary>Opción legible de órgano institucional para formularios de Gobierno.</summary>
public sealed record OpcionOrganoCatalogo(string OrganoId, string Etiqueta);

/// <summary>Opción legible de sesión de órgano para resoluciones del comité.</summary>
public sealed record OpcionSesionOrganoCatalogo(string SesionId, string Etiqueta);

/// <summary>Opción legible de resolución institucional vigente.</summary>
public sealed record OpcionResolucionOrganoCatalogo(string ResolucionId, string Etiqueta) : IOpcionEtiqueta;

/// <summary>Opción legible de consentimiento otorgado por la persona (incluye archivo de respaldo).</summary>
public sealed record OpcionConsentimientoCatalogo(string ConsentimientoId, string Etiqueta, string ArchivoId);

/// <summary>Opción legible de cuenta contable vigente de movimiento.</summary>
public sealed record OpcionCuentaContableCatalogo(string CuentaContableId, string Etiqueta) : IOpcionEtiqueta;

/// <summary>Opción legible de vínculo común institucional.</summary>
public sealed record OpcionVinculoComunCatalogo(string VinculoId, string Etiqueta);

/// <summary>Opción legible de tipo de transacción contable/operativa.</summary>
public sealed record OpcionTipoTransaccionCatalogo(string TipoId, string Etiqueta) : IOpcionEtiqueta;

/// <summary>Opción legible de norma regulatoria vigente.</summary>
public sealed record OpcionNormaCatalogo(string NormaId, string Etiqueta) : IOpcionEtiqueta;

/// <summary>
/// Consultas auxiliares no bloqueantes compartidas entre pantallas operativas (socios y productos vigentes).
/// Degrada con seguridad cuando el perfil del usuario no tiene permiso de consulta transversal.
///</summary>
internal static class ConsultasRapidasCanal
{
    public static readonly IReadOnlyList<string> TiposIdentificacionBusqueda = ["Cédula", "RUC", "Pasaporte", "Refugiado"];

    internal static string NormalizarCodigoTipoIdentificacion(string? tipo) =>
        (tipo ?? string.Empty).Trim().ToUpperInvariant() switch
        {
            "R" or "RUC" => "R",
            "P" or "PASAPORTE" => "P",
            "F" or "REFUGIADO" => "F",
            _ => "C",
        };

    public static async Task<(SocioRapidoEncontrado? Socio, string? Aviso)> BuscarPersonaPorIdentificacionAsync(
        CanalServicio canal,
        string tipoIdentificacion,
        string identificacion,
        DateTime deadline,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(identificacion))
        {
            return (null, "Ingrese el número de cédula, RUC o pasaporte para buscar.");
        }

        try
        {
            using var llamada = canal.Cliente<ServicioSocios.ServicioSociosClient>()
                .BuscarPersonaAsync(
                    new BuscarPersonaSolicitud
                    {
                        TipoIdentificacion = NormalizarCodigoTipoIdentificacion(tipoIdentificacion),
                        Identificacion = identificacion.Trim(),
                    },
                    deadline: deadline,
                    cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
            if (!respuesta.Exito)
            {
                return (null, respuesta.Error?.Mensaje ?? "No se pudo consultar el socio.");
            }

            if (!respuesta.Encontrada || respuesta.Persona is null)
            {
                return (null, "No se encontró ninguna persona registrada con esa identificación.");
            }

            var p = respuesta.Persona;
            var nombre = !string.IsNullOrWhiteSpace(p.RazonSocial)
                ? p.RazonSocial.Trim()
                : $"{p.Nombres} {p.Apellidos}".Trim();
            return (
                new SocioRapidoEncontrado(
                    p.PersonaId,
                    string.IsNullOrWhiteSpace(nombre) ? p.Identificacion : nombre,
                    p.Identificacion,
                    ConstruirIniciales(nombre),
                    string.IsNullOrWhiteSpace(p.SocioId) ? null : p.SocioId.Trim(),
                    string.IsNullOrWhiteSpace(p.NumeroSocio) ? null : p.NumeroSocio.Trim(),
                    string.IsNullOrWhiteSpace(p.EstadoSocio) ? null : p.EstadoSocio.Trim()),
                null);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.PermissionDenied)
        {
            return (null, "Su rol actual no permite buscar por documento; ingrese o precargue el identificador del socio directamente.");
        }
        catch (RpcException)
        {
            return (null, "No se pudo consultar el socio en este momento. Puede ingresar el identificador manualmente.");
        }
    }

    public static async Task<(List<OpcionProductoCreditoCatalogo> Productos, string? Aviso)> ListarProductosCreditoActivosAsync(
        CanalServicio canal,
        DateTime deadline,
        CancellationToken ct)
    {
        try
        {
            using var llamada = canal.Cliente<ServicioNormasYParametros.ServicioNormasYParametrosClient>()
                .ConsultarProductosCreditoAsync(
                    new ConsultarProductosCreditoSolicitud { SoloActivos = true },
                    deadline: deadline,
                    cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
            if (!respuesta.Exito)
            {
                return ([], respuesta.Error?.Mensaje ?? "No se pudieron cargar las líneas de crédito.");
            }

            var lista = respuesta.Productos
                .Select(p => new OpcionProductoCreditoCatalogo(
                    p.ProductoId,
                    p.Codigo,
                    p.Nombre,
                    p.Metodo,
                    p.TasaNominalAnualMillonesimas,
                    p.MontoMinimoCentavos,
                    p.MontoMaximoCentavos,
                    p.PlazoMaxMeses,
                    p.GarantesRequeridos))
                .ToList();
            return (lista, lista.Count == 0 ? "No existen líneas de crédito activas configuradas." : null);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.PermissionDenied)
        {
            return ([], "Su rol actual no lista líneas de crédito automáticamente; ingrese o precargue el identificador del producto.");
        }
        catch (RpcException)
        {
            return ([], "No se pudieron cargar las líneas de crédito en este momento.");
        }
    }

    public static async Task<(List<OpcionCajaCatalogo> Cajas, string? Aviso)> ListarCajasDisponiblesAsync(
        CanalServicio canal,
        DateTime deadline,
        CancellationToken ct)
    {
        try
        {
            using var llamada = canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                .ListarCajasYTiposTransaccionAsync(
                    new ListarCajasYTiposTransaccionSolicitud(),
                    deadline: deadline,
                    cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
            if (!respuesta.Exito)
            {
                return ([], respuesta.Error?.Mensaje ?? "No se pudieron consultar las cajas disponibles.");
            }

            var contadorVentanilla = 0;
            var contadorFondo = 0;
            var lista = new List<OpcionCajaCatalogo>(respuesta.Cajas.Count);
            foreach (var caja in respuesta.Cajas)
            {
                var esFondo = caja.Tipo == TipoCajaContrato.TipoCajaFondo;
                var numero = esFondo ? ++contadorFondo : ++contadorVentanilla;
                var nombreTipo = esFondo ? "Fondo / bóveda" : "Ventanilla";
                var limite = string.Create(CultureInfo.InvariantCulture, $"$ {(caja.LimiteEfectivo?.Centavos ?? 0) / 100m:N2}");
                lista.Add(new OpcionCajaCatalogo(caja.CajaId, $"{nombreTipo} #{numero} · Límite {limite}", esFondo));
            }

            return (lista, null);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.PermissionDenied)
        {
            return ([], "Su sesión no lista el catálogo de cajas automáticamente.");
        }
        catch (RpcException)
        {
            return ([], "No se pudieron consultar las cajas en este momento.");
        }
    }

    public static async Task<(List<OpcionUsuarioCatalogo> Usuarios, string? Aviso)> ListarUsuariosActivosAsync(
        CanalServicio canal,
        DateTime deadline,
        CancellationToken ct)
    {
        try
        {
            using var llamada = canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                .ConsultarUsuariosAsync(
                    new ConsultarUsuariosSolicitud { Estado = "ACTIVO" },
                    deadline: deadline,
                    cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
            if (!respuesta.Exito)
            {
                return ([], respuesta.Error?.Mensaje ?? "No se pudieron consultar los usuarios activos.");
            }

            var lista = respuesta.Usuarios
                .Select(u => new OpcionUsuarioCatalogo(
                    u.UsuarioId,
                    string.IsNullOrWhiteSpace(u.NombrePersona)
                        ? u.NombreUsuario
                        : $"{u.NombrePersona.Trim()} ({u.NombreUsuario})"))
                .ToList();
            return (lista, null);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.PermissionDenied)
        {
            return ([], "Su sesión no lista usuarios activos automáticamente.");
        }
        catch (RpcException)
        {
            return ([], "No se pudieron consultar los usuarios en este momento.");
        }
    }

    public static async Task<(List<OpcionParroquiaCatalogo> Parroquias, string? Aviso)> ListarParroquiasAsync(
        CanalServicio canal,
        DateTime deadline,
        CancellationToken ct)
    {
        try
        {
            using var llamada = canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                .ListarDivisionTerritorialYTiposRelacionAsync(
                    new ListarDivisionTerritorialYTiposRelacionSolicitud(),
                    deadline: deadline,
                    cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
            if (!respuesta.Exito)
            {
                return ([], respuesta.Error?.Mensaje ?? "No se pudo consultar el catálogo territorial.");
            }

            var cantones = respuesta.Cantones.ToDictionary(static c => c.CantonId, static c => c.Nombre);
            var lista = respuesta.Parroquias
                .OrderBy(static p => p.Nombre, StringComparer.CurrentCultureIgnoreCase)
                .Select(p =>
                {
                    var canton = cantones.TryGetValue(p.CantonId, out var nombreCanton) ? nombreCanton : string.Empty;
                    var etiqueta = string.IsNullOrWhiteSpace(canton) ? p.Nombre : $"{p.Nombre} · {canton}";
                    return new OpcionParroquiaCatalogo(p.ParroquiaId, etiqueta);
                })
                .ToList();
            return (lista, null);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.PermissionDenied)
        {
            return ([], "Su sesión no lista el catálogo territorial automáticamente.");
        }
        catch (RpcException)
        {
            return ([], "No se pudo consultar el catálogo territorial en este momento.");
        }
    }

    public static async Task<(List<OpcionSesionOrganoCatalogo> Sesiones, List<OpcionResolucionOrganoCatalogo> Resoluciones, string? Aviso)> ListarSesionesYResolucionesAsync(
        CanalServicio canal,
        DateTime deadline,
        CancellationToken ct)
    {
        try
        {
            using var llamada = canal.Cliente<ServicioGobierno.ServicioGobiernoClient>()
                .ConsultarSesionesYResolucionesAsync(
                    new ConsultarSesionesYResolucionesSolicitud(),
                    deadline: deadline,
                    cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
            if (!respuesta.Exito)
            {
                return ([], [], respuesta.Error?.Mensaje ?? "No se pudieron consultar sesiones ni resoluciones.");
            }

            var sesiones = respuesta.Sesiones
                .Select(s => new OpcionSesionOrganoCatalogo(
                    s.SesionId,
                    $"{FormatearTipoOrgano(s.TipoOrgano)} · {FormatearFechaCorta(s.InicioUtc)} (Conv. {s.ConvocatoriaNumero})"))
                .ToList();

            var resoluciones = respuesta.Resoluciones
                .Select(r => new OpcionResolucionOrganoCatalogo(
                    r.ResolucionId,
                    $"Res. {r.Numero} · {FormatearTipoOrgano(r.TipoOrgano)} ({FormatearFechaCorta(r.SesionInicioUtc)})"))
                .ToList();

            return (sesiones, resoluciones, null);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.PermissionDenied)
        {
            return ([], [], "Su sesión no lista sesiones y resoluciones automáticamente.");
        }
        catch (RpcException)
        {
            return ([], [], "No se pudieron consultar sesiones ni resoluciones en este momento.");
        }
    }

    public static async Task<(List<OpcionConsentimientoCatalogo> Consentimientos, string? Aviso)> ListarConsentimientosPersonaAsync(
        CanalServicio canal,
        string personaId,
        DateTime deadline,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(personaId))
        {
            return ([], null);
        }

        try
        {
            using var llamada = canal.Cliente<ServicioSocios.ServicioSociosClient>()
                .ConsultarConsentimientosAsync(
                    new ConsultarConsentimientosSolicitud { PersonaId = personaId.Trim() },
                    deadline: deadline,
                    cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
            if (!respuesta.Exito)
            {
                return ([], respuesta.Error?.Mensaje ?? "No se pudieron consultar los consentimientos de la persona.");
            }

            var lista = respuesta.Consentimientos
                .Where(static c => c.Otorgado)
                .Select(c => new OpcionConsentimientoCatalogo(
                    c.ConsentimientoId,
                    $"{c.Finalidad} ({FormatearFechaCorta(c.FechaUtc)})",
                    c.ArchivoId ?? string.Empty))
                .ToList();
            return (lista, null);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.PermissionDenied)
        {
            return ([], "Su sesión no lista consentimientos automáticamente.");
        }
        catch (RpcException)
        {
            return ([], "No se pudieron consultar los consentimientos en este momento.");
        }
    }

    public static async Task<(string? CuentaAhorroId, string Resumen, string? Aviso)> ResolverCuentaAhorroAsync(
        CanalServicio canal,
        string numeroCuenta,
        DateTime deadline,
        CancellationToken ct)
    {
        var clave = numeroCuenta.Trim();
        if (clave.Length == 0)
        {
            return (null, string.Empty, "Ingrese el número de cuenta de ahorro.");
        }

        try
        {
            var solicitud = Guid.TryParse(clave, out var guid)
                ? new ConsultarCuentaDepositoSolicitud { CuentaAhorroId = guid.ToString("D") }
                : new ConsultarCuentaDepositoSolicitud { NumeroCuenta = clave };
            using var llamada = canal.Cliente<ServicioVentanilla.ServicioVentanillaClient>()
                .ConsultarCuentaDepositoAsync(solicitud, deadline: deadline, cancellationToken: ct);
            var r = await llamada.ResponseAsync.ConfigureAwait(false);
            if (!r.Exito || string.IsNullOrWhiteSpace(r.CuentaAhorroId))
            {
                return (null, string.Empty, r.Error?.Mensaje ?? "No se encontró la cuenta de ahorro.");
            }

            var resumen = $"Cuenta {r.NumeroCuenta} · {r.NombreTitular} ({r.EstadoCuenta})";
            return (r.CuentaAhorroId, resumen, null);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.PermissionDenied)
        {
            return (null, string.Empty, "Su sesión no puede consultar cuentas de ahorro.");
        }
        catch (RpcException)
        {
            return (null, string.Empty, "No se pudo consultar la cuenta de ahorro en este momento.");
        }
    }

    public static async Task<(List<OpcionCuentaContableCatalogo> Cuentas, string? Aviso)> ListarCuentasContablesAsync(
        CanalServicio canal,
        DateTime deadline,
        CancellationToken ct)
    {
        try
        {
            using var llamada = canal.Cliente<ServicioContabilidadYCierre.ServicioContabilidadYCierreClient>()
                .ConsultarPlanCuentasAsync(
                    new ConsultarPlanCuentasSolicitud { SoloVigentes = true, SoloMovimiento = true },
                    deadline: deadline,
                    cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
            if (!respuesta.Exito)
            {
                return ([], respuesta.Error?.Mensaje ?? "No se pudo consultar el plan de cuentas.");
            }

            var lista = respuesta.Cuentas
                .OrderBy(static c => c.Codigo, StringComparer.Ordinal)
                .Select(c => new OpcionCuentaContableCatalogo(c.CuentaContableId, $"{c.Codigo} · {c.Nombre}"))
                .ToList();
            return (lista, null);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.PermissionDenied)
        {
            return ([], "Su sesión no lista el plan de cuentas automáticamente.");
        }
        catch (RpcException)
        {
            return ([], "No se pudo consultar el plan de cuentas en este momento.");
        }
    }

    public static async Task<(List<OpcionVinculoComunCatalogo> Vinculos, string? Aviso)> ListarVinculosComunesAsync(
        CanalServicio canal,
        DateTime deadline,
        CancellationToken ct)
    {
        try
        {
            using var llamada = canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                .ObtenerConfiguracionInstitucionalAsync(
                    new ObtenerConfiguracionInstitucionalSolicitud(),
                    deadline: deadline,
                    cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
            if (!respuesta.Exito || !respuesta.Configurada)
            {
                return ([], respuesta.Error?.Mensaje ?? "No se pudo consultar la configuración de vínculos comunes.");
            }

            var lista = new List<OpcionVinculoComunCatalogo>();
            var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            void Agregar(VinculoComunDatosContrato? v)
            {
                if (v is null || string.IsNullOrWhiteSpace(v.VinculoId) || !ids.Add(v.VinculoId))
                {
                    return;
                }

                var detalle = string.IsNullOrWhiteSpace(v.EntidadReferencia)
                    ? FormatearTipoVinculo(v.Tipo)
                    : $"{FormatearTipoVinculo(v.Tipo)} · {v.EntidadReferencia.Trim()}";
                lista.Add(new OpcionVinculoComunCatalogo(v.VinculoId, detalle));
            }

            Agregar(respuesta.VinculoVigente);
            foreach (var v in respuesta.HistorialVinculos)
            {
                Agregar(v);
            }

            return (lista, null);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.PermissionDenied)
        {
            return ([], "Su sesión no lista los vínculos comunes automáticamente.");
        }
        catch (RpcException)
        {
            return ([], "No se pudo consultar los vínculos comunes en este momento.");
        }
    }

    public static async Task<(List<OpcionTipoTransaccionCatalogo> Tipos, string? Aviso)> ListarTiposTransaccionAsync(
        CanalServicio canal,
        DateTime deadline,
        CancellationToken ct)
    {
        try
        {
            using var llamada = canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                .ListarCajasYTiposTransaccionAsync(
                    new ListarCajasYTiposTransaccionSolicitud(),
                    deadline: deadline,
                    cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
            if (!respuesta.Exito)
            {
                return ([], respuesta.Error?.Mensaje ?? "No se pudieron consultar los tipos de transacción.");
            }

            var lista = respuesta.TiposTransaccion
                .OrderBy(static t => t.Codigo, StringComparer.Ordinal)
                .Select(t => new OpcionTipoTransaccionCatalogo(t.TipoId, $"{t.Codigo} ({t.Naturaleza})"))
                .ToList();
            return (lista, null);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.PermissionDenied)
        {
            return ([], "Su sesión no lista los tipos de transacción automáticamente.");
        }
        catch (RpcException)
        {
            return ([], "No se pudieron consultar los tipos de transacción en este momento.");
        }
    }

    public static async Task<(List<OpcionNormaCatalogo> Normas, string? Aviso)> ListarNormasAsync(
        CanalServicio canal,
        DateTime deadline,
        CancellationToken ct)
    {
        try
        {
            using var llamada = canal.Cliente<ServicioNormasYParametros.ServicioNormasYParametrosClient>()
                .ConsultarNormasYObligacionesAsync(
                    new ConsultarNormasYObligacionesSolicitud { SoloVigentes = true },
                    deadline: deadline,
                    cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
            if (!respuesta.Exito)
            {
                return ([], respuesta.Error?.Mensaje ?? "No se pudieron consultar las normas vigentes.");
            }

            var lista = respuesta.Normas
                .OrderBy(static n => n.Numero, StringComparer.Ordinal)
                .Select(n => new OpcionNormaCatalogo(
                    n.NormaId,
                    string.IsNullOrWhiteSpace(n.Numero)
                        ? $"{n.TipoNorma} · {n.Titulo}".Trim(' ', '·')
                        : $"{n.Numero} · {n.Titulo}"))
                .ToList();
            return (lista, null);
        }
        catch (RpcException ex) when (ex.StatusCode == StatusCode.PermissionDenied)
        {
            return ([], "Su sesión no lista las normas vigentes automáticamente.");
        }
        catch (RpcException)
        {
            return ([], "No se pudieron consultar las normas vigentes en este momento.");
        }
    }

    private static string FormatearTipoVinculo(TipoVinculoComunContrato tipo) => tipo switch
    {
        TipoVinculoComunContrato.TipoVinculoComunGeografico => "Geográfico",
        TipoVinculoComunContrato.TipoVinculoComunGremio => "Gremial",
        TipoVinculoComunContrato.TipoVinculoComunInstitucion => "Institucional",
        TipoVinculoComunContrato.TipoVinculoComunEmpleador => "Empleador",
        TipoVinculoComunContrato.TipoVinculoComunFamiliar => "Familiar",
        TipoVinculoComunContrato.TipoVinculoComunBarrial => "Barrial",
        TipoVinculoComunContrato.TipoVinculoComunCooperativaNoAyc => "Cooperativa no AyC",
        _ => "Vínculo común",
    };

    private static string FormatearTipoOrgano(TipoOrganoContrato tipo) => tipo switch
    {
        TipoOrganoContrato.TipoOrganoGobierno => "Asamblea General",
        TipoOrganoContrato.TipoOrganoDirectivo => "Directiva",
        TipoOrganoContrato.TipoOrganoControl => "Junta de Vigilancia",
        TipoOrganoContrato.TipoOrganoComiteCredito => "Comité de Crédito",
        TipoOrganoContrato.TipoOrganoElectoral => "Tribunal Electoral",
        TipoOrganoContrato.TipoOrganoCumplimiento => "Cumplimiento",
        _ => "Órgano",
    };

    private static string FormatearFechaCorta(string? fechaIso)
    {
        if (string.IsNullOrWhiteSpace(fechaIso))
        {
            return "sin fecha";
        }

        return DateTimeOffset.TryParse(fechaIso, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var fecha)
            ? fecha.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture)
            : fechaIso;
    }

    private static string ConstruirIniciales(string nombre)
    {
        var partes = nombre.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return partes.Length switch
        {
            0 => "?",
            1 => partes[0][..1].ToUpperInvariant(),
            _ => string.Concat(char.ToUpperInvariant(partes[0][0]), char.ToUpperInvariant(partes[1][0])),
        };
    }

    /// <summary>Lista los órganos registrados para los formularios de Gobierno.</summary>
    public static async Task<(List<OpcionOrganoCatalogo> Organos, string? Aviso)> ListarOrganosAsync(
        CanalServicio canal, DateTime deadline, CancellationToken ct)
    {
        try
        {
            using var llamada = canal.Cliente<ServicioGobierno.ServicioGobiernoClient>()
                .ConsultarOrganosAsync(new ConsultarOrganosSolicitud(), deadline: deadline, cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
            if (!respuesta.Exito)
            {
                return ([], respuesta.Error?.Mensaje ?? "No se pudieron consultar los órganos.");
            }

            return (respuesta.Organos
                .Where(organo => !string.IsNullOrWhiteSpace(organo.OrganoId))
                .Select(organo => new OpcionOrganoCatalogo(
                    organo.OrganoId,
                    $"{EtiquetasGobierno.TextoTipoOrgano(organo.Tipo)} · {EtiquetasGobierno.TextoModalidadAsamblea(organo.ModalidadAsamblea)} ({organo.OrganoId[..Math.Min(8, organo.OrganoId.Length)]})"))
                .ToList(), null);
        }
        catch (RpcException) when (!ct.IsCancellationRequested)
        {
            return ([], "No se pudieron consultar los órganos en este momento.");
        }
    }

    /// <summary>Obtiene las políticas vigentes o usa las opciones institucionales en roles sin acceso al catálogo administrativo.</summary>
    public static async Task<IReadOnlyList<OpcionPoliticaRetencion>> ListarPoliticasRetencionAsync(
        CanalServicio canal, DateTime deadline, CancellationToken ct)
    {
        try
        {
            using var llamada = canal.Cliente<ServicioSeguridadYAdministracion.ServicioSeguridadYAdministracionClient>()
                .ListarCatalogosExternosAsync(new ListarCatalogosExternosSolicitud { IncluirValores = false },
                    deadline: deadline, cancellationToken: ct);
            var respuesta = await llamada.ResponseAsync.ConfigureAwait(false);
            if (respuesta.Exito && respuesta.PoliticasRetencion.Count > 0)
            {
                return respuesta.PoliticasRetencion
                    .Where(politica => !string.IsNullOrWhiteSpace(politica.PoliticaRetencionId))
                    .Select(politica => new OpcionPoliticaRetencion(
                        politica.PoliticaRetencionId,
                        $"{politica.TipoRegistro} · {TextoSoporte(politica.Soporte)} ({politica.Anios} años)"))
                    .ToArray();
            }
        }
        catch (RpcException) when (!ct.IsCancellationRequested)
        {
            // El listado del servidor exige acceso al catálogo administrativo.
        }

        ct.ThrowIfCancellationRequested();
        return CatalogoPoliticasRetencion.Predeterminadas;
    }

    private static string TextoSoporte(SoportePoliticaRetencionContrato soporte) => soporte switch
    {
        SoportePoliticaRetencionContrato.SoportePoliticaRetencionFisico => "Físico",
        SoportePoliticaRetencionContrato.SoportePoliticaRetencionDigital => "Digital",
        _ => "Soporte no especificado",
    };

}
