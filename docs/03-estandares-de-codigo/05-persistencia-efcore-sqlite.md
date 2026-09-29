# 03.5 — Persistencia Modular con EF Core 10 y SQLite

Este documento establece las convenciones de acceso a datos, diseño relacional y buenas prácticas de **Entity Framework Core 10** en **`SICAFIN.Infrastructure`**.

---

## 1. Organización del Código de Persistencia

Toda la lógica de acceso a datos reside bajo `SICAFIN.Infrastructure.Persistence`:

```text
SICAFIN.Infrastructure/
└── Persistence/
    ├── SicafinDbContext.cs              # DbContext principal con ApplyConfigurationsFromAssembly
    ├── SicafinDbContextFactory.cs       # IDesignTimeDbContextFactory para migraciones CLI
    ├── UnitOfWork.cs                    # Coordinación atómica y despacho de IDominioEvento
    ├── RepositorioBase.cs               # Operaciones CRUD atómicas compartidas
    ├── ClienteRepositorio.cs            # Repositorios concretos directamente en raíz de Persistence
    ├── CreditoRepositorio.cs
    ├── CuentaAhorroRepositorio.cs
    ├── CajaRepositorio.cs
    ├── ...                              # Resto de repositorios por agregado
    ├── Interceptors/                    # Interceptores de ChangeTracker
    │   ├── IntegridadContableInterceptor.cs
    │   └── InmutabilidadFinancieraInterceptor.cs
    ├── Configurations/                  # 10 directorios temáticos con IEntityTypeConfiguration<T>
    │   ├── Ahorros/                     # Cuentas de ahorro, DPF y movimientos
    │   ├── Aportes/                     # Cuentas de aportación estatutaria
    │   ├── Auditoria/                   # AuditoriaComando
    │   ├── Caja/                        # Cajas físicas, turnos y arqueos
    │   ├── Catalogos/                   # Monedas, impuestos, feriados, mora
    │   ├── Clientes/                    # Socios, direcciones, familiares
    │   ├── Contabilidad/                # Asientos, cuentas contables y periodos
    │   ├── Creditos/                    # Créditos, cuotas, garantías y cargos
    │   ├── Notificaciones/              # Mensajería y avisos del sistema
    │   └── Seguridad/                   # Usuarios, roles y sesiones
    ├── Contabilidad/                    # Repositorios especializados de contabilidad
    ├── Migrations/                      # Historial sincronizado de 7 migraciones EF Core
    └── Seeds/                           # Catálogos maestros iniciales (SeedRoles, etc.)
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

---

## 6. Historial de Migraciones EF Core Sincronizadas

La infraestructura cuenta con **7 migraciones oficiales** ordenadas cronológicamente bajo `SICAFIN.Infrastructure.Persistence.Migrations`:

| # | Migración | Descripción y Alcance |
| :---: | :--- | :--- |
| 1 | `20260910150643_Inicial` | Esquema base inicial: clientes, catálogos, contabilidad, cajas, ahorros y créditos. |
| 2 | `20260910151634_Fase5` | Ajustes de integridad en relaciones de cartera y plan de cuentas. |
| 3 | `20260910171952_FaseD3Mora` | Tablas de canastas de mora, rangos de días y clasificación regulatoria. |
| 4 | `20260910172632_FaseD4Cartera` | Provisiones de cartera, reestructuraciones y estados de créditos ampliados. |
| 5 | `20260910174239_FaseD6Cierre` | Cierres contables mensuales/anuales y resúmenes operativos de caja. |
| 6 | `20260911201404_FaseD7Integridad` | Refuerzo de claves foráneas, índices de búsqueda y restricciones de inmutabilidad. |
| 7 | `20260917034925_FaseD8Dpf` | Soporte para Depósitos a Plazo Fijo: campos `PlazoDias` y `FechaVencimiento` en cuentas de ahorro. |
