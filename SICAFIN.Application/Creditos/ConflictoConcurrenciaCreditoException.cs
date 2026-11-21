namespace SICAFIN.Application.Creditos;

public sealed class ConflictoConcurrenciaCreditoException(Exception causa)
    : Exception("El crédito cambió durante la operación. Actualice los datos y revise la operación.", causa);
