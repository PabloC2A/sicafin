using System.Data.Common;
using System.Security.Cryptography;
using System.Text.Json;
using SICAFIN.Aplicacion.Comun;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.OperacionTecnica;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Aplicacion.D16;

/// <summary>Comando idempotente para actualizar la versión del esquema y migrar la base (<c>SCRUM-140 / CU-D16.2</c>).</summary>
public sealed record ActualizarVersionYMigrarComando(
    Guid ComandoId,
    int VersionObjetivo);

/// <summary>Resultado libre de tipos de dominio de la migración operativa de la base.</summary>
public sealed record ResultadoMigracionBaseDto(
    int VersionAnterior,
    int VersionAplicada,
    bool MigracionEjecutada,
    bool CadenaBitacoraIntegra,
    string Huella);

/// <summary>
/// Caso de uso <c>CU-D16.2 Actualizar versión y migrar la base</c> (<c>SCRUM-140</c>):
/// exige rol <c>ADMINISTRADOR_SISTEMA</c> y permiso <c>d16.actualizar_version_y_migrar_la_base</c>,
/// valida ausencia de turnos de caja abiertos y otras sesiones activas (CA-3), verifica respaldo
/// vigente (CA-2), aplica la migración incremental fuera de transacción (CA-1), comprueba
/// integridad de <c>v_aud_cadena_rota</c> (CA-5) y registra idempotencia en
/// <c>aud_comando_procesado</c> (CA-4).
/// </summary>
public sealed class ServicioActualizarVersionYMigrarLaBase(
    IUnidadDeTrabajo unidadDeTrabajo,
    IOperacionTecnicaRepositorio repositorio,
    IRespaldoBase respaldoBase,
    IActualizadorBase actualizadorBase,
    ISesionUsuarioRepositorio sesiones,
    ISesion sesion,
    ITraductorErrores traductorErrores)
{
    public const string RolAdministradorSistema = "ADMINISTRADOR_SISTEMA";
    public const string PermisoActualizarVersion = "d16.actualizar_version_y_migrar_la_base";
    public const string OperacionActualizarVersion = "D16.ActualizarVersionYMigrarLaBase";

    private const string EntidadTabla = "aud_comando_procesado";
    private static readonly Guid SesionTecnicaSistemaId = Guid.Parse("01920000-0000-7000-8000-000000000001");

    /// <summary>Ejecuta la actualización operativa de versión y migración de la base.</summary>
    public async Task<RespuestaAplicacion<ResultadoMigracionBaseDto>> Actualizar(
        ActualizarVersionYMigrarComando comando,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(comando);

        if (!sesion.Autenticada ||
            sesion.EsSistema ||
            sesion.UsuarioId is not { } actorId ||
            actorId == Guid.Empty ||
            sesion.SesionId is not { } sesionId ||
            sesionId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<ResultadoMigracionBaseDto>(
                "E-SEG-SESION",
                "Se requiere una sesión de administrador activa para actualizar y migrar la base.");
        }

        if (comando.ComandoId == Guid.Empty)
        {
            return RespuestaAplicacion.Fallo<ResultadoMigracionBaseDto>(
                "E-COM-COMANDO-ID",
                "El identificador del comando es obligatorio.");
        }

        if (comando.VersionObjetivo <= 0)
        {
            return RespuestaAplicacion.Fallo<ResultadoMigracionBaseDto>(
                "E-OPE-MIGRACION-VERSION",
                "La versión objetivo de migración debe ser mayor que cero.");
        }

        var huella = Convert.ToHexStringLower(SHA256.HashData(
            JsonSerializer.SerializeToUtf8Bytes(new { comando.VersionObjetivo })));

        try
        {
            // Fase 1: autorización, idempotencia y bloqueo por turnos/sesiones activas en transacción corta.
            await using (var txPre = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false))
            {
                var rolesYPermisos = await sesiones.ObtenerRolesYPermisos(txPre, actorId, ct).ConfigureAwait(false);
                if (!rolesYPermisos.Roles.Contains(RolAdministradorSistema, StringComparer.Ordinal) ||
                    !rolesYPermisos.Permisos.Contains(PermisoActualizarVersion, StringComparer.Ordinal))
                {
                    return RespuestaAplicacion.Fallo<ResultadoMigracionBaseDto>(
                        "E-SEG-PERMISO",
                        "Se requieren el rol Administrador del sistema y el permiso d16.actualizar_version_y_migrar_la_base.");
                }

                var previo = await txPre.YaProcesado(
                    comando.ComandoId,
                    OperacionActualizarVersion,
                    EntidadTabla,
                    ct).ConfigureAwait(false);
                if (previo.EsFallo)
                {
                    return RespuestaAplicacion.Desde<ResultadoMigracionBaseDto>(previo.Error);
                }

                if (previo.Valor is { } existente)
                {
                    var guardado = existente.Como<ResultadoMigracionBaseDto>();
                    return string.Equals(guardado.Huella, huella, StringComparison.Ordinal)
                        ? RespuestaAplicacion.Exito(guardado)
                        : RespuestaAplicacion.Fallo<ResultadoMigracionBaseDto>(
                            "E-COM-IDEMPOTENCIA-CONFLICTO",
                            "El identificador del comando ya se utilizó para otra actualización de versión.");
                }

                var turnosAbiertos = await repositorio.ContarTurnosCajaAbiertos(txPre, ct).ConfigureAwait(false);
                if (turnosAbiertos > 0)
                {
                    return RespuestaAplicacion.Fallo<ResultadoMigracionBaseDto>(
                        "E-OPE-TURNOS-ABIERTOS",
                        "No se puede actualizar la base mientras existan turnos de caja abiertos.");
                }

                var otrasSesiones = await repositorio
                    .ContarOtrasSesionesActivas(txPre, sesionId, SesionTecnicaSistemaId, ct)
                    .ConfigureAwait(false);
                if (otrasSesiones > 0)
                {
                    return RespuestaAplicacion.Fallo<ResultadoMigracionBaseDto>(
                        "E-OPE-SESIONES-ACTIVAS",
                        "No se puede actualizar la base mientras existan otras sesiones de usuario activas.");
                }
            }

            // Fase 2 (CA-2): exigir respaldo cifrado vigente antes de migrar.
            if (!await respaldoBase.HayRespaldoVigente(ct).ConfigureAwait(false))
            {
                return RespuestaAplicacion.Fallo<ResultadoMigracionBaseDto>(
                    "E-OPE-SIN-RESPALDO",
                    "No existe un respaldo cifrado vigente; genere un respaldo antes de migrar la base (CU-D16.1).");
            }

            // Fase 3 (CA-1): aplicar migración incremental fuera de transacción (wal_checkpoint + foreign_keys=OFF + DDL).
            var versionAnterior = await actualizadorBase.ObtenerVersionActual(ct).ConfigureAwait(false);
            var migracion = await actualizadorBase.AplicarMigraciones(comando.VersionObjetivo, ct).ConfigureAwait(false);
            if (migracion.EsFallo)
            {
                return RespuestaAplicacion.Desde<ResultadoMigracionBaseDto>(migracion.Error);
            }

            var versionAplicada = await actualizadorBase.ObtenerVersionActual(ct).ConfigureAwait(false);

            // Fase 4 (CA-4 y CA-5): verificar cadena de bitácora íntegra y registrar comprobante idempotente.
            await using var txPost = await unidadDeTrabajo.Iniciar(ct).ConfigureAwait(false);
            var rupturas = await repositorio.ContarRupturasCadenaBitacora(txPost, ct).ConfigureAwait(false);
            if (rupturas > 0)
            {
                return RespuestaAplicacion.Fallo<ResultadoMigracionBaseDto>(
                    "E-AUD-CADENA-ROTA",
                    "La verificación posterior a la migración detectó rupturas en la cadena de la bitácora.");
            }

            var resultado = new ResultadoMigracionBaseDto(
                versionAnterior,
                versionAplicada,
                migracion.Valor,
                CadenaBitacoraIntegra: true,
                huella);

            var confirmado = await txPost.Confirmar(
                comando.ComandoId,
                OperacionActualizarVersion,
                EntidadTabla,
                $"v{versionAplicada}",
                resultado,
                ct).ConfigureAwait(false);

            return RespuestaAplicacion.Desde(confirmado);
        }
        catch (DbException ex)
        {
            return RespuestaAplicacion.Desde<ResultadoMigracionBaseDto>(traductorErrores.Traducir(ex));
        }
    }
}
