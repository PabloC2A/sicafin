using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.ContabilidadYNomina;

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
/// (<c>con_asiento_contable</c>, <c>R-05</c>, <c>SCRUM-83</c>).
/// </summary>
public sealed class AsientoContable
{
    private const long MontoMaximoCentavos = 999_999_999_999_999L;

    /// <summary>Identificador fijo del usuario técnico interno <c>sistema</c>.</summary>
    public static readonly Guid UsuarioSistemaId = Guid.Parse("4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1");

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
        HashRegistro = CalcularHash();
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
    public IReadOnlyList<LineaAsiento> Lineas => _lineas;

    /// <summary>Huella SHA-256 hex minúscula calculada sobre la cabecera inmutable del asiento.</summary>
    public string HashRegistro { get; private set; }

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

    /// <summary>Agrega una partida al debe del asiento mientras permanece en borrador.</summary>
    public Resultado Debitar(Guid cuentaContableId, Dinero monto, Guid? socioId = null, string? referencia = null) =>
        AgregarLinea(cuentaContableId, monto, Dinero.Cero, socioId, referencia);

    /// <summary>Agrega una partida al haber del asiento mientras permanece en borrador.</summary>
    public Resultado Acreditar(Guid cuentaContableId, Dinero monto, Guid? socioId = null, string? referencia = null) =>
        AgregarLinea(cuentaContableId, Dinero.Cero, monto, socioId, referencia);

    /// <summary>Aprueba un asiento en borrador que cumple partida doble y segregación de funciones.</summary>
    public Resultado Aprobar(Guid aprobadoPor)
    {
        if (Estado != EstadoAsiento.Borrador)
        {
            return Error.Funcional(CodigosError.Con002, "Solo se puede aprobar un asiento en estado borrador.");
        }

        if (aprobadoPor == Guid.Empty || !Cuadra)
        {
            return Error.Funcional(CodigosError.Con005, "El asiento debe cuadrar en partida doble y tener aprobador.");
        }

        if (Origen == OrigenAsiento.Manual && aprobadoPor == ElaboradoPor)
        {
            return Error.Funcional(CodigosError.Con006, "El asiento manual requiere la aprobación de una persona distinta.");
        }

        if (Origen == OrigenAsiento.Automatico && (ElaboradoPor != UsuarioSistemaId || aprobadoPor != UsuarioSistemaId))
        {
            return Error.Funcional(CodigosError.Con007, "Solo el usuario técnico sistema puede aprobar asientos automáticos.");
        }

        Estado = EstadoAsiento.Aprobado;
        AprobadoPor = aprobadoPor;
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
        HashRegistro = CalcularHash();
        return Resultado.Exito();
    }

    private string CalcularHash()
    {
        var texto = string.Join(
            '|',
            AsientoId.ToString("D", CultureInfo.InvariantCulture),
            Numero,
            PeriodoContableId.ToString("D", CultureInfo.InvariantCulture),
            Fecha.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            TipoCodigo,
            OrigenCodigo,
            Glosa,
            TotalDebe.Centavos.ToString(CultureInfo.InvariantCulture),
            TotalHaber.Centavos.ToString(CultureInfo.InvariantCulture),
            ElaboradoPor.ToString("D", CultureInfo.InvariantCulture),
            RevierteAsientoId?.ToString("D", CultureInfo.InvariantCulture) ?? string.Empty);

        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(texto)));
    }
}
