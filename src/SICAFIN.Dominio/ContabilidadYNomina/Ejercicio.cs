using SICAFIN.Dominio.Comun;

namespace SICAFIN.Dominio.ContabilidadYNomina;

/// <summary>Estado del ciclo de vida de un ejercicio contable anual (<c>con_ejercicio</c>).</summary>
public enum EstadoEjercicio
{
    Abierto,
    Cerrado,
}

/// <summary>
/// Entidad raíz de agregado del ejercicio contable anual (<c>con_ejercicio</c>, <c>SCRUM-57</c>).
/// Controla la apertura de periodos mensuales mientras el ejercicio permanece abierto.
/// </summary>
public sealed class Ejercicio
{
    private Ejercicio(Guid ejercicioId, int anio, EstadoEjercicio estado)
    {
        EjercicioId = ejercicioId;
        Anio = anio;
        Estado = estado;
    }

    /// <summary>Identificador único del ejercicio contable.</summary>
    public Guid EjercicioId { get; }

    /// <summary>Año calendario del ejercicio contable.</summary>
    public int Anio { get; }

    /// <summary>Estado actual del ejercicio (<see cref="EstadoEjercicio.Abierto"/> o <see cref="EstadoEjercicio.Cerrado"/>).</summary>
    public EstadoEjercicio Estado { get; private set; }

    /// <summary>Representación literal del estado en SQLite (<c>ABIERTO</c> o <c>CERRADO</c>).</summary>
    public string EstadoSqlite => Estado == EstadoEjercicio.Abierto ? "ABIERTO" : "CERRADO";

    /// <summary>Crea un nuevo ejercicio contable en estado abierto.</summary>
    public static Resultado<Ejercicio> Crear(int anio, Guid? ejercicioId = null)
    {
        if (anio is < 2000 or > 2100)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El año del ejercicio contable debe estar entre 2000 y 2100.");
        }

        var id = ejercicioId ?? Guid.CreateVersion7();
        if (id == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador del ejercicio contable no es válido.");
        }

        return new Ejercicio(id, anio, EstadoEjercicio.Abierto);
    }

    /// <summary>Rehidrata un ejercicio contable desde persistencia.</summary>
    public static Resultado<Ejercicio> Rehidratar(Guid ejercicioId, int anio, string estadoSqlite)
    {
        if (ejercicioId == Guid.Empty)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El identificador del ejercicio contable no es válido.");
        }

        if (anio < 0)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, "El año del ejercicio contable no puede ser negativo.");
        }

        var estado = estadoSqlite switch
        {
            "ABIERTO" => EstadoEjercicio.Abierto,
            "CERRADO" => EstadoEjercicio.Cerrado,
            _ => (EstadoEjercicio?)null,
        };

        if (estado is null)
        {
            return Error.Funcional(CodigosError.PersistenciaValidacion, $"El estado de ejercicio '{estadoSqlite}' no es válido.");
        }

        return new Ejercicio(ejercicioId, anio, estado.Value);
    }

    /// <summary>
    /// Abre un nuevo periodo contable mensual dentro del ejercicio si este permanece abierto (<c>SCRUM-57</c>).
    /// </summary>
    public Resultado<PeriodoContable> AbrirPeriodo(int mes, Guid? periodoContableId = null)
    {
        if (Estado != EstadoEjercicio.Abierto)
        {
            return Error.Funcional(
                CodigosError.Con015,
                "No se puede abrir un periodo contable en un ejercicio que ya está cerrado.");
        }

        return PeriodoContable.CrearAbierto(EjercicioId, Anio, mes, periodoContableId);
    }

    /// <summary>Cierra el ejercicio contable de forma irreversible.</summary>
    public Resultado Cerrar()
    {
        if (Estado != EstadoEjercicio.Abierto)
        {
            return Error.Funcional(CodigosError.Con015, "El ejercicio contable ya se encuentra cerrado.");
        }

        Estado = EstadoEjercicio.Cerrado;
        return Resultado.Exito();
    }
}
