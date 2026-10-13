# 01.2 — Responsabilidades Detalladas por Capa

Este documento desglosa el alcance funcional, restricciones de código y responsabilidades operativas de cada proyecto de la solución **SICAFIN**.

---

## 1. Capa de Dominio (`SICAFIN.Domain`)

Es el núcleo absoluto del sistema. Modela los conceptos financieros, reglas de negocio e invariantes legales de las cajas y cooperativas reguladas por la SEPS.

### Principios y Restricciones
- **Independencia Tecnológica Total**: No contiene referencias a EF Core, MediatR, SQLite, System.Data ni UI. Posee 0 dependencias externas.
- **Modelo de Dominio Rico**: Clases selladas (`public sealed class`) con constructores privados y fábricas estáticas `Crear(...)` o verbos equivalentes.
- **Inmutabilidad y Encapsulación**: Setters privados en todas las propiedades. Colecciones expuestas únicamente como `IReadOnlyList<T>` con listas de respaldo privadas `_items`.
- **Cálculos Puros**: Las calculadoras financieras (`CalculadoraCredito`, el devengo de `CuentaAhorro`) son componentes sin estado ni acceso a bases de datos, 100% verificables en pruebas unitarias en memoria.

### Bounded Contexts y Módulos
1. **Ahorros**: Cuentas a la vista y Depósitos a Plazo Fijo (DPF con plazo en días y fecha de vencimiento), depósitos, retiros con fecha valor, devengamiento de intereses y retención fiscal SRI.
2. **Aportes**: Certificados de aportación cooperativa de capital estatutario y acreditación de dividendos.
3. **Auditoria**: Entidad inmutable `AuditoriaComando` para el rastro regulatorio de operaciones.
4. **Caja**: Ventanillas físicas, control de turnos de cajero con balance de apertura y cuadre de efectivo al cierre.
5. **Catalogos**: Monedas (USD), fondos de reserva, grupos de impuestos (IVA/Retención), feriados, calendarios y clasificación de mora.
6. **Clientes**: Padrón de socios, personas naturales y jurídicas, cédula/RUC ecuatoriano con validación de dígito verificador, historial laboral, referencias y cargos.
7. **Common**: Abstracciones base (`EntidadBase`, `AgregadoRaiz`, `ValueObject`, `Resultado<T>`, `DomainError`).
8. **Contabilidad**: Catálogo de cuentas SEPS (63 cuentas), asientos contables por partida doble estricta y candados de periodos contables.
9. **Creditos**: Cartera de préstamos, tablas de amortización francesas en decimal puro, cuotas, transacciones, garantías, garantes, pliego de cargos y reestructuras.
10. **Notificaciones**: Avisos operativos y administrativos del sistema.
11. **Personal**: Empleados, cajeros y oficiales de crédito asignados a cartera.
12. **Productos**: Definición de parámetros para productos de ahorro, aportes y créditos.
13. **Seguridad**: Usuarios, roles, matriz canónica de 19 permisos atómicos y contratos de cifrado de contraseñas.

---

## 2. Capa de Aplicación (`SICAFIN.Application`)

Orquesta los casos de uso del sistema. Transforma las intenciones del usuario (comandos y consultas) en operaciones sobre el modelo de dominio.

### Componentes Clave
- **Bus CQRS (MediatR)**:
  - **Comandos**: Mutan el sistema. Declarados como `public sealed record MiComando(...) : IComando<TResultado>`.
  - **Consultas**: Consultan datos sin alterar estado. Declaradas como `public sealed record MiConsulta(...) : IConsulta<TResultado>`.
- **Pipeline Behaviors Transversales (Orden de Ejecución)**:
  1. `AuditLoggingBehavior<TRequest, TResponse>`: Registra quién, cuándo, en qué fecha operativa, con qué trama y con qué resultado mutó el sistema (incluyendo accesos no autorizados).
  2. `AutorizacionBehavior<TRequest, TResponse>`: Aplica el modelo RBAC validando la sesión activa, permisos `[RequierePermiso]` y consistencia anti-suplantación del actor (`UsuarioId`/`EjecutadoPor`).
  3. `ValidationBehavior<TRequest, TResponse>`: Ejecuta validaciones sintácticas y financieras declarativas con FluentValidation antes de permitir que la invocación llegue al Handler.
- **Mapeo de Datos (Mappers Estáticos Tipados)**: Mapeadores manuales optimizados en `Application/<Modulo>/Mappers/` (`ClienteMapper`, `CreditosMapper`, `AhorrosMapper`, etc.) y proyecciones LINQ directas hacia DTOs inmutables (`sealed record`) sin sobrecarga de reflexión en runtime.
- **Manejadores (Handlers)**: Clases delgadas `internal sealed class` con constructor primario, inmutables y enfocadas exclusivamente en orquestar el flujo de negocio.

---

## 3. Capa de Infraestructura (`SICAFIN.Infrastructure`)

Provee los adaptadores concretos a tecnologías externas, bases de datos y sistemas de archivos.

### Componentes Clave
- **Persistencia (EF Core 10 + SQLite + SQLCipher AES-256)**:
  - Repositorios especializados implementados directamente en `Persistence/` (con submódulos en `Contabilidad/` y `Auditoria/`).
  - Mapeos organizados por configuración de tipo modular (`IEntityTypeConfiguration<T>`) bajo 10 directorios temáticos en `Persistence/Configurations/`.
  - Cifrado transparente de la base de datos en reposo mediante `SQLitePCLRaw.bundle_e_sqlcipher`.
  - Migraciones de esquema sincronizadas (7 migraciones hasta `FaseD8Dpf`).
- **Respaldo de Base de Datos**:
  - `IServicioRespaldo` / `ServicioRespaldo`: Ejecución no bloqueante de `VACUUM INTO` para copias de seguridad consistentes con marca temporal.
- **Interceptors de EF Core**:
  - `IntegridadContableInterceptor`: Bloquea transacciones donde `TotalDebe != TotalHaber` en asientos publicados.
  - `InmutabilidadFinancieraInterceptor`: Impide que entidades financieras cerradas o publicadas sean alteradas vía `UPDATE` o `DELETE`.
- **Generación Documental**:
  - **QuestPDF**: Generación tipada de estados de cuenta, comprobantes de pago y balances en formato PDF.
  - **ClosedXML**: Exportación de libros contables y padrón de socios a libros de cálculo Excel.
- **Logging Estructurado**: Serilog con message templates y niveles de severidad (`Information`, `Warning`, `Error`).

---

## 4. Capa de Presentación (`SICAFIN.Desktop`)

Interfaz gráfica de usuario multiplataforma construida para ejecutarse en terminales de escritorio de agencias y cajas.

### Componentes Clave
- **Avalonia UI 12**: Sistema moderno de ventanas multiplataforma con FluentAvalonia y tipografía Inter.
- **Compiled Bindings**: Activado obligatoriamente (`x:DataType="vm:MiViewModel"`) para comprobación estricta de tipos XAML en compilación.
- **CommunityToolkit.Mvvm**: Propiedades observables (`[ObservableProperty]`) y comandos (`[RelayCommand]`).
- **Composition Root**: El único ensamblaje del contenedor vive en `Bootstrapper` → `DependencyInjectionConfigurator` (llamado por `Program.EjecutarArranque`). `App.axaml.cs` es un adaptador Avalonia sin segundo `ServiceCollection`: consume `App.Servicios` (puente temporal del lifetime) y arma ventana + `RootNavigator`.
- **Navegación de sesión**: `RootNavigator` es dueño de `LoginScope` y `SessionScope` (`IServiceScope`); `NavigationStore` y `MainShellViewModel` son Scoped; los VMs de pantalla son Transient resueltos vía `IViewModelFactory` del scope activo.
- **Regla Estricta**: Cero lógica de negocio ni acceso a bases de datos en code-behind (`.axaml.cs`). Cero Service Locator en ViewModels/Shell (fitness T-ARCH-1/T-ARCH-3).

---

## 5. Capa de Pruebas y Calidad (`SICAFIN.Tests`)

Garantiza la corrección matemática, la integridad funcional y el cumplimiento estricto de las directrices arquitectónicas.

### Componentes Clave
- **xUnit 2.9 (Aserciones Nativas `Assert`)**: Suite determinista de más de 2000 casos sin librerías pesadas externas de aserción.
- **Pruebas Teóricas (`[Theory]`, `[InlineData]`)**: Validación de algoritmos de amortización, cálculo de mora y dígito verificador de cédula/RUC.
- **NSubstitute 6.2**: Creación de dobles de prueba y mocks atómicos para servicios y repositorios.
- **Fitness Functions (NetArchTest.Rules)**: Pruebas automatizadas de arquitectura que validan de forma continua que ninguna capa viole la regla de dependencias.
