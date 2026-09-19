using System.Diagnostics.CodeAnalysis;

namespace SICAFIN.Domain.Common;

public sealed class Resultado<T>
{
    private readonly T? _valor;
    private readonly IReadOnlyList<DomainError> _errores;

    public bool EsExitoso { get; }

    [MemberNotNullWhen(true, nameof(_valor))]
    public bool TieneValor => EsExitoso;

    public IReadOnlyList<DomainError> Errores => _errores;

    public T Valor => EsExitoso
        ? _valor!
        : throw new InvalidOperationException("No se puede obtener el valor de un resultado fallido.");

    private Resultado(T valor)
    {
        _valor = valor;
        _errores = [];
        EsExitoso = true;
    }

    private Resultado(IReadOnlyList<DomainError> errores)
    {
        _valor = default;
        _errores = errores;
        EsExitoso = false;
    }

    [SuppressMessage("Design", "CA1000:No declarar miembros estáticos en tipos genéricos",
        Justification = "Fábricas del patrón Result<T>; el consumo como Resultado<T>.Exitoso(...) es intencional.")]
    public static Resultado<T> Exitoso(T valor) => new(valor);

    [SuppressMessage("Design", "CA1000:No declarar miembros estáticos en tipos genéricos",
        Justification = "Fábricas del patrón Result<T>; el consumo como Resultado<T>.Fallido(...) es intencional.")]
    public static Resultado<T> Fallido(params DomainError[] errores) =>
        errores is null || errores.Length == 0
            ? throw new DomainException("El resultado fallido exige al menos un error.")
            : new(errores);

    [SuppressMessage("Design", "CA1000:No declarar miembros estáticos en tipos genéricos",
        Justification = "Fábricas del patrón Result<T>; el consumo como Resultado<T>.Fallido(...) es intencional.")]
    public static Resultado<T> Fallido(IReadOnlyList<DomainError> errores) =>
        errores is null || errores.Count == 0
            ? throw new DomainException("El resultado fallido exige al menos un error.")
            : new(errores);

    public static implicit operator Resultado<T>(T valor) => Exitoso(valor);

    public static implicit operator Resultado<T>(DomainError error) => Fallido(error);

    public Resultado<TSalida> Map<TSalida>(Func<T, TSalida> transformacion)
    {
        return EsExitoso
            ? Resultado<TSalida>.Exitoso(transformacion(_valor!))
            : Resultado<TSalida>.Fallido(_errores);
    }

    public async Task<Resultado<TSalida>> MapAsync<TSalida>(Func<T, Task<TSalida>> transformacion)
    {
        return EsExitoso
            ? Resultado<TSalida>.Exitoso(await transformacion(_valor!))
            : Resultado<TSalida>.Fallido(_errores);
    }
}
