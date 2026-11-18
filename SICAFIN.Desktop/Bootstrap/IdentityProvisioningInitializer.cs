using System;
using System.Linq;
using Microsoft.Extensions.Logging;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Clientes;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Infrastructure.Persistence;
using SICAFIN.Infrastructure.Seeds;

namespace SICAFIN.Desktop.Bootstrap;

internal sealed partial class IdentityProvisioningInitializer
{
    private readonly SicafinDbContext _db;
    private readonly ICifradorClaves _cifrador;
    private readonly ILogger<IdentityProvisioningInitializer> _logger;

    public IdentityProvisioningInitializer(
        SicafinDbContext db,
        ICifradorClaves cifrador,
        ILogger<IdentityProvisioningInitializer> logger)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _cifrador = cifrador ?? throw new ArgumentNullException(nameof(cifrador));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    public void ProvisionIdentity(
        string environmentName,
        string[] args,
        string? claveAdminOverride = null)
    {
        ArgumentNullException.ThrowIfNull(environmentName);
        ArgumentNullException.ThrowIfNull(args);

        // 1. Evaluación Perezosa: comprobar si se requiere aprovisionar el usuario admin
        var adminExistente = _db.Usuarios.FirstOrDefault(u => u.Codigo == "admin");
        bool requiereAdmin = adminExistente is null;

        string? claveAdmin = null;
        if (requiereAdmin)
        {
            var resolucion = IdentitySecretResolver.ResolverClaveAdminInicial(
                environmentName,
                args,
                claveAdminOverride);

            claveAdmin = resolucion.ClaveAdmin;

            if (resolucion.EsFallbackDesarrollo)
            {
                LogAvisoFallbackDesarrollo();
            }
        }

        LogIniciandoAprovisionamiento();

        // 2. Ejecución dentro de una unidad transaccional atómica completa
        using var transaction = _db.Database.BeginTransaction();
        try
        {
            AsegurarSucursalMatriz();
            AsegurarRolesBase();

            // Persiste sucursal y roles antes de consultar el Id de Administrador (evita issue B2)
            _db.SaveChanges();

            if (requiereAdmin)
            {
                AsegurarUsuarioAdmin(claveAdmin!);
                _db.SaveChanges();
            }

            // 3. Comprobación obligatoria de invariantes ANTES de confirmar la transacción (Política B)
            VerificarInvariantesIdentidad();

            transaction.Commit();
            LogAprovisionamientoExitoso();
        }
        catch (Exception ex)
        {
            try
            {
                transaction.Rollback();
            }
            catch (Exception rbEx)
            {
                LogErrorRollback(rbEx);
            }

            // El diagnóstico FTL recae exclusivamente en el bloque F7 de Bootstrapper
            // (evita doble logging con severidad Error + Fatal para el mismo fallo).

            if (ex is FatalBootstrapException)
            {
                throw;
            }

            throw new FatalBootstrapException("Fallo crítico durante el aprovisionamiento de identidad inicial.", ex, exitCode: 1);
        }

        LogIdentidadVerificada();
    }

    private void AsegurarSucursalMatriz()
    {
        var sucursal = _db.Sucursales.FirstOrDefault(s => s.Codigo == OficinaUnica.CodigoSucursal);
        if (sucursal is null)
        {
            sucursal = Sucursal.Crear("Oficina Matriz", OficinaUnica.CodigoSucursal);
            _db.Sucursales.Add(sucursal);
        }
    }

    private void AsegurarRolesBase()
    {
        // Itera en memoria sobre SeedRoles.Roles sin invocar SeedRoles.AsegurarAsync()
        // para mantener el control determinista de persistencia dentro de la transacción activa.
        foreach (var (nombre, descripcion, permisos) in SeedRoles.Roles)
        {
            var existente = _db.Roles.SingleOrDefault(r => r.Nombre == nombre);
            if (existente is null)
            {
                _db.Roles.Add(Rol.Crear(nombre, permisos, descripcion));
            }
            else SeedRoles.ActualizarAdministradorAnterior(existente);
        }
    }

    private void AsegurarUsuarioAdmin(string claveAdmin)
    {
        const string codigoAdmin = "admin";
        var admin = _db.Usuarios.FirstOrDefault(u => u.Codigo == codigoAdmin);
        if (admin is null)
        {
            var rolAdmin = _db.Roles.FirstOrDefault(r => r.Nombre == "Administrador")
                ?? throw new InvalidOperationException("El rol 'Administrador' debe existir físicamente antes de registrar al usuario admin.");

            var (hash, salt) = _cifrador.CrearHash(claveAdmin);
            var usuario = Usuario.Crear(codigoAdmin, "Administrador del sistema", hash, salt, rolAdmin.Id);
            _db.Usuarios.Add(usuario);
        }
    }

    private void VerificarInvariantesIdentidad()
    {
        // Invariante 1: Sucursal matriz "01" existe, activa y es matriz (PadreId == null)
        var matriz = _db.Sucursales.FirstOrDefault(s => s.Codigo == OficinaUnica.CodigoSucursal);
        if (matriz is null || !matriz.Activa || !matriz.EsMatriz)
        {
            throw new FatalBootstrapException(
                "Invariante violada: la sucursal matriz '01' no existe, no está activa o no está configurada como matriz.",
                exitCode: 1);
        }

        // Invariante 2: Existencia de los 4 roles estructurales de SeedRoles.Roles activos
        foreach (var (nombre, _, _) in SeedRoles.Roles)
        {
            var rol = _db.Roles.FirstOrDefault(r => r.Nombre == nombre);
            if (rol is null || !rol.Activo)
            {
                throw new FatalBootstrapException(
                    $"Invariante violada: el rol requerido '{nombre}' no existe o no está activo.",
                    exitCode: 1);
            }
        }

        // Invariante 3: Usuario inicial 'admin' existe con credenciales no vacías y rol correcto
        var admin = _db.Usuarios.FirstOrDefault(u => u.Codigo == "admin");
        if (admin is null || string.IsNullOrWhiteSpace(admin.HashClave) || string.IsNullOrWhiteSpace(admin.Salt))
        {
            throw new FatalBootstrapException(
                "Invariante violada: el usuario inicial 'admin' no existe o sus credenciales están vacías.",
                exitCode: 1);
        }

        var rolAdmin = _db.Roles.FirstOrDefault(r => r.Nombre == "Administrador");
        if (rolAdmin is null || admin.RolId != rolAdmin.Id)
        {
            throw new FatalBootstrapException(
                "Invariante violada: el rol del usuario 'admin' no corresponde al rol 'Administrador'.",
                exitCode: 1);
        }

        // Política B: Verificaciones no bloqueantes (solo Warning, sin mutar la entidad)
        if (!admin.Activo)
        {
            LogAvisoAdminInactivo();
        }

        if (admin.Bloqueado)
        {
            LogAvisoAdminBloqueado();
        }
    }

    [LoggerMessage(EventId = 7001, Level = LogLevel.Information, Message = "Iniciando aprovisionamiento transaccional de identidad inicial...")]
    private partial void LogIniciandoAprovisionamiento();

    [LoggerMessage(EventId = 7002, Level = LogLevel.Warning, Message = "Primer arranque en entorno Development sin clave administrativa provista. Se utilizará la clave local predeterminada de desarrollo.")]
    private partial void LogAvisoFallbackDesarrollo();

    [LoggerMessage(EventId = 7003, Level = LogLevel.Information, Message = "Aprovisionamiento de identidad completado con éxito.")]
    private partial void LogAprovisionamientoExitoso();

    [LoggerMessage(EventId = 7004, Level = LogLevel.Error, Message = "No fue posible completar el rollback de la transacción de identidad.")]
    private partial void LogErrorRollback(Exception ex);

    [LoggerMessage(EventId = 7006, Level = LogLevel.Information, Message = "Identidad del sistema verificada con éxito. Estado: IDENTITY READY.")]
    private partial void LogIdentidadVerificada();

    [LoggerMessage(EventId = 7007, Level = LogLevel.Warning, Message = "El usuario administrador inicial existe pero se encuentra inactivo. No se modificará su estado.")]
    private partial void LogAvisoAdminInactivo();

    [LoggerMessage(EventId = 7008, Level = LogLevel.Warning, Message = "El usuario administrador inicial existe pero se encuentra bloqueado. No se modificará su estado.")]
    private partial void LogAvisoAdminBloqueado();
}
