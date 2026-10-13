using Microsoft.EntityFrameworkCore;
using SICAFIN.Domain.Creditos;
namespace SICAFIN.Infrastructure.Persistence;

internal sealed class ProvisionCarteraRepositorio(SicafinDbContext context) : RepositorioBase<ProvisionCartera>(context), IProvisionCarteraRepositorio
{

}
