using System.Collections.Generic;
using System.Linq;
using SICAFIN.Domain.Common;

namespace SICAFIN.Desktop.Presentation.Messages;

/// <summary>Texto para el operador a partir de los errores de un Resultado fallido.</summary>
public static class MensajesError
{
    public static string Unir(IEnumerable<DomainError> errores)
        => string.Join(" ", errores.Select(e => e.Mensaje));
}
