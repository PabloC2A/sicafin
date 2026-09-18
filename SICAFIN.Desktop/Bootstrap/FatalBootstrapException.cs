using System;

namespace SICAFIN.Desktop.Bootstrap;

public sealed class FatalBootstrapException : Exception
{
    public int ExitCode { get; } = 1;

    public FatalBootstrapException(string message)
        : base(message)
    {
    }

    public FatalBootstrapException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    public FatalBootstrapException(string message, int exitCode)
        : base(message)
    {
        ExitCode = exitCode;
    }

    public FatalBootstrapException(string message, Exception innerException, int exitCode)
        : base(message, innerException)
    {
        ExitCode = exitCode;
    }
}

