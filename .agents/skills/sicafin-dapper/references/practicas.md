# Prácticas: transacciones, seguridad, rendimiento y pruebas

## Transacciones

- Dapper no gestiona transacciones: usar la del `DbTransaction` y pasarla en cada `CommandDefinition`. Con `Microsoft.Data.Sqlite` un comando sin ella **se ejecutó** dentro de una transacción abierta (probado); no confiar en que falle.
- Abrir la conexión, ejecutar y cerrar. Dapper abre y cierra una conexión cerrada, pero si ya está abierta la deja abierta.
- `Pooling=False` (ADR-031): cada conexión nueva paga la derivación de clave; no abrir una por consulta en bucles.

## Seguridad

- Inyección SQL: solo parámetros. Los nombres de tabla o columna no se parametrizan: elegirlos de una lista cerrada en código, nunca del usuario.
- `{=literal}` solo con valores fijos del código.
- No registrar `SQL + parámetros` completos en logs si llevan datos personales (`LOPDP`); registrar el nombre de la consulta.
- Mensajes de excepción de Dapper incluyen nombres de columna: traducir con `ITraductorErrores`.

## Rendimiento

- Dapper cachea por (SQL, tipo de parámetros, conexión): **SQL distinto cada vez llena la caché** (el Readme lo advierte). Parametrizar en vez de interpolar.
- Bufferizado por defecto: bueno para consultas cortas. `buffered: false` / `QueryUnbufferedAsync` para volúmenes grandes; el lector queda abierto mientras se enumera, así que no cerrar la conexión antes.
- Seleccionar solo las columnas necesarias; `select *` acopla el mapeo al esquema.
- Un `Execute` con lista ejecuta un comando por elemento: dentro de una transacción SQLite es rápido; fuera, cada uno confirma por separado.

## Pruebas

- Probar contra una base `:memory:` o temporal con el esquema real: el mapeo falla en silencio, y solo una lectura lo detecta.
- Una prueba por manejador: escribir, leer el texto crudo con `ExecuteScalar<string>` y releer el valor tipado.
- Probar listas `IN` con cada tipo que tenga manejador.
- Prueba de «columna con alias mal escrito»: debe fallar en tu código (comprobar `null`/`default`), no pasar en silencio.

## Revisión rápida

- [ ] SQL parametrizado, sin concatenar valores.
- [ ] `CommandDefinition` con `transaction` y `cancellationToken`.
- [ ] Cardinalidad correcta (`Single`/`First`/`OrDefault`).
- [ ] Manejadores con `RemoveTypeMap`; sin listas `IN` de tipos con manejador.
- [ ] Propiedades anulables donde la columna lo es.
- [ ] Sin `float`/`double`/`decimal` para dinero.
- [ ] Prueba que lee lo escrito.
