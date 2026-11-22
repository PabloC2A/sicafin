using System.Security.Cryptography;
using System.Text.Json;
using MediatR;
using Microsoft.EntityFrameworkCore;
using SICAFIN.Application.Caja.Dtos;
using SICAFIN.Application.Caja.Remota;
using SICAFIN.Application.Common;
using SICAFIN.Domain.Common;
using SICAFIN.Infrastructure.Persistence;

namespace SICAFIN.Api;

internal sealed class RecibosPuesto(SicafinDbContext db, ISender sender, SesionHttpCaja sesion)
{
    private sealed record Registro(string Operacion, string Huella, string Recibo);

    public async Task<IResult> EjecutarAsync<T>(HttpContext contexto, string operacion, T solicitud,
        Func<CancellationToken, Task<Resultado<IComando<Guid>>>> preparar)
    {
        var ct = contexto.RequestAborted;
        if (!Guid.TryParseExact(contexto.Request.Headers["Idempotency-Key"].ToString(), "D", out var clave) || clave == Guid.Empty)
            return RutasCaja.Error<TurnoCajaDto>(StatusCodes.Status400BadRequest, "IDEMPOTENCY_KEY",
                "La operación requiere una clave de solicitud válida.");

        var usuario = sesion.UsuarioId;
        var huella = Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(solicitud, JsonSerializerOptions.Web)));
        // SQLCipher permite un solo escritor. El comando y el recibo se confirman juntos.
        await using var transaccion = await db.Database.BeginTransactionAsync(ct);
        if (!await sesion.SigueVigenteAsync(sesion.Version, ct))
            return RutasCaja.SinSesion();

        var registrado = await db.Database.SqlQuery<Registro>($"""
            SELECT Operacion, Huella, Recibo FROM RecibosCajaRemota WHERE UsuarioId = {usuario} AND Clave = {clave}
            """).SingleOrDefaultAsync(ct);
        if (registrado is not null)
        {
            if (registrado.Operacion != operacion || registrado.Huella != huella)
                return RutasCaja.Error<TurnoCajaDto>(StatusCodes.Status409Conflict, "IDEMPOTENCY_CONFLICT",
                    "La clave de solicitud ya se usó con otros datos.");

            var anterior = JsonSerializer.Deserialize<TurnoCajaDto>(registrado.Recibo, JsonSerializerOptions.Web);
            return RutasCaja.Ok(anterior ?? throw new InvalidOperationException("Recibo de caja inválido."));
        }

        var comando = await preparar(ct);
        if (!comando.EsExitoso) return RutasCaja.Error<TurnoCajaDto>(comando.Errores[0]);
        var resultado = await sender.Send(comando.Valor, ct);
        if (!resultado.EsExitoso) return RutasCaja.Error<TurnoCajaDto>(resultado.Errores[0]);

        var turno = await RutasCaja.LeerTurnoAsync(db, sesion.Codigo, resultado.Valor, ct)
            ?? throw new InvalidOperationException("El turno guardado no pertenece a la sesión.");
        var recibo = JsonSerializer.Serialize(turno, JsonSerializerOptions.Web);
        await db.Database.ExecuteSqlInterpolatedAsync($"""
            INSERT INTO RecibosCajaRemota (UsuarioId, Clave, Operacion, Huella, Recibo)
            VALUES ({usuario}, {clave}, {operacion}, {huella}, {recibo})
            """, ct);

        ct.ThrowIfCancellationRequested();
        var autorizacion = sesion.CapturarEscritura(sesion.Version);
        if (autorizacion is null || !autorizacion.Confirmar(transaccion.Commit))
            return RutasCaja.SinSesion();

        return RutasCaja.Ok(turno);
    }
}
