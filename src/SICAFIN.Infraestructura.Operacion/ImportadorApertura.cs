using System.Globalization;
using System.Text;
using Microsoft.VisualBasic.FileIO;
using SICAFIN.Aplicacion.Contabilidad;
using SICAFIN.Dominio.Comun;


namespace SICAFIN.Infraestructura.Operacion;

/// <summary>Lector de la plantilla CSV UTF-8 del plan de cuentas.</summary>
public sealed class ImportadorApertura : ILectorPlanCuentas
{
    private static readonly string[] Cabecera =
        ["codigo", "nombre", "nivel", "codigo_padre", "naturaleza", "movimiento", "reportable_seps", "usada_por_caja", "vigente_desde"];

    /// <inheritdoc />
    public LotePlanCuentas LeerPlanCuentas(ReadOnlyMemory<byte> csv, CancellationToken ct)
    {
        var filas = new List<FilaCuentaContable>();
        var errores = new List<ErrorFilaPlan>();
        if (csv.IsEmpty || csv.Length > 2 * 1024 * 1024)
        {
            return new([], [ErrorCsv(1, "Seleccione una plantilla CSV de hasta 2 MiB.")]);
        }

        string texto;
        try
        {
            texto = new UTF8Encoding(false, true).GetString(csv.Span).TrimStart('\uFEFF');
        }
        catch (DecoderFallbackException)
        {
            return new([], [ErrorCsv(1, "Guarde la plantilla con codificación UTF-8.")]);
        }

        using var lector = new StringReader(texto);
        using var parser = new TextFieldParser(lector);
        parser.HasFieldsEnclosedInQuotes = true;
        parser.SetDelimiters(",");
        try
        {
            var encabezado = parser.ReadFields();
            if (encabezado is null || !encabezado.SequenceEqual(Cabecera, StringComparer.Ordinal))
            {
                return new([], [ErrorCsv(1, "Use los encabezados de la plantilla del plan de cuentas.")]);
            }
        }
        catch (MalformedLineException)
        {
            return new([], [ErrorCsv(1, "Revise los encabezados de la plantilla del plan de cuentas.")]);
        }

        while (!parser.EndOfData)
        {
            ct.ThrowIfCancellationRequested();
            var numero = parser.LineNumber;
            try
            {
                var datos = parser.ReadFields();
                if (datos is null || !ConvertirFila(datos, out var cuenta))
                {
                    errores.Add(ErrorCsv(numero, "Revise las columnas, el nivel, los indicadores y la fecha de vigencia."));
                    continue;
                }

                filas.Add(new(numero, cuenta));
            }
            catch (MalformedLineException)
            {
                errores.Add(ErrorCsv(parser.ErrorLineNumber, "Revise las comillas y separadores de la fila."));
            }
        }

        if (filas.Count == 0 && errores.Count == 0)
        {
            errores.Add(ErrorCsv(1, "Agregue las cuentas que desea cargar."));
        }

        return new(filas, errores);
    }

    private static bool ConvertirFila(string[] datos, out CuentaPlan cuenta)
    {
        if (datos.Length == Cabecera.Length &&
            int.TryParse(datos[2], NumberStyles.None, CultureInfo.InvariantCulture, out var nivel) &&
            datos[5] is "0" or "1" && datos[6] is "0" or "1" && datos[7] is "0" or "1" &&
            DateOnly.TryParseExact(datos[8], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var fecha))
        {
            cuenta = new(datos[0], datos[1], nivel, datos[3], datos[4], datos[5] == "1", datos[6] == "1", datos[7] == "1", fecha);
            return true;
        }

        cuenta = default!;
        return false;
    }

    private static ErrorFilaPlan ErrorCsv(long fila, string mensaje) => new(fila, Error.Funcional("E-CON-CSV", mensaje));
}
