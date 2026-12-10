namespace SICAFIN.Contratos.Comun;

/// <summary>
/// Claves contractuales de operación utilizadas para la verificación de idempotencia de comandos
/// entre el servicio y el cliente de escritorio.
/// </summary>
public static class OperacionesIdempotentes
{
    /// <summary>Cobro de cuota de crédito en caja operativa.</summary>
    public const string CobrarCuotaCredito = "D1.CobrarCuotaDeCredito";

    /// <summary>Cobro de cargo al socio en caja operativa.</summary>
    public const string CobrarCargoSocio = "D1.CobrarCargoDelSocio";

    /// <summary>Resolución de una solicitud de doble firma o aprobación operativa.</summary>
    public const string ResolverSolicitudAprobacion = "RESOLVER_SOLICITUD_APROBACION";

    /// <summary>Cierre de arqueo sorpresivo de caja.</summary>
    public const string HacerArqueoSorpresivo = "D2.HacerArqueoSorpresivo";

    /// <summary>Traslado de fondos retenidos por orden judicial hacia la cuenta única del BCE.</summary>
    public const string TrasladarFondosJudicial = "D3.TrasladarFondosJudicial";

    /// <summary>Registro de vínculo laboral o de proveedor de una persona.</summary>
    public const string RegistrarRolEmpleadoOProveedor = "D3.RegistrarEmpleadoOProveedor.RegistrarRol";

    /// <summary>Terminación de vínculo laboral o de proveedor de una persona.</summary>
    public const string TerminarRolEmpleadoOProveedor = "D3.RegistrarEmpleadoOProveedor.TerminarRol";

    /// <summary>Análisis de capacidad de pago de una solicitud de crédito.</summary>
    public const string AnalizarCapacidadPago = "D5.AnalizarCapacidadDePago";

    /// <summary>Registro contable de nota de débito o nota de crédito.</summary>
    public const string RegistrarNotaDebitoCredito = "D8.RegistrarNotaDebitoCredito";

    /// <summary>Registro de orden de pago en tesorería/caja.</summary>
    public const string RegistrarOrdenPago = "D9.RegistrarOrdenDePago";

    /// <summary>Registro de orden de ingreso en tesorería/caja.</summary>
    public const string RegistrarOrdenIngreso = "D9.RegistrarOrdenDeIngreso";
}
