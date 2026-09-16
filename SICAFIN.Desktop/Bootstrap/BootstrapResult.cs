using System;

namespace SICAFIN.Desktop.Bootstrap;

public sealed class BootstrapResult : IDisposable
{
    internal bool Disposed { get; private set; }

    public void Dispose()
    {
        if (Disposed)
        {
            return;
        }

        Disposed = true;
    }
}
