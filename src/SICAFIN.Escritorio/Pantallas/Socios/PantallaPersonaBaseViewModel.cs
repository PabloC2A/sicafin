using SICAFIN.Escritorio.Controles;
using SICAFIN.Escritorio.Navegacion;
using SICAFIN.Escritorio.Presentacion;
using SICAFIN.Escritorio.Servicios;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Coordina la selección de persona y la navegación entre operaciones de Socios.</summary>
public abstract class PantallaPersonaBaseViewModel : PantallaEscrituraViewModel, IPantalla, IPantallaConIntencionSocios
{
    private int _revisionBusqueda;

    internal PantallaPersonaBaseViewModel(CanalServicio canal) : base(canal)
    {
        Buscador = new BuscadorSocioPredictivoViewModel(canal, ConfirmarSeleccionAsync, BuscarTextoAsync);
        Buscador.PropertyChanged += (_, cambio) =>
        {
            if (cambio.PropertyName == nameof(Buscador.Texto))
            {
                // El borrador nuevo invalida una consulta anterior aunque todavía no se haya confirmado.
                _revisionBusqueda++;
            }
        };
    }

    public abstract string Titulo { get; }
    public string Modulo => "Socios";
    public abstract IReadOnlyList<string> Permisos { get; }
    public BuscadorSocioPredictivoViewModel Buscador { get; }

    internal abstract DestinoSocios Destino { get; }

    DestinoSocios IPantallaConIntencionSocios.DestinoSocios => Destino;
    Func<DestinoSocios, OpcionBusquedaSocio?, Task>? IPantallaConIntencionSocios.SolicitarNavegacionSocios { get; set; }

    Task IPantallaConIntencionSocios.AplicarIntencionSociosAsync(IntencionSocios intencion) =>
        ConfirmarSeleccionAsync(intencion.Socio);

    internal Task NavegarAsync(DestinoSocios destino, OpcionBusquedaSocio? socio = null) =>
        ((IPantallaConIntencionSocios)this).SolicitarNavegacionSocios?.Invoke(destino, socio) ?? Task.CompletedTask;

    protected abstract Task SeleccionarSocioAsync(OpcionBusquedaSocio opcion);

    private Task ConfirmarSeleccionAsync(OpcionBusquedaSocio opcion)
    {
        _revisionBusqueda++;
        return SeleccionarSocioAsync(opcion);
    }

    private bool EsBusquedaVigente(int version, int revision) =>
        revision == _revisionBusqueda && EsSesionVigente(version) && PuedeEditar;

    protected virtual Task? ResolverBusquedaDirecta(string texto) => null;

    private async Task BuscarTextoAsync(string texto)
    {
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
        var sugerencias = await Buscador.SugerirAsync(texto, CancellationToken.None);
        if (!EsBusquedaVigente(version, revision))
        {
            return;
        }

        var opcion = sugerencias.FirstOrDefault(s =>
            s.Identificacion.Equals(texto, StringComparison.OrdinalIgnoreCase)
            || s.NumeroSocio.Equals(texto, StringComparison.OrdinalIgnoreCase));
        if (opcion is not null || (sugerencias.Count == 1 && !texto.Any(char.IsDigit)))
        {
            await SeleccionarSocioAsync(opcion ?? sugerencias[0]);
        }
        else if (sugerencias.Count > 1)
        {
            LimpiarSeleccionFallida(texto);
            PublicarAviso(TipoNotificacion.Informacion, "Seleccione uno de los socios sugeridos.");
        }
        else
        {
            await BuscarDocumentoAsync(texto, version, revision);
        }
    }

    private async Task BuscarDocumentoAsync(string texto, int version, int revision)
    {
        if (texto.Any(char.IsWhiteSpace))
        {
            LimpiarSeleccionFallida(texto);
            PublicarAviso(TipoNotificacion.Advertencia, "No encontramos socios con esa búsqueda.");
            return;
        }

        string[] tipos = texto.All(char.IsDigit) ? (texto.Length switch
        {
            10 => ["C", "P", "F"],
            13 => ["R", "P", "F"],
            _ => ["P", "F"],
        }) : ["P", "F"];
        foreach (var tipo in tipos)
        {
            var (persona, _) = await ConsultasRapidasCanal.BuscarPersonaPorIdentificacionAsync(
                Canal, tipo, texto, Plazo(5), CancellationToken.None);
            if (!EsBusquedaVigente(version, revision))
            {
                return;
            }

            if (persona is not null)
            {
                await SeleccionarSocioAsync(new OpcionBusquedaSocio(persona.PersonaId, persona.SocioId ?? string.Empty,
                    persona.NumeroSocio ?? string.Empty, tipo, persona.Identificacion, persona.NombreCompleto,
                    persona.EstadoSocio ?? string.Empty));
                return;
            }
        }

        LimpiarSeleccionFallida(texto);
        PublicarAviso(TipoNotificacion.Advertencia, "No encontramos una persona con esa identificación.");
    }

    protected virtual void LimpiarPersonaNoEncontrada() => LimpiarFormulario();

    private void LimpiarSeleccionFallida(string texto)
    {
        LimpiarPersonaNoEncontrada();
        Buscador.Texto = texto;
    }

    public sealed record Opcion(string Codigo, string Etiqueta);
}
