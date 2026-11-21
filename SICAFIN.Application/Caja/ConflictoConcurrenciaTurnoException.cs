namespace SICAFIN.Application.Caja;

public sealed class ConflictoConcurrenciaTurnoException(Exception causa)
    : Exception("El turno de caja cambió durante la operación. Actualice el turno y revise los datos.", causa);
