using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Personal;

/// <summary>
/// Traducción de m_staff (Staff): empleado de la caja.
/// EsOficialCredito equivale a is_loan_officer: distingue al oficial
/// (coloca créditos, maneja cartera) del administrativo/cajero.
/// UsuarioId enlaza opcionalmente con el usuario del sistema (Seguridad).
/// </summary>
public sealed class Personal : AgregadoRaiz
{
    public string Nombres { get; private set; } = null!;
    public string Apellidos { get; private set; } = null!;
    public string Cedula { get; private set; } = null!;
    public string Celular { get; private set; } = null!;
    public string? Email { get; private set; }
    public Guid SucursalId { get; private set; }
    public bool EsOficialCredito { get; private set; }
    public string? Puesto { get; private set; }
    public DateOnly? FechaIngreso { get; private set; }
    public Guid? UsuarioId { get; private set; }
    public bool Activo { get; private set; } = true;

    private Personal() { }

    public static Personal Crear(
        string nombres,
        string apellidos,
        string cedula,
        string celular,
        Guid sucursalId,
        bool esOficialCredito,
        string? email = null,
        string? puesto = null,
        DateOnly? fechaIngreso = null,
        Guid? usuarioId = null)
    {
        if (string.IsNullOrWhiteSpace(nombres))
            throw new DomainException("Los nombres son obligatorios.");
        if (string.IsNullOrWhiteSpace(apellidos))
            throw new DomainException("Los apellidos son obligatorios.");
        var doc = (cedula ?? string.Empty).Trim();
        if (!Clientes.ValidadorCedula.EsValida(doc))
            throw new DomainException("La cédula ecuatoriana no es válida.");
        var tel = string.IsNullOrWhiteSpace(celular) ? null : celular.Trim();
        if (tel is null)
            throw new DomainException("El celular es obligatorio.");
        if (sucursalId == Guid.Empty)
            throw new DomainException("La sucursal es obligatoria.");
        var correo = string.IsNullOrWhiteSpace(email) ? null : email.Trim();
        if (correo is not null && !correo.Contains('@'))
            throw new DomainException("El correo no tiene un formato válido.");

        var empleado = new Personal
        {
            Nombres = nombres.Trim(),
            Apellidos = apellidos.Trim(),
            Cedula = doc,
            Celular = tel,
            Email = correo,
            SucursalId = sucursalId,
            EsOficialCredito = esOficialCredito,
            Puesto = string.IsNullOrWhiteSpace(puesto) ? null : puesto.Trim(),
            FechaIngreso = fechaIngreso,
            UsuarioId = usuarioId,
            Activo = true
        };

        empleado.AgregarEvento(new Eventos.PersonalRegistrado(
            empleado.Id, empleado.NombreCompleto, empleado.SucursalId, empleado.EsOficialCredito));

        return empleado;
    }

    public string NombreCompleto => $"{Nombres} {Apellidos}";

    public void EnlazarUsuario(Guid usuarioId)
    {
        if (usuarioId == Guid.Empty)
            throw new DomainException("El usuario es obligatorio.");
        if (!Activo)
            throw new DomainException("No se puede enlazar un usuario a personal inactivo.");

        UsuarioId = usuarioId;
        ModificadoEn = DateTime.UtcNow;
    }

    public void DesenlazarUsuario()
    {
        UsuarioId = null;
        ModificadoEn = DateTime.UtcNow;
    }

    public void Desactivar(string? motivo = null)
    {
        if (!Activo)
            return;

        Activo = false;
        ModificadoEn = DateTime.UtcNow;
        AgregarEvento(new Eventos.PersonalDesactivado(Id, NombreCompleto, motivo?.Trim()));
    }

    public void Reactivar()
    {
        Activo = true;
        ModificadoEn = DateTime.UtcNow;
    }
}
