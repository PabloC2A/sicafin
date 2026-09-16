using System;

namespace SICAFIN.Desktop.Bootstrap;

public static class Bootstrapper
{
    public static BootstrapResult Iniciar(string[] args)
    {
        // TODO(Fase2): retirar --simulate-fatal-bootstrap una vez se disponga de la infraestructura de configuración.
        // Mecanismo exclusivo y temporal de verificación de Fail-Fast de Fase 1.
        // No debe persistirse, documentarse como configuración ni utilizarse en producción.
        for (int i = 0; i < args.Length; i++)
        {
            if (args[i].Equals("--simulate-fatal-bootstrap", StringComparison.Ordinal))
            {
                throw new FatalBootstrapException("Simulación de fallo crítico no recuperable en el bootstrap.");
            }
        }

        return new BootstrapResult();
    }
}
