using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.Tesoreria;

/// <summary>
/// Cuenta bancaria institucional mantenida en una entidad del Sistema Financiero Nacional
/// (<c>tes_cuenta_institucional</c>).
/// </summary>
public sealed class CuentaInstitucional
{
    public const string TipoAhorros = "AHORROS";
    public const int LongitudMaximaNumero = 200;
    public const int LongitudMaximaFirmas = 2000;
    public const string CodigoErrorDatos = "E-TES-CUENTA-DATOS";

    private CuentaInstitucional(
        Guid cuentaInstId,
        Guid entidadSfnId,
        string numero,
        string tipo,
        string firmasAutorizadas,
        Guid cuentaContableId)
    {
        CuentaInstId = cuentaInstId;
        EntidadSfnId = entidadSfnId;
        Numero = numero;
        Tipo = tipo;
        FirmasAutorizadas = firmasAutorizadas;
        CuentaContableId = cuentaContableId;
    }

    /// <summary>Identificador único de la cuenta institucional (<c>tes_cuenta_institucional.cuenta_inst_id</c>).</summary>
    public Guid CuentaInstId { get; }

    /// <summary>Identificador de la entidad financiera donde reside la cuenta.</summary>
    public Guid EntidadSfnId { get; }

    /// <summary>Número de cuenta asignado por la entidad financiera.</summary>
    public string Numero { get; }

    /// <summary>Tipo de cuenta institucional (<c>AHORROS</c>).</summary>
    public string Tipo { get; }

    /// <summary>Descripción de firmas autorizadas para movilizar la cuenta.</summary>
    public string FirmasAutorizadas { get; }

    /// <summary>Cuenta contable de mayor vinculada en <c>con_plan_cuenta</c>.</summary>
    public Guid CuentaContableId { get; }

    /// <summary>Crea una cuenta institucional validando sus invariantes de negocio y de esquema.</summary>
    public static Resultado<CuentaInstitucional> Crear(
        Guid entidadSfnId,
        string numero,
        string tipo,
        string firmasAutorizadas,
        Guid cuentaContableId,
        Guid? cuentaInstId = null)
    {
        if (entidadSfnId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "La entidad financiera de la cuenta es obligatoria.");
        }

        if (cuentaContableId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "La cuenta contable asociada es obligatoria.");
        }

        if (cuentaInstId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador de la cuenta institucional no es válido.");
        }

        var numeroLimpio = numero?.Trim() ?? string.Empty;
        if (numeroLimpio.Length == 0 || numeroLimpio.Length > LongitudMaximaNumero)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                $"El número de cuenta debe tener entre 1 y {LongitudMaximaNumero} caracteres.");
        }

        var tipoNormalizado = string.IsNullOrWhiteSpace(tipo) ? TipoAhorros : tipo.Trim().ToUpperInvariant();
        if (!string.Equals(tipoNormalizado, TipoAhorros, StringComparison.Ordinal))
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "El tipo de cuenta institucional admitido es AHORROS.");
        }

        var firmasLimpias = firmasAutorizadas?.Trim() ?? string.Empty;
        if (firmasLimpias.Length == 0 || firmasLimpias.Length > LongitudMaximaFirmas)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                $"Las firmas autorizadas son obligatorias y no deben superar {LongitudMaximaFirmas} caracteres.");
        }

        return new CuentaInstitucional(
            cuentaInstId ?? Guid.CreateVersion7(),
            entidadSfnId,
            numeroLimpio,
            tipoNormalizado,
            firmasLimpias,
            cuentaContableId);
    }

    /// <summary>Reconstruye una cuenta institucional desde almacenamiento confiable.</summary>
    public static CuentaInstitucional Reconstruir(
        Guid cuentaInstId,
        Guid entidadSfnId,
        string numero,
        string tipo,
        string firmasAutorizadas,
        Guid cuentaContableId) =>
        new(cuentaInstId, entidadSfnId, numero, tipo, firmasAutorizadas, cuentaContableId);

    /// <summary>Registra un movimiento del extracto bancario perteneciente a esta cuenta.</summary>
    public Resultado<MovimientoBancario> RegistrarMovimiento(
        string tipo,
        DateOnly fecha,
        Dinero valor,
        string? referencia = null,
        Guid? transaccionId = null) =>
        MovimientoBancario.Crear(CuentaInstId, tipo, fecha, valor, referencia, transaccionId);

    /// <summary>
    /// Concilia el período mensual contrastando el saldo del estado de cuenta contra el saldo en
    /// libros y determinando las partidas conciliatorias entre ambos registros.
    /// </summary>
    public Resultado<ConciliacionBancaria> Conciliar(
        string periodo,
        Dinero saldoEstadoCuenta,
        Dinero saldoLibros,
        Guid elaboradoPor,
        IReadOnlyList<MovimientoBancario> movimientosBanco,
        IReadOnlyList<MovimientoContableCuenta> movimientosLibros,
        Guid? revisadoPor = null)
    {
        var partidas = DeterminarPartidas(periodo, movimientosBanco, movimientosLibros);
        if (partidas.EsFallo)
        {
            return partidas.Error;
        }

        return ConciliacionBancaria.Crear(
            CuentaInstId,
            periodo,
            saldoEstadoCuenta,
            saldoLibros,
            elaboradoPor,
            partidas.Valor,
            revisadoPor);
    }

    /// <summary>Valida el extracto y el mayor antes de conciliar o consultar la cuenta.</summary>
    public Resultado<IReadOnlyList<PartidaConciliatoria>> DeterminarPartidas(
        string periodo,
        IReadOnlyList<MovimientoBancario> movimientosBanco,
        IReadOnlyList<MovimientoContableCuenta> movimientosLibros)
    {
        ArgumentNullException.ThrowIfNull(movimientosBanco);
        ArgumentNullException.ThrowIfNull(movimientosLibros);

        var rango = ConciliacionBancaria.ValidarPeriodo(periodo);
        if (rango.EsFallo)
        {
            return rango.Error;
        }

        var (_, desde, hasta) = rango.Valor;
        var movimientos = new HashSet<Guid>();
        foreach (var banco in movimientosBanco)
        {
            if (banco is null || banco.CuentaInstId != CuentaInstId || !movimientos.Add(banco.MovBancoId)
                || banco.Fecha < desde || banco.Fecha > hasta)
            {
                return Error.Funcional("E-TES-CONCILIACION-BANCO", "Verifique la cuenta, el período y la unicidad del movimiento bancario.");
            }
        }

        foreach (var linea in movimientosLibros)
        {
            if (linea is null || linea.FechaContable < desde || linea.FechaContable > hasta
                || linea.NaturalezaCuenta is not ("D" or "A")
                || linea.Debe.Centavos is < 0 or > Dinero.MaximoCentavos
                || linea.Haber.Centavos is < 0 or > Dinero.MaximoCentavos)
            {
                return Error.Funcional("E-TES-CONCILIACION-LIBROS", "Verifique el período, la naturaleza y los importes del libro mayor.");
            }
        }

        return CruzarMovimientos(movimientosBanco, movimientosLibros);
    }

    /// <summary>Determina las partidas conciliatorias entre movimientos bancarios y movimientos contables.</summary>
    public static IReadOnlyList<PartidaConciliatoria> CalcularPartidasConciliatorias(
        IReadOnlyList<MovimientoBancario> movimientosBanco,
        IReadOnlyList<MovimientoContableCuenta> movimientosLibros)
    {
        ArgumentNullException.ThrowIfNull(movimientosBanco);
        ArgumentNullException.ThrowIfNull(movimientosLibros);

        var resultado = CruzarMovimientos(movimientosBanco, movimientosLibros);
        return resultado.EsExito ? resultado.Valor : throw new OverflowException(resultado.Error.Mensaje);
    }

    private static Resultado<IReadOnlyList<PartidaConciliatoria>> CruzarMovimientos(
        IReadOnlyList<MovimientoBancario> movimientosBanco,
        IReadOnlyList<MovimientoContableCuenta> movimientosLibros)
    {
        var partidas = new List<PartidaConciliatoria>();
        var librosPorTransaccion = movimientosLibros
            .Where(static l => l.TransaccionId.HasValue)
            .GroupBy(static l => l.TransaccionId!.Value)
            .ToDictionary(static g => g.Key, static g => g.ToArray());

        var bancoPorTransaccion = movimientosBanco
            .Where(static m => m.TransaccionId.HasValue)
            .GroupBy(static m => m.TransaccionId!.Value)
            .ToDictionary(static g => g.Key, static g => g.Aggregate(
                (Int128)0, static (total, m) => total + m.ValorConSigno.Centavos));
        var conciliadas = new HashSet<Guid>();

        foreach (var mov in movimientosBanco)
        {
            if (!mov.TransaccionId.HasValue)
            {
                partidas.Add(new PartidaConciliatoria(
                    mov.MovBancoId,
                    null,
                    null,
                    mov.Tipo,
                    mov.Fecha,
                    mov.Valor,
                    mov.Referencia,
                    PartidaConciliatoria.CategoriaEnBancoNoContabilizado,
                    "Movimiento del estado de cuenta sin transacción contable vinculada."));
                continue;
            }

            if (!librosPorTransaccion.TryGetValue(mov.TransaccionId.Value, out var asientos) || asientos.Length == 0)
            {
                partidas.Add(new PartidaConciliatoria(
                    mov.MovBancoId,
                    mov.TransaccionId,
                    null,
                    mov.Tipo,
                    mov.Fecha,
                    mov.Valor,
                    mov.Referencia,
                    PartidaConciliatoria.CategoriaEnBancoNoContabilizado,
                    "Movimiento bancario cuya transacción no registra asiento aprobado en el período."));
                continue;
            }

            var id = mov.TransaccionId.Value;
            if (!conciliadas.Add(id))
            {
                continue;
            }

            var totalLibros = asientos.Aggregate((Int128)0, static (total, l) => total + l.MontoConSigno.Centavos);
            var diferencia = Int128.Abs(bancoPorTransaccion[id] - totalLibros);
            if (diferencia > Dinero.MaximoCentavos)
            {
                return Error.Funcional(ConciliacionBancaria.CodigoErrorDatos,
                    "La diferencia acumulada de una transacción excede el límite monetario permitido.");
            }

            if (diferencia != 0)
            {
                partidas.Add(new PartidaConciliatoria(
                    mov.MovBancoId,
                    mov.TransaccionId,
                    asientos[0].AsientoId,
                    mov.Tipo,
                    mov.Fecha,
                    Dinero.DeCentavos(checked((long)diferencia)),
                    mov.Referencia,
                    PartidaConciliatoria.CategoriaDiferenciaValor,
                    "Diferencia entre el valor del extracto bancario y el asiento contable aprobado."));
            }
        }

        foreach (var linea in movimientosLibros)
        {
            if (linea.TransaccionId.HasValue && conciliadas.Contains(linea.TransaccionId.Value))
            {
                continue;
            }

            partidas.Add(new PartidaConciliatoria(
                null,
                linea.TransaccionId,
                linea.AsientoId,
                "LIBROS",
                linea.FechaContable,
                linea.MontoConSigno.Abs(),
                linea.Referencia,
                PartidaConciliatoria.CategoriaEnLibrosNoEnBanco,
                "Movimiento contable aprobado pendiente de reflejo en el estado de cuenta bancario."));
        }

        return Resultado<IReadOnlyList<PartidaConciliatoria>>.Exito(partidas.AsReadOnly());
    }
}
