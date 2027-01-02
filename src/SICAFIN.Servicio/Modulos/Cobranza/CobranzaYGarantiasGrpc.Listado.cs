using System.Globalization;
using Grpc.Core;
using SICAFIN.Aplicacion.Puertos.Cobranza;
using SICAFIN.Contratos.Cobranza;
using SICAFIN.Contratos.Comun;

namespace SICAFIN.Servicio.Modulos.Cobranza;

public sealed partial class CobranzaYGarantiasGrpc
{
    public override async Task<ListarCreditosEnMoraRespuesta> ListarCreditosEnMora(
        ListarCreditosEnMoraSolicitud request, ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);
        var resultado = await _servicioListado.ListarAsync(
            new FiltroListadoMora(request.Busqueda, request.Pagina, request.TamanoPagina),
            context.CancellationToken).ConfigureAwait(false);
        if (resultado.EsFallo || resultado.Datos is not { } pagina)
        {
            return new ListarCreditosEnMoraRespuesta
            {
                Error = CrearError(resultado.Error?.Codigo ?? "E-CRE-COB-CONSULTA",
                    resultado.Error?.Mensaje ?? "No se pudo consultar la cartera en mora.", resultado.Error?.EsTecnico ?? true),
            };
        }

        var respuesta = new ListarCreditosEnMoraRespuesta
        {
            Exito = true,
            FechaCorte = pagina.FechaCorte.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            DiasMoraJudicialVigente = pagina.DiasMoraJudicialVigente,
            Pagina = pagina.Pagina,
            TotalRegistros = pagina.TotalRegistros,
            TotalEtapaJudicial = pagina.TotalEtapaJudicial,
            MaximoDiasMora = pagina.MaximoDiasMora,
        };
        foreach (var fila in pagina.Creditos)
        {
            respuesta.Creditos.Add(new CreditoEnMoraContrato
            {
                CreditoId = fila.CreditoId.ToString("D"),
                NumeroOperacion = fila.NumeroOperacion,
                SocioId = fila.SocioId.ToString("D"),
                NumeroSocio = fila.NumeroSocio,
                NombreSocio = fila.NombreSocio,
                SaldoCapital = new Dinero { Centavos = fila.SaldoCapitalCentavos },
                CapitalVencido = new Dinero { Centavos = fila.CapitalVencidoCentavos },
                DiasMora = fila.DiasMora,
                CuotasVencidas = fila.CuotasVencidas,
                EstadoCartera = fila.EstadoCartera,
                EtapaSugerida = fila.EtapaSugerida,
                ElegibleEtapaJudicial = fila.ElegibleEtapaJudicial,
                FechaVencimientoMasAntigua = fila.FechaVencimientoMasAntigua.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            });
        }

        return respuesta;
    }
}
