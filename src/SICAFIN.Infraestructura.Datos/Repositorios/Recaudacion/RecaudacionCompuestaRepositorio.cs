using System.Globalization;
using Dapper;
using SICAFIN.Aplicacion.Puertos;
using SICAFIN.Aplicacion.Puertos.Recaudacion;
using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.Recaudacion;

namespace SICAFIN.Infraestructura.Datos.Repositorios.Recaudacion;

/// <summary>Repositorio Dapper para políticas de cuota compuesta y sus aplicaciones atómicas.</summary>
public sealed class RecaudacionCompuestaRepositorio : IRecaudacionCompuestaRepositorio
{
    public async Task InsertarPolitica(
        ITransaccionUnidadDeTrabajo transaccion,
        PoliticaCuotaCompuesta politica,
        string periodicidad,
        DateOnly vigenteDesde,
        Guid? resolucionId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(politica);

        const string sqlPol = """
            INSERT INTO rec_politica_cuota (
                politica_cuota_id, codigo, numero_version, monto_referencial,
                periodicidad, activa, vigente_desde, vigente_hasta, resolucion_id
            ) VALUES (
                @politicaId, @codigo, @numeroVersion, @montoReferencial,
                @periodicidad, 1, @vigenteDesde, NULL, @resolucionId
            );
            """;

        await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
            sqlPol,
            new
            {
                politicaId = politica.PoliticaCuotaId.ToString("D"),
                codigo = politica.Codigo,
                numeroVersion = politica.NumeroVersion,
                montoReferencial = politica.MontoReferencial.Centavos,
                periodicidad = periodicidad.Trim().ToUpperInvariant(),
                vigenteDesde = vigenteDesde.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                resolucionId = resolucionId?.ToString("D"),
            },
            transaccion.Transaccion,
            cancellationToken: ct)).ConfigureAwait(false);

        const string sqlRegla = """
            INSERT INTO rec_politica_cuota_regla (
                regla_id, politica_cuota_id, orden, tipo_destino, modo,
                valor_fijo, porcentaje_millonesimas, destino_id
            ) VALUES (
                @reglaId, @politicaId, @orden, @tipoDestino, @modo,
                @valorFijo, @porcentaje, @destinoId
            );
            """;

        foreach (var regla in politica.Reglas)
        {
            await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
                sqlRegla,
                new
                {
                    reglaId = Guid.CreateVersion7().ToString("D"),
                    politicaId = politica.PoliticaCuotaId.ToString("D"),
                    orden = regla.Orden,
                    tipoDestino = TipoDestinoComoTexto(regla.TipoDestino),
                    modo = ModoComoTexto(regla.Modo),
                    valorFijo = regla.ValorFijo?.Centavos,
                    porcentaje = regla.PorcentajeMillonesimas,
                    destinoId = regla.DestinoId?.ToString("D"),
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    public async Task<PoliticaCuotaConVigencia?> ObtenerPoliticaPorId(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid politicaCuotaId,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        const string sqlPol = """
            SELECT politica_cuota_id AS PoliticaCuotaId, codigo AS Codigo,
                   numero_version AS NumeroVersion, monto_referencial AS MontoReferencial,
                   vigente_desde AS VigenteDesde, vigente_hasta AS VigenteHasta
            FROM rec_politica_cuota
            WHERE politica_cuota_id = @politicaId AND activa = 1
            LIMIT 1;
            """;

        var cab = await transaccion.Conexion.QuerySingleOrDefaultAsync<FilaPolitica>(
            new CommandDefinition(sqlPol, new { politicaId = politicaCuotaId.ToString("D") }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);
        if (cab is null)
        {
            return null;
        }

        const string sqlReglas = """
            SELECT orden AS Orden, tipo_destino AS TipoDestino, modo AS Modo,
                   valor_fijo AS ValorFijo, porcentaje_millonesimas AS PorcentajeMillonesimas,
                   destino_id AS DestinoId
            FROM rec_politica_cuota_regla
            WHERE politica_cuota_id = @politicaId
            ORDER BY orden ASC;
            """;

        var filasReglas = await transaccion.Conexion.QueryAsync<FilaRegla>(
            new CommandDefinition(sqlReglas, new { politicaId = politicaCuotaId.ToString("D") }, transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        var reglas = filasReglas.Select(static r => new ReglaDistribucionCuota(
            (int)r.Orden,
            ParsearTipoDestino(r.TipoDestino),
            ParsearModo(r.Modo),
            r.ValorFijo.HasValue ? Dinero.DeCentavos(r.ValorFijo.Value) : null,
            r.PorcentajeMillonesimas,
            string.IsNullOrWhiteSpace(r.DestinoId) ? null : Guid.Parse(r.DestinoId))).ToArray();

        var res = PoliticaCuotaCompuesta.Crear(
            Guid.Parse(cab.PoliticaCuotaId),
            cab.Codigo,
            (int)cab.NumeroVersion,
            Dinero.DeCentavos(cab.MontoReferencial),
            reglas);
        if (res.EsFallo)
        {
            throw new InvalidOperationException(res.Error.Mensaje);
        }

        return new PoliticaCuotaConVigencia(
            res.Valor,
            DateOnly.ParseExact(cab.VigenteDesde, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            string.IsNullOrWhiteSpace(cab.VigenteHasta)
                ? null
                : DateOnly.ParseExact(cab.VigenteHasta, "yyyy-MM-dd", CultureInfo.InvariantCulture));
    }

    public async Task<IReadOnlyList<PoliticaCuotaResumen>> ListarPoliticasActivas(
        ITransaccionUnidadDeTrabajo transaccion,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        const string sql = """
            SELECT p.politica_cuota_id AS PoliticaCuotaId,
                   p.codigo AS Codigo,
                   p.numero_version AS NumeroVersion,
                   p.monto_referencial AS MontoReferencial,
                   p.periodicidad AS Periodicidad,
                   p.vigente_desde AS VigenteDesde,
                   (SELECT COUNT(*) FROM rec_politica_cuota_regla r WHERE r.politica_cuota_id = p.politica_cuota_id) AS CantidadReglas
            FROM rec_politica_cuota p
            WHERE p.activa = 1
            ORDER BY p.codigo ASC, p.numero_version DESC;
            """;

        var filas = await transaccion.Conexion.QueryAsync<FilaResumen>(
            new CommandDefinition(sql, transaction: transaccion.Transaccion, cancellationToken: ct))
            .ConfigureAwait(false);

        return filas.Select(static f => new PoliticaCuotaResumen(
            Guid.Parse(f.PoliticaCuotaId),
            f.Codigo,
            (int)f.NumeroVersion,
            f.MontoReferencial,
            f.Periodicidad,
            DateOnly.ParseExact(f.VigenteDesde, "yyyy-MM-dd", CultureInfo.InvariantCulture),
            (int)f.CantidadReglas)).ToArray();
    }

    public async Task RegistrarAplicaciones(
        ITransaccionUnidadDeTrabajo transaccion,
        Guid transaccionId,
        Guid politicaCuotaId,
        Guid socioId,
        IReadOnlyList<AplicacionRecaudacion> aplicaciones,
        CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        ArgumentNullException.ThrowIfNull(aplicaciones);

        const string sql = """
            INSERT INTO rec_recaudacion_aplicacion (
                aplicacion_id, transaccion_id, politica_cuota_id, socio_id,
                tipo_destino, destino_id, valor
            ) VALUES (
                @aplicacionId, @txId, @politicaId, @socioId,
                @tipoDestino, @destinoId, @valor
            );
            """;

        foreach (var app in aplicaciones)
        {
            await transaccion.Conexion.ExecuteAsync(new CommandDefinition(
                sql,
                new
                {
                    aplicacionId = Guid.CreateVersion7().ToString("D"),
                    txId = transaccionId.ToString("D"),
                    politicaId = politicaCuotaId.ToString("D"),
                    socioId = socioId.ToString("D"),
                    tipoDestino = TipoDestinoComoTexto(app.TipoDestino),
                    destinoId = app.DestinoId?.ToString("D"),
                    valor = app.Monto.Centavos,
                },
                transaccion.Transaccion,
                cancellationToken: ct)).ConfigureAwait(false);
        }
    }

    private static string TipoDestinoComoTexto(TipoDestinoRecaudacion tipo) => tipo switch
    {
        TipoDestinoRecaudacion.Ahorro => "AHORRO",
        TipoDestinoRecaudacion.AportacionPatrimonial => "APORTACION_PATRIMONIAL",
        TipoDestinoRecaudacion.FondoInstitucional => "FONDO_INSTITUCIONAL",
        TipoDestinoRecaudacion.CargoSocio => "CARGO_SOCIO",
        _ => throw new InvalidOperationException($"Destino de recaudación no soportado: {tipo}"),
    };

    private static TipoDestinoRecaudacion ParsearTipoDestino(string texto) => texto switch
    {
        "AHORRO" => TipoDestinoRecaudacion.Ahorro,
        "APORTACION_PATRIMONIAL" => TipoDestinoRecaudacion.AportacionPatrimonial,
        "FONDO_INSTITUCIONAL" => TipoDestinoRecaudacion.FondoInstitucional,
        "CARGO_SOCIO" => TipoDestinoRecaudacion.CargoSocio,
        _ => throw new InvalidOperationException($"Destino de recaudación no reconocido: {texto}"),
    };

    private static string ModoComoTexto(ModoReglaCuota modo) => modo switch
    {
        ModoReglaCuota.ValorFijo => "VALOR_FIJO",
        ModoReglaCuota.Porcentaje => "PORCENTAJE",
        ModoReglaCuota.Remanente => "REMANENTE",
        _ => throw new InvalidOperationException($"Modo de regla no soportado: {modo}"),
    };

    private static ModoReglaCuota ParsearModo(string texto) => texto switch
    {
        "VALOR_FIJO" => ModoReglaCuota.ValorFijo,
        "PORCENTAJE" => ModoReglaCuota.Porcentaje,
        "REMANENTE" => ModoReglaCuota.Remanente,
        _ => throw new InvalidOperationException($"Modo de regla no reconocido: {texto}"),
    };

    private sealed class FilaPolitica
    {
        public string PoliticaCuotaId { get; init; } = string.Empty;
        public string Codigo { get; init; } = string.Empty;
        public long NumeroVersion { get; init; }
        public long MontoReferencial { get; init; }
        public string VigenteDesde { get; init; } = string.Empty;
        public string? VigenteHasta { get; init; }
    }

    private sealed class FilaRegla
    {
        public long Orden { get; init; }
        public string TipoDestino { get; init; } = string.Empty;
        public string Modo { get; init; } = string.Empty;
        public long? ValorFijo { get; init; }
        public long? PorcentajeMillonesimas { get; init; }
        public string? DestinoId { get; init; }
    }

    private sealed class FilaResumen
    {
        public string PoliticaCuotaId { get; init; } = string.Empty;
        public string Codigo { get; init; } = string.Empty;
        public long NumeroVersion { get; init; }
        public long MontoReferencial { get; init; }
        public string Periodicidad { get; init; } = string.Empty;
        public string VigenteDesde { get; init; } = string.Empty;
        public long CantidadReglas { get; init; }
    }
}
