using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using SICAFIN.Application;
using SICAFIN.Application.Common;
using SICAFIN.Application.Common.Autorizacion;
using SICAFIN.Application.Common.Behaviors;
using SICAFIN.Application.Reporting;
using SICAFIN.Application.Respaldo;
using SICAFIN.Domain.Auditoria;
using SICAFIN.Domain.Catalogos;
using SICAFIN.Domain.Contabilidad;
using SICAFIN.Domain.Notificaciones;
using SICAFIN.Domain.Personal;
using SICAFIN.Domain.Productos;
using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Caja;
using SICAFIN.Domain.Seguridad;
using SICAFIN.Domain.Clientes;
using SICAFIN.Infrastructure.Persistence;
using SICAFIN.Infrastructure.Persistence.Contabilidad;
using SICAFIN.Infrastructure.Persistence.Interceptors;
using SICAFIN.Infrastructure.Security;

namespace SICAFIN.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AgregarInfraestructura(
        this IServiceCollection services,
        string? connectionString = null)
    {
        SQLitePCL.Batteries_V2.Init();
        connectionString ??= RutaBaseDatos.Predeterminada();

        services.AddSingleton<IntegridadContableInterceptor>();
        services.AddSingleton<InmutabilidadFinancieraInterceptor>();

        services.AddDbContext<SicafinDbContext>((sp, options) =>
            options.UseSqlite(connectionString)
                   .AddInterceptors(
                       sp.GetRequiredService<IntegridadContableInterceptor>(),
                       sp.GetRequiredService<InmutabilidadFinancieraInterceptor>()));

        services.AddLogging();
        services.AgregarAplicacion();
        services.AddValidatorsFromAssemblyContaining<IUnitOfWork>(includeInternalTypes: true);
        services.AddMediatR(cfg =>
        {
            cfg.RegisterServicesFromAssemblyContaining<IUnitOfWork>();
            // Orden: auditoría (registra también los accesos denegados) → autorización (RBAC) → validación
            cfg.AddOpenBehavior(typeof(AuditLoggingBehavior<,>));
            cfg.AddOpenBehavior(typeof(AutorizacionBehavior<,>));
            cfg.AddOpenBehavior(typeof(ValidationBehavior<,>));
        });

        // Sin sesión por defecto: la presentación registra su propia IUsuarioActual (SesionActual).
        services.TryAddSingleton<IUsuarioActual, UsuarioNoAutenticado>();

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<ContextoAutorizacionDeEscritura>();
        services.AddScoped<SICAFIN.Application.Inicio.IResumenInicioConsulta, ResumenInicioConsulta>();
        services.AddScoped<SICAFIN.Application.Inicio.IVencimientosCreditoInicioConsulta, VencimientosCreditoInicioConsulta>();
        services.AddScoped<IClienteRepositorio, ClienteRepositorio>();
        services.AddScoped<SICAFIN.Application.Clientes.ISociosOperativosConsulta, ClienteRepositorio>();
        services.AddScoped<SICAFIN.Application.Inicio.IAltasSociosInicioConsulta, ClienteRepositorio>();
        services.AddScoped<IUsuarioRepositorio, UsuarioRepositorio>();
        services.AddScoped<IConsultaSesionPersistida, ConsultaSesionPersistida>();
        services.AddScoped<IRolRepositorio, RolRepositorio>();
        services.AddScoped<ICuentaContableRepositorio, CuentaContableRepositorio>();
        services.AddScoped<IAsientoRepositorio, AsientoRepositorio>();
        services.AddScoped<IPeriodoRepositorio, PeriodoRepositorio>();
        services.AddScoped<IMapeoRolProductoRepositorio, MapeoRolProductoRepositorio>();
        services.AddScoped<IMapeoRolCreditoRepositorio, MapeoRolCreditoRepositorio>();
        services.AddScoped<IMapeoRolAporteRepositorio, MapeoRolAporteRepositorio>();
        services.AddScoped<IMapeoActividadFinancieraRepositorio, MapeoActividadFinancieraRepositorio>();
        services.AddScoped<IConfiguracionRepositorio, ConfiguracionRepositorio>();
        services.AddScoped<IMonedaRepositorio, MonedaRepositorio>();
        services.AddScoped<IFondoRepositorio, FondoRepositorio>();
        services.AddScoped<IGrupoImpuestoRepositorio, GrupoImpuestoRepositorio>();
        services.AddScoped<ICanastaMoraRepositorio, CanastaMoraRepositorio>();
        services.AddScoped<IRangoMoraRepositorio, RangoMoraRepositorio>();
        services.AddScoped<ICalendarioRepositorio, CalendarioRepositorio>();
        services.AddScoped<IServicioExternoRepositorio, ServicioExternoRepositorio>();
        services.AddScoped<IProcesoProgramadoRepositorio, ProcesoProgramadoRepositorio>();
        services.AddScoped<IEjecucionProcesoRepositorio, EjecucionProcesoRepositorio>();
        services.AddScoped<IResumenAnualRepositorio, ResumenAnualRepositorio>();
        services.AddScoped<IMedioPagoRepositorio, MedioPagoRepositorio>();
        services.AddScoped<ICargoRepositorio, CargoRepositorio>();
        services.AddScoped<IFeriadoRepositorio, FeriadoRepositorio>();
        services.AddScoped<IPersonalRepositorio, PersonalRepositorio>();
        services.AddScoped<IProductoAhorroRepositorio, ProductoAhorroRepositorio>();
        services.AddScoped<IProductoCreditoRepositorio, ProductoCreditoRepositorio>();
        services.AddScoped<IProductoAporteRepositorio, ProductoAporteRepositorio>();
        services.AddScoped<ICajaRepositorio, CajaRepositorio>();
        services.AddScoped<ITurnoCajaRepositorio, TurnoCajaRepositorio>();
        services.AddScoped<SICAFIN.Application.Inicio.IFlujoCajaInicioConsulta, TurnoCajaRepositorio>();
        services.AddScoped<SICAFIN.Application.Inicio.ISupervisionCajaInicioConsulta, TurnoCajaRepositorio>();
        services.AddScoped<SICAFIN.Application.Inicio.IAgenciaInicioConsulta, AgenciaInicioConsulta>();
        services.AddScoped<ISecuenciaCuenta, SecuenciaCuenta>();
        services.AddScoped<ICuentaAhorroRepositorio, CuentaAhorroRepositorio>();
        services.AddScoped<ICuentaAporteRepositorio, CuentaAporteRepositorio>();
        services.AddScoped<SICAFIN.Application.Aportes.Consultas.ICuentasConExcedenteConsulta, CuentaAporteRepositorio>();
        services.AddScoped<ICreditoRepositorio, CreditoRepositorio>();
        services.AddScoped<ICargoClienteRepositorio, CargoClienteRepositorio>();
        services.AddScoped<ICargoCuentaAhorroRepositorio, CargoCuentaAhorroRepositorio>();
        services.AddSingleton<ICifradorClaves, CifradorClavesPbkdf2>();
        services.AddScoped<ISecuenciaNumeroCliente, SecuenciaNumeroCliente>();
        services.AddScoped<ISucursalRepositorio, SucursalRepositorio>();
        services.AddScoped<IAuditoriaRepositorio, Auditoria.AuditoriaRepositorio>();
        services.AddScoped<ICierreContableRepositorio, CierreContableRepositorio>();
        services.AddScoped<IMapeoMedioPagoCuentaRepositorio, MapeoMedioPagoCuentaRepositorio>();
        services.AddScoped<IMapeoProductoCanastaRepositorio, MapeoProductoCanastaRepositorio>();
        services.AddScoped<IEtiquetaMoraRepositorio, EtiquetaMoraRepositorio>();
        services.AddScoped<IPausaMoraRepositorio, PausaMoraRepositorio>();
        services.AddScoped<IProvisionCarteraRepositorio, ProvisionCarteraRepositorio>();
        services.AddScoped<IDevengoInteresRepositorio, DevengoInteresRepositorio>();
        services.AddScoped<ISolicitudReestructuraRepositorio, SolicitudReestructuraRepositorio>();
        services.AddScoped<INotificacionRepositorio, NotificacionRepositorio>();
        services.AddScoped<IHistorialOficialRepositorio, HistorialOficialRepositorio>();
        services.AddScoped<IVerificacionBuroRepositorio, VerificacionBuroRepositorio>();
        services.AddScoped<IServicioRespaldo, Respaldo.ServicioRespaldo>();
        services.AddSingleton<IServicioReportes, Reporting.ServicioReportes>();
        services.AddSingleton<IFechaOperativa, FechaOperativaSistema>();

        return services;
    }
}
