# Backlog inicial de revisión

Fecha: 04/10/2026. Estado inicial, antes de modificar código de producción. Prioridad se refiere al impacto/orden de resolución; no todas las observaciones son defectos de negocio demostrados.

| ID | Prioridad / fase | Estado | Hallazgo y evidencia | Corrección/verificación prevista |
|---|---|---|---|---|
| F0-001 | P1 · fase 1, regresión fase 5 | Confirmado en Windows y código | Menú Ahorros y aportes → Retirar abre Depositar. Etiqueta «Importe a depositar», radio Depositar seleccionado y «Revisar depósito». `ShellNavigator.Fabricas.cs:206–220` solo inicializa el VM si hay parámetro; sin parámetro omite `esDeposito=false` y conserva `_esDeposito=true`. Captura `retirar-abre-deposito.jpg`. | Inicializar el modo en todas las entradas y permitir seleccionar/resolver cuenta al entrar sin contexto. Probar menú/sidebar/ficha con y sin parámetro, en ambos modos; no basta cambiar el título. |
| F0-002 | P1 · fase 1/5 | Confirmado al entrar sin contexto; alcance por revisar | La misma entrada llega sin cuenta, sin catálogo de medios y mostrando «Sin turno abierto», aunque la ventanilla muestra turno abierto. El VM carga cuenta/medios/turno desde `Inicializar`, que se omite sin parámetro. No se envió un movimiento. | Definir flujo de selección previo/inline y cargar precondiciones reales; impedir que la UI afirme «sin turno» antes de consultar. Probar también Depositar y accesos contextuales. |
| F0-003 | P2 · fase 1 | Confirmado en suite completa | Cuatro casos de `AppearanceTests` fallan con acceso a objeto Avalonia desde otro hilo, en `AppearanceService.Apply` llamado por `SetMode`. | Comprobar contrato de hilo del servicio y ejecución/aislamiento del fixture con Application.Current. Corregir servicio o prueba según la causa demostrada; mantener cobertura de persistencia y fallo de escritura. |
| F0-004 | P2 · fase 1 | Confirmado en suite completa | Tres casos de `NotificacionesTests` fallan al leer `ActualThemeVariant` desde otro hilo en `PincelTema.Resolver`. | Verificar contexto UI y aislamiento de pruebas de conversores; conservar cambios dinámicos de tema. No suprimir excepciones para hacer pasar la suite. |
| F0-005 | P2 · fase 1/8 | Confirmado por fitness | `FitnessReglasPresentacionTests.Presentacion_LosSwitchDeEstadoUsanNombresDelDominio` señala strings de estados en `ViewModels/Socios/CreditoVinculado.cs:13–16`. | Usar nombres canónicos conforme al contrato; comprobar badges y estados de créditos asociados en ficha de socio. |
| F0-006 | P2 · fase 1 | Confirmado por fitness; causa mixta por revisar | `Xaml_ControlesInteracivos_TienenNombreAccesible` exige atributo XAML y falla. PasswordField asigna el nombre del ojo en C# mediante `AutomationProperties.SetName`; allí la ausencia del atributo no demuestra ausencia de nombre runtime. Otras filas requieren revisión real. | Inventariar la lista completa del TRX, inspeccionar árbol accesible/teclado y corregir nombres realmente ausentes. El detector debe comprobar el requisito real sin excepciones generales. |
| F0-007 | P2 · fase 1, regresión fases 8/11 | Confirmado por fitness | `Xaml_FontSizeSaleDelTemaYNoDeLiterales` señala literales en NotificationsTray, CreditoCobranzaView y HomeView. | Integrar tamaños con recursos visuales existentes y revisar legibilidad/consumidores; no eliminar tokens legítimos ni inventar tamaños para cada pantalla. |
| F0-008 | P2 · fase 1, observabilidad | Confirmado por archivo y configuración | Log del día: 10.485.836 bytes, última escritura anterior al arranque del proceso actual. `LoggingConfigurator` fija límite 10.485.760 y no habilita rotación por tamaño. El archivo no ofrece evidencia del recorrido reciente. | Restaurar logging continuo con rotación/retención adecuada, verificar escritura después de alcanzar el límite y no registrar secretos. Mantener ruta/env y política documentada. |
| F0-009 | P2 · fase 6/7/9 | Revisión pendiente; no se declara defecto general | DPF/ahorros, liquidación/mantenimiento, aportes/dividendos y cartera/reestructura/recuperación comparten fábricas. El error Retirar ya demuestra que hay que probar el modo inicial. | Para cada alias comprobar selección, filtros, título, permisos, comando y resultado prometido. DPF sí tiene ConstituirDpf y LiquidarDpf; no declararlo ausente por compartir vista. |
| F0-010 | P2 · fase 2/9/11 | Revisión de trazabilidad pendiente | 34 casos de uso de Application no tienen instanciación detectada en VM/Shell/Navigation. Algunos son internos: el handler de cierre diario envía CalificarMoraDiaria y registra bitácora. | Revisar `casos-uso-sin-instancia-vm.csv`: separar operaciones internas, configuración no expuesta y brechas reales respecto de Docs; no borrar handlers por esta búsqueda. |
| F0-011 | P3 · mantenimiento documental | Confirmado | README y páginas históricas declaran 512 pruebas y cantidades antiguas de migraciones/casos de uso; existen enlaces absolutos a carpetas de otro usuario. | Mantener esta línea base como referencia actual. Actualizar documentos históricos cuando corresponda, diferenciando reglas vigentes de contadores desactualizados. |
| F0-012 | P3 · fase 12 | Candidato de limpieza | LandingViewModels contiene nombres de rutas literales pese a existir constantes Rutas. Hay aliases antiguos que todavía pueden ser consumidos. | Unificar referencias y demostrar desuso antes de retirar rutas. No eliminar aliases solo por su nombre antiguo. |

## Diez casos fallidos de la suite

La evidencia detallada está en `validacion-linea-base.json` y `TestResults/QA-UX-20261004/qa-fase0.trx`.

- 1 de estados canónicos.
- 4 de apariencia: persistencia en Light/Dark/System y fallo al guardar.
- 3 de notificaciones/conversores.
- 1 de nombres accesibles en XAML.
- 1 de tamaños de fuente del tema.

No atribuir automáticamente los siete errores de hilo a fallos que el usuario vea al operar: están reproducidos en la suite completa y aún se debe determinar la causa en el entorno de pruebas frente al contrato del runtime.

## Orden de atención al comenzar fase 1

1. F0-001/F0-002: navegación e inicialización del contexto, antes de registrar depósitos/retiros.
2. F0-008: logs disponibles para diagnosticar el siguiente recorrido.
3. F0-003/F0-004: hilo/aislamiento de apariencia y conversores; recuperar evidencia automatizada fiable.
4. F0-005/F0-006/F0-007: estados canónicos, accesibilidad real y recursos del tema, con regresión visual.
5. Continuar la matriz de fase 1 y volver a ejecutar la suite después de corregir las causas. Mantener F0-009/F0-010 vinculados a sus fases funcionales.

La fase 0 cierra el diagnóstico; la puerta de integración sigue roja. No realizar commit/integración con estos fallos sin resolver, conforme a Docs.
