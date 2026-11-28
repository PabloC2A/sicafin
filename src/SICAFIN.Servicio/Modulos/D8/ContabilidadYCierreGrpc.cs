using System.Globalization;
using Grpc.Core;
using SICAFIN.Aplicacion.D8;
using SICAFIN.Contratos.D8;
using ErrorContrato = SICAFIN.Contratos.Comun.Error;
using TipoErrorContrato = SICAFIN.Contratos.Comun.TipoError;

namespace SICAFIN.Servicio.Modulos.D8;

/// <summary>Expone los comandos contables; todo el acceso a datos pasa por el caso de uso.</summary>
public sealed class ContabilidadYCierreGrpc(ServicioMantenerPlanDeCuentasYMatrizContable servicio)
    : ServicioContabilidadYCierre.ServicioContabilidadYCierreBase
{
    public override async Task<ContabilidadRespuesta> Mantener(MantenerContabilidadSolicitud request, ServerCallContext context)
    {
        if (!Identificador(request.ComandoId?.Valor, out var comandoId))
        {
            return PeticionInvalida();
        }

        switch (request.ElementoCase)
        {
            case MantenerContabilidadSolicitud.ElementoOneofCase.Cuenta:
                var cuenta = request.Cuenta;
                if (Fecha(cuenta.VigenteDesde, out var desdeCuenta) && IdentificadorOpcional(request.ResolucionId, out var resolucion))
                {
                    return Convertir(await servicio.MantenerParaServicio(comandoId, resolucion,
                        new CuentaPlan(cuenta.Codigo, cuenta.Nombre, cuenta.Nivel, cuenta.CodigoPadre, cuenta.Naturaleza,
                            cuenta.Movimiento, cuenta.ReportableSeps, cuenta.UsadaPorCaja, desdeCuenta),
                        context.CancellationToken).ConfigureAwait(false));
                }

                break;
            case MantenerContabilidadSolicitud.ElementoOneofCase.Matriz:
                var matriz = request.Matriz;
                if (Fecha(matriz.VigenteDesde, out var desdeMatriz) &&
                    Identificador(matriz.TipoId, out var tipo) &&
                    Identificador(matriz.CuentaDebeId, out var debeMatriz) &&
                    Identificador(matriz.CuentaHaberId, out var haberMatriz) &&
                    IdentificadorOpcional(matriz.ProductoId, out var producto) &&
                    IdentificadorOpcional(matriz.SegmentoId, out var segmento))
                {
                    return Convertir(await servicio.MantenerParaServicio(comandoId,
                        new DatosReglaContable(tipo, Opcional(matriz.Componente), producto, segmento,
                            Opcional(matriz.EstadoCartera), debeMatriz, haberMatriz, desdeMatriz),
                        context.CancellationToken).ConfigureAwait(false));
                }

                break;
            case MantenerContabilidadSolicitud.ElementoOneofCase.Concepto:
                var concepto = request.Concepto;
                if (Fecha(concepto.VigenteDesde, out var desdeConcepto) &&
                    Identificador(concepto.CuentaDebeId, out var debeConcepto) &&
                    Identificador(concepto.CuentaHaberId, out var haberConcepto) &&
                    IdentificadorOpcional(concepto.ArticuloId, out var articulo))
                {
                    return Convertir(await servicio.MantenerParaServicio(comandoId,
                        new DatosConceptoContable(concepto.Codigo, concepto.Nombre, concepto.Tipo, concepto.Calculo,
                            concepto.HasPorcentajeMillonesimas ? concepto.PorcentajeMillonesimas : null,
                            debeConcepto, haberConcepto, articulo, desdeConcepto),
                        context.CancellationToken).ConfigureAwait(false));
                }

                break;
        }

        return PeticionInvalida();
    }

    public override async Task<ContabilidadRespuesta> CargarPlanCuentas(CargarPlanCuentasSolicitud request, ServerCallContext context)
    {
        if (!Identificador(request.ComandoId?.Valor, out var comandoId) ||
            !IdentificadorOpcional(request.ResolucionId, out var resolucionId))
        {
            return PeticionInvalida();
        }

        return Convertir(await servicio.CargarPlanCuentasParaServicio(comandoId, resolucionId, request.CsvUtf8.Memory,
            context.CancellationToken).ConfigureAwait(false));
    }

    private static bool Identificador(string? texto, out Guid id) => Guid.TryParseExact(texto, "D", out id) && id != Guid.Empty;

    private static bool IdentificadorOpcional(string texto, out Guid? id)
    {
        id = null;
        if (texto.Length == 0)
        {
            return true;
        }

        if (!Identificador(texto, out var valor))
        {
            return false;
        }

        id = valor;
        return true;
    }

    private static bool Fecha(string valor, out DateOnly fecha) =>
        DateOnly.TryParseExact(valor, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out fecha);

    private static string? Opcional(string valor) => valor.Length == 0 ? null : valor;

    private static ContabilidadRespuesta PeticionInvalida() =>
        new()
        {
            Error = new ErrorContrato
            {
                Codigo = "E-CON-SOLICITUD",
                Mensaje = "Revise los identificadores y las fechas del comando contable.",
                Tipo = TipoErrorContrato.Funcional,
            }
        };

    private static ContabilidadRespuesta Convertir(RespuestaContableServicio resultado)
    {
        if (resultado.Rechazo is { } rechazo)
        {
            return new() { Error = Convertir(rechazo) };
        }

        var respuesta = new ContabilidadRespuesta();
        respuesta.RegistrosId.AddRange(resultado.RegistrosId.Select(id => id.ToString("D")));
        respuesta.ErroresFila.AddRange(resultado.Errores.Select(fila =>
            new ObservacionFilaPlan { Fila = fila.Fila, Error = Convertir(fila.Rechazo) }));
        if (resultado.Aprobacion is { } aprobacion)
        {
            respuesta.ResolucionId = aprobacion.ResolucionId.ToString("D");
            respuesta.ActaId = aprobacion.ActaId.ToString("D");
            respuesta.FechaAprobacion = aprobacion.Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        return respuesta;
    }

    private static ErrorContrato Convertir(RechazoContable error) => new()
    {
        Codigo = error.Codigo,
        Mensaje = error.Mensaje,
        Tipo = error.EsTecnico ? TipoErrorContrato.Tecnico : TipoErrorContrato.Funcional,
    };
}
