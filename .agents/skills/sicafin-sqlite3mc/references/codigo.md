# Código y plataformas

Ejecutado en Windows 11 con .NET 10, `SQLite3MC.PCLRaw.bundle` 2.7.1, `Microsoft.Data.Sqlite.Core` 10.0.15 y `SQLitePCLRaw.core` 3.0.5: C#, EF Core, VB.NET, F# y PowerShell. **Bash no se probó.**

**Requisitos comunes:** usar `Microsoft.Data.Sqlite.Core` (el paquete sin `.Core` trae SQLite sin cifrado), llamar `Batteries_V2.Init()` y obtener la clave de un almacén seguro.

**Por qué funciona:** `Password` hace que la biblioteca envíe `PRAGMA key` al abrir; el cifrado va en la URI, así queda configurado antes.

## C#

```csharp
SQLitePCL.Batteries_V2.Init();

var opciones = new SqliteConnectionStringBuilder
{
    DataSource = new Uri(ruta).AbsoluteUri + "?cipher=aegis",
    Password = clave,
    Pooling = false,
};
await using var conexion = new SqliteConnection(opciones.ToString());
await conexion.OpenAsync();

await using var orden = conexion.CreateCommand();
orden.CommandText = "SELECT count(*) FROM sqlite_master";   // falla si la clave no sirve
await orden.ExecuteScalarAsync();
```

Cuidados: la cadena de conexión contiene la clave (no registrarla); `string` no se puede borrar de memoria; con agrupación activada las conexiones conservan la clave.

## EF Core

Paquete `Microsoft.EntityFrameworkCore.Sqlite.Core`.

```csharp
public class Contexto(string cadenaCifrada) : DbContext
{
    public DbSet<Item> Items => Set<Item>();
    protected override void OnConfiguring(DbContextOptionsBuilder o) => o.UseSqlite(cadenaCifrada);
}
```

Funciona porque EF usa `Microsoft.Data.Sqlite` con la misma cadena; `EnsureCreated` creó la base cifrada. Cuidados: no activar el registro de datos sensibles; las herramientas de migración necesitan la clave.

## VB.NET

```vb
SQLitePCL.Batteries_V2.Init()
Dim b As New SqliteConnectionStringBuilder With {
    .DataSource = New Uri(ruta).AbsoluteUri & "?cipher=chacha20",
    .Password = clave,
    .Pooling = False
}
Using c As New SqliteConnection(b.ToString())
    c.Open()
End Using
```

## F#

```fsharp
SQLitePCL.Batteries_V2.Init()
let b = SqliteConnectionStringBuilder()
b.DataSource <- Uri(ruta).AbsoluteUri + "?cipher=chacha20"
b.Password <- clave
b.Pooling <- false
use c = new SqliteConnection(b.ToString())
c.Open()
```

## PowerShell 7

Cargar primero la biblioteca nativa: sin ello falla con `Unable to load DLL 'sqlite3mc'`.

```powershell
$np = "$env:USERPROFILE/.nuget/packages"
$null = [Runtime.InteropServices.NativeLibrary]::Load("$np/sqlite3mc.pclraw.lib/2.7.1/runtimes/win-x64/native/sqlite3mc.dll")
Add-Type -Path "$np/sqlitepclraw.core/3.0.5/lib/net8.0/SQLitePCLRaw.core.dll"
Add-Type -Path "$np/sqlite3mc.pclraw.provider/2.7.1/lib/net6.0-windows10.0.17763/SQLite3MC.PCLRaw.provider.dll"
Add-Type -Path "$np/sqlite3mc.pclraw.bundle/2.7.1/lib/netstandard2.0/SQLitePCLRaw.batteries_v2.dll"
Add-Type -Path "$np/microsoft.data.sqlite.core/10.0.15/lib/net8.0/Microsoft.Data.Sqlite.dll"
[SQLitePCL.Batteries_V2]::Init()
```

Después, igual que en C#. Rutas dependientes de versión y arquitectura.

## Bash (sin probar)

Con el ejecutable `sqlite3mc` de las versiones publicadas:

```bash
read -rs CLAVE
printf "PRAGMA cipher='chacha20';\nPRAGMA key='%s';\nSELECT count(*) FROM sqlite_master;\n" "$CLAVE" | sqlite3mc base.db
```

La clave va por la entrada estándar, no en la línea de comandos ni en el historial. Una comilla en la clave rompe la sentencia.

## Plataformas

El paquete trae binarios para Windows (x86, x64, ARM64), Linux (glibc y musl, varias arquitecturas), macOS, Mac Catalyst, iOS, Android y WebAssembly. Solo se probó Windows x64.

| Plataforma | Atención |
|---|---|
| ASP.NET Core | La clave desde un gestor de secretos; una conexión por petición paga la derivación |
| WPF, WinUI, Avalonia | La clave protegida con DPAPI; la interfaz no debe abrir la base si hay un servicio |
| MAUI | Guardar la clave en `SecureStorage` |
| Android | Clave en Keystore; ajustar `mcost` a la memoria |
| iOS | Cabecera en claro en contenedores compartidos, y guardar la sal; `mcost` ≤ 48128 |
| Linux | Sin DPAPI: permisos de archivo y un almacén de secretos |
