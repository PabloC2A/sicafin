# 06 — Gestión de Entornos y Configuraciones en SICAFIN

Este documento detalla la arquitectura, configuración, secretos y procedimientos operativos para la ejecución y despliegue de **SICAFIN** en sus diferentes entornos.

---

## 1. Visión General de Entornos

SICAFIN implementa un modelo de cuatro entornos operativos independientes para garantizar la separación de datos, la seguridad criptográfica y la reproducibilidad de pruebas:

| Entorno | Propósito | Base de Datos SQLite | Clave de Cifrado (`SICAFIN_DB_KEY`) | Admin Inicial (`SICAFIN_ADMIN_KEY`) | Nivel Serilog |
|---|---|---|---|---|---|
| **Development** | Desarrollo local y pruebas unitarias | `%AppData%/Sicafin/sicafin.db` | Fallback local automático (`SICAFIN-DEV-LOCAL-KEY-2026`) | Fallback local automático (`admin123`) | `Debug` |
| **QA** | Aseguramiento de calidad y pruebas funcionales | `%AppData%/Sicafin/sicafin-qa.db` | **Obligatoria** (≥ 8 caracteres) | **Obligatoria** al aprovisionar (≥ 8 caracteres) | `Debug` |
| **Staging** | Homologación preoperativa | `%AppData%/Sicafin/sicafin-staging.db` | **Obligatoria** (≥ 8 caracteres) | **Obligatoria** al aprovisionar (≥ 8 caracteres) | `Information` |
| **Production** | Operación en producción | `%AppData%/Sicafin/sicafin.db` (o ruta en `Database:Path`) | **Obligatoria** (≥ 8 caracteres, alta entropía) | **Obligatoria** al aprovisionar (≥ 8 caracteres) | `Warning` |

---

## 2. Orden de Precedencia de Detección

El entorno activo se resuelve mediante `EnvironmentDetector` siguiendo un orden estricto de precedencia:

1. **Línea de comandos (CLI)**: `--environment <Nombre>` o `--environment=<Nombre>`.
2. **Variable de entorno específica**: `SICAFIN_ENVIRONMENT`.
3. **Variable de entorno estándar de .NET**: `DOTNET_ENVIRONMENT`.
4. **Fallback por omisión**: `Production` (Fail-safe: ante la ausencia de indicación explícita, se aplican las restricciones máximas de seguridad).

---

## 3. Jerarquía de Configuración (`IConfiguration`)

La configuración se ensambla jerárquicamente en `ConfigurationLoader`:

1. `appsettings.json` (valores base globales).
2. `appsettings.{Environment}.json` (sobrescribe valores para el entorno activo: `Development`, `QA`, `Staging`, `Production`).
3. Variables de entorno con prefijo `SICAFIN_` (los dos puntos `:` se sustituyen por doble guion bajo `__`, ej. `SICAFIN_Database__Path`).
4. Argumentos de línea de comandos CLI (`--Database:Key=...`, etc.).

---

## 4. Archivos de Configuración por Entorno

### 4.1 `SICAFIN.Desktop/appsettings.json` (Base)
```json
{
  "Application": {
    "Name": "SICAFIN"
  },
  "Serilog": {
    "MinimumLevel": {
      "Default": "Information"
    }
  }
}
```

### 4.2 `SICAFIN.Desktop/appsettings.Development.json`
```json
{
  "Application": {
    "Name": "SICAFIN (Desarrollo)"
  },
  "Serilog": {
    "MinimumLevel": {
      "Default": "Debug"
    }
  }
}
```

### 4.3 `SICAFIN.Desktop/appsettings.QA.json`
```json
{
  "Application": {
    "Name": "SICAFIN (QA)"
  },
  "Serilog": {
    "MinimumLevel": {
      "Default": "Debug"
    }
  }
}
```

### 4.4 `SICAFIN.Desktop/appsettings.Staging.json`
```json
{
  "Application": {
    "Name": "SICAFIN (Staging)"
  },
  "Serilog": {
    "MinimumLevel": {
      "Default": "Information"
    }
  }
}
```

### 4.5 `SICAFIN.Desktop/appsettings.Production.json`
```json
{
  "Application": {
    "Name": "SICAFIN"
  },
  "Serilog": {
    "MinimumLevel": {
      "Default": "Warning"
    }
  }
}
```

---

## 5. Plantillas de Variables de Entorno (`.env.*.example`)

Se proporcionan plantillas versionadas para cada entorno en la raíz del repositorio:

- `.env.development.example`: Configuración para desarrollo local sin fricción.
- `.env.qa.example`: Configuración con claves de prueba de QA y configuración de SonarQube local.
- `.env.staging.example`: Configuración para pruebas preoperativas y homologación.
- `.env.production.example`: Estructura para despliegue en producción con advertencias de seguridad.
- `.env`: Archivo local activo (ignorado por Git, inicializado en `Development`).

---

## 6. Formas de Ejecución

### 6.1 Vía Scripts de PowerShell (`scripts/`)

```powershell
# Cargar variables en la sesión actual
.\scripts\set-env.ps1 -Environment Development
.\scripts\set-env.ps1 -Environment QA -DbKey 'sicafin-qa-local-2026' -AdminKey 'admin-qa-local-2026'
.\scripts\set-env.ps1 -EnvFile .env.staging.example

# Ejecución directa asistida
.\scripts\run-dev.ps1
.\scripts\run-qa.ps1
.\scripts\run-staging.ps1
.\scripts\run-prod.ps1 -DbKey 'ClaveSeguraProd2026!'
```

### 6.2 Vía Perfiles de Ejecución (`launchSettings.json`)

Compatibles con Visual Studio, JetBrains Rider y `dotnet run`:

```powershell
dotnet run --project SICAFIN.Desktop --launch-profile Development
dotnet run --project SICAFIN.Desktop --launch-profile QA
dotnet run --project SICAFIN.Desktop --launch-profile Staging
dotnet run --project SICAFIN.Desktop --launch-profile Production
```

### 6.3 Vía VS Code (`.vscode/launch.json`)

Desde el panel *Run & Debug* de VS Code, seleccionar:
- `SICAFIN Desktop (Development)`
- `SICAFIN Desktop (QA)`
- `SICAFIN Desktop (Staging)`
- `SICAFIN Desktop (Production)`

### 6.4 Vía JetBrains Rider

Rider dispone de integración completa para todos los entornos mediante dos mecanismos nativos:

1. **Perfiles Compartidos de Proyecto (`.run/`)**:
   - `SICAFIN.Desktop: Development` (Perfil LaunchSettings para Desarrollo)
   - `SICAFIN.Desktop: QA` (Perfil LaunchSettings para QA)
   - `SICAFIN.Desktop: Staging` (Perfil LaunchSettings para Staging)
   - `SICAFIN.Desktop: Production` (Perfil LaunchSettings para Producción)
   - `SICAFIN.Desktop` (Configuración `.NET Project` con parámetros `--environment Development` y `.env` pre-enlazados)

2. **Perfiles de `launchSettings.json`**:
   - `SICAFIN.Desktop` (Perfil predeterminado con fallback local en Desarrollo, evitando el error de perfil no encontrado en Rider)
   - `Development`, `QA`, `Staging`, `Production`

Basta con desplegar el selector de ejecución superior en Rider y elegir cualquiera de los entornos para depurar o ejecutar con un solo clic.
