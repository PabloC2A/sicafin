using SICAFIN.Domain.Ahorros;
using SICAFIN.Domain.Aportes;
using SICAFIN.Domain.Common;
using SICAFIN.Domain.Creditos;

namespace SICAFIN.Application.Clientes;

/// <summary>
/// Lo que impide dar de baja a un socio (<c>closeClient</c> de Fineract): créditos abiertos, por aprobar o por
/// desembolsar, créditos con saldo a favor sin devolver (<c>isOverpaid</c>) y cuentas de ahorro vigentes.
/// </summary>
/// <remarks>
/// Fineract nombra tres estados de ahorro (activa, pendiente de aprobación y aprobada); SICAFIN solo tiene cuenta
/// activa o cerrada hasta que la fase 5 agregue el flujo de aprobación, y entonces los otros dos se suman aquí. Los
/// aportes cuentan igual que un ahorro: el plan los modela como cuenta de ahorros con términos y su saldo es del socio.
/// </remarks>
internal static class ProductosAbiertosDelSocio
{
    private const int MaximoNumerosEnElMensaje = 5;

    /// <param name="accion">El verbo del rechazo: «cerrar» o «retirar».</param>
    public static async Task<DomainError?> VerificarAsync(
        Guid clienteId,
        string accion,
        ICuentaAhorroRepositorio ahorros,
        ICreditoRepositorio creditos,
        ICuentaAporteRepositorio aportes,
        CancellationToken ct)
    {
        var impedimentos = new List<string>();

        var delSocio = await creditos.ListarPorClienteAsync(clienteId, ct);
        Agregar(impedimentos, "créditos abiertos, por aprobar o por desembolsar",
            delSocio.Where(c => c.Estado is EstadoCredito.Solicitado or EstadoCredito.Aprobado or EstadoCredito.Activo)
                .Select(c => c.NumeroCredito));
        Agregar(impedimentos, "créditos con saldo a favor del socio sin devolver",
            delSocio.Where(c => c.SaldoAFavor > 0).Select(c => c.NumeroCredito));

        Agregar(impedimentos, "cuentas de ahorro abiertas",
            (await ahorros.ListarPorClienteAsync(clienteId, ct)).Where(c => c.EstaActiva).Select(c => c.NumeroCuenta));
        Agregar(impedimentos, "cuentas de aportes abiertas",
            (await aportes.ListarPorClienteAsync(clienteId, ct)).Where(c => c.EstaActiva).Select(c => c.NumeroCuenta));

        return impedimentos.Count == 0
            ? null
            : DomainError.BusinessRule($"No se puede {accion} al socio: tiene {string.Join("; ", impedimentos)}.");
    }

    private static void Agregar(List<string> impedimentos, string que, IEnumerable<string> numeros)
    {
        var lista = numeros.ToList();
        if (lista.Count == 0)
            return;

        var mostrados = string.Join(", ", lista.Take(MaximoNumerosEnElMensaje));
        var resto = lista.Count > MaximoNumerosEnElMensaje ? $" y {lista.Count - MaximoNumerosEnElMensaje} más" : string.Empty;
        impedimentos.Add($"{que} ({mostrados}{resto})");
    }
}
