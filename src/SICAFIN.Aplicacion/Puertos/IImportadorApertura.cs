using SICAFIN.Dominio.Comun;

namespace SICAFIN.Aplicacion.Puertos;

/// <summary>
/// Puerto para validación, ensayo, carga inicial y cierre de apertura desde plantillas oficiales
/// (U-01 CA-3, SCRUM-141).
/// </summary>
public interface IImportadorApertura
{
    /// <summary>Valida estructura, duplicados y referencias de un lote de apertura.</summary>
    Task<Resultado<int>> ValidarLote(Guid archivoId, string tipo, CancellationToken ct = default);

    /// <summary>Ejecuta el ensayo o la carga definitiva de saldos y movimientos iniciales.</summary>
    Task<Resultado<int>> Cargar(Guid archivoId, string tipo, bool ensayo, CancellationToken ct = default);

    /// <summary>Concilia los saldos cargados contra los totales autorizados al corte.</summary>
    Task<Resultado<int>> Conciliar(DateOnly corte, CancellationToken ct = default);

    /// <summary>Cierra de forma irreversible la apertura vinculando el acta suscrita.</summary>
    Task<Resultado> CerrarApertura(Guid actaArchivoId, CancellationToken ct = default);

    /// <summary>Indica si la apertura inicial ya fue cerrada.</summary>
    Task<bool> AperturaRealizada(CancellationToken ct = default);
}
