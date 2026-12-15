using System.Diagnostics.CodeAnalysis;

using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.Contabilidad;

/// <summary>Proyección mínima de una transacción requerida para generar su asiento automático sin acoplar Contabilidad con Caja.</summary>
public readonly record struct DatosTransaccionContable(
    Guid TipoId,
    DateOnly FechaContable,
    Dinero Valor);

/// <summary>Periodo contable resuelto para contabilizar una operación.</summary>
public sealed record PeriodoContableContexto(
    Guid PeriodoContableId,
    int Anio,
    int Mes,
    bool EstaAbierto);

/// <summary>Partida monetaria solicitada para generar un asiento automático desde la matriz.</summary>
public sealed record PartidaAContabilizar(
    Dinero Monto,
    string? Componente = null,
    Guid? ProductoId = null,
    Guid? SegmentoId = null,
    string? EstadoCartera = null,
    Guid? SocioId = null,
    string? Referencia = null,
    Guid? CuentaDebeId = null,
    Guid? CuentaHaberId = null);

/// <summary>Datos de entrada requeridos por <see cref="GeneradorAsientos.Contabilizar"/>.</summary>
public sealed record SolicitudAsientoAutomatico(
    string NumeroAsiento,
    string Glosa,
    PeriodoContableContexto Periodo,
    IReadOnlyList<PartidaAContabilizar> Partidas,
    IReadOnlyList<MatrizContable> ReglasMatriz,
    TipoAsiento Tipo = TipoAsiento.Diario,
    IReadOnlyList<PartidaAContabilizar>? PartidasDebe = null);

/// <summary>
/// Servicio de dominio encargado de generar el borrador cuadrado del asiento automático
/// a partir de la matriz contable vigente.
/// </summary>
public sealed class GeneradorAsientos
{
    /// <summary>Construye el asiento automático en borrador y verifica su cuadre contra <paramref name="transaccion"/>.</summary>
    [SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "Servicio de dominio inyectable para generación de asientos contables.")]
    public Resultado<AsientoContable> Contabilizar(
        DatosTransaccionContable transaccion,
        SolicitudAsientoAutomatico solicitud)
    {
        ArgumentNullException.ThrowIfNull(solicitud);
        ArgumentNullException.ThrowIfNull(solicitud.Periodo);
        ArgumentNullException.ThrowIfNull(solicitud.Partidas);
        ArgumentNullException.ThrowIfNull(solicitud.ReglasMatriz);

        if (!solicitud.Periodo.EstaAbierto)
        {
            return Error.Funcional(CodigosError.Con008, "El periodo contable está cerrado y no admite nuevos asientos.");
        }

        if (transaccion.FechaContable.Year != solicitud.Periodo.Anio ||
            transaccion.FechaContable.Month != solicitud.Periodo.Mes)
        {
            return Error.Funcional(CodigosError.Con017, "La fecha contable de la operación no corresponde al periodo contable.");
        }

        if (solicitud.Partidas.Count == 0)
        {
            return Error.Funcional(CodigosError.Con005, "Se requiere al menos una partida para generar el asiento contable.");
        }

        long sumaPartidas = 0;
        foreach (var partida in solicitud.Partidas)
        {
            if (partida.Monto.Centavos <= 0)
            {
                return Error.Funcional(CodigosError.PersistenciaValidacion, "Toda partida del asiento debe tener un monto positivo.");
            }

            sumaPartidas = checked(sumaPartidas + partida.Monto.Centavos);
        }

        if (sumaPartidas != transaccion.Valor.Centavos)
        {
            return Error.Funcional(CodigosError.Con005, "La suma de las partidas no coincide con el valor de la transacción.");
        }

        var borrador = AsientoContable.CrearBorrador(
            solicitud.NumeroAsiento,
            solicitud.Periodo.PeriodoContableId,
            transaccion.FechaContable,
            solicitud.Tipo,
            OrigenAsiento.Automatico,
            solicitud.Glosa,
            AsientoContable.UsuarioSistemaId);
        if (borrador.EsFallo)
        {
            return borrador.Error;
        }

        var asiento = borrador.Valor;
        if (solicitud.PartidasDebe is { Count: > 0 } partidasDebe)
        {
            long sumaDebe = 0;
            foreach (var origen in partidasDebe)
            {
                if (origen.Monto.Centavos <= 0)
                {
                    return Error.Funcional(CodigosError.PersistenciaValidacion, "Toda partida del asiento debe tener un monto positivo.");
                }

                sumaDebe = checked(sumaDebe + origen.Monto.Centavos);
            }

            if (sumaDebe != transaccion.Valor.Centavos)
            {
                return Error.Funcional(CodigosError.Con005, "La suma de las partidas de origen no coincide con el valor de la transacción.");
            }

            foreach (var origen in partidasDebe)
            {
                var contexto = new ContextoMatrizContable(
                    transaccion.TipoId,
                    transaccion.FechaContable,
                    origen.Componente,
                    origen.ProductoId,
                    origen.SegmentoId,
                    origen.EstadoCartera);

                var regla = SeleccionarRegla(solicitud.ReglasMatriz, contexto);
                if (regla.EsFallo)
                {
                    return regla.Error;
                }

                var debito = asiento.Debitar(
                    origen.CuentaDebeId ?? regla.Valor.CuentaDebeId,
                    origen.Monto,
                    origen.SocioId,
                    origen.Referencia);
                if (debito.EsFallo)
                {
                    return debito.Error;
                }
            }

            foreach (var partida in solicitud.Partidas)
            {
                var contexto = new ContextoMatrizContable(
                    transaccion.TipoId,
                    transaccion.FechaContable,
                    partida.Componente,
                    partida.ProductoId,
                    partida.SegmentoId,
                    partida.EstadoCartera);

                var regla = SeleccionarRegla(solicitud.ReglasMatriz, contexto);
                if (regla.EsFallo)
                {
                    return regla.Error;
                }

                var credito = asiento.Acreditar(
                    partida.CuentaHaberId ?? regla.Valor.CuentaHaberId,
                    partida.Monto,
                    partida.SocioId,
                    partida.Referencia);
                if (credito.EsFallo)
                {
                    return credito.Error;
                }
            }
        }
        else
        {
            foreach (var partida in solicitud.Partidas)
            {
                var contexto = new ContextoMatrizContable(
                    transaccion.TipoId,
                    transaccion.FechaContable,
                    partida.Componente,
                    partida.ProductoId,
                    partida.SegmentoId,
                    partida.EstadoCartera);

                var regla = SeleccionarRegla(solicitud.ReglasMatriz, contexto);
                if (regla.EsFallo)
                {
                    return regla.Error;
                }

                var debito = asiento.Debitar(
                    partida.CuentaDebeId ?? regla.Valor.CuentaDebeId,
                    partida.Monto,
                    partida.SocioId,
                    partida.Referencia);
                if (debito.EsFallo)
                {
                    return debito.Error;
                }

                var credito = asiento.Acreditar(
                    partida.CuentaHaberId ?? regla.Valor.CuentaHaberId,
                    partida.Monto,
                    partida.SocioId,
                    partida.Referencia);
                if (credito.EsFallo)
                {
                    return credito.Error;
                }
            }
        }

        if (!asiento.Cuadra || asiento.TotalDebe != transaccion.Valor)
        {
            return Error.Funcional(CodigosError.Con005, "El asiento generado no cuadra con el valor de la transacción.");
        }

        return asiento;
    }

    /// <summary>
    /// Verifica la integridad de contabilización atómica a partir de las transacciones detectadas sin
    /// asiento aprobado equivalente.
    /// </summary>
    [SuppressMessage("Performance", "CA1822:Mark members as static",
        Justification = "Servicio de dominio inyectable para generación de asientos contables.")]
    public ResultadoIntegridadContable VerificarIntegridad(
        IReadOnlyList<TransaccionSinAsiento> transaccionesSinAsiento)
    {
        ArgumentNullException.ThrowIfNull(transaccionesSinAsiento);

        if (transaccionesSinAsiento.Count == 0)
        {
            return new ResultadoIntegridadContable(true, Array.Empty<TransaccionSinAsiento>());
        }

        var ordenadas = transaccionesSinAsiento
            .OrderBy(static t => t.FechaContable)
            .ThenBy(static t => t.Comprobante, StringComparer.Ordinal)
            .ThenBy(static t => t.TransaccionId)
            .ToArray();

        return new ResultadoIntegridadContable(false, ordenadas);
    }

    /// <summary>Resuelve la misma imputación para la intención de firma y el asiento definitivo.</summary>
    public static Resultado<MatrizContable> SeleccionarRegla(
        IReadOnlyList<MatrizContable> reglas,
        ContextoMatrizContable contexto)
    {
        ArgumentNullException.ThrowIfNull(reglas);
        ArgumentNullException.ThrowIfNull(contexto);
        var candidatas = reglas
            .Where(regla => regla.Aplica(contexto))
            .OrderByDescending(static regla => regla.Especificidad())
            .ThenByDescending(static regla => regla.VigenteDesde)
            .ToArray();

        if (candidatas.Length == 0)
        {
            return Error.Funcional(
                CodigosError.Con021,
                "No existe una regla vigente en la matriz contable para contabilizar esta operación.");
        }

        var elegida = candidatas[0];
        var especificidadMax = elegida.Especificidad();
        var ambigua = candidatas.Skip(1).Any(otra =>
            otra.Especificidad() == especificidadMax &&
            otra.VigenteDesde == elegida.VigenteDesde &&
            (otra.CuentaDebeId != elegida.CuentaDebeId || otra.CuentaHaberId != elegida.CuentaHaberId));

        if (ambigua)
        {
            return Error.Funcional(
                CodigosError.Con021,
                "Existen múltiples reglas ambiguas en la matriz contable para la misma operación.");
        }

        return elegida;
    }
}
