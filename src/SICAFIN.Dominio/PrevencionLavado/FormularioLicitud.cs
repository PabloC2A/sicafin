using System.Globalization;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Dominio.PrevencionLavado;

/// <summary>Datos declarativos ingresados para el formulario de licitud de fondos.</summary>
public sealed record DatosFormularioLicitud(
    string? BeneficiarioFinal,
    string? OrigenFondos,
    string? DestinoFondos,
    string? Forma,
    Guid? ArchivoId = null);

/// <summary>
/// Formulario de licitud de fondos vinculado a una transacción en efectivo que alcanza o supera
/// <c>UMBRAL_LICITUD</c> (<c>pla_formulario_licitud</c>; <c>SEPS-2025-0174</c> Art. 42.2).
/// </summary>
public sealed class FormularioLicitud
{
    public const string FormaEfectivo = "EFECTIVO";
    public const string FormaTransferencia = "TRANSFERENCIA";

    public const int LongitudMaximaBeneficiario = 200;
    public const int LongitudMaximaTexto = 2000;

    public const string CodigoErrorDatos = "E-PLA-LICITUD-DATOS";
    public const string CodigoErrorForma = "E-PLA-LICITUD-FORMA";

    private FormularioLicitud(
        Guid licitudId,
        Guid transaccionId,
        Guid contraparteId,
        string periodo,
        Dinero efectivoAcumuladoMes,
        string beneficiarioFinal,
        string origenFondos,
        string destinoFondos,
        string forma,
        DateTimeOffset firmadoUtc,
        Guid? archivoId)
    {
        LicitudId = licitudId;
        TransaccionId = transaccionId;
        ContraparteId = contraparteId;
        Periodo = periodo;
        EfectivoAcumuladoMes = efectivoAcumuladoMes;
        BeneficiarioFinal = beneficiarioFinal;
        OrigenFondos = origenFondos;
        DestinoFondos = destinoFondos;
        Forma = forma;
        FirmadoUtc = firmadoUtc.ToUniversalTime();
        ArchivoId = archivoId;
    }

    public Guid LicitudId { get; }

    public Guid TransaccionId { get; }

    public Guid ContraparteId { get; }

    public string Periodo { get; }

    public Dinero EfectivoAcumuladoMes { get; }

    public string BeneficiarioFinal { get; }

    public string OrigenFondos { get; }

    public string DestinoFondos { get; }

    public string Forma { get; }

    public DateTimeOffset FirmadoUtc { get; }

    public Guid? ArchivoId { get; }

    /// <summary>Obtiene el periodo mensual <c>yyyy-MM</c> de una fecha operativa.</summary>
    public static string ObtenerPeriodo(DateOnly fechaOperativa) =>
        fechaOperativa.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    /// <summary>Valida y normaliza los campos declarativos del formulario antes de registrar la transacción.</summary>
    public static Resultado<DatosFormularioLicitud> ValidarDatos(DatosFormularioLicitud? datos)
    {
        if (datos is null)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "Debe completar el formulario de licitud de fondos para continuar con la operación.");
        }

        var beneficiario = TextoObligatorio.Validar(
            datos.BeneficiarioFinal,
            LongitudMaximaBeneficiario,
            CodigoErrorDatos,
            "el beneficiario final");
        if (beneficiario.EsFallo)
        {
            return beneficiario.Error;
        }

        var origen = TextoObligatorio.Validar(
            datos.OrigenFondos,
            LongitudMaximaTexto,
            CodigoErrorDatos,
            "el origen de los fondos");
        if (origen.EsFallo)
        {
            return origen.Error;
        }

        var destino = TextoObligatorio.Validar(
            datos.DestinoFondos,
            LongitudMaximaTexto,
            CodigoErrorDatos,
            "el destino de los fondos");
        if (destino.EsFallo)
        {
            return destino.Error;
        }

        var formaNormalizada = datos.Forma?.Trim().ToUpperInvariant() ?? string.Empty;
        if (formaNormalizada is not (FormaEfectivo or FormaTransferencia))
        {
            return Error.Funcional(
                CodigoErrorForma,
                "La forma declarada en el formulario de licitud debe ser EFECTIVO o TRANSFERENCIA.");
        }

        if (datos.ArchivoId == Guid.Empty)
        {
            return Error.Funcional(
                CodigoErrorDatos,
                "El identificador del archivo adjunto del formulario de licitud no puede ser vacío.");
        }

        return new DatosFormularioLicitud(
            beneficiario.Valor,
            origen.Valor,
            destino.Valor,
            formaNormalizada,
            datos.ArchivoId);
    }

    /// <summary>Crea una instancia válida de <see cref="FormularioLicitud"/> lista para persistir después de <c>tes_transaccion</c>.</summary>
    public static Resultado<FormularioLicitud> Crear(
        Guid licitudId,
        Guid transaccionId,
        Guid contraparteId,
        DateOnly fechaOperativa,
        Dinero efectivoAcumuladoMes,
        DatosFormularioLicitud? datos,
        DateTimeOffset firmadoUtc)
    {
        if (licitudId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "El identificador del formulario de licitud es obligatorio.");
        }

        if (transaccionId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "La transacción asociada al formulario de licitud es obligatoria.");
        }

        if (contraparteId == Guid.Empty)
        {
            return Error.Funcional(CodigoErrorDatos, "La contraparte asociada al formulario de licitud es obligatoria.");
        }

        if (fechaOperativa == default)
        {
            return Error.Funcional(CodigoErrorDatos, "La fecha operativa del formulario de licitud es obligatoria.");
        }

        if (efectivoAcumuladoMes.Centavos is < 0 or > Dinero.MaximoCentavos)
        {
            return Error.Funcional(CodigoErrorDatos, "El efectivo acumulado mensual no puede ser negativo.");
        }

        if (firmadoUtc == default)
        {
            return Error.Funcional(CodigoErrorDatos, "La fecha y hora de firma del formulario de licitud es obligatoria.");
        }

        var validos = ValidarDatos(datos);
        if (validos.EsFallo)
        {
            return validos.Error;
        }

        var d = validos.Valor;
        return new FormularioLicitud(
            licitudId,
            transaccionId,
            contraparteId,
            ObtenerPeriodo(fechaOperativa),
            efectivoAcumuladoMes,
            d.BeneficiarioFinal!,
            d.OrigenFondos!,
            d.DestinoFondos!,
            d.Forma!,
            firmadoUtc.ToUniversalTime(),
            d.ArchivoId);
    }

    /// <summary>Reconstituye un formulario persistido desde <c>pla_formulario_licitud</c>.</summary>
    public static FormularioLicitud Reconstituir(
        Guid licitudId,
        Guid transaccionId,
        Guid contraparteId,
        string periodo,
        Dinero efectivoAcumuladoMes,
        string beneficiarioFinal,
        string origenFondos,
        string destinoFondos,
        string forma,
        DateTimeOffset firmadoUtc,
        Guid? archivoId) =>
        new(
            licitudId,
            transaccionId,
            contraparteId,
            periodo,
            efectivoAcumuladoMes,
            beneficiarioFinal,
            origenFondos,
            destinoFondos,
            forma,
            firmadoUtc,
            archivoId);
}
