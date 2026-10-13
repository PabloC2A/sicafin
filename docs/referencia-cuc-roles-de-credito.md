# Roles de crédito y cuentas del CUC

Cada producto de crédito necesita una cuenta por cada rol que usa. El código no trae cuentas: las elige el contador de la
caja, del plan de cuentas que la caja tiene. Esta página es la referencia de qué clase del Catálogo Único de Cuentas (CUC) de
la SEPS exige cada rol y qué subcuentas encajan. No es un plan por defecto.

Si una operación necesita un rol que el producto no tiene, se rechaza y el mensaje nombra el rol. No hay cuentas de respaldo.
Para habilitar un producto de crédito se exigen los ocho roles.

## Roles, clase exigida y uso

| Rol | Clase del CUC | Uso |
| :--- | :--- | :--- |
| Fondos de crédito (`ReferenciaFondos`) | 1 Activo | Caja o bancos. Se acredita con el desembolso y se debita con cada cobro. Puede tener una cuenta por canal de pago. |
| Cartera de créditos (`CarteraDeCreditos`) | 1 Activo | Capital desembolsado y aún no cobrado. Se debita al desembolsar y se acredita con el capital cobrado. |
| Intereses sobre créditos (`InteresSobreCreditos`) | 5 Ingresos | Interés ordinario cobrado. |
| Intereses de mora (`InteresDeMora`) | 5 Ingresos | Interés de mora cobrado. |
| Ingresos por cargos de crédito (`IngresosPorComisiones`) | 5 Ingresos | Cargos de crédito cobrados con la cuota. |
| Valores a favor del socio (`SobrepagoAFavorDelSocio`) | 2 Pasivo | Lo que el socio pagó de más. Se acredita al cobrar el excedente y se debita al devolverlo. |
| Gasto por provisión de cartera (`GastoPorProvision`) | 4 Gastos | Gasto de la provisión diaria. |
| Provisión acumulada de cartera (`ProvisionAcumulada`) | 1 Activo | Cuenta regularizadora del activo (saldo acreedor). |

El sistema valida la clase al asignar la cuenta a un rol.

## Subcuentas que encajan

Referencia tomada del índice del CUC 2023 (`legal/CUC-2023.pdf`). El contador elige la subcuenta; estas son las que
corresponden a cada caso.

| Rol y caso | Subcuenta | Nombre en el catálogo |
| :--- | :--- | :--- |
| Fondos, efectivo | 110105 | Efectivo (clase 1101 Caja) |
| Cartera, crédito productivo | 1401 y sus subcuentas por plazo (140105 de 1 a 30 días, 140110 de 31 a 90, …) | Cartera de crédito productivo por vencer |
| Cartera, consumo | 1402 y sus subcuentas por plazo | Cartera de crédito de consumo por vencer |
| Cartera, inmobiliario | 1403 y sus subcuentas por plazo | Cartera de crédito inmobiliario por vencer |
| Cartera, microcrédito | 1404 y sus subcuentas por plazo | Cartera de microcrédito por vencer |
| Cartera, vivienda de interés social y público | 1408 y sus subcuentas por plazo | Cartera de crédito de vivienda de interés social y público por vencer |
| Intereses sobre créditos, productivo | 510405 | Cartera de crédito productivo |
| Intereses sobre créditos, consumo | 510410 | Cartera de crédito de consumo |
| Intereses sobre créditos, inmobiliario | 510415 | Cartera de crédito inmobiliario |
| Intereses sobre créditos, microcrédito | 510420 | Cartera de microcrédito |
| Intereses sobre créditos, vivienda | 510427 | Cartera de crédito de vivienda de interés social y público |
| Intereses sobre créditos, educativo | 510428 | Cartera de crédito educativo |
| Intereses de mora | 510450 | De mora |
| Cargos de crédito | 549005 y 549010 | Otros servicios, tarifados con costo máximo y tarifados diferenciados |
| Valores a favor del socio | 259090 | Otras cuentas por pagar (clase 2590 Cuentas por pagar varias) |
| Gasto por provisión, productivo | 440210 | Crédito productivo (4402 Cartera de créditos) |
| Gasto por provisión, consumo | 440220 | Crédito de consumo |
| Gasto por provisión, inmobiliario | 440230 | Crédito inmobiliario |
| Gasto por provisión, vivienda | 440235 | Crédito de vivienda de interés social y público |
| Gasto por provisión, microcrédito | 440240 | Microcrédito |
| Gasto por provisión, educativo | 440245 | Crédito educativo |
| Provisión acumulada, productivo | 149905 | (Cartera de crédito productivo) |
| Provisión acumulada, consumo | 149910 | (Cartera de crédito de consumo) |
| Provisión acumulada, inmobiliario | 149915 | (Cartera de crédito inmobiliario) |
| Provisión acumulada, microcrédito | 149920 | (Cartera de microcréditos) |
| Provisión acumulada, vivienda | 149940 | (Cartera de crédito de vivienda de interés social y público) |
| Provisión acumulada, educativo | 149955 | (Cartera de crédito educativo) |

**Advertencia sobre la extracción.** Al extraer el texto del PDF, varias filas de las tablas de 4402 y de 54 quedan sin
código o sin nombre y desplazan los demás. Los códigos de arriba salen del índice del mismo catálogo, que asocia código y
nombre en la misma fila. Antes de configurar una caja real conviene confirmarlos en el PDF impreso o en la versión oficial
del catálogo.

## Lo que la configuración por rol no hace

- **Un producto por tipo de cartera.** La provisión y la cartera se asientan en las cuentas del producto. Para que el
  productivo, el consumo o el microcrédito queden separados en el catálogo, la caja crea un producto de crédito por cada tipo,
  cada uno con sus cuentas.
- **No reclasifica la cartera.** El paso de «por vencer» a «que no devenga intereses» o «vencida» y el cambio de banda de plazo
  no mueven saldos entre cuentas: la cartera sigue en la cuenta del rol hasta que el contador la reclasifique con un asiento
  manual.
- **No asienta el devengo del interés.** El interés se contabiliza al cobrarlo. El devengo mensual de los productos que lo
  piden registra el interés del mes pero no genera asiento, y el rol de intereses por cobrar (clase 1603 del catálogo) no
  existe todavía.
- **No usa los porcentajes de la SEPS como valor por defecto.** Los porcentajes y los días de cada rango de mora los configura
  la caja en los rangos.

## Cargos de cliente

El cobro de un cargo de cliente (inscripción, multa) no pertenece a un producto. Se asienta con la fuente de fondos de la
organización contra la cuenta de ingreso que tiene el cargo del catálogo:

| Lado | Cuenta |
| :--- | :--- |
| Débito | Actividad financiera `FondoOrigen` |
| Crédito | Cuenta de ingreso del cargo (obligatoria en el catálogo) |

## Qué no hacer

- No copiar estas cuentas al código, a las semillas ni a las pruebas de una caja. Son una referencia para el contador.
- No mezclar en un mismo rol cuentas de productos distintos si se quiere ver cada línea de cartera por separado.
