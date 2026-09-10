namespace SICAFIN.Domain.Common;

public interface IDominioEvento
{
    Guid Id { get; }
    DateTime OcurridoEn { get; }
}
