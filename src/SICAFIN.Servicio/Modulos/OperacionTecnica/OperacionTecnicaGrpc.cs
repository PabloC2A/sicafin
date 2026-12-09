using Grpc.Core;
using SICAFIN.Aplicacion.OperacionTecnica;
using SICAFIN.Contratos.Comun;
using SICAFIN.Contratos.OperacionTecnica;

namespace SICAFIN.Servicio.Modulos.OperacionTecnica;

/// <summary>
/// Adaptador gRPC del módulo D16 Operación técnica (<c>SCRUM-140 / CU-D16.2</c>).
/// </summary>
public sealed class OperacionTecnicaGrpc(
    ServicioActualizarVersionYMigrarLaBase actualizarVersion)
    : ServicioOperacionTecnica.ServicioOperacionTecnicaBase
{
    /// <inheritdoc />
    public override async Task<ActualizarVersionYMigrarBaseRespuesta> ActualizarVersionYMigrarBase(
        ActualizarVersionYMigrarBaseSolicitud request,
        ServerCallContext context)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(context);

        if (request.ComandoId is null || !Guid.TryParse(request.ComandoId.Valor, out var comandoId) || comandoId == Guid.Empty)
        {
            return new ActualizarVersionYMigrarBaseRespuesta
            {
                Exito = false,
                Error = new Error
                {
                    Codigo = "E-COM-COMANDO-ID",
                    Mensaje = "El identificador del comando no tiene el formato UUID requerido.",
                    Tipo = TipoError.Funcional,
                },
            };
        }

        var respuesta = await actualizarVersion.Actualizar(
            new ActualizarVersionYMigrarComando(comandoId, request.VersionObjetivo),
            context.CancellationToken).ConfigureAwait(false);

        if (respuesta.EsFallo)
        {
            return new ActualizarVersionYMigrarBaseRespuesta
            {
                Exito = false,
                Error = new Error
                {
                    Codigo = respuesta.Error.Codigo,
                    Mensaje = respuesta.Error.Mensaje,
                    Tipo = respuesta.Error.EsTecnico ? TipoError.Tecnico : TipoError.Funcional,
                },
            };
        }

        var datos = respuesta.Datos!;
        return new ActualizarVersionYMigrarBaseRespuesta
        {
            Exito = true,
            VersionAnterior = datos.VersionAnterior,
            VersionAplicada = datos.VersionAplicada,
            MigracionEjecutada = datos.MigracionEjecutada,
            CadenaBitacoraIntegra = datos.CadenaBitacoraIntegra,
        };
    }
}
