# Roles de aporte y cuentas del CUC

Cada producto de aporte (certificados de aportación) necesita una cuenta por cada rol que usa. El código no trae cuentas: las
elige el contador de la caja, del plan de cuentas que la caja tiene. Esta página es la referencia de qué clase del Catálogo
Único de Cuentas (CUC) de la SEPS exige cada rol y qué subcuentas encajan. No es un plan por defecto.

Si una operación necesita un rol que el producto no tiene, se rechaza y el mensaje nombra el rol. No hay cuentas de respaldo.
Para habilitar un producto de aporte se exigen los dos roles.

## Roles del producto

| Rol | Clase del CUC | Uso |
| :--- | :--- | :--- |
| Fondos de aportes (`ReferenciaFondos`) | 1 Activo | Caja o bancos. Se debita con la compra de certificados y se acredita con la devolución y con el pago de excedentes. Puede tener una cuenta por canal de pago. |
| Capital social (`CapitalSocial`) | 3 Patrimonio | Aportes de los socios. Se acredita con la compra y se debita con la devolución. |

El sistema valida la clase al asignar la cuenta a un rol.

## Actividades financieras de la organización

Los excedentes no son de un producto: el reparto abarca todas las cuentas de aporte, así que sus cuentas son globales.

| Actividad | Clase del CUC | Uso |
| :--- | :--- | :--- |
| `ExcedentesPorDistribuir` | 3 Patrimonio | Excedentes del ejercicio. Se debita al declarar el reparto. |
| `DividendosPorPagar` | 2 Pasivo | Excedentes por pagar a los socios. Se acredita al declarar y se debita al pagar. |

| Operación | Débito | Crédito |
| :--- | :--- | :--- |
| Compra de certificados | Fondos del producto (por canal) | Capital social del producto |
| Devolución de aportes | Capital social del producto | Fondos del producto (por canal) |
| Declaración del excedente | `ExcedentesPorDistribuir` | `DividendosPorPagar` |
| Pago del excedente | `DividendosPorPagar` | Fondos del producto (por canal) |

## Subcuentas que encajan

Referencia tomada del índice del CUC 2023 (`legal/CUC-2023.pdf`). El contador elige la subcuenta.

| Rol o actividad | Subcuenta | Nombre en el catálogo |
| :--- | :--- | :--- |
| Fondos de aportes, efectivo | 110105 | Efectivo (clase 1101 Caja) |
| Capital social | 3103 | Aportes de socios |
| Excedentes por pagar | 259010 | Excedentes por pagar (clase 2590 Cuentas por pagar varias) |
| Excedentes por distribuir | 3603 (o 3601 si ya están acumulados) | Utilidad o excedente del ejercicio (3601 Utilidades o excedentes acumuladas) |

Confirme los códigos en el PDF impreso o en la versión oficial del catálogo antes de configurar una caja real: la extracción
del texto desplaza algunas filas y el cuerpo del documento numera la clase 31 de forma distinta a su índice (en el índice,
3103 es Aportes de socios).

## Reglas

- **Un ejercicio no se reparte dos veces.** El segundo reparto del mismo ejercicio se rechaza. Los ejercicios repartidos
  antes de esta versión no tienen el ejercicio guardado y no quedan protegidos.
- **Un socio con excedente por pagar no puede cerrar su cuenta** hasta que se le pague.
- **El tope del 5 % del capital social** (art. 49 LOEPS) no se verifica todavía.

## Qué no hacer

- No copiar estas cuentas al código, a las semillas ni a las pruebas de una caja. Son una referencia para el contador.
