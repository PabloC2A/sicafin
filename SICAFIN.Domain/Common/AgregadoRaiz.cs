namespace SICAFIN.Domain.Common;

public abstract class AgregadoRaiz : EntidadBase
{
    private readonly List<IDominioEvento> _eventos = [];

    public IReadOnlyList<IDominioEvento> Eventos => _eventos.AsReadOnly();

    protected void AgregarEvento(IDominioEvento evento)
    {
        _eventos.Add(evento);
    }

    public void LimpiarEventos()
    {
        _eventos.Clear();
    }
}
