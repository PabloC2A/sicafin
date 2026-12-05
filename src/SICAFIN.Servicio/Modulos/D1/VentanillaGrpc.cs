using System.Globalization;
using Grpc.Core;
using Microsoft.AspNetCore.RateLimiting;
using SICAFIN.Aplicacion.D1;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.D1;
using SICAFIN.Servicio.Host;

namespace SICAFIN.Servicio.Modulos.D1;

/// <summary>Adaptador gRPC de la apertura de turno de ventanilla (SCRUM-45).</summary>
public sealed class VentanillaGrpc(ServicioAbrirTurno servicio) : ServicioVentanilla.ServicioVentanillaBase
{
    /// <inheritdoc />
    [EnableRateLimiting(ServidorGrpc.PoliticaTasaCriticos)]
    public override async Task<AbrirTurnoRespuesta> AbrirTurno(
        AbrirTurnoSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (!Guid.TryParseExact(request.ComandoId?.Valor, "D", out var comandoId) || comandoId == Guid.Empty)
        {
            return Rechazar("E-COM-COMANDO-ID", "El identificador del comando no tiene formato UUID válido.");
        }

        if (!Guid.TryParseExact(request.CajaId, "D", out var cajaId) || cajaId == Guid.Empty)
        {
            return Rechazar("E-TES-TURNO-CAJA-NO-ENCONTRADA", "El identificador de la caja no tiene formato UUID válido.");
        }

        if (request.SaldoInicial is not { } saldoInicial)
        {
            return Rechazar("E-TES-TURNO-SALDO-INVALIDO", "Declare el saldo inicial de la caja, incluso si es cero.");
        }

        var resultado = await servicio.AbrirTurno(
            new AbrirTurnoComando(comandoId, cajaId, saldoInicial.Centavos), context.CancellationToken).ConfigureAwait(false);

        if (resultado.EsFallo)
        {
            return Rechazar(resultado.Error.Codigo, resultado.Error.Mensaje,
                resultado.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional);
        }

        var turno = resultado.Datos!;
        return new AbrirTurnoRespuesta
        {
            Exito = true,
            TurnoId = turno.TurnoId.ToString("D"),
            CajaId = turno.CajaId.ToString("D"),
            CajeroId = turno.CajeroId.ToString("D"),
            Fecha = turno.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            SaldoInicial = new Dinero { Centavos = turno.SaldoInicialCentavos },
            SaldoSistema = new Dinero { Centavos = turno.SaldoSistemaCentavos },
            Estado = turno.Estado,
        };
    }

    private static AbrirTurnoRespuesta Rechazar(string codigo, string mensaje, TipoError tipo = TipoError.Funcional) =>
        new() { Error = new Error { Codigo = codigo, Mensaje = mensaje, Tipo = tipo } };
}
