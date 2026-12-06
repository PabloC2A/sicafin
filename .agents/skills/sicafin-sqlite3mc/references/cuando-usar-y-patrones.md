# Cuándo usar SQLite3MC 2.7.1, dónde NO conviene y patrones de valor (C# 14)

Guía agnóstica para decidir cuándo cifrar SQLite con **SQLite3 Multiple Ciphers (`SQLite3MC.PCLRaw.bundle` 2.7.1 / SQLite 3.54.1)**, dónde NO conviene y cómo operarlo de forma segura en **.NET 10 / C# 14**.

## 1. Dónde SÍ conviene usar SQLite3MC

- **Aplicaciones de escritorio, *on-premise* o edge con datos sensibles en reposo**: datos financieros, médicos, PII o credenciales locales donde el archivo `.db` podría ser copiado desde el disco o un respaldo USB.
- **Requisitos de cifrado transparente de página con integridad (AEAD / HMAC)** sin administrar un servidor RDBMS externo ni depender de licencias comerciales (SQLite3MC es MIT/open source).
- **Respaldos cifrados y rotación de claves en caliente**: `SqliteConnection.BackupDatabase` conserva el cifrado en el destino y `PRAGMA rekey` rota la clave sin exportar texto plano al disco.
- **Interoperabilidad controlada con múltiples esquemas de cifrado** (`aegis`, `ascon128`, `chacha20`, `sqlcipher`) desde un único binario nativo.

## 2. Dónde NO conviene usar SQLite3MC

- **Alta concurrencia de escritura desde múltiples hosts o microservicios distribuidos**: SQLite (cifrado o no) tiene un único escritor a la vez; para concurrencia multi-nodo usar PostgreSQL/SQL Server con TLS + TDE.
- **Bases de solo lectura con datos públicos o catálogos sin confidencialidad**: el cifrado añade costo de KDF al abrir cada conexión (especialmente con `Pooling=False`) y complica diagnóstico sin beneficio real.
- **Entornos donde múltiples procesos desconocidos abren el mismo `.db` por red (SMB/NFS)**: los bloqueos de red corrompen archivos SQLite y WAL no funciona entre máquinas distintas.
- **Cuando el atacante ya controla el proceso en ejecución (RAM)**: el cifrado en reposo protege el archivo en disco y respaldos, **no** defiende contra lectura de memoria de un proceso comprometido.

## 3. Patrones de alto valor en C# 14

### Apertura segura con verificación obligatoria de cifrado y versión real
```csharp
using Microsoft.Data.Sqlite;

public static SqliteConnection AbrirBaseCifrada(string rutaBase, string claveHex, string cifrado = "aegis")
{
    var csb = new SqliteConnectionStringBuilder
    {
        DataSource = rutaBase,
        Mode = SqliteOpenMode.ReadWrite,
        Pooling = false,
    };

    var cn = new SqliteConnection(csb.ToString());
    cn.Open();

    using (var cmd = cn.CreateCommand())
    {
        // Orden obligatorio: PRAGMA cipher -> parámetros -> PRAGMA key
        cmd.CommandText = $"""
            PRAGMA cipher = '{cifrado}';
            PRAGMA key = "x'{claveHex}'";
            SELECT count(*) FROM sqlite_master;
            """;
        _ = cmd.ExecuteScalar();
    }

    return cn;
}
```

> **Verificación real en 2.7.1**: `SELECT sqlite3mc_version();` confirma la versión cargada. Recordar que **`aes256gcm` NO existe en 2.7.1** (`Cipher 'aes256gcm' unknown`): en bases nuevas empezar por `aegis`, `ascon128` o `chacha20`.

### Respaldo cifrado sin exponer texto plano en disco
```csharp
public static void RespaldarCifrado(SqliteConnection origenAbierta, SqliteConnection destinoCifradoAbierto)
{
    // Ambos extremos deben estar abiertos con su PRAGMA cipher + PRAGMA key antes de copiar
    origenAbierta.BackupDatabase(destinoCifradoAbierto);
}
```

## 4. Antipatrones y cifrados obsoletos a evitar

- **Ejecutar `PRAGMA key` antes de `PRAGMA cipher`**: cifra o intenta abrir con el cifrado por defecto sin avisar.
- **Usar algoritmos sin autenticación o heredados en bases nuevas**: evitar `rc4`, `aes128cbc`, `aes256cbc` (sin HMAC/AEAD) y modo `legacy` salvo compatibilidad obligatoria con una base existente.
- **No ejecutar una lectura real (`SELECT count(*) FROM sqlite_master`) tras `PRAGMA key`**: el error de clave incorrecta o parámetro mal escrito no siempre aparece en el `PRAGMA` sino en la primera lectura de página.
- **Hacer `PRAGMA rekey` con transacciones abiertas o sin copia verificada previa**: un corte a mitad de `rekey` sin respaldo verificado puede dejar la base irrecuperable.
- **Guardar claves o contraseñas en código, appsettings en texto plano o logs**: proteger siempre con DPAPI / almacén de secretos del SO.
