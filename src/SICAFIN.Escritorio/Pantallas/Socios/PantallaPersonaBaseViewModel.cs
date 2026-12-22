using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Coordina la selección de persona y la navegación entre operaciones de Socios.</summary>
public abstract class PantallaPersonaBaseViewModel : PantallaEscrituraViewModel, IPantalla, IPantallaConIntencionSocios
{
    private int _revisionBusqueda;
    private CancellationTokenSource? _busquedaCts;
    private string? _documentoConfirmado;

    internal PantallaPersonaBaseViewModel(CanalServicio canal) : base(canal)
    {
        Buscador = new BuscadorSocioPredictivoViewModel(canal, ConfirmarSeleccionAsync, BuscarTextoAsync);
        PropertyChanged += (_, cambio) =>
        {
            if (cambio.PropertyName == nameof(PuedeEditar))
            {
                OnPropertyChanged(nameof(PuedeBuscarPersona));
            }
        };
        Buscador.PropertyChanged += (_, cambio) =>
        {
            if (cambio.PropertyName == nameof(Buscador.Texto))
            {
                // El borrador nuevo invalida una consulta anterior aunque todavía no se haya confirmado.
                _revisionBusqueda++;
                CancelarBusqueda();
                if (!string.Equals(Buscador.Texto, _documentoConfirmado, StringComparison.Ordinal))
                {
                    _documentoConfirmado = null;
                    InvalidarSeleccionPorEdicion();
                }
            }
        };
    }

    public abstract string Titulo { get; }
    public string Modulo => "Socios";
    public abstract IReadOnlyList<string> Permisos { get; }
    public BuscadorSocioPredictivoViewModel Buscador { get; }

    /// <summary>Permite corregir una búsqueda en curso sin habilitar la edición de datos.</summary>
    public bool PuedeBuscarPersona => PuedeEditar || CapturaHabilitada && BusquedaPersonaEnCurso;

    protected virtual bool BusquedaPersonaEnCurso => _busquedaCts is not null;

    internal abstract DestinoSocios Destino { get; }

    DestinoSocios IPantallaConIntencionSocios.DestinoSocios => Destino;
    Func<DestinoSocios, OpcionBusquedaSocio?, Task>? IPantallaConIntencionSocios.SolicitarNavegacionSocios { get; set; }

    Task IPantallaConIntencionSocios.AplicarIntencionSociosAsync(IntencionSocios intencion) =>
        ConfirmarSeleccionAsync(intencion.Socio);

    internal Task NavegarAsync(DestinoSocios destino, OpcionBusquedaSocio? socio = null) =>
        ((IPantallaConIntencionSocios)this).SolicitarNavegacionSocios?.Invoke(destino, socio) ?? Task.CompletedTask;

    protected abstract Task SeleccionarSocioAsync(OpcionBusquedaSocio opcion);
    protected virtual void InvalidarSeleccionPorEdicion() { }

    protected void MostrarDocumentoConfirmado(string documento)
    {
        _documentoConfirmado = documento;
        Buscador.Texto = documento;
    }

    private Task ConfirmarSeleccionAsync(OpcionBusquedaSocio opcion)
    {
        _revisionBusqueda++;
        CancelarBusqueda();
        _documentoConfirmado = opcion.Identificacion;
        return SeleccionarSocioAsync(opcion);
    }

    protected override void AlCambiarUsuario()
    {
        CancelarBusqueda();
        _documentoConfirmado = null;
        base.AlCambiarUsuario();
    }

    protected override void AlLiberar()
    {
        CancelarBusqueda();
        _documentoConfirmado = null;
        base.AlLiberar();
    }

    private bool EsBusquedaVigente(int version, int revision) =>
        revision == _revisionBusqueda && EsSesionVigente(version) && CapturaHabilitada;

    protected virtual Task? ResolverBusquedaDirecta(string texto) => null;

    private async Task BuscarTextoAsync(string texto)
    {
        CancelarBusqueda();
        var revision = ++_revisionBusqueda;
        if (!PuedeEditar || string.IsNullOrWhiteSpace(texto))
        {
            return;
        }

        if (ResolverBusquedaDirecta(texto) is { } directa)
        {
            await directa;
            return;
        }

        var version = VersionSesion;
        using var busqueda = new CancellationTokenSource();
        _busquedaCts = busqueda;
        var ct = busqueda.Token;
        OpcionBusquedaSocio? opcion;
        string? aviso = null;
        var tipoAviso = TipoNotificacion.Advertencia;
        Ocupado = true;
        try
        {
            var sugerencias = await Buscador.SugerirAsync(texto, ct);
            if (!EsBusquedaVigente(version, revision) || ct.IsCancellationRequested)
            {
                return;
            }

            opcion = sugerencias.FirstOrDefault(s =>
                s.Identificacion.Equals(texto, StringComparison.OrdinalIgnoreCase)
                || s.NumeroSocio.Equals(texto, StringComparison.OrdinalIgnoreCase));
            if (opcion is null)
            {
                if (sugerencias.Count == 1 && !texto.Any(char.IsAsciiDigit))
                {
                    opcion = sugerencias[0];
                }
                else if (sugerencias.Count > 1)
                {
                    tipoAviso = TipoNotificacion.Informacion;
                    aviso = "Seleccione uno de los socios sugeridos.";
                }
                else if (texto.Any(char.IsWhiteSpace))
                {
                    aviso = "No encontramos socios con esa búsqueda.";
                }
                else
                {
                    opcion = await BuscarDocumentoAsync(texto, version, revision, ct);
                    aviso = "No encontramos una persona con esa identificación.";
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return;
        }
        finally
        {
            if (ReferenceEquals(_busquedaCts, busqueda))
            {
                _busquedaCts = null;
                Ocupado = false;
            }
        }

        if (!EsBusquedaVigente(version, revision) || ct.IsCancellationRequested)
        {
            return;
        }

        if (opcion is not null)
        {
            await ConfirmarSeleccionAsync(opcion);
        }
        else if (aviso is not null)
        {
            LimpiarSeleccionFallida(texto);
            PublicarAviso(tipoAviso, aviso);
        }
    }

    private async Task<OpcionBusquedaSocio?> BuscarDocumentoAsync(string texto, int version, int revision, CancellationToken ct)
    {
        string[] tipos = texto.All(char.IsAsciiDigit) ? (texto.Length switch
        {
            10 => ["C", "P", "F"],
            13 => ["R", "P", "F"],
            _ => ["P", "F"],
        }) : ["P", "F"];
        foreach (var tipo in tipos)
        {
            var (persona, _) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(
                Canal, tipo, texto, Plazo(5), ct);
            if (!EsBusquedaVigente(version, revision) || ct.IsCancellationRequested)
            {
                return null;
            }

            if (persona is not null)
            {
                return new OpcionBusquedaSocio(persona.PersonaId, persona.SocioId ?? string.Empty,
                    persona.NumeroSocio ?? string.Empty, tipo, persona.Identificacion, persona.NombreCompleto,
                    persona.EstadoSocio ?? string.Empty);
            }
        }

        return null;
    }

    private void CancelarBusqueda()
    {
        if (_busquedaCts is not { } anterior)
        {
            return;
        }

        _busquedaCts = null;
        anterior.Cancel();
        Ocupado = false;
    }

    protected virtual void LimpiarPersonaNoEncontrada() => LimpiarFormulario();

    private void LimpiarSeleccionFallida(string texto)
    {
        LimpiarPersonaNoEncontrada();
        Buscador.Texto = texto;
    }

    public sealed record Opcion(string Codigo, string Etiqueta);
}
