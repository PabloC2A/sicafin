namespace SICAFIN.Application.Seguridad;

public sealed class ConflictoConcurrenciaUsuarioException(Exception causa)
    : Exception("La cuenta cambió durante la operación. Actualice los datos y vuelva a intentarlo.", causa);
