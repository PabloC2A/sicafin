using System;

namespace SICAFIN.Desktop.Bootstrap;

public sealed class FatalBootstrapException : Exception
{
    public FatalBootstrapException(string message)
        : base(message)
    {
    }

    public FatalBootstrapException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
