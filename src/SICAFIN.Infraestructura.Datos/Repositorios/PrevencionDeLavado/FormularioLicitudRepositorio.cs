using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.PrevencionDeLavado;
using SICAFIN.Dominio.CajaOperativa;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.PrevencionLavado;
using SICAFIN.Infraestructura.Datos.Persistencia;

namespace SICAFIN.Infraestructura.Datos.Repositorios.PrevencionDeLavado;

/// <summary>
/// Repositorio SQL directo con Dapper para <c>pla_formulario_licitud</c> (<c>SCRUM-84</c>, <c>ADR-035</c>).
/// </summary>
public sealed class FormularioLicitudRepositorio : IFormularioLicitudRepositorio
{
    private const string SqlInsertar = """
        INSERT INTO pla_formulario_licitud (
            licitud_id,
            transaccion_id,
            contraparte_id,
            periodo,
            efectivo_acumulado_mes,
            beneficiario_final,
            origen_fondos,
            destino_fondos,
            forma,
            firmado,
            archivo_id
        ) VALUES (
            @licitudId,
            @transaccionId,
            @contraparteId,
            @periodo,
            @efectivoAcumuladoMes,
            @beneficiarioFinal,
            @origenFondos,
            @destinoFondos,
            @forma,
            @firmado,
            @archivoId
        );
        """;

    private const string SqlObtenerPorTransaccion = """
        SELECT licitud_id AS LicitudId,
               transaccion_id AS TransaccionId,
               contraparte_id AS ContraparteId,
               periodo AS Periodo,
               efectivo_acumulado_mes AS EfectivoAcumuladoMesCentavos,
               beneficiario_final AS BeneficiarioFinal,
               origen_fondos AS OrigenFondos,
               destino_fondos AS DestinoFondos,
               forma AS Forma,
               firmado AS FirmadoUtc,
               archivo_id AS ArchivoIdTexto
        FROM pla_formulario_licitud
        WHERE transaccion_id = @transaccionId
        LIMIT 1;
        """;

    private const string SqlObtenerPorId = """
        SELECT licitud_id AS LicitudId,
               transaccion_id AS TransaccionId,
               contraparte_id AS ContraparteId,
               periodo AS Periodo,
               efectivo_acumulado_mes AS EfectivoAcumuladoMesCentavos,
               beneficiario_final AS BeneficiarioFinal,
               origen_fondos AS OrigenFondos,
               destino_fondos AS DestinoFondos,
               forma AS Forma,
               firmado AS FirmadoUtc,
               archivo_id AS ArchivoIdTexto
        FROM pla_formulario_licitud
        WHERE licitud_id = @licitudId
        LIMIT 1;
        """;

    public FormularioLicitudRepositorio()
    {
        ManejadoresDeTipo.Registrar();
    }

    /// <inheritdoc />
    public Task Insertar(
        ITransaccionUnidadDeTrabajo tx,
        FormularioLicitud formulario,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);
        ArgumentNullException.ThrowIfNull(formulario);

        return tx.Conexion.ExecuteAsync(new CommandDefinition(
            SqlInsertar,
            new
            {
                licitudId = formulario.LicitudId,
                transaccionId = formulario.TransaccionId,
                contraparteId = formulario.ContraparteId,
                periodo = formulario.Periodo,
                efectivoAcumuladoMes = formulario.EfectivoAcumuladoMes,
                beneficiarioFinal = formulario.BeneficiarioFinal,
                origenFondos = formulario.OrigenFondos,
                destinoFondos = formulario.DestinoFondos,
                forma = formulario.Forma,
                firmado = formulario.FirmadoUtc,
                archivoId = formulario.ArchivoId?.ToString("D", CultureInfo.InvariantCulture),
            },
            tx.Transaccion,
            cancellationToken: ct));
    }

    /// <inheritdoc />
    public async Task<FormularioLicitud?> ObtenerPorTransaccion(
        ITransaccionUnidadDeTrabajo tx,
        Guid transaccionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaFormularioLicitud>(
            tx,
            SqlObtenerPorTransaccion,
            new { transaccionId },
            ct).ConfigureAwait(false);

        return Mapear(fila);
    }

    /// <inheritdoc />
    public async Task<FormularioLicitud?> ObtenerPorId(
        ITransaccionUnidadDeTrabajo tx,
        Guid licitudId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(tx);

        var fila = await ConsultaSql.ConsultarUnoEnTransaccion<FilaFormularioLicitud>(
            tx,
            SqlObtenerPorId,
            new { licitudId },
            ct).ConfigureAwait(false);

        return Mapear(fila);
    }

    private static FormularioLicitud? Mapear(FilaFormularioLicitud? fila)
    {
        if (fila is null)
        {
            return null;
        }

        Guid? archivoId = string.IsNullOrWhiteSpace(fila.ArchivoIdTexto)
            ? null
            : Guid.ParseExact(fila.ArchivoIdTexto, "D");

        return FormularioLicitud.Reconstituir(
            fila.LicitudId,
            fila.TransaccionId,
            fila.ContraparteId,
            fila.Periodo,
            Dinero.DeCentavos(fila.EfectivoAcumuladoMesCentavos),
            fila.BeneficiarioFinal,
            fila.OrigenFondos,
            fila.DestinoFondos,
            fila.Forma,
            fila.FirmadoUtc,
            archivoId);
    }

    private sealed class FilaFormularioLicitud
    {
        public Guid LicitudId { get; init; }
        public Guid TransaccionId { get; init; }
        public Guid ContraparteId { get; init; }
        public string Periodo { get; init; } = string.Empty;
        public long EfectivoAcumuladoMesCentavos { get; init; }
        public string BeneficiarioFinal { get; init; } = string.Empty;
        public string OrigenFondos { get; init; } = string.Empty;
        public string DestinoFondos { get; init; } = string.Empty;
        public string Forma { get; init; } = string.Empty;
        public DateTimeOffset FirmadoUtc { get; init; }
        public string? ArchivoIdTexto { get; init; }
    }
}
