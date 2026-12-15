using System.Security.Cryptography;
using System.Text;
using SICAFIN.Dominio.Comun;



namespace SICAFIN.Dominio.Contabilidad;

/// <summary>Estado del ciclo de vida de un asiento contable (<c>con_asiento_contable.estado</c>).</summary>
public enum EstadoAsiento
{
    Borrador,
    Aprobado,
    Anulado,
}

/// <summary>Clasificación contable del asiento (<c>con_asiento_contable.tipo</c>).</summary>
public enum TipoAsiento
{
    Diario,
    Ajuste,
    Provision,
    Depreciacion,
    Cierre,
    Reverso,
}

/// <summary>Origen de generación del asiento (<c>con_asiento_contable.origen</c>).</summary>
public enum OrigenAsiento
{
    Automatico,
    Manual,
}

/// <summary>Partida individual de un asiento contable (<c>con_asiento_detalle</c>).</summary>
public sealed record LineaAsiento(
    Guid DetalleId,
    Guid CuentaContableId,
    Guid? SocioId,
    Dinero Debe,
    Dinero Haber,
    string? Referencia);

/// <summary>
/// Raíz de agregado del asiento contable con control de partida doble y segregación de funciones
/// (<c>con_asiento_contable</c>, <c>R-05</c>).
/// </summary>
public sealed class AsientoContable
{
    private const long MontoMaximoCentavos = Dinero.MaximoCentavos;

    /// <summary>Longitud máxima de glosa y justificaciones contables.</summary>
    public const int LongitudMaximaTexto = 2000;

    /// <summary>Identificador fijo del usuario técnico interno <c>sistema</c>.</summary>
    public static readonly Guid UsuarioSistemaId = ControlAcceso.Usuario.UsuarioSistemaId;

    private string? _hashRegistro;
    private readonly List<LineaAsiento> _lineas = [];

    private AsientoContable(
        Guid asientoId,
        string numero,
        Guid periodoContableId,
        DateOnly fecha,
        TipoAsiento tipo,
        OrigenAsiento origen,
        string glosa,
        Guid elaboradoPor,
        Guid? revierteAsientoId,
        string? motivoReverso)
    {
        AsientoId = asientoId;
        Numero = numero;
        PeriodoContableId = periodoContableId;
        Fecha = fecha;
        Tipo = tipo;
        Origen = origen;
        Glosa = glosa;
        Estado = EstadoAsiento.Borrador;
        ElaboradoPor = elaboradoPor;
        RevierteAsientoId = revierteAsientoId;
        MotivoReverso = motivoReverso;
        TotalDebe = Dinero.Cero;
        TotalHaber = Dinero.Cero;
    }

    private AsientoContable(
        Guid asientoId,
        string numero,
        Guid periodoContableId,
        DateOnly fecha,
        TipoAsiento tipo,
        OrigenAsiento origen,
        string glosa,
        EstadoAsiento estado,
        Guid elaboradoPor,
        Guid? aprobadoPor,
        Guid? revierteAsientoId,
        string? motivoReverso,
        Dinero totalDebe,
        Dinero totalHaber,
        string hashRegistro,
        IEnumerable<LineaAsiento> lineas)
    {
        AsientoId = asientoId;
        Numero = numero;
        PeriodoContableId = periodoContableId;
        Fecha = fecha;
        Tipo = tipo;
        Origen = origen;
        Glosa = glosa;
        Estado = estado;
        ElaboradoPor = elaboradoPor;
        AprobadoPor = aprobadoPor;
        RevierteAsientoId = revierteAsientoId;
        MotivoReverso = motivoReverso;
        TotalDebe = totalDebe;
        TotalHaber = totalHaber;
        _hashRegistro = hashRegistro;
        _lineas.AddRange(lineas);
    }

    /// <summary>Identificador único del asiento.</summary>
    public Guid AsientoId { get; }

    /// <summary>Número consecutivo único del asiento.</summary>
    public string Numero { get; }

    /// <summary>Periodo contable al que pertenece el asiento.</summary>
    public Guid PeriodoContableId { get; }

    /// <summary>Fecha contable del asiento.</summary>
    public DateOnly Fecha { get; }

    /// <summary>Tipo contable del asiento.</summary>
    public TipoAsiento Tipo { get; }

    /// <summary>Origen automático o manual del asiento.</summary>
    public OrigenAsiento Origen { get; }

    /// <summary>Descripción de la glosa del asiento.</summary>
    public string Glosa { get; }

    /// <summary>Estado actual del asiento.</summary>
    public EstadoAsiento Estado { get; private set; }

    /// <summary>Identificador del asiento original cuando este asiento es un reverso.</summary>
    public Guid? RevierteAsientoId { get; }

    /// <summary>Motivo obligatorio cuando el asiento revierte otro asiento aprobado.</summary>
    public string? MotivoReverso { get; }

    /// <summary>Usuario que elaboró el borrador del asiento.</summary>
    public Guid ElaboradoPor { get; }

    /// <summary>Usuario que aprobó el asiento.</summary>
    public Guid? AprobadoPor { get; private set; }

    /// <summary>Total acumulado en el debe.</summary>
    public Dinero TotalDebe { get; private set; }

    /// <summary>Total acumulado en el haber.</summary>
    public Dinero TotalHaber { get; private set; }

    /// <summary>Partidas de débito y crédito registradas en el asiento.</summary>
    public IReadOnlyList<LineaAsiento> Lineas => _lineas.AsReadOnly();

    /// <summary>Huella SHA-256 hex minúscula del asiento y sus partidas. Se conserva la huella histórica al reconstruir.</summary>
    public string HashRegistro => _hashRegistro ??= CalcularHuellaV2();

    /// <summary>Indica si la aprobación se registró bajo excepción <c>R-05</c> sin segunda persona.</summary>
    public bool ExcepcionSinSegundaPersona { get; private set; }

    /// <summary>Justificación persistida cuando se aprueba sin segunda persona (<c>R-05</c>).</summary>
    public string? JustificacionExcepcion { get; private set; }

    /// <summary>Indica si el asiento cumple partida doble con al menos dos líneas y monto positivo.</summary>
    public bool Cuadra
    {
        get
        {
            if (_lineas.Count < 2 || TotalDebe.Centavos <= 0 || TotalDebe != TotalHaber)
            {
                return false;
            }

            long sumaDebe = 0;
            long sumaHaber = 0;
            foreach (var linea in _lineas)
            {
                sumaDebe = checked(sumaDebe + linea.Debe.Centavos);
                sumaHaber = checked(sumaHaber + linea.Haber.Centavos);
            }

            return sumaDebe == TotalDebe.Centavos && sumaHaber == TotalHaber.Centavos;
        }
    }

    /// <summary>Representación textual de <see cref="Estado"/> para persistencia SQLite.</summary>
    public string EstadoCodigo => Estado switch
    {
        EstadoAsiento.Borrador => "BORRADOR",
        EstadoAsiento.Aprobado => "APROBADO",
        EstadoAsiento.Anulado => "ANULADO",
        _ => throw new InvalidOperationException("Estado de asiento no reconocido."),
    };

    /// <summary>Representación textual de <see cref="Tipo"/> para persistencia SQLite.</summary>
    public string TipoCodigo => Tipo switch
    {
        TipoAsiento.Diario => "DIARIO",
        TipoAsiento.Ajuste => "AJUSTE",
        TipoAsiento.Provision => "PROVISION",
        TipoAsiento.Depreciacion => "DEPRECIACION",
        TipoAsiento.Cierre => "CIERRE",
        TipoAsiento.Reverso => "REVERSO",
        _ => throw new InvalidOperationException("Tipo de asiento no reconocido."),
    };

    /// <summary>Representación textual de <see cref="Origen"/> para persistencia SQLite.</summary>
    public string OrigenCodigo => Origen switch
    {
        OrigenAsiento.Automatico => "AUTOMATICO",
        OrigenAsiento.Manual => "MANUAL",
        _ => throw new InvalidOperationException("Origen de asiento no reconocido."),
    };

    /// <summary>Crea un asiento nuevo en estado <see cref="EstadoAsiento.Borrador"/>.</summary>
    public static Resultado<AsientoContable> CrearBorrador(
        string numero,
        Guid periodoContableId,
        DateOnly fecha,
        TipoAsiento tipo,
        OrigenAsiento origen,
        string glosa,
        Guid elaboradoPor,
        Guid? asientoId = null,
        Guid? revierteAsientoId = null,
        string? motivoReverso = null)
    {
        if (string.IsNullOrWhiteSpace(numero) || numero.Trim().Length > 200)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Ingrese un número de asiento válido.");
        }

        if (string.IsNullOrWhiteSpace(glosa) || glosa.Trim().Length > 2000)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Ingrese una glosa válida para el asiento.");
        }

        if (periodoContableId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Seleccione un periodo contable válido.");
        }

        if (elaboradoPor == Guid.Empty)
        {
            return Error.Funcional(CodigosError.Seg001, "Se requiere un usuario autenticado para elaborar el asiento.");
        }

        if (origen == OrigenAsiento.Automatico && elaboradoPor != UsuarioSistemaId)
        {
            return Error.Funcional(CodigosError.Con007, "Solo el usuario técnico sistema puede emitir asientos automáticos.");
        }

        var motivoLimpio = string.IsNullOrWhiteSpace(motivoReverso) ? null : motivoReverso.Trim();
        if (motivoLimpio is { Length: > 2000 } ||
            (revierteAsientoId is null) != (motivoLimpio is null) ||
            (revierteAsientoId is null) != (tipo != TipoAsiento.Reverso))
        {
            return Error.Funcional(CodigosError.Con003, "Verifique los datos del reverso contable.");
        }

        var id = asientoId ?? Guid.CreateVersion7();
        if (id == Guid.Empty || id == revierteAsientoId)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador del asiento no es válido.");
        }

        return new AsientoContable(
            id,
            numero.Trim(),
            periodoContableId,
            fecha,
            tipo,
            origen,
            glosa.Trim(),
            elaboradoPor,
            revierteAsientoId,
            motivoLimpio);
    }

    /// <summary>Reconstruye un asiento contable persistido junto con sus partidas.</summary>
    public static AsientoContable Reconstruir(
        Guid asientoId,
        string numero,
        Guid periodoContableId,
        DateOnly fecha,
        TipoAsiento tipo,
        OrigenAsiento origen,
        string glosa,
        EstadoAsiento estado,
        Guid elaboradoPor,
        Guid? aprobadoPor,
        Guid? revierteAsientoId,
        string? motivoReverso,
        Dinero totalDebe,
        Dinero totalHaber,
        string hashRegistro,
        IEnumerable<LineaAsiento> lineas) =>
        new(
            asientoId,
            numero,
            periodoContableId,
            fecha,
            tipo,
            origen,
            glosa,
            estado,
            elaboradoPor,
            aprobadoPor,
            revierteAsientoId,
            motivoReverso,
            totalDebe,
            totalHaber,
            hashRegistro,
            lineas);

    /// <summary>Valida que el periodo contable esté abierto y contenga la fecha del asiento.</summary>
    public static Resultado ValidarFechaEnPeriodo(DateOnly fecha, int anioPeriodo, int mesPeriodo, bool periodoAbierto)
    {
        if (!periodoAbierto)
        {
            return Error.Funcional(CodigosError.Con008, "El periodo contable seleccionado no está abierto.");
        }

        if (fecha.Year != anioPeriodo || fecha.Month != mesPeriodo)
        {
            return Error.Funcional(
                CodigosError.Con017,
                "La fecha del asiento debe corresponder al año y mes del periodo contable abierto.");
        }

        return Resultado.Exito();
    }

    /// <summary>Valida que una cuenta contable acepte movimiento y esté vigente en la fecha del asiento.</summary>
    public static Resultado ValidarCuentaImputable(
        bool esMovimiento,
        DateOnly fechaAsiento,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta)
    {
        if (!esMovimiento)
        {
            return Error.Funcional(CodigosError.Con014, "La cuenta contable seleccionada no es una cuenta de movimiento.");
        }

        if (fechaAsiento < vigenteDesde || (vigenteHasta is { } hasta && fechaAsiento > hasta))
        {
            return Error.Funcional(CodigosError.Con013, "La cuenta contable seleccionada no está vigente en la fecha del asiento.");
        }

        return Resultado.Exito();
    }

    /// <summary>Convierte el código textual de tipo de asiento en <see cref="TipoAsiento"/>.</summary>
    public static Resultado<TipoAsiento> ParsearTipo(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "DIARIO" => TipoAsiento.Diario,
            "AJUSTE" => TipoAsiento.Ajuste,
            "PROVISION" => TipoAsiento.Provision,
            "DEPRECIACION" => TipoAsiento.Depreciacion,
            "CIERRE" => TipoAsiento.Cierre,
            "REVERSO" => TipoAsiento.Reverso,
            _ => Error.Funcional(CodigosError.PersistenciaValidacion, "El tipo de asiento contable no es válido."),
        };

    /// <summary>Convierte el código textual de estado en <see cref="EstadoAsiento"/>.</summary>
    public static Resultado<EstadoAsiento> ParsearEstado(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "BORRADOR" => EstadoAsiento.Borrador,
            "APROBADO" => EstadoAsiento.Aprobado,
            "ANULADO" => EstadoAsiento.Anulado,
            _ => Error.Funcional(CodigosError.Con002, "El estado del asiento contable no es válido."),
        };

    /// <summary>Convierte el código textual de origen en <see cref="OrigenAsiento"/>.</summary>
    public static Resultado<OrigenAsiento> ParsearOrigen(string? valor) =>
        (valor?.Trim().ToUpperInvariant()) switch
        {
            "AUTOMATICO" => OrigenAsiento.Automatico,
            "MANUAL" => OrigenAsiento.Manual,
            _ => Error.Funcional(CodigosError.PersistenciaValidacion, "El origen del asiento contable no es válido."),
        };

    /// <summary>Agrega una partida al debe del asiento mientras permanece en borrador.</summary>
    public Resultado Debitar(Guid cuentaContableId, Dinero monto, Guid? socioId = null, string? referencia = null) =>
        AgregarLinea(cuentaContableId, monto, Dinero.Cero, socioId, referencia);

    /// <summary>Agrega una partida al haber del asiento mientras permanece en borrador.</summary>
    public Resultado Acreditar(Guid cuentaContableId, Dinero monto, Guid? socioId = null, string? referencia = null) =>
        AgregarLinea(cuentaContableId, Dinero.Cero, monto, socioId, referencia);

    /// <summary>
    /// Aprueba un asiento en borrador que cumple partida doble y segregación de funciones (<c>R-05</c>).
    /// Cuando la institución no exige segunda persona, requiere una justificación para registrar la excepción.
    /// </summary>
    public Resultado Aprobar(Guid aprobadoPor, bool exigeSegundaPersona = true, string? justificacionExcepcion = null)
    {
        if (Estado != EstadoAsiento.Borrador)
        {
            return Error.Funcional(CodigosError.Con002, "Solo se puede aprobar un asiento en estado borrador.");
        }

        if (aprobadoPor == Guid.Empty || !Cuadra)
        {
            return Error.Funcional(CodigosError.Con005, "El asiento debe cuadrar en partida doble y tener aprobador.");
        }

        var excepcionSinSegundaPersona = false;
        string? justificacionLimpia = null;
        if (Origen == OrigenAsiento.Manual && aprobadoPor == ElaboradoPor)
        {
            if (exigeSegundaPersona)
            {
                return Error.Funcional(CodigosError.Con006, "El asiento manual requiere la aprobación de una persona distinta.");
            }

            justificacionLimpia = string.IsNullOrWhiteSpace(justificacionExcepcion) ? null : justificacionExcepcion.Trim();
            if (justificacionLimpia is null || justificacionLimpia.Length > LongitudMaximaTexto)
            {
                return Error.Funcional(
                    "E-CON-EXCEPCION-JUSTIFICACION",
                    "Ingrese una justificación válida para aprobar el asiento sin segunda persona (R-05).");
            }

            excepcionSinSegundaPersona = true;
        }

        if (Origen == OrigenAsiento.Automatico && (ElaboradoPor != UsuarioSistemaId || aprobadoPor != UsuarioSistemaId))
        {
            return Error.Funcional(CodigosError.Con007, "Solo el usuario técnico sistema puede aprobar asientos automáticos.");
        }

        Estado = EstadoAsiento.Aprobado;
        AprobadoPor = aprobadoPor;
        ExcepcionSinSegundaPersona = excepcionSinSegundaPersona;
        JustificacionExcepcion = justificacionLimpia;
        return Resultado.Exito();
    }

    /// <summary>
    /// Rechaza la aprobación de un asiento en borrador dejando el asiento en estado <see cref="EstadoAsiento.Borrador"/>
    /// para que pueda ser corregido.
    /// </summary>
    public Resultado Rechazar(Guid rechazadoPor, string motivo)
    {
        if (Estado != EstadoAsiento.Borrador)
        {
            return Error.Funcional(CodigosError.Con002, "Solo se puede rechazar un asiento que permanezca en estado borrador.");
        }

        if (rechazadoPor == Guid.Empty)
        {
            return Error.Funcional(CodigosError.Seg001, "Se requiere un usuario autenticado para rechazar el asiento.");
        }

        var motivoLimpio = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        if (motivoLimpio is null || motivoLimpio.Length > LongitudMaximaTexto)
        {
            return Error.Funcional(
                "E-CON-RECHAZO-MOTIVO",
                "Ingrese un motivo de rechazo válido para devolver el asiento a borrador.");
        }

        return Resultado.Exito();
    }

    /// <summary>
    /// Anula un asiento en estado <see cref="EstadoAsiento.Borrador"/>.
    /// Un asiento aprobado nunca se anula: se corrige mediante <see cref="Revertir"/>.
    /// </summary>
    public Resultado Anular(Guid anuladoPor, string motivo)
    {
        if (Estado != EstadoAsiento.Borrador)
        {
            return Error.Funcional(
                CodigosError.Con002,
                "Solo se puede anular un asiento en estado borrador; un asiento aprobado se corrige con su reverso.");
        }

        if (anuladoPor == Guid.Empty)
        {
            return Error.Funcional(CodigosError.Seg001, "Se requiere un usuario autenticado para anular el asiento.");
        }

        var motivoLimpio = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        if (motivoLimpio is null || motivoLimpio.Length > LongitudMaximaTexto)
        {
            return Error.Funcional(
                "E-CON-CORRECCION-MOTIVO",
                "Ingrese un motivo válido para anular el asiento en borrador.");
        }

        Estado = EstadoAsiento.Anulado;
        return Resultado.Exito();
    }

    /// <summary>
    /// Crea el asiento borrador de reverso en espejo para compensar un asiento en estado
    /// <see cref="EstadoAsiento.Aprobado"/>.
    /// </summary>
    public Resultado<AsientoContable> Revertir(
        string numeroReverso,
        Guid periodoContableId,
        DateOnly fechaReverso,
        Guid elaboradoPor,
        string motivo,
        string? glosa = null,
        Guid? reversoId = null)
    {
        if (Estado != EstadoAsiento.Aprobado)
        {
            return Error.Funcional(CodigosError.Con003, "Solo se puede revertir un asiento en estado aprobado.");
        }

        if (!Cuadra)
        {
            return Error.Funcional(
                CodigosError.Con004,
                "El asiento original no cumple partida doble válida para generar su reverso espejo.");
        }

        var motivoLimpio = string.IsNullOrWhiteSpace(motivo) ? null : motivo.Trim();
        if (motivoLimpio is null || motivoLimpio.Length > LongitudMaximaTexto)
        {
            return Error.Funcional(
                "E-CON-CORRECCION-MOTIVO",
                "Ingrese un motivo válido para revertir el asiento aprobado.");
        }

        string glosaFinal;
        if (string.IsNullOrWhiteSpace(glosa))
        {
            var compuesta = string.Concat("Reverso de asiento ", Numero, ": ", motivoLimpio);
            glosaFinal = compuesta.Length > LongitudMaximaTexto
                ? compuesta[..LongitudMaximaTexto]
                : compuesta;
        }
        else
        {
            glosaFinal = glosa.Trim();
        }

        var creacion = CrearBorrador(
            numeroReverso,
            periodoContableId,
            fechaReverso,
            TipoAsiento.Reverso,
            OrigenAsiento.Manual,
            glosaFinal,
            elaboradoPor,
            reversoId,
            revierteAsientoId: AsientoId,
            motivoReverso: motivoLimpio);
        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        var reverso = creacion.Valor;
        foreach (var linea in _lineas)
        {
            var resultadoLinea = linea.Debe.Centavos > 0
                ? reverso.Acreditar(linea.CuentaContableId, linea.Debe, linea.SocioId, linea.Referencia)
                : reverso.Debitar(linea.CuentaContableId, linea.Haber, linea.SocioId, linea.Referencia);
            if (resultadoLinea.EsFallo)
            {
                return resultadoLinea.Error;
            }
        }

        return reverso;
    }

    /// <summary>
    /// Verifica que este asiento de reverso sea espejo exacto del asiento <paramref name="original"/> aprobado
    /// (regla clase II equivalente a <c>trg_con_asiento_contable__reverso_espejo</c>).
    /// </summary>
    public Resultado ValidarEspejoDe(AsientoContable original)
    {
        ArgumentNullException.ThrowIfNull(original);

        if (RevierteAsientoId is null)
        {
            return Resultado.Exito();
        }

        if (RevierteAsientoId != original.AsientoId || original.Estado != EstadoAsiento.Aprobado)
        {
            return Error.Funcional(CodigosError.Con003, "Solo se puede revertir un asiento en estado aprobado.");
        }

        if (TotalDebe != original.TotalHaber || TotalHaber != original.TotalDebe)
        {
            return Error.Funcional(
                CodigosError.Con004,
                "El reverso debe tener las mismas cuentas y valores del original en sentido contrario.");
        }

        if (_lineas.Count != original._lineas.Count)
        {
            return Error.Funcional(
                CodigosError.Con004,
                "El reverso debe tener las mismas cuentas y valores del original en sentido contrario.");
        }

        var frecuencias = new Dictionary<(Guid CuentaContableId, Guid? SocioId, long Debe, long Haber), int>(_lineas.Count);
        foreach (var l in original._lineas)
        {
            var clave = (l.CuentaContableId, l.SocioId, Debe: l.Haber.Centavos, Haber: l.Debe.Centavos);
            frecuencias[clave] = frecuencias.TryGetValue(clave, out var count) ? count + 1 : 1;
        }

        foreach (var l in _lineas)
        {
            var clave = (l.CuentaContableId, l.SocioId, Debe: l.Debe.Centavos, Haber: l.Haber.Centavos);
            if (!frecuencias.TryGetValue(clave, out var restante) || restante == 0)
            {
                return Error.Funcional(
                    CodigosError.Con004,
                    "El reverso debe tener las mismas cuentas y valores del original en sentido contrario.");
            }

            if (restante == 1)
            {
                frecuencias.Remove(clave);
            }
            else
            {
                frecuencias[clave] = restante - 1;
            }
        }

        if (frecuencias.Count != 0)
        {
            return Error.Funcional(
                CodigosError.Con004,
                "El reverso debe tener las mismas cuentas y valores del original en sentido contrario.");
        }

        return Resultado.Exito();
    }

    private Resultado AgregarLinea(Guid cuentaContableId, Dinero debe, Dinero haber, Guid? socioId, string? referencia)
    {
        if (Estado != EstadoAsiento.Borrador)
        {
            return Error.Funcional(CodigosError.Con009, "Solo se pueden agregar partidas a un asiento en borrador.");
        }

        if (cuentaContableId == Guid.Empty || socioId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "Seleccione una cuenta contable válida.");
        }

        var monto = debe.Centavos > 0 ? debe.Centavos : haber.Centavos;
        if (monto <= 0 || monto > MontoMaximoCentavos)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El monto de cada partida debe ser positivo.");
        }

        var referenciaLimpia = string.IsNullOrWhiteSpace(referencia) ? null : referencia.Trim();
        if (referenciaLimpia is { Length: > 200 })
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "La referencia de la partida supera los 200 caracteres.");
        }

        var nuevoDebe = checked(TotalDebe.Centavos + debe.Centavos);
        var nuevoHaber = checked(TotalHaber.Centavos + haber.Centavos);
        if (nuevoDebe > MontoMaximoCentavos || nuevoHaber > MontoMaximoCentavos)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El total del asiento supera el límite permitido.");
        }

        _lineas.Add(new LineaAsiento(Guid.CreateVersion7(), cuentaContableId, socioId, debe, haber, referenciaLimpia));
        TotalDebe = Dinero.DeCentavos(nuevoDebe);
        TotalHaber = Dinero.DeCentavos(nuevoHaber);
        _hashRegistro = null;
        return Resultado.Exito();
    }

    /// <summary>
    /// Calcula la huella de los datos actuales en formato v2 sin sustituir la huella original.
    /// Una huella histórica de otro formato requiere su verificador de origen.
    /// </summary>
    public string CalcularHuellaV2()
    {
        // El prefijo de longitud de cada cadena evita ambigüedades incluso si la glosa contiene separadores.
        using var datos = new MemoryStream();
        using var escritor = new BinaryWriter(datos, Encoding.UTF8, leaveOpen: true);
        escritor.Write("SICAFIN.Asiento.v2");
        escritor.Write(AsientoId.ToByteArray());
        escritor.Write(Numero);
        escritor.Write(PeriodoContableId.ToByteArray());
        escritor.Write(Fecha.DayNumber);
        escritor.Write(TipoCodigo);
        escritor.Write(OrigenCodigo);
        escritor.Write(Glosa);
        escritor.Write(TotalDebe.Centavos);
        escritor.Write(TotalHaber.Centavos);
        escritor.Write(ElaboradoPor.ToByteArray());
        escritor.Write(RevierteAsientoId?.ToString("D") ?? string.Empty);
        escritor.Write(MotivoReverso ?? string.Empty);
        escritor.Write(_lineas.Count);
        foreach (var linea in _lineas.OrderBy(static l => l.DetalleId))
        {
            escritor.Write(linea.DetalleId.ToByteArray());
            escritor.Write(linea.CuentaContableId.ToByteArray());
            escritor.Write(linea.SocioId?.ToString("D") ?? string.Empty);
            escritor.Write(linea.Debe.Centavos);
            escritor.Write(linea.Haber.Centavos);
            escritor.Write(linea.Referencia ?? string.Empty);
        }

        escritor.Flush();
        return Convert.ToHexStringLower(SHA256.HashData(datos.GetBuffer().AsSpan(0, (int)datos.Length)));
    }
}
