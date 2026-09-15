# 03.5 — Persistencia Modular con EF Core 10 y SQLite

Este documento establece las convenciones de acceso a datos, diseño relacional y buenas prácticas de **Entity Framework Core 10** en **`SICAFIN.Infrastructure`**.

---

## 1. Organización del Código de Persistencia

Toda la lógica de acceso a datos reside modularizada bajo `SICAFIN.Infrastructure.Persistence`:

```text
SICAFIN.Infrastructure/
└── Persistence/
    ├── SicafinDbContext.cs
    ├── SicafinDbContextFactory.cs       # IDesignTimeDbContextFactory
    ├── UnitOfWork.cs
    ├── RepositorioBase.cs
    ├── Interceptors/                    # IntegridadContable, InmutabilidadFinanciera
    ├── Configurations/                  # IEntityTypeConfiguration<T> modulares
    │   ├── Clientes/
    │   ├── Creditos/
    │   ├── Ahorros/
    │   ├── Caja/
    │   └── Contabilidad/
    └── Repositories/                    # Implementaciones de contratos de repositorio
```

---

## 2. Configuraciones Modulares (`IEntityTypeConfiguration<T>`)

Prohibido configurar mapeos dentro de un método `OnModelCreating` monolítico. Cada entidad posee su propia configuración `internal sealed class`:

```csharp
namespace SICAFIN.Infrastructure.Persistence.Configurations.Clientes;

internal sealed class ClienteConfiguration : IEntityTypeConfiguration<Cliente>
{
    public void Configure(EntityTypeBuilder<Cliente> builder)
    {
        builder.ToTable("Clientes");

        builder.HasKey(c => c.Id);

        builder.Property(c => c.NumeroCliente)
            .IsRequired()
            .HasMaxLength(20);

        builder.HasIndex(c => c.NumeroCliente)
            .IsUnique();

        // Mapeo de Value Object o entidad propia:
        builder.OwnsMany(c => c.Direcciones, dir =>
        {
            dir.ToTable("ClienteDirecciones");
            dir.WithOwner().HasForeignKey("ClienteId");
        });
    }
}
```

Registro automático en `SicafinDbContext`:
```csharp
protected override void OnModelCreating(ModelBuilder modelBuilder)
{
    base.OnModelCreating(modelBuilder);
    modelBuilder.ApplyConfigurationsFromAssembly(typeof(SicafinDbContext).Assembly);
}
```

---

## 3. Directrices de Consulta y Rendimiento

### 3.1 Consultas de Lectura con `.AsNoTracking()`
Toda consulta ejecutada desde un handler de consulta CQRS o servicio de reporte debe incluir `.AsNoTracking()`. Esto evita que EF Core registre las entidades en el `ChangeTracker`, reduciendo significativamente el consumo de memoria y tiempo de CPU.

### 3.2 Mitigación de Producto Cartesiano con `.AsSplitQuery()`
Cuando se consultan entidades con múltiples colecciones dependientes (por ejemplo, `Credito` que carga `Cuotas`, `Garantes` y `Transacciones`), la generación de un único `JOIN` masivo produce duplicación cartesiana de filas en SQLite. Es obligatorio invocar `.AsSplitQuery()`:

```csharp
var credito = await dbSet
    .Include(c => c.Cuotas)
    .Include(c => c.Garantes)
    .Include(c => c.Transacciones)
    .AsSplitQuery()
    .FirstOrDefaultAsync(c => c.Id == id, ct);
```

### 3.3 Operaciones Directas en Lote
Para modificaciones masivas sobre grandes volúmenes de datos que no requieren validación de ciclo de vida agregado a agregado en memoria, utilizar `ExecuteUpdateAsync` o `ExecuteDeleteAsync`.

---

## 4. Cifrado Transparente en Reposo (SQLCipher AES-256)

La base de datos SQLite se almacena cifrada a nivel de archivo físico mediante `SQLitePCLRaw.bundle_e_sqlcipher`:

```csharp
// Inicialización obligatoria en arranque de infraestructura:
SQLitePCL.Batteries_V2.Init();

// Cadena de conexión con contraseña:
var connectionString = new SqliteConnectionStringBuilder
{
    DataSource = rutaBaseDatos,
    Password = claveCifrado,
    Mode = SqliteOpenMode.ReadWriteCreate
}.ToString();
```

---

## 5. Interceptors de EF Core

Los interceptores actúan como guardianes automáticos en el ciclo de vida de persistencia:

1. **`IntegridadContableInterceptor`**:
   Inspecciona las entidades `AsientoContable` marcadas como `Publicado`. Si `TotalDebe != TotalHaber`, cancela el guardado y lanza una excepción de integridad financiera.
2. **`InmutabilidadFinancieraInterceptor`**:
   Comprueba que ninguna entidad financiera confirmada (movimientos de caja, pagos de cuotas, asientos publicados) pase a estado `EntityState.Modified` o `EntityState.Deleted`.
