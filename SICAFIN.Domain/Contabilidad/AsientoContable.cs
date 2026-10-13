using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Contabilidad;

public sealed class AsientoContable : AgregadoRaiz
{
    /// <summary>Origen de los asientos que registra una persona; los demás llevan el código de la operación.</summary>
    public const string OrigenManual = "MANUAL";

    public int Numero { get; private set; }
    public TipoAsiento Tipo { get; private set; }
    public DateOnly Fecha { get; private set; }
    public string Detalle { get; private set; } = null!;
    public string? Beneficiario { get; private set; }
    public EstadoAsiento Estado { get; private set; }
    public DateTime? FechaPublicacion { get; private set; }
    public string Origen { get; private set; } = OrigenManual;
    public Guid? OrigenId { get; private set; }

    /// <summary>
    /// Agencia del asiento: decide contra qué cierre contable se valida. Los asientos
    /// anteriores a este dato no la tienen y se toman de la matriz.
    /// </summary>
    public Guid? SucursalId { get; private set; }

    /// <summary>
    /// ¿Lo registró una persona? Solo estos se reversan por esta vía; el de una operación se corrige deshaciendo la
    /// operación.
    /// </summary>
    public bool EsManual => Origen == OrigenManual;
    public bool EsReverso { get; private set; }
    public Guid? AsientoOrigenId { get; private set; }
    public bool EsReversado { get; private set; }
    public Guid? AsientoReversoId { get; private set; }
    /// <summary>Agrupa los asientos del mismo hecho económico: p. ej. interés + su retención.</summary>
    public Guid? GrupoTransaccionId { get; private set; }
    private readonly List<Partida> _partidas = [];

    public IReadOnlyList<Partida> Partidas => _partidas.AsReadOnly();

    private AsientoContable() { }

    public static AsientoContable Crear(
        int numero,
        TipoAsiento tipo,
        DateOnly fecha,
        string detalle,
        string? beneficiario = null,
        string origen = OrigenManual,
        Guid? origenId = null,
        Guid? grupoTransaccionId = null,
        Guid? sucursalId = null)
    {
        if (numero <= 0)
            throw new DomainException("El número de asiento debe ser mayor que cero.");

        if (string.IsNullOrWhiteSpace(detalle))
            throw new DomainException("El detalle del asiento es obligatorio.");

        return new AsientoContable
        {
            Numero = numero,
            Tipo = tipo,
            Fecha = fecha,
            Detalle = detalle.Trim(),
            Beneficiario = string.IsNullOrWhiteSpace(beneficiario) ? null : beneficiario.Trim(),
            Estado = EstadoAsiento.Borrador,
            Origen = string.IsNullOrWhiteSpace(origen) ? OrigenManual : origen.Trim(),
            OrigenId = origenId,
            GrupoTransaccionId = grupoTransaccionId,
            SucursalId = sucursalId,
            EsReverso = false
        };
    }

    public void AgregarPartida(string cuentaCodigo, decimal debe, decimal haber, string? descripcion = null)
    {
        ExigirBorrador();
        _partidas.Add(new Partida(cuentaCodigo, debe, haber, descripcion));
    }

    public decimal TotalDebe => Partidas.Sum(p => p.Debe);
    public decimal TotalHaber => Partidas.Sum(p => p.Haber);
    public bool EstaBalanceado => TotalDebe > 0 && TotalDebe == TotalHaber;

    public void Publicar()
    {
        ExigirBorrador();

        if (!Partidas.Any(p => p.Debe > 0) || !Partidas.Any(p => p.Haber > 0))
            throw new DomainException("El asiento debe tener al menos una partida al debe y una al haber.");

        if (!EstaBalanceado)
            throw new DomainException(
                $"El asiento no balancea: debe {TotalDebe:N2} vs haber {TotalHaber:N2}.");

        Estado = EstadoAsiento.Publicado;
        FechaPublicacion = DateTime.UtcNow;
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.AsientoPublicado(Id, Numero, Fecha));
    }

    /// <summary>
    /// Falla con el motivo por el que el asiento no admite reverso. Quien reversa lo consulta antes que el cierre
    /// contable: el asiento de una operación no se reversa por esta vía aunque su fecha esté abierta.
    /// </summary>
    public void ExigirReversable()
    {
        if (Estado != EstadoAsiento.Publicado)
            throw new DomainException("Solo se pueden reversar asientos publicados.");

        if (!EsManual)
            throw new DomainException(
                $"El asiento {Numero} lo generó la operación {Origen}: solo se reversan los asientos manuales; " +
                "ese se corrige deshaciendo la operación.");

        if (EsReversado)
            throw new DomainException("El asiento ya ha sido reversado previamente.");
    }

    /// <summary>
    /// Crea el asiento de reverso (partidas invertidas) en <paramref name="fecha"/>, la fecha operativa en que se
    /// detecta y corrige el error: un libro cerrado no se reescribe, así que la corrección se asienta en el día
    /// abierto y deja la referencia al asiento original. El nuevo asiento nace publicado y es manual, así que se
    /// puede reversar a su vez: es lo que permite deshacer un reverso hecho por error.
    /// </summary>
    public AsientoContable Reversar(int nuevoNumero, string motivo, DateOnly fecha)
    {
        ExigirReversable();

        if (string.IsNullOrWhiteSpace(motivo))
            throw new DomainException("El motivo del reverso es obligatorio.");

        if (fecha < Fecha)
            throw new DomainException("El reverso no puede fecharse antes del asiento que corrige.");

        var reverso = Crear(
            nuevoNumero,
            Tipo,
            fecha,
            $"Reverso asiento {Numero}: {motivo.Trim()}",
            Beneficiario,
            Origen,
            OrigenId,
            sucursalId: SucursalId);

        foreach (var p in Partidas)
            reverso.AgregarPartida(p.CuentaCodigo, p.Haber, p.Debe, p.Descripcion);

        reverso.EsReverso = true;
        reverso.AsientoOrigenId = Id;
        reverso.Publicar();

        EsReversado = true;
        AsientoReversoId = reverso.Id;
        ModificadoEn = DateTime.UtcNow;

        return reverso;
    }

    private void ExigirBorrador()
    {
        if (Estado != EstadoAsiento.Borrador)
            throw new DomainException("El asiento publicado es inmutable; use un reverso para corregir.");
    }
}

