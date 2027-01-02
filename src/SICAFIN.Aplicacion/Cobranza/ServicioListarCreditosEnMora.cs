using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.ControlAcceso;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Cobranza;
using SICAFIN.Dominio.Cobranza;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Institucion;

namespace SICAFIN.Aplicacion.Cobranza;

public sealed record ListadoMoraDto(
    DateOnly FechaCorte, int DiasMoraJudicialVigente, int Pagina, long TotalRegistros,
    long TotalEtapaJudicial, int MaximoDiasMora, IReadOnlyList<CreditoEnMoraDto> Creditos);

public sealed class ServicioListarCreditosEnMora(
    EjecutorConsultaAutorizada ejecutor,
    IListarCreditosEnMoraRepositorio repositorio,
    IParametrosVigentes parametros,
    EvaluadorCapacidadInstitucional evaluador)
{
    private static readonly PoliticaAutorizacion s_lectura = PoliticaAutorizacion.AlgunoDe(
        "No tiene permiso para consultar la cartera en mora.", ["AUDITOR"],
        [ServicioGestionarCobranza.PermisoGestionarCobranza]);

    public Task<RespuestaAplicacion<ListadoMoraDto>> ListarAsync(FiltroListadoMora filtro, CancellationToken ct)
    {
        ArgumentNullException.ThrowIfNull(filtro);
        return ejecutor.EjecutarParaServicioAsync<ListadoMoraDto>(s_lectura, async (_, token) =>
        {
            var consulta = filtro with
            {
                Busqueda = filtro.Busqueda.Trim(),
                Pagina = Math.Max(1, filtro.Pagina),
                TamanoPagina = filtro.TamanoPagina == 0 ? 8 : filtro.TamanoPagina,
            };
            if (consulta.Busqueda.Length > 200 || filtro.Pagina is < 0 or > 100_000 || consulta.TamanoPagina is < 1 or > 8)
            {
                return Error.Funcional("E-CRE-MORA-FILTRO", "Revise la búsqueda y la página solicitada.");
            }

            var capacidad = await evaluador.ExigirConsultaPermitida(CodigosCapacidad.Cobranza, token).ConfigureAwait(false);
            if (capacidad.EsFallo)
            {
                return capacidad.Error;
            }

            var fecha = await repositorio.ObtenerFechaOperativaAsync(token).ConfigureAwait(false);
            if (fecha is not { } fechaCorte)
            {
                return Error.Funcional(CodigosError.Reg013, "No existe una fecha operativa abierta para consultar la cartera en mora.");
            }

            var umbral = await parametros.DiasMoraJudicial(fechaCorte, token).ConfigureAwait(false);
            if (umbral.EsFallo)
            {
                return umbral.Error;
            }
            if (umbral.Valor is not > 0)
            {
                return Error.Funcional("E-REG-PARAMETRO-MORA-JUDICIAL", "No existe un parámetro vigente para la etapa judicial.");
            }

            var dias = umbral.Valor.Value;
            var pagina = await repositorio.ListarAsync(consulta, fechaCorte, dias, token).ConfigureAwait(false);
            var paginaEfectiva = pagina.TotalRegistros == 0
                ? 1
                : Math.Min(consulta.Pagina, (int)Math.Max(1L, Math.Min(int.MaxValue, ((pagina.TotalRegistros - 1) / consulta.TamanoPagina) + 1)));
            return new ListadoMoraDto(fechaCorte, dias, paginaEfectiva, pagina.TotalRegistros,
                pagina.TotalEtapaJudicial, pagina.MaximoDiasMora,
                [.. pagina.Filas.Select(c => new CreditoEnMoraDto(
                    c.CreditoId, c.NumeroOperacion, c.SocioId, c.NumeroSocio, c.NombreSocio,
                    c.SaldoCapitalCentavos, c.CapitalVencidoCentavos, c.DiasMora, c.CuotasVencidas,
                    c.EstadoCartera, GestionCobranza.DeterminarEtapaSugerida(c.DiasMora, dias) switch
                    {
                        EtapaCobranza.Preventiva => "PREVENTIVA",
                        EtapaCobranza.Judicial => "JUDICIAL",
                        _ => "EXTRAJUDICIAL",
                    }, c.DiasMora >= dias, c.FechaVencimientoMasAntigua))]);
        }, ct);
    }
}
