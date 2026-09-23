# FASE 0: Contrato Arquitectónico de Startup y Ciclo de Vida

## 1. Propósito y Límites de la Fase 0

El objetivo exclusivo de la **Fase 0** es definir el **contrato arquitectónico fundacional** que gobernará el proceso de inicialización, ejecución y terminación de `SICAFIN.Desktop`, estableciendo sus estados, entradas, salidas, reglas de fallo, propiedad de recursos y dirección de dependencias, **sin adelantar implementación ni mecanismos técnicos concretos**.

### Lo que la Fase 0 NO Implementa ni Decide Prematuramente:
```text
❌ No implementa SQLite ni SQLCipher (Fase 5)
❌ No decide nombres ni longitudes de claves de BD o admin (Fases 5 y 7)
❌ No implementa EF Core, migraciones ni PRAGMAs (Fase 6)
❌ No implementa Serilog ni sinks específicos (Fase 3)
❌ No implementa DI Container ni ServiceCollection (Fase 4)
❌ No implementa Avalonia, Login, Ventanas ni RootNavigator (Fase 8)
❌ No implementa provisionamiento de usuarios ni sucursales (Fase 7)
❌ No implementa filtros de sanitización específicos (Fases 3 y 9)
```

---

## 2. Metodología: Secuencia de Cimientos y Cadena de Fases

> **Regla Metodológica Fundamental**:
> - **Fase 0** establece el contrato arquitectónico fundacional y, por su naturaleza puramente normativa y documental, no requiere implementación de código propia.
> - **A partir de la Fase 1**, ninguna fase podrá implementarse hasta que la fase precedente haya cerrado su contrato específico, su implementación desacoplada y su suite de pruebas automatizadas, superando su respectivo *Gate* de aceptación.

```text
┌────────────────────────────────────────────────────────┐
│ FASE 0 — Contrato Arquitectónico de Startup            │  ◄── [FASE ACTUAL: GATE 0]
└───────────────────────────┬────────────────────────────┘
                            │
                            ▼
┌────────────────────────────────────────────────────────┐
│ FASE 1 — Application Bootstrap Mínimo                  │
│          Punto de entrada, estados y ciclo de vida     │
└───────────────────────────┬────────────────────────────┘
                            │
                            ▼
┌────────────────────────────────────────────────────────┐
│ FASE 2 — Configuration & Environment                   │
│          Jerarquía de configuración y precedencia      │
└───────────────────────────┬────────────────────────────┘
                            │
                            ▼
┌────────────────────────────────────────────────────────┐
│ FASE 3 — Structured Logging & Crash Reporting          │
│          Observabilidad diagnóstica y logs de fallo    │
└───────────────────────────┬────────────────────────────┘
                            │
                            ▼
┌────────────────────────────────────────────────────────┐
│ FASE 4 — Composition Root & DI                         │
│          Contenedor, validación estricta y scopes      │
└───────────────────────────┬────────────────────────────┘
                            │
                            ▼
┌────────────────────────────────────────────────────────┐
│ FASE 5 — Database Infrastructure                       │
│          Persistencia física y gestión de secretos     │
└───────────────────────────┬────────────────────────────┘
                            │
                            ▼
┌────────────────────────────────────────────────────────┐
│ FASE 6 — Database Initialization                       │
│          Políticas de esquema, verificación y WAL      │
└───────────────────────────┬────────────────────────────┘
                            │
                            ▼
┌────────────────────────────────────────────────────────┐
│ FASE 7 — Initial Identity Provisioning                 │
│          Aprovisionamiento inicial de instalación      │
└───────────────────────────┬────────────────────────────┘
                            │
                            ▼
┌────────────────────────────────────────────────────────┐
│ FASE 8 — Avalonia Application Lifecycle                │
│          Integración de UI, navegación y ventanas      │
└───────────────────────────┬────────────────────────────┘
                            │
                            ▼
┌────────────────────────────────────────────────────────┐
│ FASE 9 — Security Hardening & Pruebas Integrales       │
│          Auditoría de seguridad y pruebas de estrés    │
└────────────────────────────────────────────────────────┘
```

---

## 3. Estados Conceptuales del Ciclo de Vida

El proceso de ejecución transita a través de un conjunto finito y determinista de estados conceptuales:

```text
       [Invocación del Proceso]
                  │
                  ▼
            ┌───────────┐
            │ STARTING  │───────┐
            └─────┬─────┘       │
                  │             │
                  ▼             │
            ┌───────────┐       │
            │BOOTSTRAP- │───────┼───► [Fallo Crítico No Recuperable]
            │   PED     │       │                 │
            └─────┬─────┘       │                 ▼
                  │             │       ┌────────────────────┐
                  ▼             │       │ FAIL-FAST SHUTDOWN │
            ┌───────────┐       │       └─────────┬──────────┘
            │APPLICATION│───────┘                 │
            │   READY   │                         ▼
            └─────┬─────┘                   [Recursos Liberados]
                  │                         [Exit Code != 0]
                  ▼
            ┌───────────┐
            │  RUNNING  │
            └─────┬─────┘
                  │ (Finalización normal)
                  ▼
            ┌───────────┐
            │ SHUTDOWN  │
            └─────┬─────┘
                  │
                  ▼
            [Recursos Liberados]
            [Exit Code 0]
```

### Definición Formal de los Estados:

1. **`STARTING`**:
   - El proceso ha sido invocado en `Program.Main`.
   - Se capturan las entradas de ejecución (argumentos CLI, variables de entorno del SO y contexto del runtime).

2. **`BOOTSTRAPPED`**:
   - El proceso ha completado exitosamente la etapa de bootstrap definida para la fase actual y ha producido los recursos requeridos para continuar.
   - Representa la culminación limpia del **bootstrap técnico** de la fase activa.
   - *(En la Fase 1, el flujo mínimo es `STARTING -> BOOTSTRAPPED -> SHUTDOWN`, sin requerir aún infraestructura de persistencia ni interfaz de usuario).*

3. **`APPLICATION READY`**:
   - El proceso ha completado todas las etapas obligatorias de inicialización previstas para la versión implementada del sistema.
   - El sistema ha verificado que todas las dependencias críticas están disponibles y está formalmente habilitado para entrar en el ciclo operativo.

4. **`RUNNING`**:
   - Representa el ciclo operativo activo de la aplicación (en fases avanzadas con Avalonia: loop de eventos de ventanas, interacción del usuario y navegación).

5. **`FAIL-FAST SHUTDOWN`**:
   - Se produjo una anomalía no recuperable en cualquier etapa crítica de inicialización (`STARTING`, `BOOTSTRAPPED` o `APPLICATION READY`).
   - **La interfaz de usuario NUNCA se inicializa ni se muestra ventana alguna**.
   - Se registra el diagnóstico del fallo mediante el mecanismo de registro disponible en la fase.
   - Se liberan determinísticamente los recursos que hayan alcanzado a ser creados.
   - El proceso termina anticipadamente con código de salida distinto de cero (`!= 0`).

6. **`SHUTDOWN`**:
   - La etapa de ejecución finalizó normalmente (por solicitud explícita de salida o término natural del flujo).
   - Se liberan determinísticamente todos los recursos adquiridos (`IDisposable`).
   - El proceso termina limpiamente con código de salida `0`.

---

## 4. Contratos de Entrada y Salida

### 4.1 Contrato de Entrada (Abstracto)
```text
Program.Main(string[] args)
          │
          ├── Argumentos de línea de comandos (CLI)
          ├── Variables de entorno del Sistema Operativo
          └── Contexto del runtime de ejecución (.NET 10)
```
- **Canal de Entrada Unificado**: El proceso acepta argumentos CLI y variables de entorno del SO. Las fases posteriores definirán parámetros y flags específicos respetando este canal único.
- **Regla Fundamental de Secretos**: Todo secreto requerido por una etapa posterior deberá ser proporcionado externamente y nunca tendrá valores fallback embebidos en código, configuración versionada o binarios. El mecanismo concreto de provisión será definido por la fase responsable.

### 4.2 Contrato de Salida y Propiedad de Recursos
- **Semántica de `BootstrapResult`**:
  `BootstrapResult` representa el resultado del proceso de bootstrap y mantiene la propiedad de los recursos adquiridos durante dicho proceso que deban sobrevivir hasta la siguiente etapa del ciclo de vida.
- **Propiedad y Disposición Determinista**:
  - `BootstrapResult` implementa `IDisposable`.
  - El ámbito principal (`Program.EjecutarArranque`) es el **único poseedor** de la instancia de `BootstrapResult` (el `finally` hace `App.RestablecerServicios` → `bootstrap?.Dispose()`).
  - Debe gestionarse mediante un bloque de posesión explícito (`using`) cuando se use fuera de `Program` (tests).
  - `BootstrapResult` libera en orden determinista: contenedor de servicios → logger → configuration.
  - `RootNavigator` **no** es dueño de `BootstrapResult` (solo de `LoginScope`/`SessionScope`).
  - La estructura interna concreta de `BootstrapResult` no se define en Fase 0; crecerá ordenadamente conforme las fases posteriores añadan capacidades.
- **Contrato de Código de Salida**:
  - `0`: Ejecución completada satisfactoriamente.
  - `!= 0`: Terminación por anomalía crítica no recuperable (*Fail-Fast*). La implementación concreta del retorno (ej. `return exitCode` en `Main`) se definirá en la Fase 1.

---

## 5. Clasificación de Severidad y Política Fail-Fast

### 5.1 Clasificación de Anomalías de Arranque
Para evitar abortos innecesarios o silenciamiento peligroso de fallos, el arranque clasifica las anomalías en tres niveles:

| Severidad | Definición | Comportamiento del Sistema |
| :--- | :--- | :--- |
| **`Fatal`** | Fallo no recuperable en una dependencia crítica obligatoria de la fase activa. | **Fail-Fast Inmediato**: Aborta el arranque, no abre UI, libera recursos y termina con código `!= 0`. |
| **`Recoverable`** | Anomalía que puede ser manejada mediante recuperación, reintento, contingencia o degradación controlada, sin comprometer la integridad del proceso. | Aplica la estrategia de recuperación definida por la fase. Si la recuperación resulta exitosa y mantiene las invariantes requeridas, el proceso puede continuar; de lo contrario, la anomalía podrá escalar a `Fatal`. |
| **`Warning`** | Anomalía en una capacidad opcional no esencial para la integridad del sistema. | Registra advertencia diagnóstica y continúa normalmente. |

### 5.2 Regla de Oro: Prohibición de Recuperaciones Silenciosas
> **Regla de Observabilidad**:
> Toda recuperación, fallback o degradación controlada que permita continuar el proceso deberá producir obligatoriamente un evento diagnóstico con severidad adecuada, dejando constancia de la condición anómala que provocó la recuperación. Queda estrictamente prohibido capturar excepciones críticas y continuar silenciosamente.

### 5.3 Dependencias Críticas vs Opcionales
> **Regla de Dependencia Crítica**:
> Cada fase deberá declarar explícitamente cuáles dependencias son críticas para poder continuar y cuáles son opcionales. Un fallo no recuperable de una dependencia crítica constituye una condición `Fatal`.

---

## 6. Dirección de Dependencias y Fronteras Arquitectónicas

### 6.1 Unidireccionalidad Estricta de Dependencias
Para preservar Clean Architecture y evitar dependencias circulares:
1. **La Configuración y el Logging NO dependen de la UI ni de la Base de Datos**:
   - Deben poder resolverse e inicializarse en el segundo cero, sin conexión a persistencia ni librerías de UI activas.
2. **La Persistencia (Database) NO depende de la Navegación ni de la UI**:
   - La persistencia no conoce ViewModels, ventanas ni sesiones.
3. **Frontera Estricta entre Inicialización de Persistencia e Identidad**:
   - `DATABASE READY` (Fase 6) representa exclusivamente la disponibilidad técnica y compatibilidad de la infraestructura de persistencia (motor disponible, conexión válida, esquema compatible, estructura requerida disponible e infraestructura persistente preparada); no implica la existencia ni validez de datos funcionales de identidad o de negocio.
   - `IDENTITY PROVISIONING` (Fase 7) se ejecuta **únicamente después** de que la Fase 6 haya declarado `DATABASE READY`.
4. **Frontera Inviolable de Contabilidad y Dominios de Negocio**:
   - El **Policy Hub de Contabilidad** es el dueño exclusivo del plan de cuentas, períodos y reglas contables.
   - **Acceso Técnico ≠ Autoridad de Dominio**: El hecho de que el proceso de arranque tenga acceso técnico a la persistencia no le concede autoridad funcional sobre los datos pertenecientes a otros bounded contexts o Policy Hubs. El arranque técnico tiene estrictamente prohibido inicializar o alterar políticas de negocio.

### 6.2 Regla Arquitectónica Anti-Service-Locator
> **Restricción Arquitectónica** (implementada y verificada en F8):
> Las dependencias de presentación son explícitas y proporcionadas por la composición de la aplicación (ctor DI + `IViewModelFactory` del scope activo). Queda prohibida la resolución imperativa mediante Service Locator (consultas globales a `App.Servicios` en ViewModels/Shell). `App.Servicios` permanece solo como puente temporal nullable asignado por `Program.EjecutarArranque` durante el lifetime de escritorio y limpiado en `finally`. La fitness function T-ARCH-1/T-ARCH-3/T-ARCH-4 (`FitnessFunctionsFase8Tests`) falla el build si la regla se degrada. El allowlist de `IServiceProvider` es: `DependencyInjectionConfigurator`, `Bootstrapper`, `BootstrapResult`, `ScopeViewModelFactory`/`IViewModelFactory`, `RootNavigator`, `App`, `Program`.

---

## 7. Mapeo de Responsabilidades por Fase

Para blindar la secuencia contra decisiones prematuras, se fija la siguiente matriz de asignación de responsabilidades:

| Decisión / Capacidad | Fase Asignada |
| :--- | :--- |
| **Estados del ciclo de vida, Fail-Fast, Dependencias Unidireccionales, Fronteras de Dominio** | **Fase 0 (Esta Fase)** |
| Punto de entrada mínimo (`Program.Main`), `BootstrapResult : IDisposable`, control de exit codes, flujo `STARTING -> BOOTSTRAPPED -> SHUTDOWN` | **Fase 1** |
| Precedencia de entornos (CLI, EnvVars), carga jerárquica de configuración | **Fase 2** |
| Logging estructurado, rotación de archivos diagnósticos, Crash Reporting | **Fase 3** |
| Composition Root, registro de dependencias, validación de contenedor y scopes | **Fase 4** |
| Infraestructura de persistencia, motor de BD, provisión segura de secretos de BD | **Fase 5** |
| Inicialización de persistencia, configuración de conexiones, verificación de compatibilidad de esquema (`DATABASE READY`) | **Fase 6** |
| Aprovisionamiento transaccional de identidad inicial (sucursal matriz, roles, usuario inicial) (`IDENTITY READY`) | **Fase 7** |
| Integración del ciclo de vida de Avalonia, factorías tipadas de navegación, presentación de UI (`RUNNING`) | **Fase 8** |
| Hardening de seguridad, sanitización de diagnósticos, pruebas de estrés y auditoría integral | **Fase 9** |

---

## 8. Baseline del Repositorio antes de Fase 1

Antes de iniciar cualquier modificación de código en la Fase 1, se registra el estado de partida de la suite de pruebas del repositorio para garantizar control de regresión:

```text
BASELINE DEL REPOSITORIO ANTES DE FASE 1
Fecha de Verificación: 2026-09-15
Total de Pruebas: 412
Superadas:        412
Con error:          0
Omitidas:           0
Resultado:        PASSED (100% verde)
```

---

## 9. Criterios de Aceptación del Gate 0

Para dar por cerrada formalmente la **Fase 0** y autorizar el inicio de la **Fase 1**, se valida:

1. [x] **Objetivo y límites** de la Fase 0 claramente delimitados (sin dependencias técnicas prematuras).
2. [x] **Nivel normativo y no implementación**: Se verificó que la Fase 0 permanece exclusivamente en el nivel contractual/documental y no introduce implementación perteneciente a Fases 1–9.
3. [x] **Estados conceptuales del ciclo de vida y sus transiciones contractuales** definidos de forma determinística (`STARTING`, `BOOTSTRAPPED`, `APPLICATION READY`, `RUNNING`, `FAIL-FAST SHUTDOWN`, `SHUTDOWN`).
4. [x] **Contrato abstracto de entrada** definido (CLI, EnvVars, runtime context).
5. [x] **Contrato abstracto de salida y propiedad de recursos** formalizado (`BootstrapResult : IDisposable`, posesión única en `Main`, exit codes deterministas).
6. [x] **Clasificación de severidad** (`Fatal`, `Recoverable`, `Warning`) y regla de no recuperaciones silenciosas establecida.
7. [x] **Política Fail-Fast** ante dependencias críticas obligatorias establecida (prohibición total de UI ante fallo).
8. [x] **Dirección de dependencias unidireccionales** y separación estricta entre persistencia e identidad establecida (`DATABASE READY` ≠ `IDENTITY READY`).
9. [x] **Regla Anti-Service-Locator**: Las dependencias de presentación deberán ser explícitas y proporcionadas por la composición de la aplicación, evitando la resolución imperativa mediante Service Locator.
10. [x] **Frontera de dominios de negocio** y exclusión de autoridad del arranque sobre el Policy Hub de Contabilidad formalizada.
11. [x] **Matriz de asignación de fases** documentada para blindar las Fases 1 a 9 contra decisiones fuera de alcance.
12. [x] **Regla metodológica** reconociendo la naturaleza puramente documental y fundacional de la Fase 0.
13. [x] **Baseline de regresión del repositorio registrado** (el baseline de 412/412 pruebas confirma que la formalización documental de Fase 0 no introdujo regresiones en el código existente; las pruebas no constituyen validación directa del contrato arquitectónico de Fase 0).
14. [x] **Diferenciación conceptual entre estados del ciclo de vida y estados de disponibilidad** (`BOOTSTRAPPED`, `APPLICATION READY`, `DATABASE READY`, `IDENTITY READY`, `RUNNING`) formalizada.
15. [x] **Frontera DATABASE READY** definida como disponibilidad técnica de persistencia y no como existencia de identidad o datos funcionales (`DATABASE READY` ≠ `IDENTITY READY`).
