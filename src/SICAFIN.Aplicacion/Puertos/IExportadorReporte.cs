using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.Puertos;

/// <summary>Formatos documentales soportados en servidor (ADR-033, DEC-78).</summary>
public enum FormatoSalida
{
    /// <summary>Documento PDF generado con QuestPDF.</summary>
    Pdf,

    /// <summary>Libro Excel generado con ClosedXML.</summary>
    Excel,
}

/// <summary>Archivo binario generado en servidor para transferencia por gRPC hacia el escritorio.</summary>
public sealed record ArchivoSalida(
    string NombreArchivo,
    string TipoContenido,
    byte[] Contenido,
    string HuellaSha256);

/// <summary>Metadatos e integridad SHA-256 de un documento exportado directamente en un flujo.</summary>
public sealed record MetadatosArchivoSalida(
    string NombreArchivo,
    string TipoContenido,
    long TamanoBytes,
    string HuellaSha256);

/// <summary>
/// Puerto de generación documental en servidor (<c>SICAFIN.Infraestructura.Reportes</c>; U-01 CA-3).
/// </summary>
public interface IExportadorReporte
{
    /// <summary>Genera un PDF o libro Excel a partir de <paramref name="tabla"/>.</summary>
    Task<Resultado<ArchivoSalida>> GenerarArchivo(TablaReporte tabla, FormatoSalida formato, CancellationToken ct = default);

    /// <summary>
    /// Genera un PDF o libro Excel escribiéndolo directamente sobre <paramref name="destino"/> para evitar
    /// duplicar binarios completos en memoria durante el envío por fragmentos.
    /// </summary>
    Task<Resultado<MetadatosArchivoSalida>> ExportarEnFlujo(
        TablaReporte tabla,
        FormatoSalida formato,
        Stream destino,
        CancellationToken ct = default);

    /// <summary>Solicita la impresión directa del reporte hacia una impresora configurada.</summary>
    Task<Resultado> Imprimir(TablaReporte tabla, string impresora, CancellationToken ct = default);
}
