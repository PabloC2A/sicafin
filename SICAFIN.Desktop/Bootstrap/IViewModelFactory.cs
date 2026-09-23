using System;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using SICAFIN.Desktop.Services;

namespace SICAFIN.Desktop.Bootstrap;

/// <summary>
/// Resuelve ViewModels desde el scope activo (session/login) sin exponer
/// IServiceProvider en Shell ni ViewModels (fitness T-ARCH-4).
/// </summary>
public interface IViewModelFactory
{
    T Crear<T>() where T : notnull;
}

/// <summary>
/// Implementación Scoped: captura el IServiceProvider del scope de la sesión.
/// </summary>
internal sealed class ScopeViewModelFactory(IServiceProvider scopeProvider) : IViewModelFactory
{
    public T Crear<T>() where T : notnull
        => scopeProvider.GetRequiredService<T>();
}
