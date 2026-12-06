# Configurar tipos de transacción
Rama de referencia: feat/escritorio-seguridad-pantallas · preservar la consulta local no versionada · sin publicar.
Runner: .NET 10 / Avalonia Headless. Risk: item 2 (reglas de doble firma).
Estimación: 450–650 líneas con pruebas, una unidad local.

## Specs
- S1 — «perfecto continua si pofavor con otra pantalla si es que esta ya esta terminada»: completar la siguiente pantalla local con escritura real, Tipos de transacción. No crear, borrar, cambiar código, ni modificar elegibilidad normativa. Configurar exclusivamente la fila existente que el servidor permite. No tocar cajas.
- S2 — Conservar ubicación dentro de Administración → Sistema, componentes, modal para edición corta, búsqueda y paginación actuales. Usar identidad real de la fila y el backend como fuente.
## Tasks
- T1 → S1/S2 · mapa comprobado; hacer pruebas RED, adaptar proyección conservando datos del contrato, edición y recuperación, QA independiente · pendiente de implementación.
## Log
L1: perfecto continua si pofavor con otra pantalla si es que esta ya esta terminada
L2: Señales aprobada. D13 usa UUID existente, ADMINISTRADOR_SISTEMA con permiso y sin AUDITOR; solo tipos permitidos. Umbral entero en centavos, activado con cero = todo monto. Escritura de un solo tipo y ninguna caja; recuperación valida operación, tabla tes_tipo_transaccion, UUID y sobre huella/respuesta. No usar etiquetas formateadas como fuente de los valores. La consulta es un cambio local no versionado en la carpeta principal; no duplicarla ni incorporar otros cambios sin aislar sus dependencias.
L3: Implementación local en el checkout principal sobre la consulta sin versionar. Modal y confirmación D13 completa. UI 9/9, suite relacionada 174/174, compilación escritorio 0/0 y verificación independiente estructural conforme; no se hizo prueba manual o revisión nativa. Sin commit: hay cambios previos y dependencias de navegación locales que deben separarse antes de congelar un candidato. No se publicó.
