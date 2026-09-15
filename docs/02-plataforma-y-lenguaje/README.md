# 02 — Plataforma, Runtime y Guía Maestra del Lenguaje C# 14

Este apartado constituye la especificación oficial y guía de referencia del lenguaje **C# 14** y la plataforma **.NET 10** para todo el ecosistema de software de **SICAFIN**. Cada directriz, patrón y estructura de código aquí documentada es de cumplimiento estricto y mandatorio en todas las capas de la solución.

---

## 1. Configuración de Plataforma y Compilador (.NET 10 & C# 14)

Todos los proyectos de la solución (`SICAFIN.Domain`, `SICAFIN.Application`, `SICAFIN.Infrastructure`, `SICAFIN.Desktop`, `SICAFIN.Tests`) operan bajo la versión más reciente del runtime y el compilador de C#:

- **Target Framework**: `.NET 10.0` (`net10.0`).
- **SDK Oficial**: `10.0.400` fijado en `global.json` con política `rollForward: latestPatch`.
- **Versión del Lenguaje**: **C# 14** habilitada explícitamente mediante `<LangVersion>latest</LangVersion>`.
- **Modo Estricto de Compilación**: `<TreatWarningsAsErrors>true</TreatWarningsAsErrors>` activo en todos los archivos `.csproj`. Queda terminantemente prohibido ignorar o silenciar advertencias de compilación sin justificación técnica aprobada.
- **Tipos de Referencia Anulables**: `<Nullable>enable</Nullable>` activo globalmente para garantizar la seguridad frente a referencias nulas en tiempo de compilación.
- **Importaciones Implícitas**: `<ImplicitUsings>enable</ImplicitUsings>` para namespaces universales de la BCL.

### Plantilla Estándar de `.csproj` en SICAFIN
```xml
<Project Sdk="Microsoft.NET.Sdk">

  <PropertyGroup>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <LangVersion>latest</LangVersion>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>

</Project>
```

---

## 2. Índice de Guías Modulares

Para facilitar el estudio y la consulta rápida de cada aspecto del lenguaje y la plataforma, esta sección se divide en los siguientes manuales específicos:

1. **[01. Fundamentos del Lenguaje, Precisión Financiera y Control de Flujo](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/02-plataforma-y-lenguaje/01-fundamentos-csharp14.md)**:
   Declaración de variables, tipos integrales, la regla sagrada del tipo `decimal`, strings, pattern matching, cláusulas de guarda *fail-fast*, manejo de excepciones y tipos temporales (`DateOnly`, `DateTimeOffset`).

2. **[02. Programación Orientada a Objetos y Tipado Avanzado](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/02-plataforma-y-lenguaje/02-poo-y-tipado-avanzado.md)**:
   Clases selladas (`sealed`), constructores primarios, encapsulación, miembros estáticos, records inmutables, tuplas de valor, interfaces y tipos de referencia anulables (NRT).

3. **[03. Colecciones Modernas, Expresiones de Colección y Gestión de Memoria](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/02-plataforma-y-lenguaje/03-colecciones-y-memoria.md)**:
   Expresiones de colección `[]`, list patterns, `Span<T>` / `ReadOnlySpan<T>`, manipulación de buffers de alta eficiencia y optimizaciones LINQ.

4. **[04. Asincronía, Novedades Oficiales de C# 14 y Serialización](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/02-plataforma-y-lenguaje/04-asincronia-y-rendimiento.md)**:
   `async` / `await`, `ValueTask`, `CancellationToken`, serialización JSON con `System.Text.Json`, y catálogo de novedades C# 14 (`extension` members, `field` keyword, asignación condicional nula, etc.).

5. **[05. Matriz Oficial de Paquetes NuGet y Convenciones por Capa](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/02-plataforma-y-lenguaje/05-matriz-paquetes-nuget.md)**:
   Versiones exactas de librerías oficiales de la solución (EF Core 10.0.12, MediatR 14.2.0, FluentValidation 12.1.1, Riok.Mapperly, QuestPDF, Avalonia UI 12, Serilog) y sus directrices de uso.
