# Registrar factores de riesgo
Rama codex/listas-de-control · base 1c380a5c · local, sin publicar.
Runner .NET 10 Release/MTP. Unidad única estimada: 400 líneas.

## Specs
- S1 — «Ya continua con la siguiente pantalla»: Factores de riesgo en Administración → Sistema. Solo el alta D11 con dimensión, descripción, peso entero en millonésimas y versión. Sin listado ficticio, alertas ni cálculos. Solo Oficial de cumplimiento con permiso.
- S2 — Continuidad de componentes institucionales: layout horizontal y controles existentes. Preservar Listas de control al compartir la captura y comprobación D11.
## Tasks
- T1 → S1/S2 · inline con verificación independiente. Risk: item 2 (acceso de cumplimiento), item 3 (ruta compartida con Listas de control) · commit eff28eb0 + corrección d98cd4f9; revisión nativa detenida sin aprobación.
## Log
L1: Ya continua con la siguiente pantalla
L2: D11 admite cuatro dimensiones, peso 1–999999999 y versión >=0. Verificar factor en pla_factor_riesgo y lista en pla_lista_control; no alterar permisos ni datos previos.
L3: RED falta de vista. GREEN 6 focalizadas finales, 180 en suite relacionada antes de portar la última sonda, Release 0/0 y formato. Verificador 5/5; comprobación diferencial de Listas: 4/4 también en la base (éxito directo y recuperación). Se portó rechazo del comprobante de lista para el factor. START v3 medio pendiente; no se publica ni se toca el checkout principal.
L4: Usuario eligió granted. Cuatro lentes abrieron tres hallazgos del mismo detalle de RPC en Listas. Se restauró el detalle exacto, se agregó caso de comprobante inválido con espera visible y bloqueo de segundo envío. 7/7 focalizadas; corrección local d98cd4f9, 29 líneas de delta. Validador confirmó R1-001/R4-001 y no regresiones, pero R3-001 sigue abierto: la aserción de UI no verifica el texto interno exacto del RPC. Cierre escalated (targeted_validator_rejected); no se volvió a corregir/revisar, ni se publicó.
