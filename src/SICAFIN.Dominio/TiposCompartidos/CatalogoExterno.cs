using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.TiposCompartidos;

/// <summary>
/// Valor oficial perteneciente a un catálogo externo con vigencia temporal inmutable
/// (<c>cmp_valor_catalogo</c>; SCRUM-36).
/// </summary>
public sealed class ValorCatalogo
{
    public const int LongitudMaximaCodigo = 200;
    public const int LongitudMaximaDescripcion = 2000;

    private ValorCatalogo(
        Guid valorId,
        Guid catalogoId,
        string codigo,
        string descripcion,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta)
    {
        ValorId = valorId;
        CatalogoId = catalogoId;
        Codigo = codigo;
        Descripcion = descripcion;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
    }

    public Guid ValorId { get; }

    public Guid CatalogoId { get; }

    public string Codigo { get; }

    public string Descripcion { get; }

    public DateOnly VigenteDesde { get; }

    public DateOnly? VigenteHasta { get; private set; }

    /// <summary>Crea un valor de catálogo externo validando campos y coherencia de vigencia.</summary>
    public static Resultado<ValorCatalogo> Crear(
        Guid valorId,
        Guid catalogoId,
        string codigo,
        string descripcion,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta = null)
    {
        if (valorId == Guid.Empty)
        {
            return Error.Funcional("E-CMP-VALOR-INVALIDO", "El identificador del valor de catálogo es obligatorio.");
        }

        if (catalogoId == Guid.Empty)
        {
            return Error.Funcional("E-CMP-CATALOGO-INVALIDO", "El identificador del catálogo externo es obligatorio.");
        }

        if (string.IsNullOrWhiteSpace(codigo))
        {
            return Error.Funcional("E-CMP-VALOR-CODIGO", "El código externo del catálogo es obligatorio.");
        }

        var codigoLimpio = codigo.Trim();
        if (codigoLimpio.Length > LongitudMaximaCodigo)
        {
            return Error.Funcional("E-CMP-VALOR-CODIGO", $"El código externo no puede superar {LongitudMaximaCodigo} caracteres.");
        }

        if (string.IsNullOrWhiteSpace(descripcion))
        {
            return Error.Funcional("E-CMP-VALOR-DESCRIPCION", "La descripción del valor de catálogo es obligatoria.");
        }

        var descripcionLimpia = descripcion.Trim();
        if (descripcionLimpia.Length > LongitudMaximaDescripcion)
        {
            return Error.Funcional("E-CMP-VALOR-DESCRIPCION", $"La descripción no puede superar {LongitudMaximaDescripcion} caracteres.");
        }

        if (vigenteHasta is not null && vigenteHasta.Value < vigenteDesde)
        {
            return Error.Funcional("E-REG-FECHA-INVALIDA", "La fecha de fin de vigencia no puede ser anterior al inicio.");
        }

        return new ValorCatalogo(valorId, catalogoId, codigoLimpio, descripcionLimpia, vigenteDesde, vigenteHasta);
    }

    /// <summary>Reconstruye un valor de catálogo persistido en <c>cmp_valor_catalogo</c>.</summary>
    public static ValorCatalogo Reconstruir(
        Guid valorId,
        Guid catalogoId,
        string codigo,
        string descripcion,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta) =>
        new(valorId, catalogoId, codigo, descripcion, vigenteDesde, vigenteHasta);

    /// <summary>Cierra la vigencia del valor respetando el candado <c>E-DAT-004</c>.</summary>
    public Resultado CerrarVigencia(DateOnly fechaCierre)
    {
        if (VigenteHasta is not null)
        {
            return Error.Funcional(CodigosError.Dat004, "La vigencia del valor de catálogo ya estaba cerrada.");
        }

        if (fechaCierre < VigenteDesde)
        {
            return Error.Funcional("E-REG-FECHA-INVALIDA", "La fecha de cierre no puede ser anterior al inicio de vigencia.");
        }

        VigenteHasta = fechaCierre;
        return Resultado.Exito();
    }

    /// <summary>Indica si el valor estaba vigente en la fecha del hecho evaluada.</summary>
    public bool EstaVigenteEn(DateOnly fecha) =>
        fecha >= VigenteDesde && (VigenteHasta is null || fecha <= VigenteHasta.Value);

    /// <summary>Determina si existe solapamiento de vigencia con otro intervalo para el mismo código.</summary>
    public bool SeSolapaCon(DateOnly desde, DateOnly? hasta)
    {
        var finPropio = VigenteHasta ?? DateOnly.MaxValue;
        var finOtro = hasta ?? DateOnly.MaxValue;
        return VigenteDesde <= finOtro && desde <= finPropio;
    }
}

/// <summary>
/// Homologación entre un valor interno del sistema y un <see cref="ValorCatalogo"/> externo
/// (<c>cmp_homologacion_codigo</c>; SCRUM-36).
/// </summary>
public sealed class HomologacionCodigo
{
    public const int LongitudMaximaTexto = 200;

    private HomologacionCodigo(
        Guid homologacionId,
        string listaInterna,
        string valorInterno,
        Guid valorId,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta)
    {
        HomologacionId = homologacionId;
        ListaInterna = listaInterna;
        ValorInterno = valorInterno;
        ValorId = valorId;
        VigenteDesde = vigenteDesde;
        VigenteHasta = vigenteHasta;
    }

    public Guid HomologacionId { get; }

    public string ListaInterna { get; }

    public string ValorInterno { get; }

    public Guid ValorId { get; }

    public DateOnly VigenteDesde { get; }

    public DateOnly? VigenteHasta { get; private set; }

    /// <summary>Crea una homologación validando textos y rango temporal.</summary>
    public static Resultado<HomologacionCodigo> Crear(
        Guid homologacionId,
        string listaInterna,
        string valorInterno,
        Guid valorId,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta = null)
    {
        if (homologacionId == Guid.Empty)
        {
            return Error.Funcional("E-CMP-HOMOLOGACION-INVALIDA", "El identificador de homologación es obligatorio.");
        }

        if (valorId == Guid.Empty)
        {
            return Error.Funcional("E-CMP-VALOR-INVALIDO", "La homologación debe apuntar a un valor de catálogo válido.");
        }

        if (string.IsNullOrWhiteSpace(listaInterna))
        {
            return Error.Funcional("E-CMP-LISTA-INTERNA", "La lista interna de homologación es obligatoria.");
        }

        var listaLimpia = listaInterna.Trim().ToUpperInvariant();
        if (listaLimpia.Length > LongitudMaximaTexto)
        {
            return Error.Funcional("E-CMP-LISTA-INTERNA", $"La lista interna no puede superar {LongitudMaximaTexto} caracteres.");
        }

        if (string.IsNullOrWhiteSpace(valorInterno))
        {
            return Error.Funcional("E-CMP-VALOR-INTERNO", "El valor interno a homologar es obligatorio.");
        }

        var valorLimpio = valorInterno.Trim().ToUpperInvariant();
        if (valorLimpio.Length > LongitudMaximaTexto)
        {
            return Error.Funcional("E-CMP-VALOR-INTERNO", $"El valor interno no puede superar {LongitudMaximaTexto} caracteres.");
        }

        if (vigenteHasta is not null && vigenteHasta.Value < vigenteDesde)
        {
            return Error.Funcional("E-REG-FECHA-INVALIDA", "La fecha de fin de vigencia de la homologación no puede ser anterior al inicio.");
        }

        return new HomologacionCodigo(homologacionId, listaLimpia, valorLimpio, valorId, vigenteDesde, vigenteHasta);
    }

    /// <summary>Reconstruye una homologación persistida en <c>cmp_homologacion_codigo</c>.</summary>
    public static HomologacionCodigo Reconstruir(
        Guid homologacionId,
        string listaInterna,
        string valorInterno,
        Guid valorId,
        DateOnly vigenteDesde,
        DateOnly? vigenteHasta) =>
        new(homologacionId, listaInterna, valorInterno, valorId, vigenteDesde, vigenteHasta);

    /// <summary>Cierra la vigencia de la homologación respetando <c>E-DAT-004</c>.</summary>
    public Resultado CerrarVigencia(DateOnly fechaCierre)
    {
        if (VigenteHasta is not null)
        {
            return Error.Funcional(CodigosError.Dat004, "La vigencia de la homologación ya estaba cerrada.");
        }

        if (fechaCierre < VigenteDesde)
        {
            return Error.Funcional("E-REG-FECHA-INVALIDA", "La fecha de cierre no puede ser anterior al inicio de vigencia.");
        }

        VigenteHasta = fechaCierre;
        return Resultado.Exito();
    }

    /// <summary>Indica si la homologación aplica a la fecha del hecho consultada.</summary>
    public bool EstaVigenteEn(DateOnly fecha) =>
        fecha >= VigenteDesde && (VigenteHasta is null || fecha <= VigenteHasta.Value);

    /// <summary>Determina si existe solapamiento con otra homologación de la misma clave interna.</summary>
    public bool SeSolapaCon(DateOnly desde, DateOnly? hasta)
    {
        var finPropio = VigenteHasta ?? DateOnly.MaxValue;
        var finOtro = hasta ?? DateOnly.MaxValue;
        return VigenteDesde <= finOtro && desde <= finPropio;
    }
}

/// <summary>
/// Catálogo externo oficial publicado por un ente regulador con sus valores y homologaciones
/// (<c>cmp_catalogo_externo</c>; SCRUM-36 / CU-D13.5).
/// </summary>
public sealed class CatalogoExterno
{
    public const int LongitudMaximaTexto = 200;

    private CatalogoExterno(
        Guid catalogoId,
        Guid enteId,
        string numero,
        string nombre,
        string versionFuente,
        DateOnly vigenteDesde,
        IReadOnlyList<ValorCatalogo> valores,
        IReadOnlyList<HomologacionCodigo> homologaciones)
    {
        CatalogoId = catalogoId;
        EnteId = enteId;
        Numero = numero;
        Nombre = nombre;
        VersionFuente = versionFuente;
        VigenteDesde = vigenteDesde;
        Valores = valores;
        Homologaciones = homologaciones;
    }

    public Guid CatalogoId { get; }

    public Guid EnteId { get; }

    public string Numero { get; }

    public string Nombre { get; }

    public string VersionFuente { get; }

    public DateOnly VigenteDesde { get; }

    public IReadOnlyList<ValorCatalogo> Valores { get; }

    public IReadOnlyList<HomologacionCodigo> Homologaciones { get; }

    /// <summary>
    /// Crea un catálogo externo validando campos obligatorios, ausencia de solapamientos
    /// (<c>E-DAT-006</c>) y referencias internas coherentes de homologación.
    /// </summary>
    public static Resultado<CatalogoExterno> Crear(
        Guid catalogoId,
        Guid enteId,
        string numero,
        string nombre,
        string versionFuente,
        DateOnly vigenteDesde,
        IReadOnlyList<ValorCatalogo>? valores = null,
        IReadOnlyList<HomologacionCodigo>? homologaciones = null)
    {
        if (catalogoId == Guid.Empty)
        {
            return Error.Funcional("E-CMP-CATALOGO-INVALIDO", "El identificador del catálogo externo es obligatorio.");
        }

        if (enteId == Guid.Empty)
        {
            return Error.Funcional("E-REG-ENTE-INVALIDO", "El ente regulador del catálogo externo es obligatorio.");
        }

        var validacionNumero = ValidarCampoTexto(numero, "E-CMP-CATALOGO-NUMERO", "El número o código de tabla del catálogo es obligatorio.");
        if (validacionNumero.EsFallo)
        {
            return validacionNumero.Error;
        }

        var validacionNombre = ValidarCampoTexto(nombre, "E-CMP-CATALOGO-NOMBRE", "El nombre del catálogo externo es obligatorio.");
        if (validacionNombre.EsFallo)
        {
            return validacionNombre.Error;
        }

        var validacionVersion = ValidarCampoTexto(versionFuente, "E-CMP-CATALOGO-VERSION", "La versión del manual técnico es obligatoria.");
        if (validacionVersion.EsFallo)
        {
            return validacionVersion.Error;
        }

        var listaValores = (valores ?? []).ToArray();
        var listaHomologaciones = (homologaciones ?? []).ToArray();

        var validacionValores = ValidarNoSolapeValores(catalogoId, listaValores);
        if (validacionValores.EsFallo)
        {
            return validacionValores.Error;
        }

        var validacionHomologaciones = ValidarHomologaciones(listaValores, listaHomologaciones);
        if (validacionHomologaciones.EsFallo)
        {
            return validacionHomologaciones.Error;
        }

        return new CatalogoExterno(
            catalogoId,
            enteId,
            validacionNumero.Valor,
            validacionNombre.Valor,
            validacionVersion.Valor,
            vigenteDesde,
            listaValores,
            listaHomologaciones);
    }

    /// <summary>Reconstruye un catálogo externo desde persistencia.</summary>
    public static CatalogoExterno Reconstruir(
        Guid catalogoId,
        Guid enteId,
        string numero,
        string nombre,
        string versionFuente,
        DateOnly vigenteDesde,
        IReadOnlyList<ValorCatalogo>? valores = null,
        IReadOnlyList<HomologacionCodigo>? homologaciones = null) =>
        new(
            catalogoId,
            enteId,
            numero,
            nombre,
            versionFuente,
            vigenteDesde,
            valores ?? [],
            homologaciones ?? []);

    /// <summary>
    /// Traduce un código interno al valor externo del catálogo vigente a la fecha del hecho
    /// (<c>CatalogoExterno.traducir</c>, SCRUM-36).
    /// </summary>
    public Resultado<ValorCatalogo> Traducir(string listaInterna, string valorInterno, DateOnly fechaOperativa)
    {
        if (string.IsNullOrWhiteSpace(listaInterna) || string.IsNullOrWhiteSpace(valorInterno))
        {
            return Error.Funcional(
                "E-CMP-TRADUCCION-ENTRADA",
                "Debe indicar la lista interna y el valor interno para traducir el código externo.");
        }

        if (fechaOperativa < VigenteDesde)
        {
            var listaNormalizada = listaInterna.Trim().ToUpperInvariant();
            var valorNormalizado = valorInterno.Trim().ToUpperInvariant();
            return Error.Funcional(
                "E-CMP-HOMOLOGACION-NO-ENCONTRADA",
                $"No existe un código externo vigente para {listaNormalizada}/{valorNormalizado} en la fecha {fechaOperativa:yyyy-MM-dd}.");
        }

        return Traducir(listaInterna, valorInterno, fechaOperativa, Valores, Homologaciones);
    }

    /// <summary>
    /// Resuelve un código interno hacia su código externo vigente a la fecha operativa del hecho
    /// a partir de las listas de valores y homologaciones suministradas.
    /// </summary>
    public static Resultado<ValorCatalogo> Traducir(
        string listaInterna,
        string valorInterno,
        DateOnly fechaOperativa,
        IEnumerable<ValorCatalogo> valores,
        IEnumerable<HomologacionCodigo> homologaciones)
    {
        ArgumentNullException.ThrowIfNull(valores);
        ArgumentNullException.ThrowIfNull(homologaciones);

        if (string.IsNullOrWhiteSpace(listaInterna) || string.IsNullOrWhiteSpace(valorInterno))
        {
            return Error.Funcional(
                "E-CMP-TRADUCCION-ENTRADA",
                "Debe indicar la lista interna y el valor interno para traducir el código externo.");
        }

        var listaNormalizada = listaInterna.Trim().ToUpperInvariant();
        var valorNormalizado = valorInterno.Trim().ToUpperInvariant();
        var mapaValores = valores.DistinctBy(v => v.ValorId).ToDictionary(v => v.ValorId);

        var coincidencias = homologaciones
            .Where(h => string.Equals(h.ListaInterna, listaNormalizada, StringComparison.Ordinal)
                && string.Equals(h.ValorInterno, valorNormalizado, StringComparison.Ordinal)
                && h.EstaVigenteEn(fechaOperativa))
            .Select(h => mapaValores.GetValueOrDefault(h.ValorId))
            .Where(v => v is not null && v.EstaVigenteEn(fechaOperativa))
            .Select(v => v!)
            .ToArray();

        if (coincidencias.Length == 0)
        {
            return Error.Funcional(
                "E-CMP-HOMOLOGACION-NO-ENCONTRADA",
                $"No existe un código externo vigente para {listaNormalizada}/{valorNormalizado} en la fecha {fechaOperativa:yyyy-MM-dd}.");
        }

        if (coincidencias.Length > 1)
        {
            return Error.Funcional(
                CodigosError.Dat006,
                $"Existe más de una homologación vigente para {listaNormalizada}/{valorNormalizado} en {fechaOperativa:yyyy-MM-dd}.");
        }

        return coincidencias[0];
    }

    private static Resultado<string> ValidarCampoTexto(string valor, string codigo, string mensajeRequerido)
    {
        if (string.IsNullOrWhiteSpace(valor))
        {
            return Error.Funcional(codigo, mensajeRequerido);
        }

        var limpio = valor.Trim();
        if (limpio.Length > LongitudMaximaTexto)
        {
            return Error.Funcional(codigo, $"El texto no puede superar {LongitudMaximaTexto} caracteres.");
        }

        return limpio;
    }

    private static Resultado ValidarNoSolapeValores(Guid catalogoId, ValorCatalogo[] valores)
    {
        for (var i = 0; i < valores.Length; i++)
        {
            if (valores[i].CatalogoId != catalogoId)
            {
                return Error.Funcional("E-CMP-CATALOGO-INVALIDO", "Todos los valores deben pertenecer al mismo catálogo.");
            }

            for (var j = i + 1; j < valores.Length; j++)
            {
                if (string.Equals(valores[i].Codigo, valores[j].Codigo, StringComparison.Ordinal)
                    && valores[i].SeSolapaCon(valores[j].VigenteDesde, valores[j].VigenteHasta))
                {
                    return Error.Funcional(
                        CodigosError.Dat006,
                        $"El código externo '{valores[i].Codigo}' tiene vigencias solapadas dentro del catálogo.");
                }
            }
        }

        return Resultado.Exito();
    }

    private static Resultado ValidarHomologaciones(ValorCatalogo[] valores, HomologacionCodigo[] homologaciones)
    {
        var valoresPorId = valores.ToDictionary(v => v.ValorId);
        for (var i = 0; i < homologaciones.Length; i++)
        {
            var homologacion = homologaciones[i];
            if (!valoresPorId.TryGetValue(homologacion.ValorId, out var valor))
            {
                return Error.Funcional(
                    "E-CMP-VALOR-NO-ENCONTRADO",
                    "La homologación apunta a un valor que no forma parte del catálogo.");
            }

            if (homologacion.VigenteDesde < valor.VigenteDesde
                || (valor.VigenteHasta is { } finValor
                    && (homologacion.VigenteHasta is null || homologacion.VigenteHasta.Value > finValor)))
            {
                return Error.Funcional(
                    "E-REG-FECHA-INVALIDA",
                    $"La vigencia de la homologación '{homologacion.ListaInterna}/{homologacion.ValorInterno}' excede la vigencia del valor externo '{valor.Codigo}'.");
            }

            for (var j = i + 1; j < homologaciones.Length; j++)
            {
                if (string.Equals(homologacion.ListaInterna, homologaciones[j].ListaInterna, StringComparison.Ordinal)
                    && string.Equals(homologacion.ValorInterno, homologaciones[j].ValorInterno, StringComparison.Ordinal)
                    && homologacion.SeSolapaCon(homologaciones[j].VigenteDesde, homologaciones[j].VigenteHasta))
                {
                    return Error.Funcional(
                        CodigosError.Dat006,
                        $"La homologación '{homologacion.ListaInterna}/{homologacion.ValorInterno}' tiene vigencias solapadas.");
                }
            }
        }

        return Resultado.Exito();
    }
}
