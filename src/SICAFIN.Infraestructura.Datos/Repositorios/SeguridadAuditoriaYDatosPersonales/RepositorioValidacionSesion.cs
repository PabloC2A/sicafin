using Dapper;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.Puertos.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Dominio.SeguridadAuditoriaYDatosPersonales;
using SICAFIN.Infraestructura.Datos.Conexion;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.SeguridadAuditoriaYDatosPersonales;

/// <summary>
/// Repositorio SQL directo con Dapper para validar tokens de sesión humana y cerrar sesiones
/// vencidas sobre conexiones nuevas sin pool (<c>Pooling=False</c>, <c>BEGIN IMMEDIATE</c>;
/// <c>ADR-032</c>, <c>ADR-035</c>, <c>ADR-039</c>).
/// </summary>
public sealed class RepositorioValidacionSesion : IRepositorioValidacionSesion
{
    internal const string SqlObtenerSesionActivaPorHuella = """
        SELECT s.sesion_usuario_id AS SesionId,
               s.usuario_id AS UsuarioId,
               u.nombre_usuario AS NombreUsuario,
               s.huella_token AS HuellaToken
        FROM aud_sesion_usuario s
        JOIN aud_usuario u ON u.usuario_id = s.usuario_id
        WHERE s.huella_token = @huella
          AND s.resultado = 'EXITO'
          AND s.fin IS NULL
          AND u.estado = 'ACTIVO'
          AND u.fecha_baja IS NULL
          AND s.usuario_id <> @usuarioSistema
          AND s.sesion_usuario_id <> @sesionSistema
        LIMIT 1;
        """;

    internal const string SqlCerrarSesionPorVencimiento = """
        UPDATE aud_sesion_usuario
        SET fin = @finUtc
        WHERE sesion_usuario_id = @sesionId
          AND fin IS NULL;
        """;

    private readonly FabricaConexiones _fabrica;

    /// <summary>Inicializa el repositorio garantizando el registro de los manejadores de tipo SQLite.</summary>
    public RepositorioValidacionSesion(FabricaConexiones fabrica)
    {
        ArgumentNullException.ThrowIfNull(fabrica);

        ManejadoresDeTipo.Registrar();
        _fabrica = fabrica;
    }

    /// <inheritdoc />
    public async Task<SesionActivaParaValidacion?> ObtenerSesionActivaPorHuella(
        string huellaToken,
        CancellationToken ct = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(huellaToken);

        await using var conexion = _fabrica.Abrir();
        var fila = await conexion.QueryFirstOrDefaultAsync<FilaSesion>(
            new CommandDefinition(
                SqlObtenerSesionActivaPorHuella,
                new
                {
                    huella = huellaToken,
                    usuarioSistema = Usuario.UsuarioSistemaId,
                    sesionSistema = SesionUsuario.SesionTecnicaSistemaId,
                },
                cancellationToken: ct)).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var roles = (await conexion.QueryAsync<string>(
            new CommandDefinition(
                SesionUsuarioRepositorio.SqlRolesVigentes,
                new { usuarioId = fila.UsuarioId },
                cancellationToken: ct)).ConfigureAwait(false))
            .AsList();

        return new SesionActivaParaValidacion(
            fila.SesionId,
            fila.UsuarioId,
            fila.NombreUsuario,
            fila.HuellaToken,
            roles);
    }

    /// <inheritdoc />
    public async Task<ResultadoCierreSesion> CerrarSesionPorVencimiento(
        Guid sesionId,
        DateTimeOffset finUtc,
        CancellationToken ct = default)
    {
        try
        {
            await using var conexion = _fabrica.Abrir();
            await using var tx = conexion.BeginTransaction(deferred: false);

            await conexion.ExecuteAsync(
                new CommandDefinition(
                    SqlCerrarSesionPorVencimiento,
                    new { sesionId, finUtc = finUtc.ToUniversalTime() },
                    tx,
                    cancellationToken: ct)).ConfigureAwait(false);

            await tx.CommitAsync(ct).ConfigureAwait(false);
            return new ResultadoCierreSesion(Exito: true);
        }
        catch (SqliteException ex)
        {
            return new ResultadoCierreSesion(Exito: false, CodigoMotor: ex.SqliteErrorCode);
        }
    }

    private sealed record FilaSesion(
        Guid SesionId,
        Guid UsuarioId,
        string NombreUsuario,
        string? HuellaToken);
}
