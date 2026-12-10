namespace SICAFIN.Escritorio.Navegacion;

/// <summary>
/// Contrato polimórfico implementado por las pantallas que ajustan sus capacidades internas
/// según los roles y permisos de la sesión autenticada.
/// </summary>
public interface IPantallaAutorizable
{
    /// <summary>Aplica los permisos efectivos de la sesión autenticada a los controles de la pantalla.</summary>
    void AplicarSesion(ContextoSesionCliente sesion);
}
