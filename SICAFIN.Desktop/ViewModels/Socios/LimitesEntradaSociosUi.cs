namespace SICAFIN.Desktop.ViewModels.Socios;

/// <summary>
/// Límites defensivos compartidos por los formularios de socios. Reflejan los
/// tamaños aceptados por Application y persistencia para evitar rechazos tardíos.
/// </summary>
public static class LimitesEntradaSociosUi
{
    public const int Documento = 20;
    public const int Nombres = 100;
    public const int Telefono = 20;
    public const int CelularEcuador = 10;
    public const int TelefonoConvencionalEcuador = 9;
    public const int Correo = 100;
    public const int CiudadProvincia = 100;
    public const int Calle = 200;
    public const int Recinto = 100;
    public const int Pais = 60;
    public const int CodigoPostal = 20;
    public const int Observacion = 500;
    public const int Ocupacion = 100;
    public const int IdentificadorAdicional = 30;
    public const int DescripcionIdentificador = 200;
    public const int Referencia = 60;
    public const int Banco = 100;
    public const int MotivoAuditoria = 500;
}
