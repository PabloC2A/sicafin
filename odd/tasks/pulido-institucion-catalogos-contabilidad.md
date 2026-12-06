# Pulido de Institución, Catálogos y Contabilidad
Rama: feat/escritorio-seguridad-pantallas · base d6edb9d0 · entrega local: ask-on-risk
Runner: .NET 10 Release / Microsoft Testing Platform. Referencia local: SICAFIN.Desktop, solo lectura.

## Specs
- S1: «vamos mejorando la UI mejorando asi como lo hicimos con las otras pantallas Institución y Oficinas»; reutilizar componentes, espaciado, paleta y disposición actuales sin agregar reglas.
- S2: «y tambien esas caps que te pase» y «Usa los componentes para armar todas las pantallas»; mejorar las tres rutas actuales de catálogos bajo Administración/Sistema.
- S3: «en plan de cuentas y esa opción de la segunda imagen, creo que es mejor separar en varias opciones, así como lo tenía en Sicafin desktop»; mostrar en Contabilidad los flujos contables existentes por separado sin duplicar permisos, captura ni backend.
- S4: «Haz primero esto, mejorando y todo»; no arrancar los módulos nuevos del inventario ni agregar rutas sin soporte.

## Tasks
- T1 → S1–S2 · inline · verificado · b11970a8 · 442 líneas.
- T2 → S3–S4 · inline después del pulido de páginas · verificado · 4edd79b4 · 532 líneas.

## Log
L1 (2026-12-04): Perfecto pero antes de ir uno por una vamos mejorando la UI mejorando asi como lo hicimos con las otras pantallas Institución y Oficinas, y todas esas pantllas si porfavor y tambien esas caps que te pase&#x20;
¿Puedes, por favor, ayudarme haciendo estas páginas? Sí, revisa si cafín desktop. Sé que hay unas funcionalidades que no habían ahí, así que coge un poco el estilo y replícalo acá, mejoralo, separa si es que tienes que separar en diferentes opciones que vayan en el header en ese, ya sea en institución, contabilidad o administración. Hazlo por favor, ¿sí? Igual ahí tienes el Cafín desktop para que te puedas ir guiando. No te inventes nada, replica estilos y todo. Usa los componentes para armar todas las pantallas, por favor. Haz primero esto, mejorando y todo, ¿sí? Y por ejemplo, en cuentas, en plan de cuentas y esa opción de la segunda imagen, creo que es mejor separar en varias opciones, así como lo tenía en Sicafin desktop. Revisa ese apartado para que veas cómo lo tenían en el apartado de contabilidad

L2: T1 conserva las operaciones de Institución y Oficinas y usa EncabezadoPagina, TablaEstandar, CampoFecha y grillas adaptativas cuando corresponden en Catálogos. RED: faltaba el encabezado de la pantalla; GREEN: Catálogos 7/7, Institución 7/7.
L3: T2 separa las cuatro acciones actuales del menú contable y abre secciones del mismo ViewModel; conserva permiso, comandos, datos, borradores y recuperar captura. RED: orden de Sistema anterior; GREEN: navegación 1/1, backend contable 15/15.
L4: Compilación Release estricta sin advertencias ni errores; categoría Escritorio 69/69; format check y diff check limpios. Sin prueba visual interactiva o CI en esta entrega. Assess T1 y segmento T1–T2: medium / under_budget / review_due=false. Anchos refactorizados en las vistas: el movimiento de formularios explica el volumen de diff. Sin publicar; bitácora local excluida.
