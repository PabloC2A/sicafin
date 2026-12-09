using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.RegulacionYLimites;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Institucion;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.RegulacionYLimites;

/// <summary>
/// Repositorio SQL directo con Dapper para la única institución institucionalmente configurada
/// (<c>reg_institucion</c>; SCRUM-34, ADR-035).
/// </summary>
public sealed class InstitucionRepositorio : IInstitucionRepositorio
{
    private const string SqlObtenerUnica = """
        SELECT institucion_id AS InstitucionId,
               ruc AS Ruc,
               denominacion AS Denominacion,
               tipo_entidad AS TipoEntidad,
               resolucion_seps AS ResolucionSeps,
               fecha_resolucion AS FechaResolucion,
               codigo_catastro AS CodigoCatastro,
               codigo_uafe AS CodigoUafe,
               fecha_ultima_actualizacion_uafe AS FechaUltimaActualizacionUafe,
               estado_juridico AS EstadoJuridico,
               estado_regularizacion AS EstadoRegularizacion,
               fecha_limite_regularizacion AS FechaLimiteRegularizacion,
               seguro_depositos AS SeguroDepositosEntero,
               telefono AS Telefono,
               correo_electronico AS CorreoElectronico,
               regla_socio_garante AS ReglaSocioGarante,
               exige_aprobacion_asiento AS ExigeAprobacionAsientoEntero,
               exige_testigo_arqueo AS ExigeTestigoArqueoEntero
        FROM reg_institucion
        LIMIT 1;
        """;

    private const string SqlInsertar = """
        INSERT INTO reg_institucion (
            institucion_id, ruc, denominacion, tipo_entidad, resolucion_seps, fecha_resolucion,
            codigo_catastro, codigo_uafe, fecha_ultima_actualizacion_uafe, estado_juridico,
            estado_regularizacion, fecha_limite_regularizacion, seguro_depositos, telefono,
            correo_electronico, regla_socio_garante, exige_aprobacion_asiento, exige_testigo_arqueo
        ) VALUES (
            @institucionId, @ruc, @denominacion, @tipoEntidad, @resolucionSeps, @fechaResolucion,
            @codigoCatastro, @codigoUafe, @fechaUltimaActualizacionUafe, @estadoJuridico,
            @estadoRegularizacion, @fechaLimiteRegularizacion, @seguroDepositos, @telefono,
            @correoElectronico, @reglaSocioGarante, @exigeAprobacionAsiento, @exigeTestigoArqueo
        );
        """;

    /// <summary>Inicializa el repositorio garantizando el registro de manejadores SQLite.</summary>
    public InstitucionRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public async Task<Institucion?> ObtenerUnica(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaInstitucion>(
            transaccion,
            SqlObtenerUnica,
            ct: ct).ConfigureAwait(false);

        if (fila is null)
        {
            return null;
        }

        var tipoEntidad = Institucion.ParsearTipoEntidad(fila.TipoEntidad);
        var estadoJuridico = Institucion.ParsearEstadoJuridico(fila.EstadoJuridico);
        var estadoRegularizacion = Institucion.ParsearEstadoRegularizacion(fila.EstadoRegularizacion);
        var reglaGarante = Institucion.ParsearReglaSocioGarante(fila.ReglaSocioGarante);

        if (tipoEntidad.EsFallo || estadoJuridico.EsFallo || estadoRegularizacion.EsFallo || reglaGarante.EsFallo)
        {
            throw new InvalidOperationException("Registro institucional en reg_institucion contiene enumeraciones no válidas.");
        }

        return Institucion.Reconstruir(
            fila.InstitucionId,
            fila.Ruc,
            fila.Denominacion,
            tipoEntidad.Valor,
            fila.ResolucionSeps,
            fila.FechaResolucion,
            fila.CodigoCatastro,
            fila.CodigoUafe,
            fila.FechaUltimaActualizacionUafe,
            estadoJuridico.Valor,
            estadoRegularizacion.Valor,
            fila.FechaLimiteRegularizacion,
            fila.SeguroDepositosEntero != 0,
            fila.Telefono,
            fila.CorreoElectronico,
            reglaGarante.Valor,
            fila.ExigeAprobacionAsientoEntero != 0,
            fila.ExigeTestigoArqueoEntero != 0);
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo transaccion,
        Institucion institucion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(institucion);

        return transaccion.Conexion.ExecuteAsync(
            new CommandDefinition(
                SqlInsertar,
                new
                {
                    institucionId = institucion.InstitucionId,
                    ruc = institucion.Ruc,
                    denominacion = institucion.Denominacion,
                    tipoEntidad = institucion.TipoEntidadComoTexto(),
                    resolucionSeps = institucion.ResolucionSeps,
                    fechaResolucion = institucion.FechaResolucion,
                    codigoCatastro = institucion.CodigoCatastro,
                    codigoUafe = institucion.CodigoUafe,
                    fechaUltimaActualizacionUafe = institucion.FechaUltimaActualizacionUafe,
                    estadoJuridico = institucion.EstadoJuridicoComoTexto(),
                    estadoRegularizacion = institucion.EstadoRegularizacionComoTexto(),
                    fechaLimiteRegularizacion = institucion.FechaLimiteRegularizacion,
                    seguroDepositos = institucion.SeguroDepositos ? 1L : 0L,
                    telefono = institucion.Telefono,
                    correoElectronico = institucion.CorreoElectronico,
                    reglaSocioGarante = institucion.ReglaSocioGaranteComoTexto(),
                    exigeAprobacionAsiento = institucion.ExigeAprobacionAsiento ? 1L : 0L,
                    exigeTestigoArqueo = institucion.ExigeTestigoArqueo ? 1L : 0L,
                },
                transaccion.Transaccion,
                cancellationToken: ct));
    }

    private sealed record FilaInstitucion(
        Guid InstitucionId,
        string Ruc,
        string Denominacion,
        string TipoEntidad,
        string ResolucionSeps,
        DateOnly FechaResolucion,
        string? CodigoCatastro,
        string? CodigoUafe,
        DateOnly? FechaUltimaActualizacionUafe,
        string EstadoJuridico,
        string EstadoRegularizacion,
        DateOnly FechaLimiteRegularizacion,
        long SeguroDepositosEntero,
        string Telefono,
        string CorreoElectronico,
        string ReglaSocioGarante,
        long ExigeAprobacionAsientoEntero,
        long ExigeTestigoArqueoEntero);
}
