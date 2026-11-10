# Roles de ahorro y cuentas del CUC

Cada producto de ahorro necesita una cuenta por cada rol que usa. El código no trae cuentas: las elige el contador de la caja,
del plan de cuentas que la caja tiene. Esta página es la referencia de qué clase del Catálogo Único de Cuentas (CUC) de la
SEPS exige cada rol y qué subcuentas encajan. No es un plan por defecto.

Si una operación necesita un rol que el producto no tiene, se rechaza y el mensaje nombra el rol. No hay cuentas de respaldo.

## Roles, clase exigida y uso

| Rol | Clase del CUC | Uso |
| :--- | :--- | :--- |
| Fondos de ahorro (`ReferenciaFondos`) | 1 Activo | Caja o bancos. Debita los depósitos y acredita los retiros. Puede tener una cuenta por canal de pago. |
| Depósitos de socios (`Control`) | 2 Pasivo | Saldo que se debe a cada socio. |
| Intereses sobre ahorros (`InteresSobreAhorros`) | 4 Gastos | Gasto del devengo diario de intereses. |
| Intereses causados por pagar (`InteresCausadoPorPagar`) | 2 Pasivo | Se acredita con el devengo y se debita al abonar el interés. |
| Ingresos por cargos (`IngresosPorCargos`) | 5 Ingresos | Cargos que cobra la caja a la cuenta. |
| Ingresos por penalidades (`IngresosPorPenalidades`) | 5 Ingresos | Penalidades. |
| Sobregiros concedidos (`ControlSobregiro`) | 1 Activo | Parte de un débito que deja el saldo bajo cero. Solo si el producto permite sobregiro. |

El sistema valida la clase al asignar la cuenta a un rol. Los roles `TransferenciasEnSuspenso`, `IngresosPorInteres`,
`PerdidasDadasDeBaja` y `PasivoPorEscheat` existen en el sistema pero ningún flujo los usa todavía.

## Subcuentas que encajan

Referencia tomada del índice del CUC 2023 (`legal/CUC-2023.pdf`). El contador elige la subcuenta; estas son las que
corresponden a cada caso.

| Rol y caso | Subcuenta | Nombre en el catálogo |
| :--- | :--- | :--- |
| Depósitos de socios, ahorro a la vista | 210135 | Depósitos de ahorro |
| Depósitos de socios, depósito a plazo | 2103 y sus subcuentas por plazo (210305 de 1 a 30 días, 210310 de 31 a 90, 210315 de 91 a 180, …) | Depósitos a plazo |
| Intereses causados por pagar, ahorro a la vista | 250105 | Intereses por pagar, depósitos a la vista |
| Intereses causados por pagar, depósito a plazo | 250115 | Intereses por pagar, depósitos a plazo fijo |
| Intereses causados por pagar, otros | 250190 | Intereses por pagar, otros |
| Intereses sobre ahorros, ahorro a la vista | 410115 | Depósitos de ahorro |
| Intereses sobre ahorros, depósito a plazo | 410130 | Depósitos a plazo |
| Fondos de ahorro, efectivo | 110105 | Efectivo (clase 1101 Caja) |

**Advertencia sobre la tabla 4101.** Al extraer el texto del PDF, las filas de encabezado de la tabla de subcuentas de 4101
quedan sin código y desplazan los demás. Los códigos de arriba salen del índice del mismo catálogo, que sí asocia código y
nombre en la misma fila, y coinciden con leer la tabla por posición. Antes de configurar una caja real conviene confirmarlo
en el PDF impreso o en la versión oficial del catálogo.

Para los bancos (fondos por canal de transferencia) y para los ingresos por cargos y el sobregiro, el catálogo tiene más de
una subcuenta posible; el contador elige la que corresponde a su caja.

## Qué no hacer

- No copiar estas cuentas al código, a las semillas ni a las pruebas de una caja. Son una referencia para el contador.
- No usar `250190` (otros) para el interés de ahorro salvo que la caja no tenga las subcuentas por tipo de depósito.
- No mezclar en un mismo rol cuentas de productos distintos: cada producto tiene sus propias cuentas por rol, de modo que el
  saldo de cada línea de captación (vista, plazo) quede separado en el catálogo.

## Base normativa

- Código Orgánico Monetario y Financiero, artículo 262, numeral 3: es infracción grave «No observar las disposiciones
  respecto del régimen financiero y contable».
- Código Orgánico Monetario y Financiero, artículo 227: los sistemas de control interno deben asegurar la confiabilidad de la
  información contable y el cumplimiento de las normas aplicables.
- Código Orgánico Monetario y Financiero, artículo 218: las entidades se someten a las políticas contables de la Junta de
  Política y Regulación Monetaria y Financiera y a las normas de control de sus organismos de control.
