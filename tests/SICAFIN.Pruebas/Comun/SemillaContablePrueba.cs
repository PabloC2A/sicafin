using System.Data;
using System.Globalization;
using Dapper;

namespace SICAFIN.Pruebas.Comun;

/// <summary>
/// Auxiliar estático reutilizable para asegurar en pruebas sobre <see cref="BaseDePrueba"/> las
/// reglas CUC base de <c>con_matriz_contable</c> y parámetros normativos de prueba en
/// <c>reg_parametro_normativo</c>. Requiere una sesión activa en <c>ctx_sesion()</c>.
/// </summary>
public static class SemillaContablePrueba
{
    /// <summary>Sesión de sistema sembrada en <c>05_semilla.sql</c> válida para <c>ctx_sesion()</c>.</summary>
    public static readonly Guid SesionSistemaId = Guid.Parse("01920000-0000-7000-8000-000000000001");

    /// <summary>Fecha de inicio de vigencia base posterior a las normas sembradas en <c>05_semilla.sql</c>.</summary>
    public static readonly DateOnly FechaVigenciaBase = new(2026, 1, 1);

    /// <summary>Cuenta CUC 110105 — Efectivo.</summary>
    public static readonly Guid CuentaEfectivo110105 = Guid.Parse("e8cbb0d6-5969-5ede-9fee-e2cac0bee255");

    /// <summary>Cuenta CUC 110310 — Bancos y otras entidades financieras (sector público y privado).</summary>
    public static readonly Guid CuentaBancos110310 = Guid.Parse("203b484e-563c-5c93-84cd-23e9ce5339dc");

    /// <summary>Cuenta CUC 140205 — Cartera de crédito de consumo por vencer.</summary>
    public static readonly Guid CuentaCarteraConsumo140205 = Guid.Parse("38161a1a-dd23-5c5c-a6ea-66c824db1002");

    /// <summary>Cuenta CUC 210135 — Depósitos de ahorro.</summary>
    public static readonly Guid CuentaDepositosAhorro210135 = Guid.Parse("27b70578-b359-529a-ba71-b7841e92c041");

    /// <summary>Cuenta CUC 410115 — Intereses causados de depósitos de ahorro.</summary>
    public static readonly Guid CuentaInteresesCausadosAhorro410115 = Guid.Parse("475ef03f-d9b9-5593-b891-4d4f2abbc0d6");

    /// <summary>Cuenta CUC 510410 — Intereses y descuentos ganados de cartera de consumo.</summary>
    public static readonly Guid CuentaInteresesGanadosConsumo510410 = Guid.Parse("6fb67619-b9f8-59ff-b3be-4bbb614cfb8f");

    /// <summary>Cuenta CUC 510450 — Intereses de mora.</summary>
    public static readonly Guid CuentaInteresesMora510450 = Guid.Parse("26f57775-bea4-5519-9569-6c427fd753b5");

    /// <summary>Tipo de transacción DEP_AHO (AHO).</summary>
    public static readonly Guid TipoDepositoAhorro = Guid.Parse("2dd7baee-1f47-547f-a714-53cb4ad3d8e7");

    /// <summary>Tipo de transacción RET_AHO (AHO).</summary>
    public static readonly Guid TipoRetiroAhorro = Guid.Parse("b2b741e1-404d-5647-8ca0-f06f78a8189f");

    /// <summary>Tipo de transacción TRANSF_AHO (AHO).</summary>
    public static readonly Guid TipoTransferenciaAhorro = Guid.Parse("65a22a78-da7b-5e77-8489-6456ac1f05ef");

    /// <summary>Tipo de transacción NOTA_DEBITO (AHO).</summary>
    public static readonly Guid TipoNotaDebito = Guid.Parse("639f2ef9-8bc9-58d9-91fb-bf183e1c88d3");

    /// <summary>Tipo de transacción NOTA_CREDITO (AHO).</summary>
    public static readonly Guid TipoNotaCredito = Guid.Parse("a06eaf0e-27a5-5f98-9541-e844d2b84687");

    /// <summary>Tipo de transacción CAPITALIZACION (AHO).</summary>
    public static readonly Guid TipoCapitalizacion = Guid.Parse("3a1d7d2a-3dda-5e6b-8272-dfc0c5c10c32");

    /// <summary>Tipo de transacción DESEMB (CRE).</summary>
    public static readonly Guid TipoDesembolso = Guid.Parse("ad587c0a-9859-5bee-bdda-c46d1804bea0");

    /// <summary>Tipo de transacción PAGO_CRE (CRE).</summary>
    public static readonly Guid TipoPagoCredito = Guid.Parse("9bd8766d-168c-5342-96c2-4f5f4cfe7f30");

    /// <summary>Tipo de transacción ORDEN_INGRESO (TES).</summary>
    public static readonly Guid TipoOrdenIngreso = Guid.Parse("2a744222-232a-5092-840a-4308c3cb2721");

    /// <summary>Tipo de transacción ORDEN_PAGO (TES).</summary>
    public static readonly Guid TipoOrdenPago = Guid.Parse("2ad3fbf2-a982-51b0-8e8a-5756c50519c3");

    /// <summary>Artículo 316 JPRF sembrado en <c>05_semilla.sql</c>.</summary>
    public static readonly Guid ArticuloJprf316Id = Guid.Parse("534ecbeb-e014-51b1-9947-096c24433e2b");

    /// <summary>Artículo 13-16 LOPDP sembrado en <c>05_semilla.sql</c>.</summary>
    public static readonly Guid ArticuloLopdp1316Id = Guid.Parse("e2562c48-62e4-57fc-b274-24f8375763e4");

    private sealed record ReglaContableBase(
        Guid TipoId,
        string? Componente,
        Guid CuentaDebeId,
        Guid CuentaHaberId);

    private sealed record ParametroBasePrueba(
        string Codigo,
        long Valor,
        string Unidad,
        Guid ArticuloId);

    private static readonly ReglaContableBase[] ReglasContablesBase =
    [
        new(TipoDepositoAhorro, null, CuentaEfectivo110105, CuentaDepositosAhorro210135),
        new(TipoRetiroAhorro, null, CuentaDepositosAhorro210135, CuentaEfectivo110105),
        new(TipoTransferenciaAhorro, null, CuentaDepositosAhorro210135, CuentaBancos110310),
        new(TipoNotaDebito, null, CuentaDepositosAhorro210135, CuentaEfectivo110105),
        new(TipoNotaCredito, null, CuentaEfectivo110105, CuentaDepositosAhorro210135),
        new(TipoCapitalizacion, null, CuentaInteresesCausadosAhorro410115, CuentaDepositosAhorro210135),
        new(TipoOrdenIngreso, null, CuentaEfectivo110105, CuentaDepositosAhorro210135),
        new(TipoOrdenPago, null, CuentaDepositosAhorro210135, CuentaBancos110310),
        new(TipoDesembolso, "CAPITAL", CuentaCarteraConsumo140205, CuentaDepositosAhorro210135),
        new(TipoPagoCredito, "CAPITAL", CuentaEfectivo110105, CuentaCarteraConsumo140205),
        new(TipoPagoCredito, "INTERES", CuentaEfectivo110105, CuentaInteresesGanadosConsumo510410),
        new(TipoPagoCredito, "MORA", CuentaEfectivo110105, CuentaInteresesMora510450),
    ];

    private static readonly ParametroBasePrueba[] ParametrosBase =
    [
        new("TOPE_ACTIVOS", 40_000_000L, "USD_CENTAVOS", ArticuloJprf316Id),
        new("PCT_CRED_SOCIO", 500L, "PORCENTAJE_CENTESIMAS", ArticuloJprf316Id),
        new("PCT_AHO_SOCIO", 500L, "PORCENTAJE_CENTESIMAS", ArticuloJprf316Id),
        new("PCT_ACT_FIJO", 1_000L, "PORCENTAJE_CENTESIMAS", ArticuloJprf316Id),
        new("UMBRAL_RESU", 1_000_000L, "USD_CENTAVOS", ArticuloJprf316Id),
        new("UMBRAL_LICITUD", 500_000L, "USD_CENTAVOS", ArticuloJprf316Id),
        new("EFECTIVO_MAXIMO", 1_000_000L, "USD_CENTAVOS", ArticuloJprf316Id),
        new("DIAS_ACUMULADO_UMBRAL", 30L, "DIAS", ArticuloJprf316Id),
        new("TOPE_RESU_INCLUSIVO", 1L, "LOGICO", ArticuloJprf316Id),
        new("BASE_DIAS_ANIO", 360L, "DIAS", ArticuloJprf316Id),
        new("MESES_INACTIVIDAD_CUENTA", 12L, "MESES", ArticuloJprf316Id),
        new("LIM5_REGIMEN_ARRANQUE", 1L, "LOGICO", ArticuloJprf316Id),
        new("LIM5_MIN_SOCIOS_CON_SALDO", 20L, "SOCIOS", ArticuloJprf316Id),
        new("LIM5_MIN_TOTAL_DEPOSITOS", 0L, "USD_CENTAVOS", ArticuloJprf316Id),
        new("DIAS_MORA_JUDICIAL", 180L, "DIAS", ArticuloJprf316Id),
        new("PLAZO_SUSPENSION_DATOS", 3L, "DIAS_TERMINO", ArticuloLopdp1316Id),
    ];

    private const string SqlInsertarReglaMatriz = """
        INSERT INTO con_matriz_contable (
            matriz_id, tipo_id, componente, producto_id, segmento_id, estado_cartera,
            cuenta_debe_id, cuenta_haber_id, vigente_desde
        )
        SELECT @matrizId, @tipoId, @componente, NULL, NULL, NULL, @cuentaDebeId, @cuentaHaberId, @vigenteDesde
        WHERE NOT EXISTS (
            SELECT 1
            FROM con_matriz_contable m
            WHERE m.tipo_id = @tipoId
              AND COALESCE(m.componente, '') = COALESCE(@componente, '')
              AND COALESCE(m.producto_id, '') = ''
              AND COALESCE(m.segmento_id, '') = ''
              AND COALESCE(m.estado_cartera, '') = ''
              AND m.vigente_desde <= @vigenteDesde
        );
        """;

    private const string SqlInsertarParametro = """
        INSERT INTO reg_parametro_normativo (
            parametro_id, articulo_id, codigo, valor, unidad, vigente_desde, vigente_hasta
        )
        SELECT @parametroId, @articuloId, @codigo, @valor, @unidad, @vigenteDesde, @vigenteHasta
        WHERE NOT EXISTS (
            SELECT 1
            FROM reg_parametro_normativo p
            WHERE p.codigo = @codigo
              AND p.vigente_desde <= COALESCE(@vigenteHasta, '9999-12-31')
              AND @vigenteDesde <= COALESCE(p.vigente_hasta, '9999-12-31')
        );
        """;

    /// <summary>Asegura las reglas CUC base de <c>con_matriz_contable</c> y los parámetros normativos de prueba sobre <paramref name="conexion"/>.</summary>
    public static void AsegurarTodoBase(
        IDbConnection conexion,
        IDbTransaction? transaccion = null,
        DateOnly? vigenteDesde = null)
    {
        ArgumentNullException.ThrowIfNull(conexion);
        AsegurarMatrizContableBase(conexion, transaccion, vigenteDesde);
        AsegurarParametrosBase(conexion, transaccion, vigenteDesde);
    }

    /// <summary>Asegura las reglas CUC base de <c>con_matriz_contable</c> y los parámetros normativos de prueba dentro de <paramref name="transaccion"/>.</summary>
    public static void AsegurarTodoBase(IDbTransaction transaccion, DateOnly? vigenteDesde = null)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        AsegurarTodoBase(transaccion.Connection!, transaccion, vigenteDesde);
    }

    /// <summary>Asegura de forma idempotente las filas CUC base en <c>con_matriz_contable</c> sobre <paramref name="conexion"/>.</summary>
    public static void AsegurarMatrizContableBase(
        IDbConnection conexion,
        IDbTransaction? transaccion = null,
        DateOnly? vigenteDesde = null)
    {
        ArgumentNullException.ThrowIfNull(conexion);
        var fecha = FormatearFecha(vigenteDesde ?? FechaVigenciaBase);
        foreach (var regla in ReglasContablesBase)
        {
            conexion.Execute(
                SqlInsertarReglaMatriz,
                CrearParametrosRegla(regla.TipoId, regla.Componente, regla.CuentaDebeId, regla.CuentaHaberId, fecha),
                transaccion);
        }
    }

    /// <summary>Asegura de forma idempotente las filas CUC base en <c>con_matriz_contable</c> dentro de <paramref name="transaccion"/>.</summary>
    public static void AsegurarMatrizContableBase(IDbTransaction transaccion, DateOnly? vigenteDesde = null)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        AsegurarMatrizContableBase(transaccion.Connection!, transaccion, vigenteDesde);
    }

    /// <summary>Asegura de forma idempotente una regla puntual en <c>con_matriz_contable</c> sin duplicar SQL.</summary>
    public static void AsegurarReglaMatrizContable(
        IDbConnection conexion,
        Guid tipoId,
        Guid cuentaDebeId,
        Guid cuentaHaberId,
        DateOnly? vigenteDesde = null,
        string? componente = null,
        IDbTransaction? transaccion = null)
    {
        ArgumentNullException.ThrowIfNull(conexion);
        var fecha = FormatearFecha(vigenteDesde ?? FechaVigenciaBase);
        conexion.Execute(
            SqlInsertarReglaMatriz,
            CrearParametrosRegla(tipoId, componente, cuentaDebeId, cuentaHaberId, fecha),
            transaccion);
    }

    /// <summary>Asegura de forma idempotente los parámetros normativos requeridos en pruebas sobre <paramref name="conexion"/>.</summary>
    public static void AsegurarParametrosBase(
        IDbConnection conexion,
        IDbTransaction? transaccion = null,
        DateOnly? vigenteDesde = null)
    {
        ArgumentNullException.ThrowIfNull(conexion);
        var fecha = FormatearFecha(vigenteDesde ?? FechaVigenciaBase);
        foreach (var parametro in ParametrosBase)
        {
            conexion.Execute(
                SqlInsertarParametro,
                CrearParametrosNormativos(parametro.Codigo, parametro.Valor, parametro.Unidad, fecha, null, parametro.ArticuloId),
                transaccion);
        }
    }

    /// <summary>Asegura de forma idempotente los parámetros normativos requeridos en pruebas dentro de <paramref name="transaccion"/>.</summary>
    public static void AsegurarParametrosBase(IDbTransaction transaccion, DateOnly? vigenteDesde = null)
    {
        ArgumentNullException.ThrowIfNull(transaccion);
        AsegurarParametrosBase(transaccion.Connection!, transaccion, vigenteDesde);
    }

    /// <summary>Asegura de forma idempotente un parámetro normativo puntual en <c>reg_parametro_normativo</c> sin solapar vigencias.</summary>
    public static void AsegurarParametro(
        IDbConnection conexion,
        string codigo,
        long valor,
        string unidad,
        DateOnly? vigenteDesde = null,
        DateOnly? vigenteHasta = null,
        Guid? articuloId = null,
        IDbTransaction? transaccion = null)
    {
        ArgumentNullException.ThrowIfNull(conexion);
        ArgumentException.ThrowIfNullOrWhiteSpace(codigo);
        ArgumentException.ThrowIfNullOrWhiteSpace(unidad);

        var desde = FormatearFecha(vigenteDesde ?? FechaVigenciaBase);
        var hasta = vigenteHasta is { } fin ? FormatearFecha(fin) : null;
        conexion.Execute(
            SqlInsertarParametro,
            CrearParametrosNormativos(codigo, valor, unidad, desde, hasta, articuloId ?? ArticuloJprf316Id),
            transaccion);
    }

    private static object CrearParametrosRegla(
        Guid tipoId,
        string? componente,
        Guid cuentaDebeId,
        Guid cuentaHaberId,
        string fecha) =>
        new
        {
            matrizId = Guid.CreateVersion7().ToString("D"),
            tipoId = tipoId.ToString("D"),
            componente,
            cuentaDebeId = cuentaDebeId.ToString("D"),
            cuentaHaberId = cuentaHaberId.ToString("D"),
            vigenteDesde = fecha,
        };

    private static object CrearParametrosNormativos(
        string codigo,
        long valor,
        string unidad,
        string vigenteDesde,
        string? vigenteHasta,
        Guid articuloId) =>
        new
        {
            parametroId = Guid.CreateVersion7().ToString("D"),
            articuloId = articuloId.ToString("D"),
            codigo,
            valor,
            unidad,
            vigenteDesde,
            vigenteHasta,
        };

    private static string FormatearFecha(DateOnly fecha) => fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}
