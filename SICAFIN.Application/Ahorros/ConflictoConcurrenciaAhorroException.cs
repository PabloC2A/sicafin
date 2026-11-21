namespace SICAFIN.Application.Ahorros;

public sealed class ConflictoConcurrenciaAhorroException(Exception causa)
    : Exception("La cuenta de ahorro cambió durante la operación. Actualice la cuenta y revise los datos.", causa);
