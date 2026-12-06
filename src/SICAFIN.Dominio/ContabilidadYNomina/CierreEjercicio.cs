using System.Numerics;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.ContabilidadYNomina;

/// <summary>Base de reparto aprobada por la asamblea para distribuir excedentes entre socios (<c>con_distribucion_excedente.base</c>).</summary>
public enum BaseRepartoExcedente
{
    AhorroPromedio,
    InteresesPagados,
}

/// <summary>Origen de la reserva legal constituida (<c>con_reserva_legal.origen</c>).</summary>
public enum OrigenReservaLegal
{
    Excedente,
    Donacion,
    Legado,
}

/// <summary>Saldo neto acumulado en el ejercicio de una cuenta de resultados (grupos <c>4</c> o <c>5</c>).</summary>
public sealed record SaldoCuentaResultado(
    Guid CuentaContableId,
    string Codigo,
    string Naturaleza,
    Dinero SaldoNeto);

/// <summary>Saldo neto al cierre del ejercicio de una cuenta patrimonial/balance (grupos <c>1</c>, <c>2</c> o <c>3</c>).</summary>
public sealed record SaldoCuentaPatrimonial(
    Guid CuentaContableId,
    string Codigo,
    string Naturaleza,
    Dinero SaldoNeto);

/// <summary>Base individual de un socio para calcular su participación en el reparto de excedentes.</summary>
public sealed record BaseSocioExcedente(Guid SocioId, Dinero BaseSocio);

/// <summary>Reserva legal irrepartible asignada sobre los excedentes (<c>con_reserva_legal</c>).</summary>
public sealed record ReservaLegal(
    Guid ReservaId,
    Guid CierreId,
    Tasa PctExcedente,
    Dinero Valor,
    OrigenReservaLegal Origen,
    Guid AsientoId)
{
    /// <summary>Representación literal del origen en SQLite.</summary>
    public string OrigenSqlite => Origen switch
    {
        OrigenReservaLegal.Excedente => "EXCEDENTE",
        OrigenReservaLegal.Donacion => "DONACION",
        OrigenReservaLegal.Legado => "LEGADO",
        _ => throw new InvalidOperationException($"Origen de reserva no soportado: {Origen}."),
    };
}

/// <summary>Participación individual calculada al centavo para un socio (<c>con_excedente_socio</c>).</summary>
public sealed record ExcedenteSocio(
    Guid DistribucionId,
    Guid SocioId,
    Dinero BaseSocio,
    Dinero Valor,
    Guid? TransaccionId = null);

/// <summary>Distribución aprobada de excedentes entre socios (<c>con_distribucion_excedente</c>).</summary>
public sealed record DistribucionExcedente(
    Guid DistribucionId,
    Guid CierreId,
    Dinero Monto,
    BaseRepartoExcedente Base,
    Guid? ResolucionId,
    IReadOnlyList<ExcedenteSocio> DetalleSocios)
{
    /// <summary>Representación literal de la base en SQLite.</summary>
    public string BaseSqlite => Base switch
    {
        BaseRepartoExcedente.AhorroPromedio => "AHORRO_PROMEDIO",
        BaseRepartoExcedente.InteresesPagados => "INTERESES_PAGADOS",
        _ => throw new InvalidOperationException($"Base de reparto no soportada: {Base}."),
    };
}

/// <summary>
/// Entidad raíz de agregado del cierre anual del ejercicio contable (<c>con_cierre_ejercicio</c>, <c>SCRUM-114</c>).
/// Diferencia <c>excedente_socios</c> de <c>utilidad_terceros</c> conforme al Art. 50 de la LOEPS,
/// constituye el Fondo Irrepartible de Reserva Legal y distribuye el remanente proporcionalmente al centavo.
/// </summary>
public sealed class CierreEjercicio
{
    private const long MontoMaximoCentavos = 999_999_999_999_999L;

    private CierreEjercicio(
        Guid cierreId,
        Guid ejercicioId,
        Dinero resultado,
        Dinero excedenteSocios,
        Dinero utilidadTerceros,
        bool esExcedente,
        Guid? resolucionAsambleaId,
        Guid? auditoriaControlId,
        bool aprobado,
        ReservaLegal? reservaLegal,
        DistribucionExcedente? distribucionExcedente)
    {
        CierreId = cierreId;
        EjercicioId = ejercicioId;
        Resultado = resultado;
        ExcedenteSocios = excedenteSocios;
        UtilidadTerceros = utilidadTerceros;
        EsExcedente = esExcedente;
        ResolucionAsambleaId = resolucionAsambleaId;
        AuditoriaControlId = auditoriaControlId;
        Aprobado = aprobado;
        ReservaLegal = reservaLegal;
        DistribucionExcedente = distribucionExcedente;
    }

    /// <summary>Identificador único del cierre de ejercicio.</summary>
    public Guid CierreId { get; }

    /// <summary>Identificador del ejercicio contable cerrado.</summary>
    public Guid EjercicioId { get; }

    /// <summary>Resultado neto del ejercicio (<c>ExcedenteSocios + UtilidadTerceros</c>).</summary>
    public Dinero Resultado { get; }

    /// <summary>Resultado neto proveniente de operaciones con socios.</summary>
    public Dinero ExcedenteSocios { get; }

    /// <summary>Resultado neto proveniente de operaciones con terceros.</summary>
    public Dinero UtilidadTerceros { get; }

    /// <summary>Indica si el ejercicio cerró con excedente neto (<see cref="Resultado"/> positivo).</summary>
    public bool EsExcedente { get; }

    /// <summary>Resolución de asamblea general que aprobó el cierre y distribución.</summary>
    public Guid? ResolucionAsambleaId { get; private set; }

    /// <summary>Informe o auditoría del órgano de control previo a la resolución.</summary>
    public Guid? AuditoriaControlId { get; private set; }

    /// <summary>Indica si el cierre ya fue aprobado formalmente.</summary>
    public bool Aprobado { get; private set; }

    /// <summary>Reserva legal constituida sobre los excedentes de socios, cuando aplica.</summary>
    public ReservaLegal? ReservaLegal { get; private set; }

    /// <summary>Distribución de excedentes entre socios, cuando aplica.</summary>
    public DistribucionExcedente? DistribucionExcedente { get; private set; }

    /// <summary>
    /// Monto base de operaciones con socios disponible para reserva legal y distribución:
    /// nunca supera el resultado neto total de la entidad y es cero en pérdida o cuando no hay excedente de socios.
    /// </summary>
    public Dinero ExcedenteBaseSocios =>
        !EsExcedente || ExcedenteSocios.Centavos <= 0
            ? Dinero.Cero
            : Dinero.DeCentavos(Math.Min(ExcedenteSocios.Centavos, Resultado.Centavos));

    /// <summary>Crea un nuevo cierre de ejercicio diferenciando operaciones con socios y terceros.</summary>
    public static Resultado<CierreEjercicio> Crear(
        Guid ejercicioId,
        Dinero excedenteSocios,
        Dinero utilidadTerceros,
        Guid? cierreId = null)
    {
        if (ejercicioId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador del ejercicio contable es obligatorio.");
        }

        var id = cierreId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador del cierre de ejercicio no es válido.");
        }

        long resultadoCentavos;
        try
        {
            resultadoCentavos = checked(excedenteSocios.Centavos + utilidadTerceros.Centavos);
        }
        catch (OverflowException)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El resultado del ejercicio excede el límite permitido.");
        }

        if (Math.Abs(excedenteSocios.Centavos) > MontoMaximoCentavos ||
            Math.Abs(utilidadTerceros.Centavos) > MontoMaximoCentavos ||
            Math.Abs(resultadoCentavos) > MontoMaximoCentavos)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Los montos del cierre de ejercicio superan el límite permitido.");
        }

        var esExcedente = resultadoCentavos > 0;
        return new CierreEjercicio(
            id,
            ejercicioId,
            Dinero.DeCentavos(resultadoCentavos),
            excedenteSocios,
            utilidadTerceros,
            esExcedente,
            resolucionAsambleaId: null,
            auditoriaControlId: null,
            aprobado: false,
            reservaLegal: null,
            distribucionExcedente: null);
    }

    /// <summary>Rehidrata un cierre de ejercicio persistido.</summary>
    public static Resultado<CierreEjercicio> Rehidratar(
        Guid cierreId,
        Guid ejercicioId,
        Dinero resultado,
        Dinero excedenteSocios,
        Dinero utilidadTerceros,
        bool esExcedente,
        Guid? resolucionAsambleaId,
        Guid? auditoriaControlId,
        ReservaLegal? reservaLegal = null,
        DistribucionExcedente? distribucionExcedente = null)
    {
        if (cierreId == Guid.Empty || ejercicioId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Los identificadores del cierre de ejercicio no son válidos.");
        }

        if (resultado.Centavos != checked(excedenteSocios.Centavos + utilidadTerceros.Centavos))
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El resultado del cierre no coincide con la suma de excedente de socios y utilidad de terceros.");
        }

        return new CierreEjercicio(
            cierreId,
            ejercicioId,
            resultado,
            excedenteSocios,
            utilidadTerceros,
            esExcedente,
            resolucionAsambleaId,
            auditoriaControlId,
            aprobado: true,
            reservaLegal,
            distribucionExcedente);
    }

    /// <summary>Convierte el código textual de base de reparto en <see cref="BaseRepartoExcedente"/>.</summary>
    public static Resultado<BaseRepartoExcedente> ParsearBaseReparto(string? codigo) =>
        (codigo?.Trim().ToUpperInvariant()) switch
        {
            "AHORRO_PROMEDIO" => BaseRepartoExcedente.AhorroPromedio,
            "INTERESES_PAGADOS" => BaseRepartoExcedente.InteresesPagados,
            _ => Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "La base de reparto debe ser AHORRO_PROMEDIO o INTERESES_PAGADOS."),
        };

    /// <summary>Convierte el código textual de origen de reserva en <see cref="OrigenReservaLegal"/>.</summary>
    public static Resultado<OrigenReservaLegal> ParsearOrigenReserva(string? codigo) =>
        (codigo?.Trim().ToUpperInvariant()) switch
        {
            "EXCEDENTE" => OrigenReservaLegal.Excedente,
            "DONACION" => OrigenReservaLegal.Donacion,
            "LEGADO" => OrigenReservaLegal.Legado,
            _ => Error.Funcional(
                CodigosError.PersistenciaValidacion,
                "El origen de la reserva legal debe ser EXCEDENTE, DONACION o LEGADO."),
        };

    /// <summary>
    /// Asigna el Fondo Irrepartible de Reserva Legal antes de cualquier distribución (<c>CA-2</c>, <c>CA-4</c>),
    /// validando que el porcentaje aprobado cumpla el mínimo parametrizado (<c>RESERVA_EXCEDENTES_PCT</c>).
    /// </summary>
    public Resultado<ReservaLegal> AsignarReserva(
        Tasa pctReserva,
        Tasa pctMinimoParametrizado,
        Guid asientoId,
        OrigenReservaLegal origen = OrigenReservaLegal.Excedente,
        Guid? reservaId = null)
    {
        if (Aprobado)
        {
            return Error.Funcional("E-CON-CIERRE-APROBADO", "El cierre del ejercicio ya fue aprobado y es inmutable.");
        }

        if (!EsExcedente || ExcedenteBaseSocios.Centavos <= 0)
        {
            return Error.Funcional(
                "E-CON-PERDIDA-SIN-REPARTO",
                "No se asigna reserva legal ni reparto cuando el ejercicio no registra excedente de socios.");
        }

        if (pctMinimoParametrizado < Tasa.Cero || pctMinimoParametrizado > Tasa.DePorcentaje(100m))
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El porcentaje normativo de reserva legal no es válido.");
        }

        if (pctReserva < Tasa.Cero || pctReserva > Tasa.DePorcentaje(100m))
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El porcentaje de reserva legal debe estar entre 0 % y 100 %.");
        }

        if (pctReserva < pctMinimoParametrizado)
        {
            return Error.Funcional(
                "E-CON-RESERVA-MINIMA",
                "El porcentaje de reserva legal aprobado no puede ser inferior al parámetro normativo vigente.");
        }

        if (asientoId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El asiento contable de la reserva legal es obligatorio.");
        }

        var id = reservaId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador de la reserva legal no es válido.");
        }

        var valor = ExcedenteBaseSocios.AplicarTasa(pctReserva);
        var reserva = new ReservaLegal(id, CierreId, pctReserva, valor, origen, asientoId);
        ReservaLegal = reserva;
        DistribucionExcedente = null;
        return reserva;
    }

    /// <summary>
    /// Distribuye el excedente remanente después de la reserva legal en proporción exacta a la base
    /// de cada socio al centavo, asignando la diferencia de redondeo para que la suma sea exacta (<c>CA-3</c>).
    /// </summary>
    public Resultado<DistribucionExcedente> Distribuir(
        BaseRepartoExcedente baseReparto,
        IReadOnlyList<BaseSocioExcedente> basesSocios,
        Guid? resolucionId,
        Guid? distribucionId = null)
    {
        ArgumentNullException.ThrowIfNull(basesSocios);

        if (Aprobado)
        {
            return Error.Funcional("E-CON-CIERRE-APROBADO", "El cierre del ejercicio ya fue aprobado y es inmutable.");
        }

        if (!EsExcedente || ExcedenteBaseSocios.Centavos <= 0)
        {
            return Error.Funcional(
                "E-CON-PERDIDA-SIN-REPARTO",
                "Si el resultado es pérdida o sin excedente de socios no procede reparto.");
        }

        if (ReservaLegal is null)
        {
            return Error.Funcional(
                "E-CON-RESERVA-REQUERIDA",
                "Debe constituir la reserva legal antes de distribuir excedentes.");
        }

        if (resolucionId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador de la resolución de asamblea no es válido.");
        }

        var id = distribucionId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador de la distribución no es válido.");
        }

        var sociosVistos = new HashSet<Guid>();
        foreach (var item in basesSocios)
        {
            if (item.SocioId == Guid.Empty)
            {
                return Error.Funcional(CodigosError.PersistenciaValidacion, "Cada socio de la distribución debe tener un identificador válido.");
            }

            if (item.BaseSocio.Centavos < 0)
            {
                return Error.Funcional(CodigosError.PersistenciaValidacion, "La base de reparto de un socio no puede ser negativa.");
            }

            if (!sociosVistos.Add(item.SocioId))
            {
                return Error.Funcional(CodigosError.PersistenciaValidacion, "Existen socios duplicados en la base de reparto de excedentes.");
            }
        }

        var montoADistribuir = checked(ExcedenteBaseSocios.Centavos - ReservaLegal.Valor.Centavos);
        if (montoADistribuir <= 0)
        {
            var vacia = new DistribucionExcedente(id, CierreId, Dinero.Cero, baseReparto, resolucionId, []);
            DistribucionExcedente = vacia;
            return vacia;
        }

        if (resolucionId is null)
        {
            return Error.Funcional(
                "E-CON-RESOLUCION-ASAMBLEA",
                "La distribución de excedentes requiere una resolución aprobada por la asamblea general.");
        }

        var basesPositivas = basesSocios.Where(static b => b.BaseSocio.Centavos > 0).ToArray();
        if (basesPositivas.Length == 0)
        {
            return Error.Funcional(
                "E-CON-BASE-DISTRIBUCION",
                "No existen socios con base positiva para distribuir el excedente.");
        }

        var sumaBases = BigInteger.Zero;
        foreach (var b in basesPositivas)
        {
            sumaBases += b.BaseSocio.Centavos;
        }

        var valores = new long[basesPositivas.Length];
        var residuos = new (int Indice, BigInteger Residuo, long Base, Guid SocioId)[basesPositivas.Length];
        long sumaAsignada = 0;

        for (var i = 0; i < basesPositivas.Length; i++)
        {
            var baseSocio = basesPositivas[i].BaseSocio.Centavos;
            var numerador = new BigInteger(montoADistribuir) * baseSocio;
            var (cociente, residuo) = BigInteger.DivRem(numerador, sumaBases);
            if ((residuo << 1) >= sumaBases)
            {
                cociente += BigInteger.One;
            }

            var valor = checked((long)cociente);
            valores[i] = valor;
            sumaAsignada = checked(sumaAsignada + valor);
            residuos[i] = (i, residuo, baseSocio, basesPositivas[i].SocioId);
        }

        var diferencia = montoADistribuir - sumaAsignada;
        if (diferencia > 0)
        {
            // Se asigna 1 centavo adicional empezando por los residuos más cercanos al siguiente entero.
            Array.Sort(residuos, static (a, b) =>
            {
                var cmpResiduo = b.Residuo.CompareTo(a.Residuo);
                if (cmpResiduo != 0)
                {
                    return cmpResiduo;
                }

                var cmpBase = b.Base.CompareTo(a.Base);
                return cmpBase != 0 ? cmpBase : a.SocioId.CompareTo(b.SocioId);
            });

            var restante = diferencia;
            for (var i = 0; i < residuos.Length && restante > 0; i++)
            {
                valores[residuos[i].Indice]++;
                restante--;
            }
        }
        else if (diferencia < 0)
        {
            // Se resta 1 centavo empezando por quienes recibieron redondeo por exceso con menor residuo.
            Array.Sort(residuos, static (a, b) =>
            {
                var cmpResiduo = a.Residuo.CompareTo(b.Residuo);
                if (cmpResiduo != 0)
                {
                    return cmpResiduo;
                }

                var cmpBase = a.Base.CompareTo(b.Base);
                return cmpBase != 0 ? cmpBase : b.SocioId.CompareTo(a.SocioId);
            });

            var exceso = -diferencia;
            for (var i = 0; i < residuos.Length && exceso > 0; i++)
            {
                var idx = residuos[i].Indice;
                if (valores[idx] > 0)
                {
                    valores[idx]--;
                    exceso--;
                }
            }
        }

        var detalle = new ExcedenteSocio[basesPositivas.Length];
        for (var i = 0; i < basesPositivas.Length; i++)
        {
            detalle[i] = new ExcedenteSocio(
                id,
                basesPositivas[i].SocioId,
                basesPositivas[i].BaseSocio,
                Dinero.DeCentavos(valores[i]));
        }

        var distribucion = new DistribucionExcedente(
            id,
            CierreId,
            Dinero.DeCentavos(montoADistribuir),
            baseReparto,
            resolucionId,
            detalle);

        DistribucionExcedente = distribucion;
        return distribucion;
    }

    /// <summary>
    /// Aprueba formalmente el cierre de ejercicio con su resolución de asamblea y auditoría de control (<c>CA-1</c>, <c>CA-4</c>).
    /// </summary>
    public Resultado Aprobar(Guid? resolucionAsambleaId, Guid? auditoriaControlId = null)
    {
        if (Aprobado)
        {
            return Error.Funcional("E-CON-CIERRE-APROBADO", "El cierre del ejercicio ya fue aprobado.");
        }

        if (resolucionAsambleaId == Guid.Empty || auditoriaControlId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Los identificadores de resolución y auditoría no son válidos.");
        }

        if (EsExcedente && ExcedenteBaseSocios.Centavos > 0)
        {
            if (ReservaLegal is null)
            {
                return Error.Funcional(
                    "E-CON-RESERVA-REQUERIDA",
                    "Debe asignar la reserva legal antes de aprobar el cierre con excedentes.");
            }

            var remanente = checked(ExcedenteBaseSocios.Centavos - ReservaLegal.Valor.Centavos);
            if (remanente > 0 && DistribucionExcedente is null)
            {
                return Error.Funcional(
                    "E-CON-DISTRIBUCION-REQUERIDA",
                    "Debe calcular la distribución del excedente remanente antes de aprobar el cierre.");
            }

            if (DistribucionExcedente is { Monto.Centavos: > 0 } && resolucionAsambleaId is null)
            {
                return Error.Funcional(
                    "E-CON-RESOLUCION-ASAMBLEA",
                    "Se requiere la resolución de la asamblea general para aprobar la distribución de excedentes.");
            }
        }
        else if (ReservaLegal is not null || DistribucionExcedente is not null)
        {
            return Error.Funcional(
                "E-CON-PERDIDA-SIN-REPARTO",
                "Cuando el resultado es pérdida o sin excedente no debe registrarse reserva ni distribución.");
        }

        ResolucionAsambleaId = resolucionAsambleaId;
        AuditoriaControlId = auditoriaControlId;
        Aprobado = true;
        return Comun.Resultado.Exito();
    }
}
