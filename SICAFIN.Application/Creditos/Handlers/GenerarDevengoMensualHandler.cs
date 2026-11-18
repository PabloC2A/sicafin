using SICAFIN.Application.Common;
using SICAFIN.Application.Creditos.Comandos;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;
using SICAFIN.Domain.Productos;

namespace SICAFIN.Application.Creditos.Handlers;

internal sealed class GenerarDevengoMensualHandler(
    ICreditoRepositorio creditos,
    IProductoCreditoRepositorio productos,
    IDevengoInteresRepositorio devengos,
    IUnitOfWork unitOfWork)
    : IManejadorComando<GenerarDevengoMensual, int>
{
    public async Task<Resultado<int>> Handle(GenerarDevengoMensual comando, CancellationToken ct)
    {
        var generados = 0;
        var activos = await creditos.ListarActivosAsync(ct);

        foreach (var credito in activos)
        {
            if (await devengos.ObtenerAsync(credito.Id, comando.Anio, comando.Mes, ct) is not null)
                continue;

            var producto = await productos.ObtenerPorIdAsync(credito.ProductoCreditoId, ct);
            if (producto is null || !producto.DevengaInteres)
                continue;

            var monto = credito.CalcularDevengoMes(comando.Anio, comando.Mes);
            if (monto <= 0)
                continue;

            try
            {
                var devengo = DevengoInteresMensual.Crear(credito.Id, comando.Anio, comando.Mes, monto);
                devengo.EstablecerCreadoPor(comando.UsuarioId.Trim());
                await devengos.AgregarAsync(devengo, ct);
                generados++;
            }
            catch (DomainException ex)
            {
                unitOfWork.DescartarCambios();
                return DomainError.BusinessRule(ex.Message);
            }
        }

        await unitOfWork.GuardarCambiosAsync(ct);
        return generados;
    }
}
