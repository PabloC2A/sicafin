using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Seguridad;

public sealed class Usuario : AgregadoRaiz
{
    public const int MaxIntentosFallidos = 5;

    public string Codigo { get; private set; } = null!;
    public string Nombres { get; private set; } = null!;
    public string HashClave { get; private set; } = null!;
    public string Salt { get; private set; } = null!;
    public Guid RolId { get; private set; }
    public bool Activo { get; private set; }
    public bool Bloqueado { get; private set; }
    public int IntentosFallidos { get; private set; }
    public DateTime? UltimoAcceso { get; private set; }
    public Guid RevisionSeguridad { get; private set; }

    private Usuario() { }

    public static Usuario Crear(
        string codigo,
        string nombres,
        string hashClave,
        string salt,
        Guid rolId)
    {
        if (string.IsNullOrWhiteSpace(codigo))
            throw new DomainException("El código de usuario es obligatorio.");

        if (string.IsNullOrWhiteSpace(nombres))
            throw new DomainException("Los nombres del usuario son obligatorios.");

        if (string.IsNullOrWhiteSpace(hashClave) || string.IsNullOrWhiteSpace(salt))
            throw new DomainException("El hash de la clave es obligatorio.");

        codigo = codigo.Trim().ToLowerInvariant();
        if (codigo.Length < 3 || codigo.Length > 30)
            throw new DomainException("El código debe tener entre 3 y 30 caracteres.");

        var usuario = new Usuario
        {
            Codigo = codigo,
            Nombres = nombres.Trim(),
            HashClave = hashClave,
            Salt = salt,
            RolId = rolId,
            Activo = true,
            Bloqueado = false,
            IntentosFallidos = 0
        };

        usuario.AgregarEvento(new Eventos.UsuarioRegistrado(usuario.Id, usuario.Codigo));
        return usuario;
    }

    public bool PuedeAcceder => Activo && !Bloqueado;

    public void RegistrarAccesoExitoso()
    {
        IntentosFallidos = 0;
        UltimoAcceso = DateTime.UtcNow;
        ModificadoEn = DateTime.UtcNow;
    }

    public void RegistrarFalloAcceso()
    {
        IntentosFallidos++;
        ModificadoEn = DateTime.UtcNow;

        if (IntentosFallidos >= MaxIntentosFallidos && !Bloqueado)
        {
            Bloqueado = true;
            RevisionSeguridad = Guid.NewGuid();
            AgregarEvento(new Eventos.UsuarioBloqueado(Id, Codigo, "Intentos fallidos excedidos"));
        }
    }

    /// <summary>
    /// Cambio voluntario de clave (exige la actual en el comando): NO desbloquea.
    /// Un usuario bloqueado a mano solo lo reactiva un administrador
    /// (DesbloquearUsuario); de lo contrario el bloqueo se evadiría.
    /// </summary>
    public void CambiarClave(string nuevoHash, string nuevoSalt)
    {
        if (string.IsNullOrWhiteSpace(nuevoHash) || string.IsNullOrWhiteSpace(nuevoSalt))
            throw new DomainException("El hash de la nueva clave es obligatorio.");

        HashClave = nuevoHash;
        Salt = nuevoSalt;
        RevisionSeguridad = Guid.NewGuid();
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.ClaveCambiada(Id, Codigo));
    }

    public void AsignarRol(Guid rolId)
    {
        if (rolId == Guid.Empty)
            throw new DomainException("El rol es obligatorio.");

        if (RolId == rolId) return;
        RolId = rolId;
        RevisionSeguridad = Guid.NewGuid();
        ModificadoEn = DateTime.UtcNow;
    }

    public void Bloquear(string motivo = "Bloqueo manual")
    {
        Bloqueado = true;
        RevisionSeguridad = Guid.NewGuid();
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.UsuarioBloqueado(Id, Codigo, motivo));
    }

    public void Desbloquear()
    {
        Bloqueado = false;
        IntentosFallidos = 0;
        RevisionSeguridad = Guid.NewGuid();
        ModificadoEn = DateTime.UtcNow;
    }

    public void Desactivar()
    {
        Activo = false;
        RevisionSeguridad = Guid.NewGuid();
        ModificadoEn = DateTime.UtcNow;
    }
}
