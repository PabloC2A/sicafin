# Matriz de requisitos y escenarios funcionales

Campaña `QA-UX-20261004`. Fecha: 04/10/2026. Esta matriz define qué debe probarse; salvo el recorrido inicial descrito en el informe, sus casos están pendientes. No representa cobertura automatizada medida.

## Cómo seguir cada acción

1. Localizar ruta y ViewModel en `rutas.csv`.
2. Filtrar `acciones.csv` por su vista; contiene una fila por declaración interactiva, incluidos campos, selecciones y comandos de controles compuestos. No equivale a 805 botones ni cuenta las filas dinámicas como botones diferentes.
3. Consultar `comandos-vm.csv`, `comandos-dinamicos.csv` y `consumidores-controles.csv` para comandos generados, confirmaciones y controles compartidos.
4. Seguir `envios-bus.csv` o `envios-bus-indirectos.csv` hasta `casos-uso.csv`, el handler y los permisos. Los comandos listados por clase en rutas son candidatos, no la cadena exacta de cada botón.
5. Relacionar la acción con los escenarios siguientes, ejecutar con precondiciones reales y registrar evidencia y estado por ID de acción. Un enlace estático identificado solo acredita que existe una propiedad de comando, no que sea ejecutable ni que el binding resuelva el DataContext correcto.

Referencias normativas:

- **ARQ**: `docs/01-arquitectura/02-responsabilidades-por-capa.md` y `04-contrato-startup-y-ciclo-vida.md`.
- **SEG**: `docs/01-arquitectura/03-servicios-transversales.md`.
- **FIN**: `docs/04-referencia-fineract/01-mapa-conceptual-fineract.md`.
- **SOC**: `docs/04-referencia-fineract/02-analisis-cliente-socio.md`.
- **VAL**: `docs/03-estandares-de-codigo/03-validacion-fluentvalidation.md` y `04-manejo-resultados-y-errores.md`.
- **NUM**: `docs/02-plataforma-y-lenguaje/01-fundamentos-csharp14.md`.
- **ENV**: `docs/06-entornos-y-configuracion.md`.
- **QA**: `docs/03-estandares-de-codigo/06-estrategia-pruebas.md` y `docs/05-qa-y-sonar/README.md`.
- **UI**: `SICAFIN.Desktop/GUIA-VISUAL-UI.md`, su plan V2 y las validaciones anteriores, como antecedentes visuales.

Las rutas exactas, permisos y nombres de comandos actuales se conservan en los CSV. Los nombres de escenarios siguientes describen acciones de negocio y no inventan nuevas API.

## Escenarios por módulo

| ID | Fase y pantalla/área | Requisito | Casos que ejecutar y resultado exigido | Referencias |
|---|---|---|---|---|
| Q00-01 | 0 · Bootstrap/configuración | Desarrollo explícito y base efectiva identificada | Leer argumentos/entorno/configuración; resolver ruta; conexión READONLY; comparar migraciones locales/aplicadas. No crear ni resetear la base. | ENV, ARQ |
| Q00-02 | 0 · Build/suite | Línea base reproducible | Build completo con cero advertencias; suite completa con TRX; registrar fallos previos aunque el gate de integración quede rojo. | QA |
| Q01-01 | 1 · Login | Autenticación real y manejo de fallos | Vacío, credencial válida/inválida, usuario bloqueado/inactivo, intentos, Enter y envío repetido; limpiar secreto según política y mostrar error legible. | SEG, VAL |
| Q01-02 | 1 · Shell/logout | Sesión y recursos aislados | Logout/login de usuarios distintos, volver/avanzar, cancelar carga y respuesta tardía; no conservar datos ni permisos del usuario anterior. | ARQ, SEG |
| Q01-03 | 1 · Navegación | Toda entrada llega al contexto prometido | Menú, sidebar, portadas, acceso contextual y búsqueda; comprobar modo depósito/retiro, producto DPF y parámetros de socio/crédito/turno. Entrada sin selección debe permitir obtenerla o conducir al selector adecuado. | ARQ, FIN, UI |
| Q01-04 | 1 · Diálogos/selector/wizard | Acciones y teclado coherentes | Abrir/cancelar/X/Escape, guardar/Enter, foco/Tab, doble clic de selección, pasos anterior/siguiente, conservar formulario ante error y evitar guardado al cancelar. | VAL, UI |
| Q01-05 | 1 · Apariencia/avisos/buscador | Componentes comunes utilizables | Claro/oscuro/sistema, persistencia y cambio en vivo; popups y contraste; búsqueda sin resultado/error/reintento; notificaciones y contexto correcto. | ARQ, UI |
| Q02-01 | 2 · Sucursales | Organización válida | Crear/editar según comandos reales, códigos duplicados, padre inválido, jerarquía cíclica y referencias en uso. | FIN, VAL |
| Q02-02 | 2 · Personal | Cajero/oficial válido y cartera no huérfana | Crear/editar, activar/desactivar; selección de oficial; restricciones de personal ya asignado. | SOC, FIN |
| Q02-03 | 2 · Usuarios y roles | Permisos efectivos en ruta y caso de uso | Usuarios exclusivos de prueba; administrador/gerente/contador/cajero/rol limitado; activar/bloquear/asignar; navegación y operación denegadas sin permiso, sin éxito ficticio. | SEG, VAL |
| Q02-04 | 2 · Terminales/cajas | Caja y sucursal operativas | Alta/consulta/estado, cajero asignado y caja inactiva; catálogo debe alimentar apertura de turno. | FIN |
| Q02-05 | 2 · Productos | Parámetros reales y vigentes | Crédito, ahorro y aporte: creación/edición disponible, tasas, nominales, mínimos/máximos, plazos; producto inactivo y valores incoherentes rechazados. | FIN, NUM, VAL |
| Q02-06 | 2 · Medios/cargos | Efectivo y otros medios diferenciados | Crear/editar disponible/desactivar; banco/referencia exigidos para cheque/transferencia; catálogo real en operaciones; cargos vigentes. | FIN, VAL |
| Q02-07 | 2 · Calendario/riesgo | Días hábiles y rangos configurados | Feriados/rangos, fechas inválidas, vigencias y límites; comprobar efecto real en cuotas y mora en fases de crédito. | FIN, NUM |
| Q03-01 | 3 · Registro/edición de socio | Identidad válida y única | Natural/jurídica conforme al contrato, cédula/RUC/pasaporte, documento inválido/duplicado, campos requeridos, cancelación y doble envío; un solo socio persistido. | SOC, VAL |
| Q03-02 | 3 · Padrón/ficha | Consulta y selección correctas | Buscar por campos soportados, filtrar estados, ordenar alcance real, paginar, abrir ficha y editar; conservar el ID correcto al navegar. | SOC, UI |
| Q03-03 | 3 · Estados de socio | Transiciones con historial | Aprobar/rechazar/suspender/reactivar/cerrar/retirar en registros adecuados, motivo y actor; transición inválida y obligaciones pendientes rechazadas. | SOC, SEG |
| Q03-04 | 3 · Identificadores/direcciones/familiares/oficial | Ecosistema íntegro | Unicidad global de identificadores, una dirección activa por tipo, agregar/editar disponible y relaciones válidas; seleccionar otro socio sin datos residuales. | SOC |
| Q03-05 | 3/4 · Cargos de socio | Cargo, cobro y estado coherentes | Aplicar/abonar/exonerar/anular según contrato; parcial/completo/exceso; efectivo con turno; historial y contabilidad correspondientes. | SOC, FIN |
| Q04-01 | 4 · Apertura/ventanilla | Turno real requerido para efectivo | Abrir con fondo; caja/cajero/sucursal correctos; duplicado, caja inactiva, turno ajeno; efectivo sin turno falla sin movimiento parcial. | FIN, SEG |
| Q04-02 | 4 · Movimientos/historial | Caja reconcilia el efectivo | Entrada/salida válida e inválida, fondos insuficientes, precisión, envío repetido, filtros y paginación; saldo = apertura + ingresos − egresos según registros. | FIN, NUM |
| Q04-03 | 4/12 · Arqueo/cierre | Conteo y diferencias auditados | Denominaciones, cero/sobrante/faltante, cierre repetido, operación tras cierre; cerrar el turno principal después de flujos dependientes. | FIN, SEG |
| Q05-01 | 5 · Apertura de ahorro | Cuenta y producto correctos | Socio activo, producto activo, mínimo de apertura, medio de pago, depósito inicial opcional según producto; recuperación de cuenta tras reinicio. | FIN, VAL |
| Q05-02 | 5 · Depósito/retiro | Operación única y saldo real | Monto válido/cero/negativo/tercer decimal, retiro exacto/exceso, referencia requerida, turno requerido; movimiento + saldo + caja + asiento concordantes. | FIN, NUM, SEG |
| Q05-03 | 5 · Mantenimiento | Intereses, retención/cargos y cierre válidos | Capitalización individual/masiva según contrato, repetición y corte; cargo, saldo mínimo, cierre con saldo; no usar tasa o fecha ficticia en UI. | FIN, NUM |
| Q06-01 | 6 · Constitución DPF | Plazo y vencimiento pactados | Entrada específica DPF, selección correcta de modalidad, capital/plazo inválido y válido, fecha de vencimiento persistida y snapshot del producto. | FIN, NUM |
| Q06-02 | 6 · Ficha/pago/liquidación DPF | Vencimiento y pago respetados | Intento anticipado, vencimiento exacto, interés pendiente, entrega y cierre, doble pago; cuadrar caja/asiento. Auditar significado de InteresAnticipado antes de aceptar esa ruta. | FIN |
| Q07-01 | 7 · Apertura/compra de aportes | Certificados y nominal consistentes | Socio/producto válidos, mínimo de certificados, cantidad inválida y compra repetida; cuenta y movimientos persistentes. | FIN, NUM |
| Q07-02 | 7 · Dividendos/excedentes/cierre | Ganancias y cierre sin duplicación | Distribución/pago disponible, liquidación/cierre con restricciones, aliases del menú; saldo/ganancias/caja/asiento conciliados. | FIN, SEG |
| Q08-01 | 8 · Solicitud/simulación | Condiciones crediticias válidas | Socio/producto, monto/plazo, tasa/base, simulación francesa decimal, garante y cobertura cuando se requieran; producto cambiado después no altera snapshot pactado. | FIN, NUM, VAL |
| Q08-02 | 8 · Aprobación/rechazo | Estado y calendario válidos | Solicitado → Aprobado/Rechazado; permisos, día inhábil, doble decisión, tabla e historial concordantes. | FIN, SEG |
| Q08-03 | 8 · Desembolso | Entrega una sola vez | Aprobado → Activo, medio/turno/referencia, rechazo de entrega repetida; registro financiero y asiento únicos. | FIN, SEG |
| Q09-01 | 9 · Cobro | Imputación documentada | Parcial/completo/excedente, Mora → Cargos → Interés → Capital; cuotas, estado Pagado cuando corresponde y caja/asiento conciliados. | FIN, NUM |
| Q09-02 | 9 · Reversos | Último pago y asiento espejo | Reversar último, rechazar anterior, cargos LIFO, dinero/cuota/caja/asiento restituidos mediante reverso y sin editar publicados. | FIN, SEG |
| Q09-03 | 9 · Cartera/mora/provisión | Cálculos y rangos reales | Mora, A1–E, pausas, provisión única, fechas de borde y consulta actual; fixtures temporales si no hay fecha operativa configurable en UI. | FIN, NUM |
| Q09-04 | 9 · Reestructura/recuperación | Cuatro ojos y trazabilidad | Solicitar/aprobar/rechazar/aplicar, actor diferente, reaplicación rechazada, cuotas históricas conservadas; garantes/garantías/buró/reasignación según soporte real. | FIN, SEG |
| Q10-01 | 10 · Plan/asiento manual | Partida doble e inmutabilidad | Cuenta detalle, debe/haber, asiento desequilibrado, publicación repetida, periodo bloqueado y reverso; publicado no editable. | FIN, SEG, NUM |
| Q10-02 | 10 · Diario/balance | Totales y alcance correctos | Fechas/sucursal/período, paginación y detalle, contrastar operaciones de campaña y sumas; error de consulta diferente de vacío. | FIN, VAL |
| Q10-03 | 10 · Períodos/candados | Bloqueo efectivo y sin reapertura | Crear/cerrar según contrato; transacción en fecha/sucursal cerrada rechazada sin efectos parciales; cierres después de pruebas financieras. | FIN, SEG |
| Q11-01 | 11 · Reportes | PDF/Excel reales y concordantes | Exportaciones disponibles, cancelación de archivo, errores de escritura, fechas y selección, sin datos, formato/total; abrir e inspeccionar artefactos reales. | ARQ, FIN |
| Q11-02 | 11 · Procesos | Ejecución y bitácora coherentes | Cierre diario, intereses, mora/provisión según orquestación; repetición, fallos y reintentos; no duplicar operaciones ni mostrar éxito parcial como completo. | FIN, SEG |
| Q11-03 | 11 · Tablero/avisos | Datos y enlaces derivados de consultas | KPIs antes/después, fechas/alcance, errores por consulta, lectura individual/masiva y navegación contextual a entidad correcta. | ARQ, VAL, UI |
| Q12-01 | 12 · Limpieza Desktop | Desuso demostrado y sin datos ficticios en operación | Revisar C#, XAML, DI, ViewLocator, recursos y compatibilidad antes de eliminar; separar tokens visuales de IDs/saldos/tasas quemados. | ARQ, QA, UI |
| Q12-02 | 12 · Regresión integral | Campaña persistente completa | Socio → turno → ahorro/aporte → crédito → cobro → contabilidad → exportación → arqueo → reinicio; comparar IDs y totales, repetir roles/temas; suite completa y gate de integración. | FIN, SEG, ENV, QA |

## Comprobaciones comunes para cada ID de acción

Las filas de acciones permanecen pendientes hasta verificar comportamiento normal y, cuando corresponda, vacío/carga/error, CanExecute, cancelación, doble envío, teclado/foco, textos largos, ancho y tema. No todos los campos admiten todos esos estados: marcar «no aplica» con explicación, nunca omitirlo silenciosamente.

Los CSV también inventarían acciones declaradas dentro de controles compartidos; sus propiedades se conectan en el consumidor. Revisar ambas partes. Las confirmaciones construidas por C# no son rutas nuevas: tienen entradas propias en `comandos-dinamicos.csv` y se probarán desde su acción origen.

Los casos de uso sin instancia identificada en VM están en `casos-uso-sin-instancia-vm.csv`. Revisar si los ejecuta un proceso/handler/servicio, si son configuración no expuesta o si existe una brecha respecto de Docs. La búsqueda estática no prueba código muerto.
