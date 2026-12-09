using SICAFIN.Dominio.Comun;
using SICAFIN.Dominio.RegulacionYLimites;

namespace SICAFIN.Dominio.PersonasSociosYOrganos;

/// <summary>Datos de identificación y filiación para registrar una persona natural o jurídica.</summary>
public sealed record DatosIdentidadPersona(
    Guid PersonaId,
    string TipoPersona,
    string TipoIdentificacion,
    string Identificacion,
    string Nombres,
    string? Apellidos,
    string? RazonSocial,
    DateOnly FechaNacimiento,
    string Genero,
    string EstadoCivil);

/// <summary>Datos demográficos, económicos y de prevención de lavado para registrar una persona.</summary>
public sealed record DatosPerfilSocioeconomicoPersona(
    string Nacionalidad,
    string PaisNacimiento,
    string NivelInstruccion,
    string ActividadSujeto,
    string ActividadEconomica,
    Dinero IngresoMensual,
    string? OrigenFondos = null,
    string? RucPersonaNatural = null,
    bool EnRegistroEmprendimiento = false,
    bool? EsPep = null);

/// <summary>Dirección domiciliaria o laboral con vigencia controlada (<c>per_persona_direccion</c>; SCRUM-39).</summary>
public sealed class DireccionPersona
{
    private DireccionPersona(
        Guid direccionId,
        Guid personaId,
        string parroquiaId,
        string tipo,
        string direccion,
        string? referencia,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta)
    {
        DireccionId = direccionId;
        PersonaId = personaId;
        ParroquiaId = parroquiaId;
        Tipo = tipo;
        Direccion = direccion;
        Referencia = referencia;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
    }

    /// <summary>Identificador único de la dirección.</summary>
    public Guid DireccionId { get; }

    /// <summary>Persona titular de la dirección.</summary>
    public Guid PersonaId { get; }

    /// <summary>Parroquia perteneciente a la división territorial (<c>reg_parroquia.parroquia_id</c>).</summary>
    public string ParroquiaId { get; }

    /// <summary>Clasificación de la dirección (<c>DOMICILIO</c> o <c>TRABAJO</c>).</summary>
    public string Tipo { get; }

    /// <summary>Descripción exacta de la dirección.</summary>
    public string Direccion { get; }

    /// <summary>Referencia geográfica opcional.</summary>
    public string? Referencia { get; }

    /// <summary>Inicio de vigencia de la dirección.</summary>
    public DateOnly VigenteDesde { get; }

    /// <summary>Fecha de cierre de vigencia, o <c>null</c> si sigue vigente.</summary>
    public DateOnly? VigenteHasta { get; private set; }

    /// <summary>Crea una dirección validando parroquia, tipo, longitud y rango de vigencia.</summary>
    public static Resultado<DireccionPersona> Crear(
        Guid direccionId,
        Guid personaId,
        string parroquiaId,
        string tipo,
        string direccion,
        string? referencia,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta = null)
    {
        if (direccionId == Guid.Empty || personaId == Guid.Empty)
        {
            return Error.Funcional("E-PER-DIRECCION-ID", "El identificador de dirección y persona es obligatorio.");
        }

        var parroquia = parroquiaId?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(parroquia) || parroquia.Length > 30)
        {
            return Error.Funcional("E-PER-PARROQUIA-INVALIDA", "La parroquia de la dirección es obligatoria y no puede superar 30 caracteres.");
        }

        var tipoNorm = tipo?.Trim().ToUpperInvariant() ?? string.Empty;
        if (tipoNorm is not ("DOMICILIO" or "TRABAJO"))
        {
            return Error.Funcional("E-PER-TIPO-DIRECCION", "El tipo de dirección debe ser DOMICILIO o TRABAJO.");
        }

        var dirNorm = direccion?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(dirNorm) || dirNorm.Length > 2000)
        {
            return Error.Funcional("E-PER-DIRECCION-TEXTO", "La dirección es obligatoria y no puede superar 2000 caracteres.");
        }

        var refNorm = string.IsNullOrWhiteSpace(referencia) ? null : referencia.Trim();
        if (refNorm is not null && refNorm.Length > 200)
        {
            return Error.Funcional("E-PER-DIRECCION-REFERENCIA", "La referencia no puede superar 200 caracteres.");
        }

        if (vigenteHasta is { } hasta && hasta < vigenteDesde)
        {
            return Error.Funcional("E-PER-DIRECCION-VIGENCIA", "La fecha de cierre de la dirección no puede ser anterior al inicio.");
        }

        return new DireccionPersona(direccionId, personaId, parroquia, tipoNorm, dirNorm, refNorm, vigenteDesde, vigenteHasta);
    }

    /// <summary>Reconstruye una dirección persistida desde base de datos.</summary>
    public static DireccionPersona Reconstruir(
        Guid direccionId,
        Guid personaId,
        string parroquiaId,
        string tipo,
        string direccion,
        string? referencia,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta) =>
        new(direccionId, personaId, parroquiaId, tipo, direccion, referencia, vigenteDesde, vigenteHasta);

    /// <summary>Cierra la vigencia de la dirección si aún permanece abierta (<c>E-DAT-004</c> si ya estaba cerrada).</summary>
    public Resultado CerrarVigencia(DateOnly fechaCierre)
    {
        if (VigenteHasta is not null)
        {
            return Error.Funcional(CodigosError.Dat004, "La vigencia de la dirección ya estaba cerrada.");
        }

        if (fechaCierre < VigenteDesde)
        {
            return Error.Funcional("E-PER-DIRECCION-VIGENCIA", "La fecha de cierre no puede ser anterior al inicio.");
        }

        VigenteHasta = fechaCierre;
        return Resultado.Exito();
    }

    /// <summary>Indica si la dirección se encuentra vigente en <paramref name="fecha"/>.</summary>
    public bool EstaVigenteEn(DateOnly fecha) =>
        fecha >= VigenteDesde && (VigenteHasta is null || fecha <= VigenteHasta.Value);

    internal bool SeSolapaCon(DateOnly desde, DateOnly? hasta)
    {
        var finExistente = VigenteHasta ?? DateOnly.MaxValue;
        var finNuevo = hasta ?? DateOnly.MaxValue;
        return VigenteDesde <= finNuevo && desde <= finExistente;
    }
}

/// <summary>Medio de contacto registrado para una persona (<c>per_persona_contacto</c>; SCRUM-39).</summary>
public sealed class ContactoPersona
{
    private ContactoPersona(
        Guid contactoId,
        Guid personaId,
        string tipo,
        string valor,
        bool principal)
    {
        ContactoId = contactoId;
        PersonaId = personaId;
        Tipo = tipo;
        Valor = valor;
        Principal = principal;
    }

    /// <summary>Identificador único del medio de contacto.</summary>
    public Guid ContactoId { get; }

    /// <summary>Persona titular del contacto.</summary>
    public Guid PersonaId { get; }

    /// <summary>Tipo de contacto (<c>CELULAR</c>, <c>FIJO</c> o <c>EMAIL</c>).</summary>
    public string Tipo { get; }

    /// <summary>Dato de contacto (número o correo electrónico).</summary>
    public string Valor { get; }

    /// <summary>Indica si constituye el contacto principal de la persona.</summary>
    public bool Principal { get; }

    /// <summary>Crea un contacto validando tipo permitido y longitud del valor.</summary>
    public static Resultado<ContactoPersona> Crear(
        Guid contactoId,
        Guid personaId,
        string tipo,
        string valor,
        bool principal)
    {
        if (contactoId == Guid.Empty || personaId == Guid.Empty)
        {
            return Error.Funcional("E-PER-CONTACTO-ID", "El identificador de contacto y persona es obligatorio.");
        }

        var tipoNorm = tipo?.Trim().ToUpperInvariant() ?? string.Empty;
        if (tipoNorm is not ("CELULAR" or "FIJO" or "EMAIL"))
        {
            return Error.Funcional("E-PER-TIPO-CONTACTO", "El tipo de contacto debe ser CELULAR, FIJO o EMAIL.");
        }

        var valorNorm = valor?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(valorNorm) || valorNorm.Length > 200)
        {
            return Error.Funcional("E-PER-CONTACTO-VALOR", "El valor de contacto es obligatorio y no puede superar 200 caracteres.");
        }

        if (tipoNorm == "EMAIL" && !EsCorreoValido(valorNorm))
        {
            return Error.Funcional("E-PER-EMAIL-INVALIDO", "El correo electrónico del contacto no tiene un formato válido.");
        }

        return new ContactoPersona(contactoId, personaId, tipoNorm, valorNorm, principal);
    }

    private static bool EsCorreoValido(string correo)
    {
        if (string.IsNullOrEmpty(correo) || correo.Length > 200 || correo.Any(char.IsWhiteSpace))
        {
            return false;
        }

        var arroba = correo.IndexOf('@');
        if (arroba <= 0 || arroba != correo.LastIndexOf('@') || arroba >= correo.Length - 1)
        {
            return false;
        }

        var dominio = correo[(arroba + 1)..];
        var punto = dominio.IndexOf('.');
        return punto > 0 && punto < dominio.Length - 1;
    }

    /// <summary>Reconstruye un contacto persistido desde base de datos.</summary>
    public static ContactoPersona Reconstruir(
        Guid contactoId,
        Guid personaId,
        string tipo,
        string valor,
        bool principal) =>
        new(contactoId, personaId, tipo, valor, principal);
}

/// <summary>Relación de parentesco, sociedad o dependencia (<c>per_persona_relacion</c>; SCRUM-39).</summary>
public sealed class RelacionPersona
{
    private RelacionPersona(
        Guid relacionId,
        Guid personaOrigenId,
        Guid personaDestinoId,
        Guid tipoRelacionId,
        int? grado,
        long? porcentajeMillonesimas,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta)
    {
        RelacionId = relacionId;
        PersonaOrigenId = personaOrigenId;
        PersonaDestinoId = personaDestinoId;
        TipoRelacionId = tipoRelacionId;
        Grado = grado;
        PorcentajeMillonesimas = porcentajeMillonesimas;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
    }

    /// <summary>Identificador único de la relación.</summary>
    public Guid RelacionId { get; }

    /// <summary>Persona origen vinculada.</summary>
    public Guid PersonaOrigenId { get; }

    /// <summary>Persona destino vinculada (distinta de origen).</summary>
    public Guid PersonaDestinoId { get; }

    /// <summary>Tipo de relación (<c>per_tipo_relacion.tipo_relacion_id</c>).</summary>
    public Guid TipoRelacionId { get; }

    /// <summary>Grado de parentesco o vínculo cuando aplica.</summary>
    public int? Grado { get; }

    /// <summary>Porcentaje de participación en millonésimas (<c>long</c>).</summary>
    public long? PorcentajeMillonesimas { get; }

    /// <summary>Inicio de vigencia de la relación.</summary>
    public DateOnly VigenteDesde { get; }

    /// <summary>Fecha de cierre de vigencia, o <c>null</c> si permanece abierta.</summary>
    public DateOnly? VigenteHasta { get; private set; }

    /// <summary>Crea una relación validando ausencia de auto-vínculo, grado, porcentaje y vigencia.</summary>
    public static Resultado<RelacionPersona> Crear(
        Guid relacionId,
        Guid personaOrigenId,
        Guid personaDestinoId,
        Guid tipoRelacionId,
        int? grado,
        long? porcentajeMillonesimas,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta = null)
    {
        if (relacionId == Guid.Empty || personaOrigenId == Guid.Empty || personaDestinoId == Guid.Empty || tipoRelacionId == Guid.Empty)
        {
            return Error.Funcional("E-PER-RELACION-ID", "Los identificadores de la relación de persona son obligatorios.");
        }

        if (personaOrigenId == personaDestinoId)
        {
            return Error.Funcional("E-PER-AUTORELACION", "Una persona no puede vincularse consigo misma.");
        }

        if (grado is < 0)
        {
            return Error.Funcional("E-PER-GRADO-INVALIDO", "El grado de vinculación no puede ser negativo.");
        }

        if (porcentajeMillonesimas is { } pct && (pct < 0 || pct > Tasa.CienPorCientoMillonesimas))
        {
            return Error.Funcional("E-PER-PORCENTAJE-INVALIDO", "El porcentaje de vinculación debe ubicarse entre 0 % y 100 %.");
        }

        if (vigenteHasta is { } hasta && hasta < vigenteDesde)
        {
            return Error.Funcional("E-PER-RELACION-VIGENCIA", "La fecha de cierre de la relación no puede ser anterior al inicio.");
        }

        return new RelacionPersona(
            relacionId,
            personaOrigenId,
            personaDestinoId,
            tipoRelacionId,
            grado,
            porcentajeMillonesimas,
            vigenteDesde,
            vigenteHasta);
    }

    /// <summary>Reconstruye una relación persistida desde base de datos.</summary>
    public static RelacionPersona Reconstruir(
        Guid relacionId,
        Guid personaOrigenId,
        Guid personaDestinoId,
        Guid tipoRelacionId,
        int? grado,
        long? porcentajeMillonesimas,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta) =>
        new(relacionId, personaOrigenId, personaDestinoId, tipoRelacionId, grado, porcentajeMillonesimas, vigenteDesde, vigenteHasta);

    /// <summary>Cierra la vigencia de la relación si aún estaba abierta (<c>E-DAT-004</c> si ya estaba cerrada).</summary>
    public Resultado CerrarVigencia(DateOnly fechaCierre)
    {
        if (VigenteHasta is not null)
        {
            return Error.Funcional(CodigosError.Dat004, "La vigencia de la relación ya estaba cerrada.");
        }

        if (fechaCierre < VigenteDesde)
        {
            return Error.Funcional("E-PER-RELACION-VIGENCIA", "La fecha de cierre no puede ser anterior al inicio.");
        }

        VigenteHasta = fechaCierre;
        return Resultado.Exito();
    }

    /// <summary>Indica si la dirección se encuentra vigente en <paramref name="fecha"/>.</summary>
    public bool EstaVigenteEn(DateOnly fecha) =>
        fecha >= VigenteDesde && (VigenteHasta is null || fecha <= VigenteHasta.Value);

    internal bool SeSolapaCon(DateOnly desde, DateOnly? hasta)
    {
        var finExistente = VigenteHasta ?? DateOnly.MaxValue;
        var finNuevo = hasta ?? DateOnly.MaxValue;
        return VigenteDesde <= finNuevo && desde <= finExistente;
    }
}

/// <summary>
/// Raíz de agregado de persona natural o jurídica (<c>per_persona</c>), titular de direcciones,
/// contactos, relaciones y consentimientos informados por finalidad según la LOPDP (SCRUM-39, SCRUM-40).
/// </summary>
public sealed class Persona
{
    private const long MontoMaximoCentavos = Dinero.MaximoCentavos;

    private readonly List<DireccionPersona> _direcciones;
    private readonly List<ContactoPersona> _contactos;
    private readonly List<RelacionPersona> _relaciones;
    private readonly List<ConsentimientoDatos> _consentimientos;

    private Persona(
        Guid personaId,
        string tipoPersona,
        string tipoIdentificacion,
        string identificacion,
        string nombres,
        string? apellidos,
        string? razonSocial,
        DateOnly fechaNacimiento,
        string genero,
        string estadoCivil,
        string nacionalidad,
        string paisNacimiento,
        string nivelInstruccion,
        string actividadSujeto,
        string actividadEconomica,
        Dinero ingresoMensual,
        string? origenFondos,
        string? rucPersonaNatural,
        bool enRegistroEmprendimiento,
        bool? esPep,
        DateTimeOffset registradoEnUtc,
        IEnumerable<DireccionPersona>? direcciones,
        IEnumerable<ContactoPersona>? contactos,
        IEnumerable<RelacionPersona>? relaciones,
        IEnumerable<ConsentimientoDatos>? consentimientos)
    {
        PersonaId = personaId;
        TipoPersona = tipoPersona;
        TipoIdentificacion = tipoIdentificacion;
        Identificacion = identificacion;
        Nombres = nombres;
        Apellidos = apellidos;
        RazonSocial = razonSocial;
        FechaNacimiento = fechaNacimiento;
        Genero = genero;
        EstadoCivil = estadoCivil;
        Nacionalidad = nacionalidad;
        PaisNacimiento = paisNacimiento;
        NivelInstruccion = nivelInstruccion;
        ActividadSujeto = actividadSujeto;
        ActividadEconomica = actividadEconomica;
        IngresoMensual = ingresoMensual;
        OrigenFondos = origenFondos;
        RucPersonaNatural = rucPersonaNatural;
        EnRegistroEmprendimiento = enRegistroEmprendimiento;
        EsPep = esPep;
        RegistradoEnUtc = registradoEnUtc;
        _direcciones = direcciones is null ? [] : [.. direcciones];
        _contactos = contactos is null ? [] : [.. contactos];
        _relaciones = relaciones is null ? [] : [.. relaciones];
        _consentimientos = consentimientos is null ? [] : [.. consentimientos];
    }

    /// <summary>Identificador único de la persona (<c>per_persona.persona_id</c>).</summary>
    public Guid PersonaId { get; }

    /// <summary>Clasificación legal (<c>N</c> natural o <c>J</c> jurídica).</summary>
    public string TipoPersona { get; }

    /// <summary>Tipo de documento de identificación (<c>C</c>, <c>R</c>, <c>P</c>, <c>F</c>).</summary>
    public string TipoIdentificacion { get; }

    /// <summary>Número de identificación único en la institución.</summary>
    public string Identificacion { get; }

    /// <summary>Nombres o denominación principal.</summary>
    public string Nombres { get; }

    /// <summary>Apellidos cuando corresponde a persona natural.</summary>
    public string? Apellidos { get; }

    /// <summary>Razón social cuando corresponde a persona jurídica.</summary>
    public string? RazonSocial { get; }

    /// <summary>Fecha de nacimiento o constitución.</summary>
    public DateOnly FechaNacimiento { get; }

    /// <summary>Género de la persona (o código institucional para persona jurídica).</summary>
    public string Genero { get; }

    /// <summary>Estado civil (<c>SOLTERO</c>, <c>CASADO</c>, <c>DIVORCIADO</c>, <c>VIUDO</c>, <c>UNION_DE_HECHO</c>, <c>NO_APLICA</c>).</summary>
    public string EstadoCivil { get; }

    /// <summary>Nacionalidad declarada.</summary>
    public string Nacionalidad { get; }

    /// <summary>País de nacimiento.</summary>
    public string PaisNacimiento { get; }

    /// <summary>Nivel de instrucción declarado.</summary>
    public string NivelInstruccion { get; }

    /// <summary>Clasificación de actividad económica del sujeto.</summary>
    public string ActividadSujeto { get; }

    /// <summary>Código o categoría de actividad económica.</summary>
    public string ActividadEconomica { get; }

    /// <summary>Ingreso mensual exacto en centavos (<see cref="Dinero"/>).</summary>
    public Dinero IngresoMensual { get; }

    /// <summary>Origen declarado de los fondos.</summary>
    public string? OrigenFondos { get; }

    /// <summary>RUC adicional para persona natural (13 dígitos SRI) cuando aplica.</summary>
    public string? RucPersonaNatural { get; }

    /// <summary>Indica si consta en el registro de emprendimiento.</summary>
    public bool EnRegistroEmprendimiento { get; }

    /// <summary>Indicador de Persona Expuesta Políticamente (PEP).</summary>
    public bool? EsPep { get; }

    /// <summary>Marca temporal UTC de registro inicial.</summary>
    public DateTimeOffset RegistradoEnUtc { get; }

    /// <summary>Direcciones registradas para la persona.</summary>
    public IReadOnlyList<DireccionPersona> Direcciones => _direcciones.AsReadOnly();

    /// <summary>Medios de contacto registrados para la persona.</summary>
    public IReadOnlyList<ContactoPersona> Contactos => _contactos.AsReadOnly();

    /// <summary>Relaciones de parentesco, sociedad o dependencia desde esta persona.</summary>
    public IReadOnlyList<RelacionPersona> Relaciones => _relaciones.AsReadOnly();

    /// <summary>Historial cronológico e inmutable de consentimientos y revocatorias por finalidad.</summary>
    public IReadOnlyList<ConsentimientoDatos> Consentimientos => _consentimientos.AsReadOnly();

    /// <summary>Valida el algoritmo oficial módulo 10 para cédula ecuatoriana de 10 dígitos (CA-3).</summary>
    public static bool EsCedulaEcuatorianaValida(string? cedula)
    {
        if (string.IsNullOrWhiteSpace(cedula))
        {
            return false;
        }

        var texto = cedula.Trim();
        if (texto.Length != 10 || !texto.All(char.IsAsciiDigit))
        {
            return false;
        }

        var provincia = (texto[0] - '0') * 10 + (texto[1] - '0');
        if ((provincia < 1 || provincia > 24) && provincia != 30)
        {
            return false;
        }

        var tercerDigito = texto[2] - '0';
        if (tercerDigito > 5)
        {
            return false;
        }

        var suma = 0;
        for (var i = 0; i < 9; i++)
        {
            var producto = (texto[i] - '0') * (i % 2 == 0 ? 2 : 1);
            if (producto >= 10)
            {
                producto -= 9;
            }

            suma += producto;
        }

        var residuo = suma % 10;
        var esperado = residuo == 0 ? 0 : 10 - residuo;
        return esperado == (texto[9] - '0');
    }

    /// <summary>
    /// Valida el tipo y número de identificación según la normativa ecuatoriana vigente
    /// (cédula módulo 10, RUC dígito verificador, pasaporte o refugiado 3..15; CA-3).
    /// </summary>
    public static Resultado<string> ValidarIdentificacion(string? tipoIdentificacion, string? identificacion)
    {
        var tipo = tipoIdentificacion?.Trim().ToUpperInvariant() ?? string.Empty;
        if (tipo is not ("C" or "R" or "P" or "F"))
        {
            return Error.Funcional(
                "E-PER-TIPO-IDENTIFICACION",
                "El tipo de identificación debe ser C (cédula), R (RUC), P (pasaporte) o F (refugiado).");
        }

        var texto = identificacion?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(texto) || texto.Length > 15)
        {
            return Error.Funcional(
                "E-PER-IDENTIFICACION-INVALIDA",
                tipo is "C" or "R"
                    ? "Cédula inválida — verifique el número"
                    : "La identificación de pasaporte o refugiado debe tener entre 3 y 15 caracteres.");
        }

        return tipo switch
        {
            "C" when !EsCedulaEcuatorianaValida(texto) =>
                Error.Funcional("E-PER-IDENTIFICACION-INVALIDA", "Cédula inválida — verifique el número"),
            "R" when !Institucion.EsRucEcuatorianoValido(texto) =>
                Error.Funcional("E-PER-IDENTIFICACION-INVALIDA", "Cédula inválida — verifique el número"),
            "P" or "F" when texto.Length < 3 =>
                Error.Funcional(
                    "E-PER-IDENTIFICACION-INVALIDA",
                    "La identificación de pasaporte o refugiado debe tener entre 3 y 15 caracteres."),
            _ => texto,
        };
    }

    /// <summary>
    /// Crea un nuevo registro de persona usando objetos de valor de identidad y perfil socioeconómico.
    /// </summary>
    public static Resultado<Persona> Crear(
        DatosIdentidadPersona identidad,
        DatosPerfilSocioeconomicoPersona perfil,
        DateTimeOffset registradoEnUtc)
    {
        ArgumentNullException.ThrowIfNull(identidad);
        ArgumentNullException.ThrowIfNull(perfil);

        return Crear(
            identidad.PersonaId,
            identidad.TipoPersona,
            identidad.TipoIdentificacion,
            identidad.Identificacion,
            identidad.Nombres,
            identidad.Apellidos,
            identidad.RazonSocial,
            identidad.FechaNacimiento,
            identidad.Genero,
            identidad.EstadoCivil,
            perfil.Nacionalidad,
            perfil.PaisNacimiento,
            perfil.NivelInstruccion,
            perfil.ActividadSujeto,
            perfil.ActividadEconomica,
            perfil.IngresoMensual,
            perfil.OrigenFondos,
            perfil.RucPersonaNatural,
            perfil.EnRegistroEmprendimiento,
            perfil.EsPep,
            registradoEnUtc);
    }

    /// <summary>
    /// Crea un nuevo registro de persona validando identificación, nombres/razón social,
    /// ingreso monetario entero y catálogos obligatorios (<c>CU-D3.1</c>, CA-1, CA-3).
    /// </summary>
    public static Resultado<Persona> Crear(
        Guid personaId,
        string tipoPersona,
        string tipoIdentificacion,
        string identificacion,
        string nombres,
        string? apellidos,
        string? razonSocial,
        DateOnly fechaNacimiento,
        string genero,
        string estadoCivil,
        string nacionalidad,
        string paisNacimiento,
        string nivelInstruccion,
        string actividadSujeto,
        string actividadEconomica,
        Dinero ingresoMensual,
        string? origenFondos,
        string? rucPersonaNatural,
        bool enRegistroEmprendimiento,
        bool? esPep,
        DateTimeOffset registradoEnUtc)
    {
        if (personaId == Guid.Empty)
        {
            return Error.Funcional("E-PER-PERSONA-REQUERIDA", "El identificador de persona es obligatorio.");
        }

        var tipoPersNorm = tipoPersona?.Trim().ToUpperInvariant() ?? string.Empty;
        if (tipoPersNorm is not ("N" or "J"))
        {
            return Error.Funcional("E-PER-TIPO-PERSONA", "El tipo de persona debe ser N (natural) o J (jurídica).");
        }

        var idValida = ValidarIdentificacion(tipoIdentificacion, identificacion);
        if (idValida.EsFallo)
        {
            return idValida.Error;
        }

        var tipoIdNorm = tipoIdentificacion.Trim().ToUpperInvariant();
        var nombresNorm = nombres?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(nombresNorm) || nombresNorm.Length > 200)
        {
            return Error.Funcional("E-PER-NOMBRES", "Los nombres o denominación son obligatorios y no pueden superar 200 caracteres.");
        }

        var apellidosNorm = string.IsNullOrWhiteSpace(apellidos) ? null : apellidos.Trim();
        var razonNorm = string.IsNullOrWhiteSpace(razonSocial) ? null : razonSocial.Trim();
        if (apellidosNorm is { Length: > 200 })
        {
            return Error.Funcional("E-PER-APELLIDOS", "Los apellidos no pueden superar 200 caracteres.");
        }

        if (razonNorm is { Length: > 200 })
        {
            return Error.Funcional("E-PER-RAZON-SOCIAL", "La razón social no puede superar 200 caracteres.");
        }

        if (tipoPersNorm == "N" && apellidosNorm is null)
        {
            return Error.Funcional("E-PER-APELLIDOS", "Los apellidos son obligatorios para persona natural y no pueden superar 200 caracteres.");
        }

        if (tipoPersNorm == "J" && razonNorm is null)
        {
            return Error.Funcional("E-PER-RAZON-SOCIAL", "La razón social es obligatoria para persona jurídica y no puede superar 200 caracteres.");
        }

        var estadoCivilNorm = estadoCivil?.Trim().ToUpperInvariant() ?? string.Empty;
        if (estadoCivilNorm is not ("SOLTERO" or "CASADO" or "DIVORCIADO" or "VIUDO" or "UNION_DE_HECHO" or "NO_APLICA"))
        {
            return Error.Funcional("E-PER-ESTADO-CIVIL", "El estado civil indicado no es válido.");
        }

        var generoNorm = genero?.Trim() ?? string.Empty;
        var nacionalidadNorm = nacionalidad?.Trim() ?? string.Empty;
        var paisNorm = paisNacimiento?.Trim() ?? string.Empty;
        var instruccionNorm = nivelInstruccion?.Trim() ?? string.Empty;
        var actSujetoNorm = actividadSujeto?.Trim() ?? string.Empty;
        var actEconNorm = actividadEconomica?.Trim() ?? string.Empty;

        if (string.IsNullOrEmpty(generoNorm) || generoNorm.Length > 30
            || string.IsNullOrEmpty(nacionalidadNorm) || nacionalidadNorm.Length > 200
            || string.IsNullOrEmpty(paisNorm) || paisNorm.Length > 30
            || string.IsNullOrEmpty(instruccionNorm) || instruccionNorm.Length > 30
            || string.IsNullOrEmpty(actSujetoNorm) || actSujetoNorm.Length > 30
            || string.IsNullOrEmpty(actEconNorm) || actEconNorm.Length > 30)
        {
            return Error.Funcional("E-PER-DATOS-OBLIGATORIOS", "Complete género, nacionalidad, país de nacimiento, instrucción y actividad económica dentro de la longitud permitida.");
        }

        if (ingresoMensual.Centavos < 0 || ingresoMensual.Centavos > MontoMaximoCentavos)
        {
            return Error.Funcional("E-PER-INGRESO-INVALIDO", "El ingreso mensual no puede ser negativo ni superar el límite operativo.");
        }

        var origenNorm = string.IsNullOrWhiteSpace(origenFondos) ? null : origenFondos.Trim();
        if (origenNorm is not null && origenNorm.Length > 2000)
        {
            return Error.Funcional("E-PER-ORIGEN-FONDOS", "El origen de fondos no puede superar 2000 caracteres.");
        }

        var rucNaturalNorm = string.IsNullOrWhiteSpace(rucPersonaNatural) ? null : rucPersonaNatural.Trim();
        if (rucNaturalNorm is not null
            && (tipoPersNorm != "N"
                || !Institucion.EsRucEcuatorianoValido(rucNaturalNorm)
                || !EsCedulaEcuatorianaValida(rucNaturalNorm[..10])))
        {
            return Error.Funcional("E-PER-IDENTIFICACION-INVALIDA", "Cédula inválida — verifique el número");
        }

        return new Persona(
            personaId,
            tipoPersNorm,
            tipoIdNorm,
            idValida.Valor,
            nombresNorm,
            apellidosNorm,
            razonNorm,
            fechaNacimiento,
            generoNorm,
            estadoCivilNorm,
            nacionalidadNorm,
            paisNorm,
            instruccionNorm,
            actSujetoNorm,
            actEconNorm,
            ingresoMensual,
            origenNorm,
            rucNaturalNorm,
            enRegistroEmprendimiento,
            esPep,
            registradoEnUtc.ToUniversalTime(),
            direcciones: null,
            contactos: null,
            relaciones: null,
            consentimientos: null);
    }

    /// <summary>Reconstruye la persona con su historial persistido de consentimientos (compatibilidad SCRUM-40).</summary>
    public static Persona Reconstruir(
        Guid personaId,
        string tipoPersona,
        string tipoIdentificacion,
        string identificacion,
        string nombres,
        string? apellidos,
        string? razonSocial,
        IEnumerable<ConsentimientoDatos>? consentimientos = null) =>
        Reconstruir(
            personaId,
            tipoPersona,
            tipoIdentificacion,
            identificacion,
            nombres,
            apellidos,
            razonSocial,
            default,
            "N/A",
            "NO_APLICA",
            "ECU",
            "ECU",
            "NO_APLICA",
            "NO_APLICA",
            "NO_APLICA",
            Dinero.Cero,
            origenFondos: null,
            rucPersonaNatural: null,
            enRegistroEmprendimiento: false,
            esPep: null,
            DateTimeOffset.UnixEpoch,
            direcciones: null,
            contactos: null,
            relaciones: null,
            consentimientos);

    /// <summary>Reconstruye el agregado completo de persona desde persistencia SQLite.</summary>
    public static Persona Reconstruir(
        Guid personaId,
        string tipoPersona,
        string tipoIdentificacion,
        string identificacion,
        string nombres,
        string? apellidos,
        string? razonSocial,
        DateOnly fechaNacimiento,
        string genero,
        string estadoCivil,
        string nacionalidad,
        string paisNacimiento,
        string nivelInstruccion,
        string actividadSujeto,
        string actividadEconomica,
        Dinero ingresoMensual,
        string? origenFondos,
        string? rucPersonaNatural,
        bool enRegistroEmprendimiento,
        bool? esPep,
        DateTimeOffset registradoEnUtc,
        IEnumerable<DireccionPersona>? direcciones,
        IEnumerable<ContactoPersona>? contactos,
        IEnumerable<RelacionPersona>? relaciones,
        IEnumerable<ConsentimientoDatos>? consentimientos)
    {
        if (personaId == Guid.Empty)
        {
            throw new ArgumentException("El identificador de persona no puede ser vacío.", nameof(personaId));
        }

        ArgumentException.ThrowIfNullOrWhiteSpace(tipoPersona);
        ArgumentException.ThrowIfNullOrWhiteSpace(tipoIdentificacion);
        ArgumentException.ThrowIfNullOrWhiteSpace(identificacion);
        ArgumentException.ThrowIfNullOrWhiteSpace(nombres);

        return new Persona(
            personaId,
            tipoPersona.Trim(),
            tipoIdentificacion.Trim(),
            identificacion.Trim(),
            nombres.Trim(),
            apellidos?.Trim(),
            razonSocial?.Trim(),
            fechaNacimiento,
            genero.Trim(),
            estadoCivil.Trim(),
            nacionalidad.Trim(),
            paisNacimiento.Trim(),
            nivelInstruccion.Trim(),
            actividadSujeto.Trim(),
            actividadEconomica.Trim(),
            ingresoMensual,
            origenFondos?.Trim(),
            rucPersonaNatural?.Trim(),
            enRegistroEmprendimiento,
            esPep,
            registradoEnUtc,
            direcciones,
            contactos,
            relaciones,
            consentimientos);
    }

    /// <summary>Agrega una dirección validando ausencia de solape por tipo (<c>Persona.agregarDireccion</c>, SCRUM-39).</summary>
    public Resultado<DireccionPersona> AgregarDireccion(
        Guid direccionId,
        string parroquiaId,
        string tipo,
        string direccion,
        string? referencia,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta = null)
    {
        var creacion = DireccionPersona.Crear(
            direccionId,
            PersonaId,
            parroquiaId,
            tipo,
            direccion,
            referencia,
            vigenteDesde,
            vigenteHasta);
        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        var nueva = creacion.Valor;
        if (_direcciones.Any(d =>
                string.Equals(d.Tipo, nueva.Tipo, StringComparison.Ordinal)
                && d.SeSolapaCon(nueva.VigenteDesde, nueva.VigenteHasta)))
        {
            return Error.Funcional(
                CodigosError.Dat006,
                $"La vigencia de la dirección '{nueva.Tipo}' se solapa con otra registrada.");
        }

        _direcciones.Add(nueva);
        return nueva;
    }

    /// <summary>Agrega un medio de contacto validando tipo y formato (<c>Persona.agregarContacto</c>, SCRUM-39).</summary>
    public Resultado<ContactoPersona> AgregarContacto(
        Guid contactoId,
        string tipo,
        string valor,
        bool principal)
    {
        var creacion = ContactoPersona.Crear(contactoId, PersonaId, tipo, valor, principal);
        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        _contactos.Add(creacion.Valor);
        return creacion.Valor;
    }

    /// <summary>Corrige un medio de contacto existente de la persona (<c>Persona.actualizarContacto</c>, SCRUM-39).</summary>
    public Resultado<ContactoPersona> ActualizarContacto(
        Guid contactoId,
        string tipo,
        string valor,
        bool principal)
    {
        var indice = _contactos.FindIndex(c => c.ContactoId == contactoId);
        if (indice < 0)
        {
            return Error.Funcional(
                "E-PER-CONTACTO-NO-ENCONTRADO",
                "El contacto indicado no pertenece a la persona.");
        }

        var creacion = ContactoPersona.Crear(contactoId, PersonaId, tipo, valor, principal);
        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        _contactos[indice] = creacion.Valor;
        return creacion.Valor;
    }

    /// <summary>Agrega una relación con otra persona validando ausencia de solape (<c>Persona.relacionarCon</c>, SCRUM-39).</summary>
    public Resultado<RelacionPersona> RelacionarCon(
        Guid relacionId,
        Guid personaDestinoId,
        Guid tipoRelacionId,
        int? grado,
        long? porcentajeMillonesimas,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta = null)
    {
        var creacion = RelacionPersona.Crear(
            relacionId,
            PersonaId,
            personaDestinoId,
            tipoRelacionId,
            grado,
            porcentajeMillonesimas,
            vigenteDesde,
            vigenteHasta);
        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        var nueva = creacion.Valor;
        if (_relaciones.Any(r =>
                r.PersonaDestinoId == nueva.PersonaDestinoId
                && r.TipoRelacionId == nueva.TipoRelacionId
                && r.SeSolapaCon(nueva.VigenteDesde, nueva.VigenteHasta)))
        {
            return Error.Funcional(
                CodigosError.Dat006,
                "La vigencia de la relación se solapa con otra existente para la misma persona y tipo.");
        }

        _relaciones.Add(nueva);
        return nueva;
    }

    /// <summary>Indica si la última manifestación registrada para <paramref name="finalidad"/> se encuentra vigente.</summary>
    public bool TieneConsentimientoVigente(string finalidad)
    {
        if (string.IsNullOrWhiteSpace(finalidad))
        {
            return false;
        }

        var finalidadLimpia = finalidad.Trim();
        for (var i = _consentimientos.Count - 1; i >= 0; i--)
        {
            if (string.Equals(_consentimientos[i].Finalidad, finalidadLimpia, StringComparison.OrdinalIgnoreCase))
            {
                return _consentimientos[i].Otorgado;
            }
        }

        return false;
    }

    /// <summary>
    /// Registra un nuevo otorgamiento de consentimiento para la finalidad indicada siempre que no
    /// exista uno ya vigente (<c>Persona.otorgarConsentimiento</c>; CU-D3.2 CA-1).
    /// </summary>
    public Resultado<ConsentimientoDatos> OtorgarConsentimiento(
        Guid consentimientoId,
        string finalidad,
        DateTimeOffset fechaUtc,
        Guid archivoId)
    {
        if (TieneConsentimientoVigente(finalidad))
        {
            return Error.Funcional(
                "E-PER-CONSENTIMIENTO-VIGENTE",
                "La persona ya mantiene un consentimiento vigente para la finalidad indicada.");
        }

        var creacion = ConsentimientoDatos.CrearOtorgamiento(
            consentimientoId,
            PersonaId,
            finalidad,
            fechaUtc,
            archivoId);
        if (creacion.EsFallo)
        {
            return creacion.Error;
        }

        _consentimientos.Add(creacion.Valor);
        return creacion.Valor;
    }

    /// <summary>
    /// Registra la revocatoria sin eliminar los otorgamientos previos cuando la finalidad se
    /// encuentra vigente (<c>Persona.revocarConsentimiento</c>; CU-D3.2 CA-2, LOPDP Art. 12).
    /// </summary>
    public Resultado<ConsentimientoDatos> RevocarConsentimiento(
        Guid consentimientoId,
        string finalidad,
        DateTimeOffset fechaUtc,
        Guid? archivoId = null)
    {
        var finalidadLimpia = finalidad?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(finalidadLimpia) || finalidadLimpia.Length > ConsentimientoDatos.LongitudMaximaFinalidad)
        {
            return Error.Funcional(
                "E-PER-FINALIDAD-INVALIDA",
                "La finalidad del consentimiento es obligatoria y no debe superar los 2000 caracteres.");
        }

        if (!TieneConsentimientoVigente(finalidadLimpia))
        {
            return Error.Funcional(
                "E-PER-SIN-CONSENTIMIENTO",
                "No existe un consentimiento vigente para revocar en la finalidad indicada.");
        }

        var revocatoria = ConsentimientoDatos.CrearRevocatoria(
            consentimientoId,
            PersonaId,
            finalidadLimpia,
            fechaUtc,
            archivoId);
        if (revocatoria.EsFallo)
        {
            return revocatoria.Error;
        }

        _consentimientos.Add(revocatoria.Valor);
        return revocatoria.Valor;
    }

    /// <summary>
    /// Determina si una persona está vinculada a dignatarios o empleados vigentes de la caja, ya sea
    /// por serlo directamente o por mantener una relación vigente dentro del grado máximo normativo
    /// (<c>Persona.esVinculadaA</c>; <c>SCRUM-69 / CU-D5.3 CA-2</c>).
    /// </summary>
    public static bool EsVinculadaA(
        Guid personaId,
        IReadOnlySet<Guid> personasDignatariosOEmpleadosVigentes,
        IReadOnlyCollection<VinculoPersonaEvaluacion> relacionesVigentes)
    {
        if (personaId == Guid.Empty)
        {
            return false;
        }

        ArgumentNullException.ThrowIfNull(personasDignatariosOEmpleadosVigentes);
        ArgumentNullException.ThrowIfNull(relacionesVigentes);

        if (personasDignatariosOEmpleadosVigentes.Contains(personaId))
        {
            return true;
        }

        foreach (var relacion in relacionesVigentes)
        {
            if (relacion.Grado is { } grado && grado > relacion.GradoMaximo)
            {
                continue;
            }

            if (relacion.PersonaOrigenId == personaId
                && personasDignatariosOEmpleadosVigentes.Contains(relacion.PersonaDestinoId))
            {
                return true;
            }

            if (relacion.PersonaDestinoId == personaId
                && personasDignatariosOEmpleadosVigentes.Contains(relacion.PersonaOrigenId))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Evalúa si esta instancia de persona está vinculada a dignatarios o empleados vigentes
    /// (<c>Persona.esVinculadaA</c>; <c>SCRUM-69 / CU-D5.3 CA-2</c>).
    /// </summary>
    public bool EsVinculadaA(
        IReadOnlySet<Guid> personasDignatariosOEmpleadosVigentes,
        IReadOnlyCollection<VinculoPersonaEvaluacion> relacionesVigentes) =>
        EsVinculadaA(PersonaId, personasDignatariosOEmpleadosVigentes, relacionesVigentes);
}

/// <summary>Relación vigente proyectada para evaluar vinculación con dignatarios o empleados (<c>SCRUM-69</c>).</summary>
public sealed record VinculoPersonaEvaluacion(
    Guid PersonaOrigenId,
    Guid PersonaDestinoId,
    string TipoCodigo,
    int? Grado,
    int GradoMaximo);
