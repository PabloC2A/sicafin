using SICAFIN.Domain.Common;

namespace SICAFIN.Domain.Clientes;

/// <summary>
/// Agregado raíz para un Cliente (cliente) de la caja de ahorro.
/// Gestiona el ciclo de vida completo con auditoría y trazabilidad.
/// </summary>
public sealed class Cliente : AgregadoRaiz
{
    // Identificación
    public string NumeroCliente { get; private set; } = null!;           // ID de negocio único e inmutable, asignado una vez al crear
    public string NumeroDocumento { get; private set; } = null!;       // Cédula, RUC o Pasaporte
    public TipoDocumento TipoDocumento { get; private set; }

    // Información personal
    public string Nombres { get; private set; } = null!;
    public string Apellidos { get; private set; } = null!;
    public DateOnly? FechaNacimiento { get; private set; }
    public Genero? Genero { get; private set; }

    // Estado y ciclo de vida
    public EstadoCliente Estado { get; private set; }
    private readonly List<CambioEstadoCliente> _historialEstados = [];

    // Ecosistema Client Fineract: identificadores, direcciones, familiares/referencias
    private readonly List<IdentificadorCliente> _identificadores = [];
    private readonly List<DireccionCliente> _direcciones = [];
    private readonly List<FamiliarCliente> _familiares = [];

    public IReadOnlyList<CambioEstadoCliente> HistorialEstados => _historialEstados.AsReadOnly();
    public IReadOnlyList<IdentificadorCliente> Identificadores => _identificadores.AsReadOnly();
    public IReadOnlyList<DireccionCliente> Direcciones => _direcciones.AsReadOnly();
    public IReadOnlyList<FamiliarCliente> Familiares => _familiares.AsReadOnly();

    // Auditoría de aprobación
    public DateTime? FechaAprobacion { get; private set; }
    public string? AprobadoPorUsuarioId { get; private set; }

    // Auditoría de rechazo
    public DateTime? FechaRechazo { get; private set; }
    public string? RechazadoPorUsuarioId { get; private set; }
    public string? MotivoRechazo { get; private set; }

    // Auditoría de cierre
    public DateTime? FechaCierre { get; private set; }
    public string? CerradoPorUsuarioId { get; private set; }
    public string? MotivoCierre { get; private set; }

    // Información de contacto y ubicación
    public Direccion? Direccion { get; private set; }
    public string? Telefono { get; private set; }
    public string? Email { get; private set; }
    public string? Celular { get; private set; }
    public Guid SucursalId { get; private set; }
    public Guid? OficialId { get; private set; }   // staff_id: personal encargado del cliente
    public DateOnly FechaIngreso { get; private set; }
    public string? Observaciones { get; private set; }

    private Cliente() { }


    /// <summary>
    /// Crea un nuevo cliente en estado Pendiente (requiere aprobación).
    /// El <paramref name="numeroCliente"/> lo provee el llamador con la secuencia
    /// persistente (ver <see cref="ISecuenciaNumeroCliente"/>); el agregado solo
    /// valida su formato. Así la entidad no depende del reloj ni de la BD.
    /// </summary>
    public static Cliente Crear(
        string numeroCliente,
        string numeroDocumento,
        TipoDocumento tipoDocumento,
        string nombres,
        string apellidos,
        Guid sucursalId,
        DateOnly fechaIngreso,
        string registradoPorUsuarioId,
        Direccion? direccion = null,
        DateOnly? fechaNacimiento = null,
        Genero? genero = null,
        string? telefono = null,
        string? email = null,
        string? celular = null,
        string? observaciones = null)
    {
        if (string.IsNullOrWhiteSpace(numeroCliente))
            throw new DomainException("El número de cliente es obligatorio.");

        if (!GeneradorNumeroCliente.EsValido(numeroCliente))
            throw new DomainException("El número de cliente no tiene un formato válido.");

        if (string.IsNullOrWhiteSpace(registradoPorUsuarioId))
            throw new DomainException("El usuario que registra es obligatorio.");

        ValidarDocumento(numeroDocumento, tipoDocumento);
        ValidarNombre(nombres, apellidos);

        var cliente = new Cliente
        {
            NumeroCliente = numeroCliente.Trim(),
            NumeroDocumento = numeroDocumento.Trim(),
            TipoDocumento = tipoDocumento,
            Nombres = nombres.Trim(),
            Apellidos = apellidos.Trim(),
            FechaNacimiento = fechaNacimiento,
            Genero = genero,
            Estado = EstadoCliente.Pendiente,  // Estado inicial: Pendiente aprobación
            Direccion = direccion,
            Telefono = telefono?.Trim(),
            Email = email?.Trim(),
            Celular = celular?.Trim(),
            SucursalId = sucursalId,
            FechaIngreso = fechaIngreso,
            Observaciones = observaciones?.Trim()
        };

        if (direccion is not null)
            cliente.AgregarDireccion(TipoDireccion.Domicilio, direccion.Ciudad, direccion.Provincia, direccion.Calle, linea1: direccion.Numero);

        // Identificador principal (equiv. m_client_identifier activo).
        cliente._identificadores.Add(new IdentificadorCliente(
            cliente.Id, tipoDocumento, numeroDocumento.Trim()));

        // Registrar el cambio de estado inicial
        cliente._historialEstados.Add(new CambioEstadoCliente(
            EstadoCliente.Pendiente,
            EstadoCliente.Pendiente,
            registradoPorUsuarioId.Trim(),
            "Creación inicial de cliente"
        ));

        cliente.AgregarEvento(new Eventos.ClienteRegistrado(cliente.Id, cliente.NumeroCliente, cliente.SucursalId));

        return cliente;
    }


    /// <summary>
    /// Actualiza la información personal del cliente (solo si está en estado Pendiente o Activo).
    /// No permite cambiar documento ni sucursal.
    /// </summary>
    public void Actualizar(
        string nombres,
        string apellidos,
        Direccion? direccion = null,
        DateOnly? fechaNacimiento = null,
        Genero? genero = null,
        string? telefono = null,
        string? email = null,
        string? celular = null,
        string? observaciones = null)
    {
        if (Estado == EstadoCliente.Cerrado || Estado == EstadoCliente.Rechazado || Estado == EstadoCliente.Retirado)
            throw new DomainException($"No se puede actualizar un cliente en estado {Estado}.");

        ValidarNombre(nombres, apellidos);

        Nombres = nombres.Trim();
        Apellidos = apellidos.Trim();
        Direccion = direccion;
        if (direccion is not null)
        {
            var domicilio = Direcciones.FirstOrDefault(d => d.EsActiva && d.Tipo == TipoDireccion.Domicilio);
            if (domicilio is null)
                AgregarDireccion(TipoDireccion.Domicilio, direccion.Ciudad, direccion.Provincia, direccion.Calle, linea1: direccion.Numero);
            else
                domicilio.Actualizar(domicilio.Tipo, direccion.Ciudad, direccion.Provincia, direccion.Calle, domicilio.Recinto, domicilio.Pais, domicilio.CodigoPostal, domicilio.Observacion, direccion.Numero, true);
        }
        else
        {
            foreach (var domicilio in Direcciones.Where(d => d.EsActiva && d.Tipo == TipoDireccion.Domicilio)) domicilio.Desactivar();
        }
        FechaNacimiento = fechaNacimiento;
        Genero = genero;
        Telefono = telefono?.Trim();
        Email = email?.Trim();
        Celular = celular?.Trim();
        Observaciones = observaciones?.Trim();
        ModificadoEn = DateTime.UtcNow;
    }

    /// <summary>
    /// Aprueba un cliente pendiente, cambiando su estado a Activo.
    /// Registra quién y cuándo lo aprobó.
    /// </summary>
    public void Aprobar(string usuarioId)
    {
        if (Estado != EstadoCliente.Pendiente)
            throw new DomainException("Solo se pueden aprobar clientes en estado Pendiente.");

        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El ID del usuario aprobador es obligatorio.");

        Estado = EstadoCliente.Activo;
        FechaAprobacion = DateTime.UtcNow;
        AprobadoPorUsuarioId = usuarioId;
        ModificadoEn = DateTime.UtcNow;

        _historialEstados.Add(new CambioEstadoCliente(
            EstadoCliente.Pendiente,
            EstadoCliente.Activo,
            usuarioId,
            "Aprobación de cliente"
        ));

        AgregarEvento(new Eventos.ClienteAprobado(Id, NumeroCliente, usuarioId));
    }

    /// <summary>
    /// Rechaza un cliente pendiente, cambiando su estado a Rechazado.
    /// Registra quién, cuándo y por qué lo rechazó.
    /// </summary>
    public void Rechazar(string usuarioId, string motivo)
    {
        if (Estado != EstadoCliente.Pendiente)
            throw new DomainException("Solo se pueden rechazar clientes en estado Pendiente.");

        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El ID del usuario que rechaza es obligatorio.");

        if (string.IsNullOrWhiteSpace(motivo))
            throw new DomainException("El motivo del rechazo es obligatorio.");

        Estado = EstadoCliente.Rechazado;
        FechaRechazo = DateTime.UtcNow;
        RechazadoPorUsuarioId = usuarioId;
        MotivoRechazo = motivo.Trim();
        ModificadoEn = DateTime.UtcNow;

        _historialEstados.Add(new CambioEstadoCliente(
            EstadoCliente.Pendiente,
            EstadoCliente.Rechazado,
            usuarioId,
            $"Rechazo: {motivo}"
        ));

        AgregarEvento(new Eventos.ClienteRechazado(Id, NumeroCliente, usuarioId, motivo));
    }

    /// <summary>
    /// Cierra un cliente activo o suspendido. Registra quién, cuándo y por qué.
    /// </summary>
    public void Cerrar(string usuarioId, string motivo = "")
    {
        if (Estado != EstadoCliente.Activo && Estado != EstadoCliente.Suspendido)
            throw new DomainException("Solo se pueden cerrar clientes activos o suspendidos.");

        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El ID del usuario que cierra es obligatorio.");

        var estadoAnterior = Estado;
        Estado = EstadoCliente.Cerrado;
        FechaCierre = DateTime.UtcNow;
        CerradoPorUsuarioId = usuarioId;
        MotivoCierre = !string.IsNullOrWhiteSpace(motivo) ? motivo.Trim() : "Cierre de cliente";
        ModificadoEn = DateTime.UtcNow;

        _historialEstados.Add(new CambioEstadoCliente(
            estadoAnterior,
            EstadoCliente.Cerrado,
            usuarioId,
            MotivoCierre
        ));

        AgregarEvento(new Eventos.ClienteCerrado(Id, NumeroCliente, usuarioId, MotivoCierre));
    }

    /// <summary>
    /// Suspende un cliente activo temporalmente.
    /// </summary>
    public void Suspender(string usuarioId, string? motivo = null)
    {
        if (Estado != EstadoCliente.Activo)
            throw new DomainException("Solo se pueden suspender clientes activos.");

        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El ID del usuario es obligatorio.");

        Estado = EstadoCliente.Suspendido;
        ModificadoEn = DateTime.UtcNow;

        _historialEstados.Add(new CambioEstadoCliente(
            EstadoCliente.Activo,
            EstadoCliente.Suspendido,
            usuarioId,
            motivo
        ));

        AgregarEvento(new Eventos.ClienteDesactivado(Id, NumeroCliente, usuarioId));
    }

    /// <summary>
    /// Reactiva un cliente suspendido.
    /// </summary>
    public void Reactivar(string usuarioId, string? motivo = null)
    {
        if (Estado != EstadoCliente.Suspendido)
            throw new DomainException("Solo se pueden reactivar clientes suspendidos.");

        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El ID del usuario es obligatorio.");

        Estado = EstadoCliente.Activo;
        ModificadoEn = DateTime.UtcNow;

        _historialEstados.Add(new CambioEstadoCliente(
            EstadoCliente.Suspendido,
            EstadoCliente.Activo,
            usuarioId,
            motivo ?? "Reactivación de cliente"
        ));

        AgregarEvento(new Eventos.ClienteActivado(Id, NumeroCliente, usuarioId));
    }

    /// <summary>
    /// Marca un cliente como retirado (retiro por su solicitud).
    /// </summary>
    public void Retirar(string usuarioId, string? motivo = null)
    {
        if (Estado != EstadoCliente.Activo && Estado != EstadoCliente.Suspendido)
            throw new DomainException("Solo se pueden retirar clientes activos o suspendidos.");

        if (string.IsNullOrWhiteSpace(usuarioId))
            throw new DomainException("El ID del usuario es obligatorio.");

        var estadoAnterior = Estado;
        Estado = EstadoCliente.Retirado;
        ModificadoEn = DateTime.UtcNow;

        _historialEstados.Add(new CambioEstadoCliente(
            estadoAnterior,
            EstadoCliente.Retirado,
            usuarioId,
            motivo ?? "Retiro de cliente"
        ));

        AgregarEvento(new Eventos.ClienteDesactivado(Id, NumeroCliente, usuarioId));
    }


    // --- Ecosistema Fineract: identificadores ---

    /// <summary>
    /// Agrega un identificador adicional (equiv. POST m_client_identifier).
    /// La unicidad global (Tipo, Numero) la garantiza el índice UNIQUE en BD;
    /// aquí se valida formato y duplicado activo dentro del mismo cliente.
    /// </summary>
    public IdentificadorCliente AgregarIdentificador(
        TipoDocumento tipo,
        string numero,
        string? descripcion = null,
        DateOnly? fechaEmision = null,
        DateOnly? fechaVencimiento = null)
    {
        if (Estado == EstadoCliente.Cerrado || Estado == EstadoCliente.Rechazado || Estado == EstadoCliente.Retirado)
            throw new DomainException($"No se pueden agregar identificadores en estado {Estado}.");

        var n = (numero ?? string.Empty).Trim();
        IdentificadorCliente.ValidarDocumento(n, tipo);

        if (Identificadores.Any(i => i.EstaActivo && i.TipoDocumento == tipo && i.Numero == n))
            throw new DomainException($"Ya existe un identificador activo '{tipo} {n}' para este cliente.");

        var identificador = new IdentificadorCliente(Id, tipo, n, descripcion, fechaEmision, fechaVencimiento);
        _identificadores.Add(identificador);
        ModificadoEn = DateTime.UtcNow;
        return identificador;
    }

    public IdentificadorCliente ActualizarIdentificador(Guid identificadorId, TipoDocumento tipo, string numero, string? descripcion, DateOnly? emision, DateOnly? vencimiento)
    {
        ValidarEdicionRelacionada();
        var identificador = Identificadores.FirstOrDefault(i => i.Id == identificadorId)
            ?? throw new DomainException("El identificador no pertenece a este cliente.");
        if (Identificadores.Any(i => i.Id != identificadorId && i.TipoDocumento == tipo && i.Numero == numero.Trim()))
            throw new DomainException("Ya existe otro identificador con ese tipo y número.");
        var esPrincipal = identificador.TipoDocumento == TipoDocumento && identificador.Numero == NumeroDocumento;
        identificador.Actualizar(tipo, numero, descripcion, emision, vencimiento);
        if (esPrincipal) { TipoDocumento = tipo; NumeroDocumento = numero.Trim(); }
        ModificadoEn = DateTime.UtcNow;
        return identificador;
    }

    private void ValidarEdicionRelacionada()
    {
        if (Estado is EstadoCliente.Cerrado or EstadoCliente.Rechazado or EstadoCliente.Retirado)
            throw new DomainException($"No se puede editar un cliente en estado {Estado}.");
    }

    public void DesactivarIdentificador(Guid identificadorId)
    {
        var identificador = Identificadores.FirstOrDefault(i => i.Id == identificadorId)
            ?? throw new DomainException("El identificador no pertenece a este cliente.");

        if (!identificador.EstaActivo)
            return;

        if (Identificadores.Count(i => i.EstaActivo) <= 1)
            throw new DomainException("El cliente no puede quedarse sin ningún identificador activo.");

        identificador.Desactivar();
        ModificadoEn = DateTime.UtcNow;
    }

    public void ReactivarIdentificador(Guid identificadorId)
    {
        var identificador = Identificadores.FirstOrDefault(i => i.Id == identificadorId)
            ?? throw new DomainException("El identificador no pertenece a este cliente.");

        if (identificador.EstaActivo)
            return;

        if (Identificadores.Any(i => i.EstaActivo && i.TipoDocumento == identificador.TipoDocumento && i.Numero == identificador.Numero && i.Id != identificador.Id))
            throw new DomainException("Ya existe otro identificador activo con el mismo tipo y número.");

        identificador.Reactivar();
        ModificadoEn = DateTime.UtcNow;
    }

    // --- Ecosistema Fineract: direcciones (m_address + m_client_address) ---

    /// <summary>
    /// Agrega una dirección. Al activar una del mismo tipo, desactiva las
    /// anteriores activas (patrón is_active de Fineract: una activa por tipo).
    /// </summary>
    public DireccionCliente AgregarDireccion(
        TipoDireccion tipo,
        string ciudad,
        string provincia,
        string? calle = null,
        string? linea1 = null,
        string? linea2 = null,
        string? recinto = null,
        string? pais = null,
        string? codigoPostal = null,
        decimal? latitud = null,
        decimal? longitud = null,
        string? observacion = null)
    {
        if (Estado == EstadoCliente.Cerrado || Estado == EstadoCliente.Rechazado || Estado == EstadoCliente.Retirado)
            throw new DomainException($"No se pueden agregar direcciones en estado {Estado}.");

        var direccion = new DireccionCliente(Id, tipo, ciudad, provincia, calle, linea1, linea2, recinto, pais, codigoPostal, latitud, longitud, observacion);
        foreach (var anterior in Direcciones.Where(d => d.EsActiva && d.Tipo == tipo))
            anterior.Desactivar();
        _direcciones.Add(direccion);
        if (tipo == TipoDireccion.Domicilio) SincronizarDomicilio(direccion);
        ModificadoEn = DateTime.UtcNow;
        return direccion;
    }

    public DireccionCliente ActualizarDireccion(Guid direccionId, TipoDireccion tipo, string ciudad, string provincia, string? calle, string? recinto, string? pais, string? postal, string? observacion)
    {
        ValidarEdicionRelacionada();
        var direccion = Direcciones.FirstOrDefault(d => d.Id == direccionId)
            ?? throw new DomainException("La dirección no pertenece a este cliente.");
        var eraDomicilio = direccion.EsActiva && direccion.Tipo == TipoDireccion.Domicilio;
        direccion.Actualizar(tipo, ciudad, provincia, calle, recinto, pais, postal, observacion);
        if (direccion.EsActiva)
        {
            foreach (var otra in Direcciones.Where(d => d.Id != direccionId && d.EsActiva && d.Tipo == tipo)) otra.Desactivar();
            if (eraDomicilio && tipo != TipoDireccion.Domicilio) Direccion = null;
            if (tipo == TipoDireccion.Domicilio) SincronizarDomicilio(direccion);
        }
        ModificadoEn = DateTime.UtcNow;
        return direccion;
    }

    private void SincronizarDomicilio(DireccionCliente domicilio) => Direccion = string.IsNullOrWhiteSpace(domicilio.Calle)
        ? null : new Direccion(domicilio.Calle, domicilio.Linea1, domicilio.Ciudad, domicilio.Provincia);

    public void DesactivarDireccion(Guid direccionId)
    {
        var direccion = Direcciones.FirstOrDefault(d => d.Id == direccionId)
            ?? throw new DomainException("La dirección no pertenece a este cliente.");
        direccion.Desactivar();
        if (direccion.Tipo == TipoDireccion.Domicilio && !Direcciones.Any(d => d.EsActiva && d.Tipo == TipoDireccion.Domicilio)) Direccion = null;
        ModificadoEn = DateTime.UtcNow;
    }

    // --- Ecosistema Fineract: familiares / referencias (m_family_members) ---

    public FamiliarCliente AgregarFamiliar(
        string nombres,
        Parentesco parentesco,
        string? apellidos = null,
        string? telefono = null,
        DateOnly? fechaNacimiento = null,
        Genero? genero = null,
        bool esDependiente = false,
        string? ocupacion = null,
        string? observacion = null)
    {
        if (Estado == EstadoCliente.Cerrado || Estado == EstadoCliente.Rechazado || Estado == EstadoCliente.Retirado)
            throw new DomainException($"No se pueden agregar familiares en estado {Estado}.");

        var familiar = new FamiliarCliente(Id, nombres, parentesco, apellidos, telefono, fechaNacimiento, genero, esDependiente, ocupacion, observacion);
        _familiares.Add(familiar);
        ModificadoEn = DateTime.UtcNow;
        return familiar;
    }

    public FamiliarCliente ActualizarFamiliar(Guid familiarId, string nombres, Parentesco parentesco,
        string? apellidos, string? telefono, DateOnly? fechaNacimiento, Genero? genero, bool esDependiente, string? ocupacion)
    {
        if (Estado is EstadoCliente.Cerrado or EstadoCliente.Rechazado or EstadoCliente.Retirado)
            throw new DomainException($"No se pueden editar familiares en estado {Estado}.");
        var familiar = Familiares.FirstOrDefault(f => f.Id == familiarId)
            ?? throw new DomainException("El familiar/referencia no pertenece a este cliente.");
        familiar.Actualizar(nombres, parentesco, apellidos, telefono, fechaNacimiento, genero, esDependiente, ocupacion);
        ModificadoEn = DateTime.UtcNow;
        return familiar;
    }

    public void EliminarFamiliar(Guid familiarId)
    {
        var familiar = Familiares.FirstOrDefault(f => f.Id == familiarId)
            ?? throw new DomainException("El familiar/referencia no pertenece a este cliente.");
        _familiares.Remove(familiar);
        ModificadoEn = DateTime.UtcNow;
    }


    // --- Encargado del cliente (staff_id) ---

    /// <summary>
    /// Asigna o reasigna el personal encargado (típicamente el oficial de
    /// crédito). Acepta null para dejar al cliente sin encargado.
    /// </summary>
    public void AsignarOficial(Guid? oficialId)
    {
        if (Estado == EstadoCliente.Cerrado || Estado == EstadoCliente.Rechazado || Estado == EstadoCliente.Retirado)
            throw new DomainException($"No se puede asignar encargado en estado {Estado}.");

        if (oficialId.HasValue && oficialId.Value == Guid.Empty)
            throw new DomainException("El encargado no es válido.");

        OficialId = oficialId;
        ModificadoEn = DateTime.UtcNow;
    }


    // Propiedades calculadas
    public string NombreCompleto => $"{Nombres} {Apellidos}";
    public bool EstaActivo => Estado == EstadoCliente.Activo;
    public bool EstaPendiente => Estado == EstadoCliente.Pendiente;
    public bool EstaRechazado => Estado == EstadoCliente.Rechazado;
    public bool EstaCerrado => Estado == EstadoCliente.Cerrado;
    public bool EstaRetirado => Estado == EstadoCliente.Retirado;
    public bool EstaSuspendido => Estado == EstadoCliente.Suspendido;

    /// <summary>
    /// Obtiene el último cambio de estado registrado.
    /// </summary>
    public CambioEstadoCliente? ObtenerUltimoCambioEstado()
    {
        return _historialEstados.Count > 0 ? _historialEstados[^1] : null;
    }

    /// <summary>
    /// Obtiene el tiempo que ha estado en su estado actual.
    /// </summary>
    public TimeSpan ObtenerTiempoEnEstadoActual()
    {
        var ultimoCambio = ObtenerUltimoCambioEstado();
        if (ultimoCambio == null)
            return TimeSpan.Zero;

        return DateTime.UtcNow - ultimoCambio.FechaCambio;
    }

    private static void ValidarDocumento(string numeroDocumento, TipoDocumento tipoDocumento)
    {
        if (string.IsNullOrWhiteSpace(numeroDocumento))
            throw new DomainException("El número de documento es obligatorio.");

        switch (tipoDocumento)
        {
            case TipoDocumento.Cedula:
                if (!ValidadorCedula.EsValida(numeroDocumento))
                    throw new DomainException("La cédula ecuatoriana no es válida.");
                break;
            case TipoDocumento.Ruc:
                if (!ValidadorCedula.EsRucValido(numeroDocumento))
                    throw new DomainException("El RUC no es válido.");
                break;
            case TipoDocumento.Pasaporte:
                if (numeroDocumento.Length < 6 || numeroDocumento.Length > 20)
                    throw new DomainException("El pasaporte debe tener entre 6 y 20 caracteres.");
                break;
        }
    }

    private static void ValidarNombre(string nombres, string apellidos)
    {
        if (string.IsNullOrWhiteSpace(nombres))
            throw new DomainException("Los nombres son obligatorios.");

        if (string.IsNullOrWhiteSpace(apellidos))
            throw new DomainException("Los apellidos son obligatorios.");
    }
}

