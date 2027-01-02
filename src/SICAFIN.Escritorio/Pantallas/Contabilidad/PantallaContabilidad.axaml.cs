using System.Text;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace SICAFIN.Escritorio.Pantallas;

/// <summary>Vista de mantenimiento del catálogo contable, matriz y nómina.</summary>
public sealed partial class PantallaContabilidad : UserControl
{
    /// <summary>Inicializa los controles declarados en XAML.</summary>
    public PantallaContabilidad()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is PantallaContabilidadViewModel modelo)
            {
                modelo.ConectarArchivos(new ArchivosPlanCuentasAvalonia(
                    () => TopLevel.GetTopLevel(this)?.StorageProvider
                        ?? throw new NotSupportedException("La pantalla no dispone de un selector de archivos.")));
            }
        };
    }

    protected override void OnDetachedFromVisualTree(Avalonia.VisualTreeAttachmentEventArgs e)
    {
        if (DataContext is PantallaContabilidadViewModel modelo)
        {
            modelo.CancelarConsultasAlSepararVista();
        }

        base.OnDetachedFromVisualTree(e);
    }
}

/// <summary>Adapta los selectores de Avalonia para el archivo del plan de cuentas.</summary>
internal sealed class ArchivosPlanCuentasAvalonia(Func<IStorageProvider> obtener)
{
    internal const string Cabecera = "codigo,nombre,nivel,codigo_padre,naturaleza,movimiento,reportable_seps,usada_por_caja,vigente_desde";
    private static readonly FilePickerFileType Csv = new("CSV") { Patterns = ["*.csv"] };

    internal async Task SeleccionarAsync(Func<string, Stream, CancellationToken, Task> cargar, CancellationToken ct)
    {
        var proveedor = obtener();
        if (!proveedor.CanOpen)
        {
            throw new NotSupportedException("La plataforma no ofrece un selector de archivos.");
        }

        var seleccion = await proveedor.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Seleccione el plan de cuentas",
            AllowMultiple = false,
            FileTypeFilter = [Csv],
        });
        using var archivo = seleccion.SingleOrDefault();
        if (archivo is null || ct.IsCancellationRequested)
        {
            return;
        }

        await using var contenido = await archivo.OpenReadAsync();
        await cargar(archivo.Name, contenido, ct);
    }

    internal async Task<bool> GuardarPlantillaAsync(CancellationToken ct)
    {
        var proveedor = obtener();
        if (!proveedor.CanSave)
        {
            throw new NotSupportedException("La plataforma no ofrece un selector de destino.");
        }

        using var destino = await proveedor.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Guardar plantilla del plan de cuentas",
            SuggestedFileName = "plantilla-plan-cuentas.csv",
            DefaultExtension = "csv",
            FileTypeChoices = [Csv],
            ShowOverwritePrompt = true,
        });
        if (destino is null || ct.IsCancellationRequested)
        {
            return false;
        }

        await using var contenido = await destino.OpenWriteAsync();
        ct.ThrowIfCancellationRequested();
        if (contenido.CanSeek)
        {
            contenido.SetLength(0);
        }

        await contenido.WriteAsync(Encoding.UTF8.GetBytes(Cabecera + "\r\n"), ct);
        return true;
    }
}
