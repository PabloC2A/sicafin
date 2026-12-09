using Dapper;
using Microsoft.Data.Sqlite;
using SICAFIN.Aplicacion.Contabilidad;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;

/// <summary>Persistencia de la cuenta contable dentro de la transacción de aplicación.</summary>
public sealed class CuentaContableRepositorio(ITraductorErrores traductor) : ICuentaContableRepositorio
{
    public async Task<IReadOnlyList<CuentaPlanPersistida>> ListarVigentes(ITransaccionUnidadDeTrabajo tx, CancellationToken ct)
    {
        const string sql = """
            SELECT c.cuenta_contable_id AS CuentaId, c.padre_id AS PadreId,
                   c.codigo AS Codigo, c.nombre AS Nombre, c.nivel AS Nivel, coalesce(p.codigo, '') AS CodigoPadre,
                   c.naturaleza AS Naturaleza, c.movimiento AS Movimiento, c.reportable_seps AS ReportableSeps,
                   c.usada_por_caja AS UsadaPorCaja, c.vigente_desde AS VigenteDesde,
                   EXISTS (SELECT 1 FROM con_plan_cuenta h WHERE h.padre_id = c.cuenta_contable_id) AS TieneSubcuentas
            FROM con_plan_cuenta c
            LEFT JOIN con_plan_cuenta p ON p.cuenta_contable_id = c.padre_id
            WHERE c.vigente_hasta IS NULL;
            """;
        var filas = await tx.Conexion.QueryAsync<FilaCuenta>(new CommandDefinition(sql,
            transaction: tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        return [.. filas.Select(f => new CuentaPlanPersistida(f.CuentaId, f.PadreId,
            new(f.Codigo, f.Nombre, f.Nivel, f.CodigoPadre, f.Naturaleza, f.Movimiento, f.ReportableSeps, f.UsadaPorCaja, f.VigenteDesde),
            f.TieneSubcuentas))];
    }

    public async Task<AprobacionPlanCuentas?> BuscarAprobacion(ITransaccionUnidadDeTrabajo tx, Guid resolucionId, string marca, CancellationToken ct)
    {
        const string sql = """
            SELECT r.resolucion_id AS ResolucionId, a.archivo_id AS ActaId, substr(s.inicio, 1, 10) AS Fecha
            FROM gob_resolucion_organo r
            JOIN gob_sesion s ON s.sesion_id = r.sesion_id
            JOIN gob_organo o ON o.organo_id = s.organo_id
            JOIN cmp_archivo_digital a ON a.archivo_id = r.archivo_id
            WHERE r.resolucion_id = @resolucionId AND o.tipo = 'DIRECTIVO' AND s.quorum = 1
              AND a.tipo_documental = 'ACTA' AND r.materia = 'OTRA'
              AND instr(char(10) || replace(r.texto, char(13), '') || char(10), char(10) || @marca || char(10)) > 0;
            """;
        var fila = await tx.Conexion.QuerySingleOrDefaultAsync<FilaAprobacion>(
            new CommandDefinition(sql, new { resolucionId, marca }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        return fila is null ? null : new(fila.ResolucionId, fila.ActaId, fila.Fecha);
    }

    public async Task<Resultado> Guardar(ITransaccionUnidadDeTrabajo tx, EscrituraCuentaPlan escritura, CancellationToken ct)
    {
        const string fila = "fila_plan_cuentas";
        var transaccion = (SqliteTransaction)tx.Transaccion;
        await transaccion.SaveAsync(fila, ct).ConfigureAwait(false);
        try
        {
            await GuardarFila(tx, escritura, ct).ConfigureAwait(false);
        }
        catch (SqliteException error) when (error.SqliteErrorCode == SQLitePCL.raw.SQLITE_CONSTRAINT)
        {
            await transaccion.RollbackAsync(fila, CancellationToken.None).ConfigureAwait(false);
            await transaccion.ReleaseAsync(fila, CancellationToken.None).ConfigureAwait(false);
            return traductor.Traducir(error);
        }

        await transaccion.ReleaseAsync(fila, ct).ConfigureAwait(false);
        return Resultado.Exito();
    }

    private static async Task GuardarFila(ITransaccionUnidadDeTrabajo tx, EscrituraCuentaPlan escritura, CancellationToken ct)
    {
        var cuenta = escritura.Cuenta;
        if (escritura.Previa is { } previa)
        {
            if (previa.CuentaId == escritura.CuentaId)
            {
                if (previa.Cuenta != cuenta)
                {
                    await tx.Conexion.ExecuteAsync(new CommandDefinition("""
                        UPDATE con_plan_cuenta SET nombre = @Nombre, reportable_seps = @ReportableSeps,
                            usada_por_caja = @UsadaPorCaja WHERE cuenta_contable_id = @id;
                        """, new { cuenta.Nombre, cuenta.ReportableSeps, cuenta.UsadaPorCaja, id = escritura.CuentaId },
                        tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
                }

                return;
            }

            await tx.Conexion.ExecuteAsync(new CommandDefinition("""
                UPDATE con_plan_cuenta SET vigente_hasta = @cierre WHERE cuenta_contable_id = @id;
                """, new { cierre = cuenta.VigenteDesde.AddDays(-1), id = previa.CuentaId },
                tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        }

        await tx.Conexion.ExecuteAsync(new CommandDefinition("""
            INSERT INTO con_plan_cuenta
                (cuenta_contable_id, codigo, nombre, nivel, padre_id, naturaleza, movimiento, reportable_seps, usada_por_caja, vigente_desde)
            VALUES (@CuentaId, @Codigo, @Nombre, @Nivel, @PadreId, @Naturaleza, @Movimiento, @ReportableSeps, @UsadaPorCaja, @VigenteDesde);
            """, new
        {
            escritura.CuentaId,
            cuenta.Codigo,
            cuenta.Nombre,
            cuenta.Nivel,
            escritura.PadreId,
            cuenta.Naturaleza,
            cuenta.Movimiento,
            cuenta.ReportableSeps,
            cuenta.UsadaPorCaja,
            cuenta.VigenteDesde
        },
            tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
    }

    private sealed class FilaCuenta
    {
        public Guid CuentaId { get; init; }
        public Guid? PadreId { get; init; }
        public string Codigo { get; init; } = "";
        public string Nombre { get; init; } = "";
        public int Nivel { get; init; }
        public string CodigoPadre { get; init; } = "";
        public string Naturaleza { get; init; } = "";
        public bool Movimiento { get; init; }
        public bool ReportableSeps { get; init; }
        public bool UsadaPorCaja { get; init; }
        public DateOnly VigenteDesde { get; init; }
        public bool TieneSubcuentas { get; init; }
    }

    private sealed class FilaAprobacion
    {
        public Guid ResolucionId { get; init; }
        public Guid ActaId { get; init; }
        public DateOnly Fecha { get; init; }
    }
}
