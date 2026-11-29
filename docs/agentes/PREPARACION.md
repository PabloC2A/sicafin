# Preparación de Pablo y Denis
Cada persona mantiene su clon, herramientas, credenciales y memoria. No se copia el directorio de configuración de otro equipo. No se instala software por historia.

### Distinguir el equipo que construye del que ejecuta

| Equipo | Requisito que corresponde comprobar | No requiere por este flujo |
|---|---|---|
| Desarrollo | SO y arquitectura del sistema **y del proceso**, shell, SDK seleccionado desde el worktree y herramientas del rol. Usar instrucciones de instalación del proveedor para ese SO. | Replicar todas las versiones de otra persona ni instalar un componente que el rol no utiliza. |
| Cliente Windows x64 | Edición, versión y build reales, arquitectura, hash del artefacto y modalidad de publicación. Si depende de un runtime instalado, comprobar el runtime requerido por el paquete; si es autocontenido, verificar la versión incluida. | SDK, Git, gh, Engram o CodeGraph. |
| Servidor LAN | Inventario propio de SO, servicio, identidad operativa, runtime y artefacto. No asumir que coincide con el cliente. | Herramientas de desarrollo para operar el servicio. |

Registrar el inventario al incorporar el equipo y actualizar solo al cambiar SO, shell, herramienta o requisitos de la rama. En una entrega referenciar ese inventario y registrar el SHA del cambio, no copiar todas las versiones al PR. PowerShell 7 y Windows PowerShell 5.1 no son intercambiables por defecto: comprobar el ejecutable que invoca el procedimiento. Desde WSL o una terminal no Windows, no tratar una ejecución Linux como evidencia de escritorio Windows.

**Selección de SDK:** desde la raíz de esta solución, la referencia es global.json, no la última versión disponible en internet. Para 10.0.404 con latestPatch se selecciona el mayor parche instalado de la banda 10.0.4xx que sea igual o posterior a 10.0.404. Otra banda por sí sola no satisface esta política. Ante una discrepancia, inspeccionar `dotnet --info` y `dotnet --list-sdks` antes de instalar o cambiar el proyecto. [Reglas oficiales de selección](https://learn.microsoft.com/en-us/dotnet/core/tools/global-json).

1. Desde la raíz de SICAFIN, comprobar las versiones y capacidades de la [guía](../PILOTO_AGENTES.md). Si falta una dependencia, identificar primero el dueño y el origen oficial: [Git](https://git-scm.com/downloads/win), [GitHub CLI](https://cli.github.com/), [SDK .NET](https://dotnet.microsoft.com/download), [Python](https://www.python.org/downloads/windows/), [Gentle AI](https://github.com/Gentleman-Programming/gentle-ai), [Engram](https://github.com/Gentleman-Programming/engram) o [CodeGraph](https://github.com/colbymchenry/codegraph). Acordar versión y autorización antes de instalar; no actualizar herramientas funcionales automáticamente.
2. Configurar SICAFIN_PLAN_ROOT en la sesión PowerShell con la ruta de la copia local de Planificacion. Comprobar que contiene la ficha de la historia y los diagramas referenciados. No buscar por todo el disco ni subir la carpeta a servicios externos.
3. Para una entrega nueva, verificar base, estado y worktrees existentes. Reutilizar el worktree de la misma entrega si ya existe; no cambiar de rama en una carpeta ajena. En un checkout desacoplado, asignar rama antes de implementar.
4. Engram debe resolver el directorio absoluto correcto y el proyecto sin ambigüedad. CodeGraph se consulta con el projectPath de ese worktree; si no hay índice, seguir la guía. Una credencial disponible no autoriza una operación remota.
5. Si alguien retoma el trabajo, necesita historia, rama, SHA publicado autorizado, revisión de ficha, criterios pendientes y evidencia compartida. Un worktree local o un recuerdo de Engram no son un traspaso.
