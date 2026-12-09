using Dapper;
using SICAFIN.Aplicacion.Contabilidad;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Nomina;


namespace SICAFIN.Infraestructura.Datos.Repositorios.ContabilidadYNomina;

/// <summary>Versiona los conceptos de nómina sin alterar sus datos históricos.</summary>
public sealed class ConceptoNominaRepositorio : IConceptoNominaRepositorio
{
    public async Task<Resultado<Guid>> Guardar(ITransaccionUnidadDeTrabajo tx, ConceptoNomina concepto, CancellationToken ct)
    {
        var validacion = concepto.Validar();
        if (validacion.EsFallo)
        {
            return validacion.Error;
        }

        var vigente = await tx.Conexion.QuerySingleOrDefaultAsync<FilaVigente>(new CommandDefinition("""
            SELECT concepto_nomina_id AS Id, vigente_desde AS Desde
            FROM con_concepto_nomina WHERE codigo = @Codigo AND vigente_hasta IS NULL;
            """, new { concepto.Codigo }, tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        if (vigente is not null)
        {
            if (concepto.VigenteDesde <= vigente.Desde)
            {
                return Error.Funcional("E-DAT-006", "Ingrese una fecha posterior a la vigencia actual del concepto.");
            }

            await tx.Conexion.ExecuteAsync(new CommandDefinition("""
                UPDATE con_concepto_nomina SET vigente_hasta = @cierre WHERE concepto_nomina_id = @id;
                """, new { cierre = concepto.VigenteDesde.AddDays(-1), id = vigente.Id },
                tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        }

        var id = Guid.CreateVersion7();
        await tx.Conexion.ExecuteAsync(new CommandDefinition("""
            INSERT INTO con_concepto_nomina
                (concepto_nomina_id, codigo, nombre, tipo, calculo, porcentaje, cuenta_debe_id, cuenta_haber_id, articulo_id, vigente_desde)
            VALUES (@id, @Codigo, @Nombre, @Tipo, @Calculo, @Porcentaje, @CuentaDebeId, @CuentaHaberId, @ArticuloId, @VigenteDesde);
            """, new
        {
            id,
            concepto.Codigo,
            concepto.Nombre,
            concepto.Tipo,
            concepto.Calculo,
            concepto.Porcentaje,
            concepto.CuentaDebeId,
            concepto.CuentaHaberId,
            concepto.ArticuloId,
            concepto.VigenteDesde
        },
            tx.Transaccion, cancellationToken: ct)).ConfigureAwait(false);
        return id;
    }

    private sealed class FilaVigente
    {
        public Guid Id { get; init; }
        public DateOnly Desde { get; init; }
    }
}
