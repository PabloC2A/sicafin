using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Contabilidad;

public sealed class AsientoContable : AgregadoRaiz
{
    public int Numero { get; private set; }
    public TipoAsiento Tipo { get; private set; }
    public DateOnly Fecha { get; private set; }
    public string Detalle { get; private set; } = null!;
    public string? Beneficiario { get; private set; }
    public EstadoAsiento Estado { get; private set; }
    public DateTime? FechaPublicacion { get; private set; }
    public string Origen { get; private set; } = "MANUAL";
    public Guid? OrigenId { get; private set; }
    public bool EsReverso { get; private set; }
    public Guid? AsientoOrigenId { get; private set; }
    public bool EsReversado { get; private set; }
    public Guid? AsientoReversoId { get; private set; }
    /// <summary>Agrupa los asientos del mismo hecho económico
    /// (equiv. transaction_id de Fineract): p. ej. interés + su retención.</summary>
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
        string origen = "MANUAL",
        Guid? origenId = null,
        Guid? grupoTransaccionId = null)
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
            Origen = string.IsNullOrWhiteSpace(origen) ? "MANUAL" : origen.Trim(),
            OrigenId = origenId,
            GrupoTransaccionId = grupoTransaccionId,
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
    /// Crea el asiento de reverso (partidas invertidas). El nuevo asiento nace
    /// publicado: la corrección queda registrada en la misma operación.
    /// </summary>
    public AsientoContable Reversar(int nuevoNumero, DateOnly fecha, string motivo)
    {
        if (Estado != EstadoAsiento.Publicado)
            throw new DomainException("Solo se pueden reversar asientos publicados.");

        if (EsReversado)
            throw new DomainException("El asiento ya ha sido reversado previamente.");

        if (EsReverso)
            throw new DomainException("No se puede reversar un asiento de reverso.");

        if (string.IsNullOrWhiteSpace(motivo))
            throw new DomainException("El motivo del reverso es obligatorio.");

        var reverso = Crear(
            nuevoNumero,
            Tipo,
            fecha,
            $"Reverso asiento {Numero}: {motivo.Trim()}",
            Beneficiario,
            Origen,
            OrigenId);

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

