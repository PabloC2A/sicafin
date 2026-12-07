# API y patrones de `Konscious.Security.Cryptography.Argon2` 1.3.1 en C# 14

Catálogo verificado contra `Konscious.Security.Cryptography.Argon2 1.3.1` (`lib/net8.0/Konscious.Security.Cryptography.Argon2.xml`, 20 miembros, 0 obsoletos).

## 1. Dónde SÍ y dónde NO usar Argon2id

- **SÍ**: almacenamiento de contraseñas de usuarios (`Argon2id`), derivación de llaves criptográficas a partir de contraseñas humanas (*key stretching*).
- **NO**:
  - Integridad de archivos, firmas de bitácora o deduplicación (es deliberadamente lento y consume RAM → usar `SHA256`).
  - Tokens de sesión o API keys de ≥128 bits aleatorios (usar `SHA256` o `HMACSHA256`).
  - Subclaves desde una llave maestra ya aleatoria de 256 bits (usar `System.Security.Cryptography.HKDF`).

## 2. API completa de `Argon2` / `Argon2id` (1.3.1)

- **Clases**: `Argon2id` (recomendada), `Argon2i`, `Argon2d` (evitar salvo caso especializado).
- **Constructor**: `new Argon2id(byte[] password)` — recibe los bytes UTF-8 de la contraseña.
- **Propiedades**:
  - `Salt` (`byte[]`): sal aleatoria única (≥16 bytes).
  - `MemorySize` (`int`): memoria en **KiB** (p. ej. `65_536` = 64 MiB; `19_456` = 19 MiB).
  - `Iterations` (`int`): número de pasadas sobre la memoria (`t` ≥ 2).
  - `DegreeOfParallelism` (`int`): hilos/carriles paralelos (`p`, típicamente `1`–`4`).
  - `KnownSecret` (`byte[]?`): *pepper* opcional guardado fuera de la base de datos.
  - `AssociatedData` (`byte[]?`): datos asociados no secretos opcionales.
- **Métodos**: `GetBytes(int bc)`, `GetBytesAsync(int bc)`, `Reset()`, `Dispose()`.

## 3. Patrón de producción con formato PHC y tiempo constante (C# 14)

```csharp
using System.Security.Cryptography;
using System.Text;
using Konscious.Security.Cryptography;

public static class HashContraseniaArgon2
{
    private const int MemoriaKib = 65_536; // 64 MiB
    private const int Iteraciones = 3;
    private const int Paralelismo = 4;
    private const int TamanoSal = 16;
    private const int TamanoHash = 32;

    public static string Hashear(string contrasenia)
    {
        ArgumentException.ThrowIfNullOrEmpty(contrasenia);
        var sal = RandomNumberGenerator.GetBytes(TamanoSal);
        var pwdBytes = Encoding.UTF8.GetBytes(contrasenia);

        try
        {
            using var argon2 = new Argon2id(pwdBytes)
            {
                Salt = sal,
                MemorySize = MemoriaKib,
                Iterations = Iteraciones,
                DegreeOfParallelism = Paralelismo,
            };

            var hash = argon2.GetBytes(TamanoHash);
            return $"$argon2id$v=19$m={MemoriaKib},t={Iteraciones},p={Paralelismo}${Convert.ToBase64String(sal)}${Convert.ToBase64String(hash)}";
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pwdBytes);
        }
    }

    public static bool Verificar(string contrasenia, string phcAlmacenado)
    {
        if (string.IsNullOrEmpty(contrasenia) || string.IsNullOrWhiteSpace(phcAlmacenado))
            return false;

        var partes = phcAlmacenado.Split('$', StringSplitOptions.RemoveEmptyEntries);
        if (partes.Length != 5 || partes[0] != "argon2id" || partes[1] != "v=19")
            return false;

        // Parseo defensivo de m=, t=, p=
        int m = 0, t = 0, p = 0;
        foreach (var kv in partes[2].Split(','))
        {
            if (kv.StartsWith("m=", StringComparison.Ordinal) && int.TryParse(kv[2..], out var mv)) m = mv;
            else if (kv.StartsWith("t=", StringComparison.Ordinal) && int.TryParse(kv[2..], out var tv)) t = tv;
            else if (kv.StartsWith("p=", StringComparison.Ordinal) && int.TryParse(kv[2..], out var pv)) p = pv;
        }
        if (m <= 0 || t <= 0 || p <= 0) return false;

        var sal = Convert.FromBase64String(partes[3]);
        var esperado = Convert.FromBase64String(partes[4]);
        var pwdBytes = Encoding.UTF8.GetBytes(contrasenia);

        try
        {
            using var argon2 = new Argon2id(pwdBytes)
            {
                Salt = sal,
                MemorySize = m,
                Iterations = t,
                DegreeOfParallelism = p,
            };

            var calculado = argon2.GetBytes(esperado.Length);
            return CryptographicOperations.FixedTimeEquals(esperado, calculado);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(pwdBytes);
        }
    }
}
```

## 4. Antipatrones a evitar

- **Confundir `MemorySize` con bytes**: `MemorySize = 64` son 64 **KiB** (trivial de crackear), NO 64 MiB (`65_536`).
- **Comparar con `string.Equals` o `SequenceEqual`**: expone *timing side-channel*; usar siempre `CryptographicOperations.FixedTimeEquals`.
- **No limitar concurrencia en endpoints de login**: con `64 MiB` por hash, 100 logins simultáneos consumen 6.4 GB de RAM (DoS por memoria). Combinar con *rate limiting* y/o `SemaphoreSlim`.
- **Recortar contraseñas silenciosamente** (p. ej. a 72 bytes como bcrypt): Argon2 acepta contraseñas largas; solo poner un tope razonable anti-DoS (ej. 1024 chars) rechazando explícitamente si se excede.
