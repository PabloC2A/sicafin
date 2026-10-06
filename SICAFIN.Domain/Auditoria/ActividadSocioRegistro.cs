namespace SICAFIN.Domain.Auditoria;
public sealed record ActividadSocioRegistro(DateTime Fecha, string Accion, string Usuario, string Resultado, string Detalle);
