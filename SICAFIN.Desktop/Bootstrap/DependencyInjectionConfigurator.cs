using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using System.Threading.Tasks;
using MediatR;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Catalogos.Comandos;
using SICAFIN.Application.Catalogos.Consultas;
using SICAFIN.Application.Catalogos.Dtos;
using SICAFIN.Desktop.Services;
using SICAFIN.Infrastructure;
using SICAFIN.Domain.Common;

namespace SICAFIN.Desktop.Bootstrap;

internal static class DependencyInjectionConfigurator
{
    internal static IServiceProvider Configurar(
        IConfigurationRoot configuration,
        string environmentName,
        string[] args,
        Serilog.ILogger logger,
        Action<IServiceCollection>? configureServicesOverride = null,
        string? rutaDbOverride = null,
        string? claveDbOverride = null)
    {
        ArgumentNullException.ThrowIfNull(configuration);
        ArgumentNullException.ThrowIfNull(environmentName);
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(logger);

        // 1. Resolución segura de persistencia y secretos (F5 resuelve y registra; F6 abre y verifica)
        string connectionString = DatabaseSecretResolver.ResolverCadenaConexion(
            configuration,
            environmentName,
            args,
            rutaDbOverride,
            claveDbOverride);

        string rutaDb = new SqliteConnectionStringBuilder(connectionString).DataSource;

        // 2. Inicialización obligatoria del bundle SQLitePCLRaw SQLCipher
        SQLitePCL.Batteries_V2.Init();
        Infrastructure.Respaldo.GestorRespaldosLocales.AplicarPendiente(connectionString);

        var services = new ServiceCollection();

        // 3. Infraestructura Transversal / Fundacional
        services.AddSingleton<IConfiguration>(configuration);
        services.AddSingleton<IConfigurationRoot>(configuration);

        // Puente hacia Microsoft.Extensions.Logging sin registrar Serilog.ILogger en DI (Opción G)
        services.AddLogging(builder => builder.AddSerilog(logger, dispose: false));

        // 4. Registro del Grafo de Infraestructura de Persistencia y Dominio
        services.AgregarInfraestructura(connectionString);
        services.AddScoped<DatabaseReadinessInitializer>();
        services.AddScoped<IdentityProvisioningInitializer>();

        logger.Information("Infraestructura de persistencia configurada en {DatabasePath}", rutaDb);

        // 5. Servicios Productivos de Presentación/Sesión Permitidos en F4
        services.AddSingleton<SesionActual>();
        services.AddSingleton(sp => new Infrastructure.Respaldo.GestorRespaldosLocales(connectionString, sp.GetRequiredService<SesionActual>()));
        services.AddSingleton<IProcesosProgramados>(sp => new ProcesosProgramadosEnScopes(sp.GetRequiredService<IServiceScopeFactory>()));
        services.AddSingleton(sp => new PlanificadorProcesos(sp.GetRequiredService<IProcesosProgramados>(), sp.GetRequiredService<SesionActual>(), sp.GetRequiredService<Microsoft.Extensions.Logging.ILogger<PlanificadorProcesos>>(), rutaDb));
        services.AddSingleton<IServicioApariencia, ServicioApariencia>();
        services.AddSingleton<IExportadorReportes, ExportadorReportes>();
        // La sesión es la identidad del pipeline MediatR (RBAC + auditoría); reemplaza
        // al UsuarioNoAutenticado por defecto de la infraestructura.
        services.AddSingleton<IUsuarioActual>(sp => sp.GetRequiredService<SesionActual>());

        // 6. Presentación (P3): único Composition Root de ViewModels + Shell.
        //    NavigationStore es scoped: una instancia por SessionScope.
        services.AddScoped<Navigation.Services.NavigationStore>();
        services.AddScoped<IViewModelFactory, ScopeViewModelFactory>();
        services.AddScoped<Services.IDialogService, Services.DialogService>();
        services.AddSingleton<Services.IServicioAtajosTeclado, Services.ServicioAtajosTeclado>();
        services.AddScoped<Shell.MainShellViewModel>();
        RegistrarPresentacion(services);

        // 7. Seam de pruebas: después de registrar dependencias base y antes de BuildServiceProvider
        configureServicesOverride?.Invoke(services);

        var options = new ServiceProviderOptions
        {
            ValidateScopes = true,
            ValidateOnBuild = true
        };

        // Compilación con validación temprana del grafo registrable y detección de captive dependencies
        return services.BuildServiceProvider(options);
    }

    /// <summary>
    /// Mantiene la creación y disposición de scopes en el composition root.
    /// Cada ejecución obtiene un mediador/contexto independiente.
    /// </summary>
    private sealed class ProcesosProgramadosEnScopes(IServiceScopeFactory scopes) : IProcesosProgramados
    {
        public async Task<Resultado<IReadOnlyList<ProcesoProgramadoDto>>> ListarActivosAsync(CancellationToken ct)
        {
            using var scope = scopes.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<IMediator>()
                .Send(new ListarProcesosProgramados(SoloActivos: true), ct);
        }

        public async Task<Resultado<bool>> EjecutarAsync(Guid procesoId, string actor, CancellationToken ct)
        {
            using var scope = scopes.CreateScope();
            return await scope.ServiceProvider.GetRequiredService<IMediator>()
                .Send(new EjecutarProcesoProgramado(procesoId, actor), ct);
        }
    }

    // Aprobación, cobranza y cartera comparten el crédito persistido, sin retener el DbContext de la sesión.
    private sealed class MediadorCredito(IServiceScopeFactory scopes) : IMediator
    {
        public Task<T> Send<T>(IRequest<T> request, CancellationToken cancellationToken = default) =>
            EnAmbito(m => m.Send(request, cancellationToken));

        public Task Send<T>(T request, CancellationToken cancellationToken = default) where T : IRequest =>
            EnAmbito(m => m.Send(request, cancellationToken));

        public Task<object?> Send(object request, CancellationToken cancellationToken = default) =>
            EnAmbito(m => m.Send(request, cancellationToken));

        public Task Publish(object notification, CancellationToken cancellationToken = default) =>
            EnAmbito(m => m.Publish(notification, cancellationToken));

        public Task Publish<T>(T notification, CancellationToken cancellationToken = default) where T : INotification =>
            EnAmbito(m => m.Publish(notification, cancellationToken));

        public IAsyncEnumerable<T> CreateStream<T>(IStreamRequest<T> request, CancellationToken cancellationToken = default) =>
            EnAmbito((m, ct) => m.CreateStream(request, ct), cancellationToken);

        public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) =>
            EnAmbito((m, ct) => m.CreateStream(request, ct), cancellationToken);

        private async Task<T> EnAmbito<T>(Func<IMediator, Task<T>> ejecutar)
        {
            using var scope = scopes.CreateScope();
            return await ejecutar(scope.ServiceProvider.GetRequiredService<IMediator>());
        }

        private async Task EnAmbito(Func<IMediator, Task> ejecutar)
        {
            using var scope = scopes.CreateScope();
            await ejecutar(scope.ServiceProvider.GetRequiredService<IMediator>());
        }

        private async IAsyncEnumerable<T> EnAmbito<T>(Func<IMediator, CancellationToken, IAsyncEnumerable<T>> ejecutar,
            [EnumeratorCancellation] CancellationToken ct)
        {
            using var scope = scopes.CreateScope();
            await foreach (var element in ejecutar(scope.ServiceProvider.GetRequiredService<IMediator>(), ct).WithCancellation(ct))
                yield return element;
        }
    }

    private static T CrearVistaCredito<T>(IServiceProvider sp) where T : class =>
        ActivatorUtilities.CreateInstance<T>(sp, sp.GetRequiredService<MediadorCredito>());

    /// <summary>Registra los ViewModels de pantallas y diálogos.</summary>
    private static void RegistrarPresentacion(IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.AddTransient<ViewModels.Seguridad.LoginViewModel>();
        services.AddTransient<ViewModels.Inicio.InicioViewModel>();
        services.AddTransient<ViewModels.Reportes.ReportesViewModel>();
        services.AddTransient<ViewModels.Navigation.SociosLandingViewModel>();
        services.AddTransient<ViewModels.Navigation.CreditosLandingViewModel>();
        services.AddTransient<ViewModels.Navigation.CaptacionesLandingViewModel>();
        services.AddTransient<ViewModels.Navigation.CajaLandingViewModel>();
        services.AddTransient<ViewModels.Navigation.ContabilidadLandingViewModel>();
        services.AddTransient<ViewModels.Navigation.AdminLandingViewModel>();
        services.AddTransient<ViewModels.Navigation.ProductosLandingViewModel>();
        services.AddTransient<ViewModels.Navigation.OrganizacionLandingViewModel>();
        services.AddTransient<ViewModels.Navigation.SistemaLandingViewModel>();

        services.AddTransient(sp => new ViewModels.Socios.SociosListViewModel(
            sp.GetRequiredService<IMediator>(), sp.GetRequiredService<SesionActual>(),
            sp.GetRequiredService<Navigation.Services.NavigationStore>(), iniciarCarga: false));
        services.AddTransient<ViewModels.Socios.SocioFichaViewModel>();
        services.AddTransient<ViewModels.Socios.SocioRegistroViewModel>();
        services.AddTransient<ViewModels.Socios.SocioEditarViewModel>();
        services.AddTransient<ViewModels.Personal.PersonalViewModel>();
        services.AddSingleton<MediadorCredito>();
        services.AddTransient(CrearVistaCredito<ViewModels.Creditos.CreditoFichaViewModel>);
        services.AddTransient(CrearVistaCredito<ViewModels.Creditos.CreditoSolicitudViewModel>);
        services.AddTransient(CrearVistaCredito<ViewModels.Creditos.CreditoCobranzaViewModel>);
        services.AddTransient(CrearVistaCredito<ViewModels.Creditos.CreditoAprobacionViewModel>);
        services.AddTransient(CrearVistaCredito<ViewModels.Creditos.CreditoCarteraViewModel>);
        services.AddTransient<ViewModels.Captaciones.Ahorros.AhorroFichaViewModel>();
        services.AddTransient<ViewModels.Captaciones.Ahorros.AhorroAperturaViewModel>();
        services.AddTransient<ViewModels.Captaciones.Ahorros.AhorroSolicitudesViewModel>();
        services.AddTransient<ViewModels.Captaciones.Ahorros.AhorroOperacionViewModel>();
        services.AddTransient<ViewModels.Captaciones.Ahorros.AhorroTransferenciaViewModel>();
        services.AddTransient<ViewModels.Captaciones.Ahorros.AhorroMantenimientoViewModel>();
        services.AddTransient<ViewModels.Captaciones.Aportes.AporteFichaViewModel>();
        services.AddTransient<ViewModels.Captaciones.Aportes.AporteAperturaViewModel>();
        services.AddTransient<ViewModels.Captaciones.Aportes.AporteCompraViewModel>();
        services.AddTransient<ViewModels.Captaciones.Aportes.AporteMantenimientoViewModel>();
        services.AddTransient<ViewModels.Configuracion.Productos.ProductosViewModel>();
        services.AddTransient<ViewModels.Configuracion.Sucursales.SucursalesViewModel>();
        services.AddTransient<ViewModels.Contabilidad.LibroDiarioViewModel>();
        services.AddTransient<ViewModels.Contabilidad.BalanceViewModel>();
        services.AddTransient<ViewModels.Contabilidad.AsientoManualViewModel>();
        services.AddTransient<ViewModels.Contabilidad.PeriodoContableViewModel>();
        services.AddTransient<ViewModels.Contabilidad.CierresContablesViewModel>();
        services.AddTransient<ViewModels.Contabilidad.ResumenesAnualesViewModel>();
        services.AddTransient<ViewModels.Configuracion.RespaldosViewModel>();
        services.AddTransient<ViewModels.Contabilidad.PlanCuentasViewModel>();
        services.AddTransient<ViewModels.Seguridad.UsuariosViewModel>();
        services.AddTransient<ViewModels.Seguridad.RolesViewModel>();
        services.AddTransient<ViewModels.Seguridad.ClaveViewModel>();
        services.AddTransient<ViewModels.Ventanilla.VentanillaViewModel>();
        services.AddTransient<ViewModels.Ventanilla.CajaAperturaViewModel>();
        services.AddTransient<ViewModels.Ventanilla.CajaArqueoViewModel>();
        services.AddTransient<ViewModels.Ventanilla.CajaHistorialViewModel>();
        services.AddTransient<ViewModels.Configuracion.Cajas.ConfiguracionCajasViewModel>();
        services.AddTransient<ViewModels.Configuracion.Catalogos.ConfiguracionCatalogosViewModel>();
    }
}
