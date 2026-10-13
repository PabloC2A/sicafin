# Trazabilidad de reglas contra la referencia

El código y las pruebas ya no citan el sistema de referencia en sus comentarios: la regla se enuncia en términos propios.
Esta página conserva, por archivo, qué referencia tenía cada comentario, para poder rastrear el origen de una regla o de un
valor esperado. Se generó al retirar esas citas del código (fase 5 del cambio a roles por producto).

Los identificadores numéricos de los roles y actividades (por ejemplo, 17 para el interés causado por pagar o 201 para los
dividendos por pagar) coinciden con los del catálogo de referencia a propósito; `RolesContablesTests` los fija.

| Archivo | Referencia que tenía el comentario |
| :--- | :--- |
| `SICAFIN.Application/Ahorros/ActivacionDeCuentaAhorro.cs` | Activa una cuenta aprobada (<c>activate</c> + <c>processPostActiveActions</c> de Fineract): la pone en marcha, recibe |
| `SICAFIN.Application/Ahorros/ActivacionDeCuentaAhorro.cs` | el depósito de apertura y cobra los cargos de activación del producto. Fineract acredita solo el depósito mínimo al |
| `SICAFIN.Application/Ahorros/Comandos/ActualizarRetencionCuentaAhorro.cs` | Enciende o apaga la retención de impuesto de una cuenta (equiv. updateWithHoldTax de Fineract). Solo afecta al |
| `SICAFIN.Application/Ahorros/Comandos/CargosDeCuentaAhorro.cs` | Asigna un cargo del catálogo a una cuenta de ahorros (addCharge de Fineract). Los valores que no se indican salen |
| `SICAFIN.Application/Ahorros/Comandos/CargosDeCuentaAhorro.cs` | Cobra los cargos de cuentas activas cuyo vencimiento llegó (job PayDueSavingsCharges de Fineract). Cada cargo es |
| `SICAFIN.Application/Ahorros/RetencionPorCuenta.cs` | Resuelve el tramo de retención de una cuenta a una fecha (equiv. TaxUtils.splitTax de Fineract): la cuenta decide si |
| `SICAFIN.Application/Catalogos/Comandos/CambiarTarifaImpuesto.cs` | Cambia la tarifa de un impuesto (equiv. actualizar un TaxComponent en Fineract): la vigente se cierra el día anterior |
| `SICAFIN.Application/Catalogos/Comandos/CrearCargo.cs` | Alta de un cargo del catálogo. Los parámetros del final son los de un cargo de ahorros (Fineract): cómo se calcula |
| `SICAFIN.Application/Catalogos/Handlers/DesactivarCargoHandler.cs` | Fineract (ChargeCannotBeUpdatedException): un cargo asociado a productos no se desactiva, porque las |
| `SICAFIN.Application/Clientes/Comandos/AgregarDireccion.cs` | Agrega una dirección (equiv. POST m_address + m_client_address). |
| `SICAFIN.Application/Clientes/Comandos/AgregarFamiliar.cs` | Agrega un familiar / referencia (equiv. POST m_family_members). |
| `SICAFIN.Application/Clientes/Comandos/AgregarIdentificador.cs` | Agrega un identificador adicional al cliente (equiv. POST m_client_identifier). |
| `SICAFIN.Application/Clientes/Handlers/ActualizarIdentificadorHandler.cs` | Unicidad global (Tipo, Numero): unique_identifier_key de Fineract. |
| `SICAFIN.Application/Clientes/Handlers/AgregarIdentificadorHandler.cs` | Unicidad global (Tipo, Numero): unique_identifier_key de Fineract. |
| `SICAFIN.Application/Clientes/ProductosAbiertosDelSocio.cs` | Lo que impide dar de baja a un socio (<c>closeClient</c> de Fineract): créditos abiertos, por aprobar o por |
| `SICAFIN.Application/Clientes/ProductosAbiertosDelSocio.cs` | Fineract nombra tres estados de ahorro (activa, pendiente de aprobación y aprobada) y los tres cuentan, igual que |
| `SICAFIN.Application/Common/Behaviors/AuditLoggingBehavior.cs` | registrando la traza de ejecución en Serilog y en AuditoriaComando (m_portfolio_command_source). |
| `SICAFIN.Application/Contabilidad/AgenciaDelAsiento.cs` | Agencia de un asiento que registra una persona. Fineract exige la oficina en cada asiento manual; aquí es opcional |
| `SICAFIN.Application/Contabilidad/CandadoDeCierre.cs` | Candado del cierre contable de una agencia (<c>checkForBranchClosures</c> de Fineract): ninguna fecha valor puede |
| `SICAFIN.Application/Contabilidad/Comandos/CrearCuentaContable.cs` | Si la cuenta admite asientos manuales (<c>manualEntriesAllowed</c> de Fineract). Se apaga en las cuentas que mueven |
| `SICAFIN.Application/Contabilidad/Comandos/EliminarCierreContable.cs` | Deshace el último cierre contable de una agencia (equiv. deleteGLClosure de Fineract). Es la única forma de |
| `SICAFIN.Application/Contabilidad/Comandos/EliminarMapeoActividadFinanciera.cs` | Elimina la cuenta de una actividad financiera (Fineract también permite borrarla). Mientras no se |
| `SICAFIN.Application/Contabilidad/Comandos/ReactivarCuentaContable.cs` | <summary>Vuelve a activar una cuenta desactivada (<c>disabled = false</c> de Fineract).</summary> |
| `SICAFIN.Application/Contabilidad/Contabilizador.cs` | Puente de contabilización automática (= acc_gl_journal_entry generado |
| `SICAFIN.Application/Contabilidad/Contabilizador.cs` | desde la operación, como en Fineract). Hay dos caminos que terminan en el |
| `SICAFIN.Application/Contabilidad/Contabilizador.cs` | la del producto, como en Fineract). |
| `SICAFIN.Application/Contabilidad/Contabilizador.cs` | <paramref name="invertir"/> genera el reverso (débito y crédito intercambiados, como en Fineract). |
| `SICAFIN.Application/Contabilidad/Handlers/DesactivarCuentaContableHandler.cs` | Desactiva una cuenta como Fineract: lo único que lo impide es que esté asignada a un mapeo. Una cuenta con |
| `SICAFIN.Application/Contabilidad/Handlers/EliminarCierreContableHandler.cs` | Fineract (deleteGLClosure): solo se puede eliminar el último cierre de la agencia. |
| `SICAFIN.Application/Contabilidad/Handlers/RegistrarAsientoManualHandler.cs` | Asiento manual con las validaciones de <c>createJournalEntry</c> de Fineract, en su orden: fecha no futura, fecha |
| `SICAFIN.Application/Contabilidad/Handlers/RegistrarCierreContableHandler.cs` | Fineract (createGLClosure): un cierre con fecha futura bloquearía operaciones que aún no ocurren. |
| `SICAFIN.Application/Contabilidad/Handlers/ReversarAsientoHandler.cs` | Reversa un asiento manual (<c>revertJournalEntry</c> de Fineract). El reverso conserva la fecha del original y se |
| `SICAFIN.Application/Contabilidad/Handlers/ReversarAsientoHandler.cs` | organización. Fineract resuelve ambas con el mismo método (getLinkedGLAccountForSavingsProduct): por ejemplo, |
| `SICAFIN.Application/Contabilidad/Validadores/MantenerCuentaContableValidators.cs` | Fineract (anyOfNotNull): un cambio sin ningún dato no tiene sentido. |
| `SICAFIN.Application/Productos/Comandos/CargosDeProductoAhorro.cs` | Asocia un cargo de ahorros a un producto (m_savings_product_charge). Las cuentas que se abran desde ahora lo |
| `SICAFIN.Application/Productos/Comandos/CrearProductoAhorro.cs` | <see cref="NombreCorto"/> es obligatorio (como <c>shortName</c> de Fineract) aunque vaya al final de la lista para |
| `SICAFIN.Application/Productos/Validadores/ActualizarProductoAhorroValidator.cs` | Fineract: al actualizar, la descripción que llega no puede ser un texto en blanco. |
| `SICAFIN.Application/Productos/Validadores/CrearProductoAhorroValidator.cs` | Fineract: shortName es obligatorio y de hasta 4 caracteres. |
| `SICAFIN.Domain/Ahorros/CargoCuentaAhorro.cs` | Cobro o perdón de un cargo de la cuenta (equiv. m_savings_account_charge_paid_by): inmutable. El dinero del cobro |
| `SICAFIN.Domain/Ahorros/CargoCuentaAhorro.cs` | Un cargo del catálogo asignado a una cuenta de ahorros (equiv. SavingsAccountCharge de Fineract). Guarda una foto |
| `SICAFIN.Domain/Ahorros/CargoCuentaAhorro.cs` | primer vencimiento desde <paramref name="hoy"/> (Fineract lo calcula desde la apertura, y al asignar un cargo |
| `SICAFIN.Domain/Ahorros/CargoCuentaAhorro.cs` | <summary>¿Tiene algo por cobrar y ya llegó su fecha? (consulta de cargos vencidos de Fineract).</summary> |
| `SICAFIN.Domain/Ahorros/CargoCuentaAhorro.cs` | centavo con <see cref="Redondeo"/>. Cero si el porcentaje redondea a cero: no se cobra (Fineract ignora la |
| `SICAFIN.Domain/Ahorros/CargoCuentaAhorro.cs` | recurrente avanza a su próximo vencimiento con el monto completo otra vez pendiente (Fineract: pay). |
| `SICAFIN.Domain/Ahorros/CargoCuentaAhorro.cs` | Perdona lo pendiente del período (Fineract: waive). La comisión de retiro no se exonera: nace en el momento |
| `SICAFIN.Domain/Ahorros/CargoCuentaAhorro.cs` | Da de baja un cargo recurrente (Fineract: inactivate): solo los recurrentes, y no si ya está vencido (hay que |
| `SICAFIN.Domain/Ahorros/CargoCuentaAhorro.cs` | Primer vencimiento a partir de una fecha (getNextDueDateFrom de Fineract): anual y mensual parten del mes y |
| `SICAFIN.Domain/Ahorros/EstadoCuentaAhorro.cs` | Estado de una cuenta de ahorro (<c>SavingsAccountStatusType</c> de Fineract). Una solicitud nace pendiente, pasa a |
| `SICAFIN.Domain/Ahorros/ICargoCuentaAhorroRepositorio.cs` | Cargos con algo pendiente cuyo vencimiento llegó, de cuentas activas (retrieveChargesWithDue de Fineract): |
| `SICAFIN.Domain/Aportes/CuentaAporte.cs` | Traducción de m_share_account (ShareAccount): cuenta de certificados de |
| `SICAFIN.Domain/Auditoria/AuditoriaComando.cs` | Libro de auditoría (equiv. m_portfolio_command_source de Fineract, simplificado |
| `SICAFIN.Domain/Caja/Caja.cs` | La ventanilla física (= Teller de Fineract, m_tellers): |
| `SICAFIN.Domain/Caja/MovimientoCaja.cs` | Renglón de la cinta del turno (equiv. m_cashier_transactions). |
| `SICAFIN.Domain/Caja/TipoMovimientoCaja.cs` | Tipos de movimiento de efectivo (= CashierTxnType de Fineract: |
| `SICAFIN.Domain/Caja/TurnoCaja.cs` | Turno de un cajero en una ventanilla (= asignación Cashier de Fineract, |
| `SICAFIN.Domain/Caja/TurnoCaja.cs` | m_cashiers, simplificada a turno abierto/cerrado en vez de fechas de |
| `SICAFIN.Domain/Catalogos/Cargo.cs` | Traducción de m_charge (Charge): definición del cargo base (ej. Inscripción $5, Multa inasistencia $2, comisión de |
| `SICAFIN.Domain/Catalogos/Cargo.cs` | retiro 1 %). Un cargo de ahorro sigue las reglas de Fineract: el momento fija cuándo se cobra, el porcentaje solo se |
| `SICAFIN.Domain/Catalogos/Cargo.cs` | Cuenta de ingreso propia del cargo (Fineract: la cuenta del cargo prevalece sobre la del producto). Sin ella |
| `SICAFIN.Domain/Catalogos/Cargo.cs` | ¿Se puede asignar a un producto o a una cuenta de ahorro? Fineract: el cargo debe ser de ahorros y estar |
| `SICAFIN.Domain/Catalogos/Cargo.cs` | Año bisiesto: el 29 de febrero es una fecha de calendario válida (MonthDay de Fineract). |
| `SICAFIN.Domain/Catalogos/EnumsCargo.cs` | Subconjunto de chargeAppliesTo de Fineract para la caja. |
| `SICAFIN.Domain/Catalogos/EnumsCargo.cs` | Subconjunto de chargeTimeType de Fineract para la caja. Los tres primeros son los de siempre de la caja y se |
| `SICAFIN.Domain/Catalogos/EnumsCargo.cs` | Cómo se calcula el monto del cargo (chargeCalculationType de Fineract). En ahorros solo se admiten estos dos. |
| `SICAFIN.Domain/Catalogos/EnumsCargo.cs` | <summary>Cargos que se repiten: anual, mensual y semanal (isRecurringFee de Fineract).</summary> |
| `SICAFIN.Domain/Catalogos/GrupoImpuesto.cs` | Cambia la tarifa del grupo (equiv. a actualizar un TaxComponent en Fineract: el porcentaje anterior queda en el |
| `SICAFIN.Domain/Catalogos/GrupoImpuesto.cs` | las mismas cuentas, salvo que se indiquen otras. Solo mira hacia adelante: no se retroactiva, igual que Fineract |
| `SICAFIN.Domain/Catalogos/GrupoImpuesto.cs` | Un grupo solo sirve para una retención si está activo y tiene al menos un tramo: Fineract no admite un grupo |
| `SICAFIN.Domain/Catalogos/GrupoImpuesto.cs` | Sin base positiva no hay impuesto: en Fineract un monto nulo o cero no genera retención. |
| `SICAFIN.Domain/Catalogos/MapeoProductoCanasta.cs` | Fineract): cada producto califica en su escalera SEPS. El FK es el mapeo. |
| `SICAFIN.Domain/Catalogos/ResumenAnual.cs` | Traducción de acc_gl_journal_entry_annual_summary: la foto al 31 de diciembre |
| `SICAFIN.Domain/Clientes/AbonoCargo.cs` | Comprobante del abono (equiv. m_client_transaction + rastro de |
| `SICAFIN.Domain/Clientes/AbonoCargo.cs` | m_client_charge_paid_by para un solo cargo). Inmutable: cuánto, cómo |
| `SICAFIN.Domain/Clientes/CargoCliente.cs` | Traducción de m_client_charge (ClientCharge): un cargo del catálogo |
| `SICAFIN.Domain/Clientes/CargoCliente.cs` | (equiv. m_client_transaction); el reparto multi-cargo |
| `SICAFIN.Domain/Clientes/CargoCliente.cs` | (m_client_charge_paid_by) es Fase 2: hoy cada pago es a un solo cargo. |
| `SICAFIN.Domain/Clientes/Cliente.cs` | Ecosistema Client Fineract: identificadores, direcciones, familiares/referencias |
| `SICAFIN.Domain/Clientes/Cliente.cs` | Identificador principal (equiv. m_client_identifier activo). |
| `SICAFIN.Domain/Clientes/Cliente.cs` | --- Ecosistema Fineract: identificadores --- |
| `SICAFIN.Domain/Clientes/Cliente.cs` | Agrega un identificador adicional (equiv. POST m_client_identifier). |
| `SICAFIN.Domain/Clientes/Cliente.cs` | --- Ecosistema Fineract: direcciones (m_address + m_client_address) --- |
| `SICAFIN.Domain/Clientes/Cliente.cs` | anteriores activas (patrón is_active de Fineract: una activa por tipo). |
| `SICAFIN.Domain/Clientes/Cliente.cs` | --- Ecosistema Fineract: familiares / referencias (m_family_members) --- |
| `SICAFIN.Domain/Clientes/DireccionCliente.cs` | Traducción de m_address + m_client_address (Address.java + ClientAddress.java). |
| `SICAFIN.Domain/Clientes/EstadoIdentificador.cs` | Equivale a ClientIdentifierStatus de Fineract (m_client_identifier.status). |
| `SICAFIN.Domain/Clientes/FamiliarCliente.cs` | Traducción de m_family_members (ClientFamilyMembers.java). |
| `SICAFIN.Domain/Clientes/FamiliarCliente.cs` | CodeValues de Fineract (relationship, marital, gender, profession) se |
| `SICAFIN.Domain/Clientes/ISecuenciaNumeroCliente.cs` | Fineract, donde el PK consumido no se reutiliza). |
| `SICAFIN.Domain/Clientes/IdentificadorCliente.cs` | Traducción de m_client_identifier (ClientIdentifier.java). |
| `SICAFIN.Domain/Clientes/IdentificadorCliente.cs` | unique_identifier_key de Fineract. |
| `SICAFIN.Domain/Clientes/Parentesco.cs` | Equivale a m_family_members.relationship_cv_id (CodeValue) de Fineract. |
| `SICAFIN.Domain/Clientes/TipoAbonoCargo.cs` | Equivale a los dos ClientTransactionType de m_client_transaction. |
| `SICAFIN.Domain/Clientes/TipoDireccion.cs` | Equivale a m_client_address.address_type_id (CodeValue) de Fineract. |
| `SICAFIN.Domain/Common/Redondeo.cs` | Fineract redondea con el modo de la configuración del tenant (<c>fineract.tenant.config.rounding-mode</c>), cuyo |
| `SICAFIN.Domain/Common/Redondeo.cs` | centavo que Fineract y para que interés, cargos e impuestos no discrepen por redondear cada uno a su manera. |
| `SICAFIN.Domain/Common/Redondeo.cs` | <summary>Redondeo bancario de Fineract (HALF_EVEN).</summary> |
| `SICAFIN.Domain/Contabilidad/ActividadFinanciera.cs` | Actividades financieras de nivel organización (equiv. FinancialActivity de Fineract): cuentas que |
| `SICAFIN.Domain/Contabilidad/AsientoContable.cs` | Agencia del asiento (<c>office_id</c> de Fineract): decide contra qué cierre contable se valida. Los asientos |
| `SICAFIN.Domain/Contabilidad/AsientoContable.cs` | operación (Fineract reversa solo los asientos con <c>manualEntry</c>). |
| `SICAFIN.Domain/Contabilidad/AsientoContable.cs` | (equiv. transaction_id de Fineract): p. ej. interés + su retención.</summary> |
| `SICAFIN.Domain/Contabilidad/AsientoContable.cs` | Crea el asiento de reverso (partidas invertidas) con la fecha del original, como Fineract: el reverso y el |
| `SICAFIN.Domain/Contabilidad/CierreContable.cs` | Candado contable por agencia y fecha valor (equiv. GLClosure de Fineract: |
| `SICAFIN.Domain/Contabilidad/CuentaContable.cs` | ¿Admite asientos manuales? (<c>manualEntriesAllowed</c> de Fineract). Se apaga en las cuentas que mueve una |
| `SICAFIN.Domain/Contabilidad/CuentaContable.cs` | Desactiva la cuenta (<c>disabled</c> de Fineract). Con movimientos también se puede: la historia queda y solo |
| `SICAFIN.Domain/Contabilidad/ICuentaContableRepositorio.cs` | Fineract no permite borrar una cuenta asignada a un producto (PRODUCT_MAPPING). |
| `SICAFIN.Domain/Contabilidad/MapeoActividadFinanciera.cs` | Cuenta contable de una actividad financiera de la organización (equiv. FinancialActivityAccount de Fineract). |
| `SICAFIN.Domain/Contabilidad/MapeoMedioPagoCuenta.cs` | de Fineract, simplificado): el efectivo cuadra contra ventanilla, la |
| `SICAFIN.Domain/Contabilidad/MapeoRolProducto.cs` | Cuenta contable que un producto asigna a un rol (equiv. ProductToGLAccountMapping de Fineract). |
| `SICAFIN.Domain/Contabilidad/RolContableAhorro.cs` | Roles contables de las cuentas de ahorro (equiv. CashAccountsForSavings de Fineract). |
| `SICAFIN.Domain/Contabilidad/RolContableAhorro.cs` | Réplica exacta de SavingsProductToGLAccountMappingHelper de Fineract (un solo tipo por rol). |
| `SICAFIN.Domain/Creditos/CalculadoraCredito.cs` | WorkingDays + Holiday reschedule de Fineract, simplificado): si el |
| `SICAFIN.Domain/Creditos/CargoCredito.cs` | Fineract, simplificado): apertura, desgravamen, mora por cuota y gasto de |
| `SICAFIN.Domain/Creditos/Credito.cs` | Traducción de m_loan (Loan): contrato de préstamo de un socio. |
| `SICAFIN.Domain/Creditos/Credito.cs` | Anula el último pago (equiv. m_loan_transaction_relation): reabre las |
| `SICAFIN.Domain/Creditos/CuotaCredito.cs` | LoanRepaymentScheduleInstallment, m_loan_repayment_schedule). |
| `SICAFIN.Domain/Creditos/DevengoInteresMensual.cs` | (equiv. transacciones ACCRUAL de Fineract). |
| `SICAFIN.Domain/Creditos/EtiquetaMoraCredito.cs` | Fineract, simplificado a grano crédito): peldaño A1–E + días de atraso a |
| `SICAFIN.Domain/Creditos/SolicitudReestructura.cs` | Fineract, simplificado a 4-ojos): el oficial solicita, el gerente aprueba |
| `SICAFIN.Domain/Creditos/TransaccionCredito.cs` | Renglón del estado de cuenta (equiv. m_loan_transaction): cada |
| `SICAFIN.Domain/Creditos/TransaccionCredito.cs` | Desglose del pago (equiv. m_loan_transaction_repayment_schedule_mapping |
| `SICAFIN.Domain/Notificaciones/Notificacion.cs` | Buzón persistente por agencia/usuario (equiv. NotificationData de Fineract, |
| `SICAFIN.Domain/Productos/ProductoAhorro.cs` | Traducción de m_savings_product (SavingsProduct): catálogo de productos de ahorro. Tasa anual nominal en %; los |
| `SICAFIN.Domain/Productos/ProductoAhorro.cs` | <summary>Hasta 4 caracteres, único y en mayúsculas (<c>short_name</c> de Fineract).</summary> |
| `SICAFIN.Domain/Productos/ProductoAhorro.cs` | <summary>Seguimiento de inactividad; Fineract lo lee del producto en cada uso y no lo copia a las cuentas.</summary> |
| `SICAFIN.Domain/Productos/ProductoAhorro.cs` | Cargos que el producto cobra a sus cuentas (equiv. m_savings_product_charge). Cada cuenta toma una foto de ellos |
| `SICAFIN.Domain/Productos/ProductoAhorro.cs` | mismo cargo dos veces ni más de un cargo anual (Fineract lo rechaza al abrir la cuenta; aquí se rechaza antes, |
| `SICAFIN.Domain/Productos/ProductoAhorro.cs` | Fineract: si retiene, el grupo es obligatorio; si no retiene, el producto no guarda grupo. |
| `SICAFIN.Domain/Productos/ProductoAhorro.cs` | Fineract: tasa mayor a cero, sin los términos propios de la libreta y sin seguimiento de inactividad. |
| `SICAFIN.Domain/Productos/ProductoAporte.cs` | Traducción mínima de m_share_product (ShareProduct): certificados de |
| `SICAFIN.Domain/Productos/TerminosAhorro.cs` | (<c>interestCompoundingPeriodType</c> de Fineract; los valores son los suyos). |
| `SICAFIN.Domain/Productos/TerminosAhorro.cs` | (<c>SavingsAccount</c> los toma del <c>SavingsProduct</c>, <c>SavingsAccount.java:398-460</c>): cambiar el producto |
| `SICAFIN.Domain/Productos/TerminosAhorro.cs` | por separado. La inactividad tampoco: Fineract no la copia, la lee del producto (<see cref="InactividadAhorro"/>). |
| `SICAFIN.Domain/Productos/TerminosAhorro.cs` | Los importes son USD con dos decimales. Un importe que Fineract deja nulo por no aplicar se guarda en cero. |
| `SICAFIN.Domain/Productos/TerminosAhorro.cs` | límite de sobregiro de la cuenta no puede superar el del producto). Fineract solo lo compara cuando el producto |
| `SICAFIN.Domain/Productos/TerminosAhorro.cs` | Un depósito (plazo fijo o programado) no es una libreta a la vista: Fineract rechaza en su producto los términos |
| `SICAFIN.Domain/Productos/TerminosAhorro.cs` | Fineract: posting.period.type.is.less.than.compound.period.type. El abono diario no existe en un depósito, y |
| `SICAFIN.Domain/Productos/TerminosAhorro.cs` | Fineract: Overdraft.limit.can.not.be.greater.than.lien.limit. |
| `SICAFIN.Domain/Productos/TerminosAhorro.cs` | Fineract guarda la frecuencia cero como ausencia de bloqueo, y no admite una unidad sin frecuencia. |
| `SICAFIN.Domain/Productos/TerminosAhorro.cs` | <c>daysToDormancy</c>, <c>daysToEscheat</c>). Fineract lo lee del producto en el momento de usarlo y no lo copia |
| `SICAFIN.Domain/Productos/TipoContabilidadAhorro.cs` | Cómo se contabilizan los movimientos del producto (equiv. AccountingRuleType de Fineract). |
| `SICAFIN.Domain/Productos/TipoContabilidadAhorro.cs` | Fineract admite para ahorro solo los valores 1 a 3 (el devengo inicial, ACCRUAL_UPFRONT, es de créditos). |
| `SICAFIN.Infrastructure/Seeds/SeedPeriodoContable.cs` | cada instalación, como en Fineract. Idempotente. |
| `SICAFIN.Tests/Application/AsientoHandlersTests.cs` | Fineract (FUTURE_DATE): un asiento manual no se registra para una fecha que aún no llega. |
| `SICAFIN.Tests/Application/AsientoHandlersTests.cs` | Mismo orden que Fineract: fecha futura, luego cierre. |
| `SICAFIN.Tests/Application/CierreContableHandlersTests.cs` | Cierre contable por agencia frente a GLClosure de Fineract: no admite fecha futura (createGLClosure) y solo el último |
| `SICAFIN.Tests/Application/CierreContableHandlersTests.cs` | [InlineData(0)]  // misma fecha: Fineract lo rechaza como duplicado |
| `SICAFIN.Tests/Application/CierreDeSocioConProductosTests.cs` | Cerrar o retirar a un socio con las salvaguardas de <c>closeClient</c> de Fineract: créditos abiertos, por aprobar o |
| `SICAFIN.Tests/Application/CierreDeSocioConProductosTests.cs` | Fineract (isOverpaid): el socio pagó de más y todavía se le debe devolver. |
| `SICAFIN.Tests/Application/ContabilizadorAgenciaTests.cs` | El asiento de una operación guarda la agencia contra cuyo cierre se validó (<c>office_id</c> de Fineract): es el dato |
| `SICAFIN.Tests/Application/DesactivarCuentaContableHandlerTests.cs` | Desactivar, reactivar y actualizar una cuenta contable con las reglas de Fineract: lo único que impide desactivar es |
| `SICAFIN.Tests/Application/DesactivarCuentaContableHandlerTests.cs` | Fineract no permite deshabilitar una cuenta asignada a un producto (PRODUCT_MAPPING). |
| `SICAFIN.Tests/Application/MantenerMapeosContablesTests.cs` | Corrección y baja de mapeos contables (Fineract permite actualizar la cuenta de un rol y actualizar o borrar la de una |
| `SICAFIN.Tests/Application/MapeoRolesTests.cs` | Fineract solo consulta el canal de pago para SAVINGS_REFERENCE; el resto usa siempre la cuenta del producto. |
| `SICAFIN.Tests/Application/MapeoRolesTests.cs` | Fineract: TRANSFERS_SUSPENSE se guarda con saveSavingsToLiabilityAccountMapping (solo pasivo). |
| `SICAFIN.Tests/Application/RetencionHandlersTests.cs` | tarifa del impuesto. Reglas de Fineract: si retiene el grupo es obligatorio y debe tener al menos un componente; si no |
| `SICAFIN.Tests/Application/RetencionHandlersTests.cs` | Fineract: un grupo necesita al menos un componente (validation.msg.at.least.one.tax.component.required). |
| `SICAFIN.Tests/Application/ReversarAsientoHandlerTests.cs` | Reverso de asientos con las reglas de <c>revertJournalEntry</c> de Fineract: solo asientos manuales, con la fecha del |
| `SICAFIN.Tests/Domain/CargoAhorroTests.cs` | Catálogo de cargos frente a Fineract (ChargeDefinitionCommandFromApiJsonDeserializer y Charge): en ahorros el |
| `SICAFIN.Tests/Domain/CargoAhorroTests.cs` | calendario. Las asociaciones al producto siguen m_savings_product_charge. |
| `SICAFIN.Tests/Domain/CargoAhorroTests.cs` | Fineract: savings.charge.calculation.type.percentage.allowed.only.for.withdrawal.or.NoActivity |
| `SICAFIN.Tests/Domain/CargoCuentaAhorroTests.cs` | Cargo asignado a una cuenta de ahorros (SavingsAccountCharge de Fineract): foto del catálogo, vencimientos de los |
| `SICAFIN.Tests/Domain/CargoCuentaAhorroTests.cs` | Fineract: un cargo de retiro o de inactividad nace con amountOutstanding = 0; se calcula al ocurrir el evento. |
| `SICAFIN.Tests/Domain/CargoCuentaAhorroTests.cs` | Fineract waive: amountWaived += outstanding, y para los recurrentes se reinicia y avanza el vencimiento. |
| `SICAFIN.Tests/Domain/CargoCuentaAhorroTests.cs` | Fineract: transaction.invalid.waiver.of.withdrawal.fee.not.supported. |
| `SICAFIN.Tests/Domain/CargoCuentaAhorroTests.cs` | Fineract: inactivation.of.charge.not.allowed.when.charge.is.due |
| `SICAFIN.Tests/Domain/CargosClienteTests.cs` | Cargos al cliente (m_client_charge): aplicar, pagar, exonerar, anular. |
| `SICAFIN.Tests/Domain/ClienteEcosistemaTests.cs` | Ecosistema Client Fineract: identificadores, direcciones y familiares. |
| `SICAFIN.Tests/Domain/ContabilidadTests.cs` | Fineract: el reverso lleva la fecha del asiento (no la de hoy) para que el cierre que protege esa fecha |
| `SICAFIN.Tests/Domain/ContabilidadTests.cs` | Fineract solo reversa los asientos con manualEntry: el de una operación se corrige deshaciéndola. |
| `SICAFIN.Tests/Domain/RedondeoTests.cs` | El redondeo del sistema es el de Fineract: HALF_EVEN, el empate va al centavo par. Estas pruebas fijan el modo en |
| `SICAFIN.Tests/Domain/RetencionImpuestoTests.cs` | Retención de impuesto sobre el interés frente a Fineract: el producto tiene withHoldTax + taxGroup, la cuenta copia |
| `SICAFIN.Tests/Domain/RetencionImpuestoTests.cs` | Fineract: al no retener se borra el grupo del producto. |
| `SICAFIN.Tests/Domain/RetencionImpuestoTests.cs` | El dominio sigue a Fineract (withHoldTax = false); la política de retener por omisión es de la aplicación. |
| `SICAFIN.Tests/Domain/RetencionImpuestoTests.cs` | Fineract: ..._DISABLE_AT_ACCOUNT_LEVEL apaga solo esa cuenta; el grupo del producto sigue ahí. |
| `SICAFIN.Tests/Domain/RetencionImpuestoTests.cs` | Fineract: "not.supported.for.this.account" cuando se activa withHoldTax sin taxGroup. |
| `SICAFIN.Tests/Domain/RetencionImpuestoTests.cs` | [InlineData(12.50, 1, 0.12)]   // 0.125: el empate va al centavo par (HALF_EVEN de Fineract) |
| `SICAFIN.Tests/Domain/RetencionImpuestoTests.cs` | Fineract: monto nulo o cero no genera retención (SavingsAccountWithHoldTaxNullAmountTest). |
| `SICAFIN.Tests/Domain/RetencionImpuestoTests.cs` | Fineract: "validation.msg.at.least.one.tax.component.required". |
| `SICAFIN.Tests/Domain/RolesContablesTests.cs (antes RolesContablesFineractTests.cs)` | Oráculo de Fineract para los roles y actividades contables de la fase 1. Cada valor sale del código fuente: |
| `SICAFIN.Tests/Domain/RolesContablesTests.cs (antes RolesContablesFineractTests.cs)` | Fineract exige UN solo tipo de cuenta por rol; si la lista de aquí cambia, se revisa contra esos archivos. |
| `SICAFIN.Tests/Domain/RolesContablesTests.cs (antes RolesContablesFineractTests.cs)` | public sealed class RolesContablesFineractTests |
| `SICAFIN.Tests/Domain/RolesContablesTests.cs (antes RolesContablesFineractTests.cs)` | Actividades que SICAFIN agrega y Fineract no tiene. La declaración de excedentes es allí un asiento manual; aquí el |
| `SICAFIN.Tests/Domain/RolesContablesTests.cs (antes RolesContablesFineractTests.cs)` | public void Rol_TieneElIdYUnSoloTipoDeCuentaDeFineract(RolContableAhorro rol, int idFineract, TipoCuenta tipo) |
| `SICAFIN.Tests/Domain/RolesContablesTests.cs (antes RolesContablesFineractTests.cs)` | Assert.Equal(idFineract, (int)rol); |
| `SICAFIN.Tests/Domain/RolesContablesTests.cs (antes RolesContablesFineractTests.cs)` | public void Actividad_TieneElIdYUnSoloTipoDeCuentaDeFineract(ActividadFinanciera actividad, int idFineract, TipoCuenta tipo) |
| `SICAFIN.Tests/Domain/RolesContablesTests.cs (antes RolesContablesFineractTests.cs)` | Assert.Equal(idFineract, (int)actividad); |
| `SICAFIN.Tests/Domain/RolesContablesTests.cs (antes RolesContablesFineractTests.cs)` | public void ActividadPropia_TieneSuIdYUnSoloTipoDeCuenta_SinChocarConLasDeFineract( |
| `SICAFIN.Tests/Domain/RolesContablesTests.cs (antes RolesContablesFineractTests.cs)` | Fineract distingue una actividad de un rol solo por su id (FinancialActivity.fromInt(id) != null). |
| `SICAFIN.Tests/Domain/RolesContablesTests.cs (antes RolesContablesFineractTests.cs)` | public void TipoDeContabilidad_AhorroSoloTieneLosValores1A3DeFineract() |
| `SICAFIN.Tests/Domain/RolesContablesTests.cs (antes RolesContablesFineractTests.cs)` | Es lo que hace comparable el tipo de cuenta de SEPS con ASSET/LIABILITY/EQUITY/EXPENSE/INCOME de Fineract. |
| `SICAFIN.Tests/Domain/TerminosAhorroTests.cs` | Términos de ahorro con las reglas de <c>SavingsProductDataValidator</c> y <c>SavingsProduct.update</c> de Fineract: |
| `SICAFIN.Tests/Domain/TerminosAhorroTests.cs` | Fineract: el producto de ahorro no restringe la combinación; la cuenta solo exige un abono reconocido. |
| `SICAFIN.Tests/Domain/TerminosAhorroTests.cs` | Fineract valida el límite de sobregiro sin mirar si el sobregiro está permitido. |
| `SICAFIN.Tests/Domain/TerminosAhorroTests.cs` | public void Bloqueo_FrecuenciaCero_QuitaElBloqueoComoEnFineract() |
| `SICAFIN.Tests/Domain/TerminosAhorroTests.cs` | Fineract: Overdraft.limit.can.not.be.greater.than.lien.limit |
| `SICAFIN.Tests/Domain/TerminosAhorroTests.cs` | private static readonly Dictionary<PeriodoAbono, PeriodoCapitalizacion[]> CombinacionesDeFineract = new() |
| `SICAFIN.Tests/Domain/TerminosAhorroTests.cs` | var admitida = CombinacionesDeFineract.TryGetValue(abono, out var validas) |
| `SICAFIN.Tests/Persistencia/ProductoAhorroTerminosPersistenciaTests.cs` | en las suyas: cambiar el producto después no toca la cuenta, que es la regla de <c>SavingsAccount</c> de Fineract. |
