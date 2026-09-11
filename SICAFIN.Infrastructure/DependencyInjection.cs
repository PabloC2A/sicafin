using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Application.Common;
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
using SICAFIN.Infrastructure.Accounting;
using SICAFIN.Infrastructure.Persistence;
using SICAFIN.Infrastructure.Security;

namespace SICAFIN.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AgregarInfraestructura(
        this IServiceCollection services,
        string? connectionString = null)
    {
        connectionString ??= RutaBaseDatos.Predeterminada();

        services.AddDbContext<SicafinDbContext>(options =>
            options.UseSqlite(connectionString));

        services.AddLogging();
        services.AddMediatR(cfg =>
            cfg.RegisterServicesFromAssemblyContaining<IUnitOfWork>());

        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.AddScoped<IClienteRepositorio, ClienteRepositorio>();
        services.AddScoped<IUsuarioRepositorio, UsuarioRepositorio>();
        services.AddScoped<IRolRepositorio, RolRepositorio>();
        services.AddScoped<ICuentaContableRepositorio, CuentaContableRepositorio>();
        services.AddScoped<IAsientoRepositorio, AsientoRepositorio>();
        services.AddScoped<IPeriodoRepositorio, PeriodoRepositorio>();
        services.AddScoped<IMapeoContableRepositorio, MapeoContableRepositorio>();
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
        services.AddScoped<ISecuenciaCuenta, SecuenciaCuenta>();
        services.AddScoped<ICuentaAhorroRepositorio, CuentaAhorroRepositorio>();
        services.AddScoped<ICuentaAporteRepositorio, CuentaAporteRepositorio>();
        services.AddScoped<ICreditoRepositorio, CreditoRepositorio>();
        services.AddScoped<SICAFIN.Domain.Clientes.ICargoClienteRepositorio, CargoClienteRepositorio>();
        services.AddSingleton<ICifradorClaves, CifradorClavesPbkdf2>();
        services.AddScoped<ISecuenciaNumeroCliente, SecuenciaNumeroCliente>();
        services.AddScoped<ISucursalRepositorio, SucursalRepositorio>();
        services.AddScoped<IAuditoriaRepositorio, Auditoria.AuditoriaRepositorio>();
        services.AddScoped<ICierreContableRepositorio, Accounting.CierreContableRepositorio>();
        services.AddScoped<IMapeoMedioPagoCuentaRepositorio, Accounting.MapeoMedioPagoCuentaRepositorio>();
        services.AddScoped<IMapeoProductoCanastaRepositorio, Persistence.MapeoProductoCanastaRepositorio>();
        services.AddScoped<IEtiquetaMoraRepositorio, Persistence.MoraCreditoRepositorios>();
        services.AddScoped<IPausaMoraRepositorio, Persistence.MoraCreditoRepositorios>();
        services.AddScoped<IProvisionCarteraRepositorio, Persistence.MoraCreditoRepositorios>();
        services.AddScoped<ISolicitudReestructuraRepositorio, Persistence.SolicitudReestructuraRepositorio>();
        services.AddScoped<INotificacionRepositorio, Persistence.NotificacionRepositorio>();
        services.AddScoped<IHistorialOficialRepositorio, Persistence.CarteraRepositorios>();
        services.AddScoped<IVerificacionBuroRepositorio, Persistence.CarteraRepositorios>();
        services.AddScoped<Respaldo.ServicioRespaldo>();
        services.AddSingleton<IFechaOperativa, FechaOperativaSistema>();

        return services;
    }
}
