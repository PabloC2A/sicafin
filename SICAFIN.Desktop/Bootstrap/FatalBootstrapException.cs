using System;

namespace SICAFIN.Desktop.Bootstrap;

public sealed class FatalBootstrapException : Exception
{
    public FatalBootstrapException(string message)
        : base(message)
    {
    }
}
