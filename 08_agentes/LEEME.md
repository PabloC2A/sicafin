# 08_agentes · Ecosistema Multi-Agente de SICAFIN

**Estado:** `APPROVED` para construir (`DEC-86`)  
**Compatibilidad:** Claude Code, Antigravity y GitHub Copilot

Esta carpeta concentra la configuración agnóstica y portable del sistema multi-agente de **SICAFIN** (Sistema de Información y Core Financiero para Cajas de Ahorro y Cajas Comunales del Ecuador bajo control de la SEPS). Define la fuente única de verdad técnica y operativa (`AGENTS.md`) junto con los adaptadores nativos para cada plataforma de asistencia.

---

## 1. Estructura de la carpeta

```text
08_agentes/
├── LEEME.md                                                # Guía oficial del ecosistema multi-agente
├── AGENTS.md                                               # Fuente única de verdad agnóstica
├── claude/
│   ├── CLAUDE.md                                           # Memoria del proyecto para Claude Code
│   └── .claude/
│       ├── settings.json                                   # Permisos, bloqueos de carpetas y variables .NET
│       └── agents/
│           ├── arquitecto.md                               # Contratos .proto, solución, Host gRPC y arquitectura
│           ├── backend.md                                  # Dominio, Aplicación, Infraestructura y Servicio/Módulos
│           ├── frontend.md                                 # Escritorio Avalonia/FluentAvalonia desacoplado
│           ├── qa.md                                       # Pruebas de aceptación por criterio y disparadores
│           ├── revisor-critico.md                          # Auditoría independiente EGM de solo lectura
│           ├── producto.md                                 # Alcance V1/V2, backlog y criterios de aceptación
│           └── normativo.md                                # Trazabilidad regulatoria SEPS/JPRF/UAFE/LOPDP
├── antigravity/
│   └── .agents/
│       ├── rules/
│       │   ├── sicafin-core.md                             # Reglas permanentes de arquitectura, dominio y seguridad
│       │   └── sicafin-egm-calidad.md                      # Reglas permanentes EGM, tiering y anti-bucle
│       └── skills/
│           └── sicafin-implementacion/
│               └── SKILL.md                                # Runbook paso a paso por unidad de especificación
└── copilot/
    └── .github/
        ├── copilot-instructions.md                         # Instrucciones globales del repositorio para Copilot
        ├── instructions/
        │   ├── backend-dotnet.instructions.md              # Estándares C# 14 / .NET 10 / SQLite WAL / SQLite3MC
        │   └── frontend-avalonia.instructions.md           # Estándares MVVM / FluentAvalonia / gRPC TLS
        └── agents/
            ├── arquitecto.agent.md                         # Agente de contratos y arquitectura para Copilot
            ├── backend.agent.md                            # Agente de backend y persistencia para Copilot
            ├── frontend.agent.md                           # Agente de escritorio Avalonia para Copilot
            ├── qa.agent.md                                 # Agente de verificación y pruebas para Copilot
            └── revisor-critico.agent.md                    # Agente auditor independiente para Copilot
```

---

## 2. Contexto oficial de la entrega y alcance

La entrega se organiza en ocho carpetas maestras (`00_gobernanza`, `01_diagramas`, `02_planificacion`, `03_datos`, `07_especificaciones_ia`, `08_agentes`, `10_producto`, `Leyes`) y el documento raíz `LEEME.md`.

| Indicador canónico | Valor oficial vigente | Fuente normativa o documental |
|---|---|---|
| Equipo responsable | Pablo Criollo (PO, SM, Arquitecto, Backend) y Denis Ruiz (Frontend, QA) | `00_gobernanza/SICAFIN_SEGS.md` |
| Alcance V1 | 100 elementos en Jira (84 historias + 16 tareas = 402 pts, incluidas `SCRUM-154`/`U-00` de 8 pts, `SCRUM-155`/`U-01` de 13 pts y `U-02` de 13 pts) | Jira (`proyecto SCRUM`, `DEC-04`), `02_planificacion/SICAFIN_Product_Backlog.xlsx`, `DEC-16`, `DEC-80` a `DEC-82` |
| Planificación V1 | 15 sprints de 2 semanas (14 de construcción + Sprint 15 piloto `SCRUM-88` + ~8 semanas de paralelo asistido para 2 cierres mensuales; horizonte ~38 semanas) | `07_especificaciones_ia/01_PLAN.md`, `DEC-82` |
| Alcance V2 | 17 elementos (52 puntos) en estado `DRAFT` (total Jira: 117 elementos / 454 pts; total especificaciones: 117 unidades) | `02_planificacion/SICAFIN_Product_Backlog.xlsx`, `DEC-17` |
| Base de datos SQLite | 181 tablas `STRICT` (24 `WITHOUT ROWID`), 27 vistas, 943 disparadores, 357 índices explícitos, 553 eventos iniciales, 1107 filas semilla | `03_datos/modelo-fisico-sqlite/` |

---

## 3. Matriz de roles, responsabilidades y alcance de escritura

Cada rol posee fronteras estrictas de lectura y escritura. Ningún agente de código modifica las carpetas protegidas de diseño, gobernanza, datos, especificaciones ni leyes. El resguardo en Claude Code utiliza reglas `Edit(**/<carpeta>/**)` dentro de `./.claude/settings.json` (en la raíz del repositorio) para proteger las 8 carpetas sin importar dónde arranque la sesión; como en Windows nativo Claude Code carece de sandbox de SO, el control efectivo sobre `03_datos/**` rige además en GitHub mediante **protección de rama principal (PR obligatorio, revisión de Code Owners, check `proteccion-datos` obligatorio, sin *force push*) + `.github/CODEOWNERS` (`03_datos/**` → `@PabloC2A`)** (o ejecución en WSL2). Los agentes abren los PR con **identidad propia** (cuenta de máquina o token aparte, nunca con la cuenta `@PabloC2A` de Pablo Criollo), porque GitHub impide aprobar un PR propio y anularía la aprobación obligatoria del PO. Las excepciones controladas sobre `03_datos/modelo-fisico-sqlite/` siguen el orden `SCRUM-82` → `U-02` → unidades consumidoras. Cada PR exige pruebas antes y después, revisión independiente, aprobación del propietario y el control `proteccion-datos`. Usar `excepcion-scrum-82` o `excepcion-u-02` para sus PR respectivos. Para retirar después un disparador de clase III, la ficha propietaria debe declarar el cambio de esquema y aplicar los mismos controles con trazabilidad de su unidad.

| Rol | Responsable | Propósito principal | Alcance exacto de escritura en código | Tier de modelo |
|---|---|---|---|---|
| Producto / PO | Pablo Criollo | Priorización, alcance V1/V2, criterios de aceptación y decisiones preparadas | Solo lectura en repo de código; en paquete gobierna `00_gobernanza/`, `02_planificacion/` y `10_producto/` bajo aprobación del PO | Intermedio |
| Arquitecto | Pablo Criollo | Contratos `.proto`, solución, dependencias, host gRPC y ADRs | `SICAFIN.sln`, `Directory.*.props`, `src/SICAFIN.Contratos/`, `src/SICAFIN.Servicio/Host/`, `tests/SICAFIN.Pruebas/Arquitectura/`, `sqlite/`, `.github/workflows/ci.yml`, `docs/adr/` (y retiro legado en `U-00`; actualización controlada `SCRUM-82` y `U-02` en `03_datos/`) | Potente |
| Backend | Pablo Criollo | Dominio, aplicación, persistencia SQLite/SQLite3MC, reportes y módulos gRPC | `src/SICAFIN.Dominio/`, `src/SICAFIN.Aplicacion/`, `src/SICAFIN.Infraestructura.*`, `src/SICAFIN.Servicio/Modulos/`, `src/SICAFIN.Servicio/Sesion/`, `tests/SICAFIN.Pruebas/Dominio/` | Intermedio |
| Frontend | Denis Ruiz | Pantallas Avalonia/FluentAvalonia contra contrato gRPC (sin bloqueo por maquetas, `DEC-78`) | `src/SICAFIN.Escritorio/` (desacoplado de `SICAFIN.Infraestructura.Reportes`, `Datos` y `Dominio`) | Intermedio |
| QA | Denis Ruiz | Pruebas de aceptación por criterio, rechazo de disparadores y regresión | `tests/SICAFIN.Pruebas/` (`D1/`–`D16/`, `Humo/`, `Nucleo/`, `Comun/`, `Infraestructura/`, `Carga/`, `Documentacion/`, salvo `Dominio/` y `Arquitectura/`) y `docs/operacion/prueba-restauracion.md` | Intermedio |
| Revisor Crítico EGM | Independiente | Auditoría técnica, financiera, normativa y de seguridad (`Productor ≠ Revisor`) | Solo lectura estricta sin `Edit`, `Write` ni `Bash` (`APROBADO` o `CAMBIOS_REQUERIDOS`) | Potente |
| Normativo | Pablo Criollo (`DEC-36`) | Validación legal/contable con IA bajo cuatro controles (RO + artículo, verificación cruzada independiente, reglas parametrizadas en BD, revisión periódica) sin abogado ni contador externo | Solo lectura en repo de código; documenta en `00_gobernanza/VERIFICACION_NORMATIVA.md` y lista de revisión para cajas evaluadoras | Intermedio |

### Reglas estructurales por capa y rol

- **Backend en `SICAFIN.Servicio`:** implementa únicamente casos de uso y sesión en `src/SICAFIN.Servicio/Modulos/` y `src/SICAFIN.Servicio/Sesion/`. La infraestructura de arranque (`Host/ServidorGrpc.cs`, `Host/RegistroServicios.cs`, `Host/IModuloServicio.cs`) corresponde al Arquitecto.
- **Desacoplamiento de `SICAFIN.Escritorio` (`DEC-78`):** el cliente de escritorio referencia únicamente `SICAFIN.Contratos`, `Avalonia`, `FluentAvaloniaUI`, `CommunityToolkit.Mvvm` (`ADR-037`) y `Grpc.Net.Client`. Nunca referencia `SICAFIN.Infraestructura.Reportes`, `SICAFIN.Infraestructura.Datos` ni `SICAFIN.Dominio`. Los documentos PDF y archivos Excel se generan en el servidor (`QuestPDF` y `ClosedXML` en `SICAFIN.Infraestructura.Reportes`) y se reciben mediante el contrato gRPC. Las pantallas se construyen contra el contrato y el tema estándar de FluentAvalonia sin esperar maquetas visuales.
- **Propiedad de archivos compartidos (`DEC-81`):** la primera unidad del plan (`07_especificaciones_ia/01_PLAN.md`) que introduce un archivo compartido lo **crea**; las unidades posteriores lo **extienden** agregando exclusivamente su módulo, repositorio o pantalla sin alterar código previo.

---

## 4. Política EGM de orquestación y eficiencia

El ecosistema multi-agente opera bajo principios estrictos de gobernanza ingenieril (**EGM**):

1. **Separación `Productor ≠ Revisor` y revisión cruzada humana:** el agente que escribe código o pruebas nunca se aprueba a sí mismo. Todo cambio producido por `arquitecto`, `backend`, `frontend` o `qa` requiere verificación independiente por `revisor-critico` en solo lectura estricta y revisión cruzada humana (**Pablo Criollo revisa la UI de Denis Ruiz; Denis Ruiz revisa lo que construye Pablo Criollo**). La aprobación final corresponde exclusivamente a **Pablo Criollo** como Product Owner.
2. **Asignación económica de modelos por complejidad:**
   - **Nivel económico** (p. ej. alias `haiku` en Claude Code o equivalente ligero): tareas acotadas y mecánicas de consulta, indexación o extracción puntual.
   - **Nivel intermedio** (p. ej. alias `sonnet` en Claude Code o equivalente estándar): construcción diaria de código, vistas, pruebas, análisis de producto y trazabilidad normativa (`backend`, `frontend`, `qa`, `producto`, `normativo`).
   - **Nivel potente** (p. ej. alias `opus` en Claude Code o equivalente avanzado): reservado exclusivamente para revisión crítica independiente (`revisor-critico`), diseño estructural y contratos (`arquitecto`) o escalamiento tras dos fallos consecutivos.
3. **Circuito anti-bucle (`MAX_RETRIES = 2`):** si un agente falla dos intentos consecutivos al resolver un error de compilación, un fallo de prueba o una divergencia con SQLite, detiene la iteración automática, registra el diagnóstico técnico completo y escala al `arquitecto`, al `revisor-critico` o al responsable humano.
4. **Cero autonomía decisoria (`DEC-43`):** ningún agente aprueba unidades de especificación, modifica la planificación en Jira ni aprueba reglas normativas por cuenta propia.
5. **Criterios permanentes de edición documental (`SICAFIN_SEGS.md` §26):**
   - Corregir en el lugar; prohibido dejar marcas de «retirado», «no vigente», «antes decía», «fe de erratas» o «ver §0».
   - Fusionar decisiones, pendientes o hallazgos equivalentes en uno solo, eliminar el duplicado y actualizar sus referencias.
   - Eliminar del documento lo cerrado e integrar su resultado donde corresponde (`DECISIONES.md`, ficha o BD).
   - Mantener la trazabilidad histórica únicamente en control de versiones y en una línea por entrega en `00_gobernanza/HISTORIAL.md`, no en el cuerpo de los documentos.

---

## 5. Flujo operativo por unidad de especificación

1. **Verificación de estado (`DEC-86`):** solo se implementan unidades en estado `APPROVED` de la V1 (100 elementos de Jira, incluidas `SCRUM-154`/`U-00` y `SCRUM-155`/`U-01`). Las 17 unidades `DRAFT` de la V2 quedan excluidas de implementación (`DEC-17`). El esquema definitivo llega al repositorio en `SCRUM-82` mediante PR sobre rama protegida con aprobación obligatoria del propietario (`.github/CODEOWNERS`), pruebas antes/después por defecto y revisor independiente, y **se cierra y acepta antes de iniciar `SCRUM-37`** (y antes de `SCRUM-83`).
2. **Orden de ejecución:** seguir estrictamente `07_especificaciones_ia/01_PLAN.md` (`U-00` → `SCRUM-80` → `U-01` → `SCRUM-26` en Sprint 1; `SCRUM-82` cerrada y aceptada antes de iniciar `SCRUM-37` y `SCRUM-83`).
3. **Ciclo por unidad (`SCRUM-nn`):**
   - `arquitecto` integra contratos `.proto` y dependencias estructurales.
   - En paralelo: `qa` escribe pruebas de aceptación por criterio (`[Trait("Historia", ...)]`, `[Trait("Criterio", ...)]`); `backend` implementa dominio, aplicación, persistencia y servicio; `frontend` implementa la pantalla y ViewModel en `SICAFIN.Escritorio`.
   - Ejecución de compilación estricta (`dotnet build -warnaserror`), suite de pruebas y revisión independiente por `revisor-critico`.
   - Revisión cruzada humana (Pablo Criollo ↔ Denis Ruiz) y aceptación final exclusiva de Pablo Criollo (Product Owner).

---

## 6. Guía de despliegue al repositorio de código

Para activar el ecosistema multi-agente en la raíz del repositorio de código SICAFIN, copiar los artefactos según la plataforma utilizada sin alterar las carpetas protegidas del paquete de diseño. En particular, **`settings.json` debe quedar ubicado exactamente en `./.claude/settings.json` en la raíz del repositorio** (copiándolo desde `08_agentes/claude/.claude/settings.json`) para que Claude Code cargue sus permisos `allow`/`deny` (`Edit(**/<carpeta>/**)`); dentro de `08_agentes/claude/.claude/settings.json` solo actúa como plantilla inactiva hasta desplegarse en la raíz.

| Herramienta | Archivos origen en `08_agentes/` | Destino en la raíz del repositorio |
|---|---|---|
| Núcleo común (todas) | `AGENTS.md` | `./AGENTS.md` |
| **Claude Code** | `claude/CLAUDE.md` y `claude/.claude/` | `./CLAUDE.md` y `./.claude/` (`./.claude/settings.json` activo en raíz + `./.claude/agents/*.md`) |
| **Antigravity** | `antigravity/.agents/` | `./.agents/` (`rules/*.md` + `skills/sicafin-implementacion/SKILL.md`) |
| **GitHub Copilot** | `copilot/.github/` | `./.github/` (`copilot-instructions.md` + `instructions/` + `agents/*.agent.md`) |

En despliegues multi-herramienta dentro del mismo repositorio, copiar `AGENTS.md` junto con las carpetas `.claude/`, `.agents/` y `.github/` de manera simultánea; todas convergen hacia las mismas reglas invariantes. Todo agente que cree un Pull Request en GitHub utiliza obligatoriamente una identidad propia (cuenta de máquina o token separado) distinta de `@PabloC2A`, preservando la validez de la aprobación del PO y de `.github/CODEOWNERS`.
