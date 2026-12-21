using SICAFIN.Escritorio.Pantallas;

namespace SICAFIN.Escritorio.Navegacion;

internal static partial class GuiasEscritorio
{
    private static Dictionary<Type, GuiaEscritorio> CrearAdministracion() => new()
    {
        [typeof(PantallaUsuariosViewModel)] = new("Consultar cuentas, gestionar roles y acceso", "administración usuario seguridad cuenta rol desbloquear baja",
        [
            new("Filtre las cuentas",
                "Use el filtro de Cuentas de usuario para acotar la consulta. Compare el código, los nombres y el estado antes de seleccionar una fila."),
            new("Revise sus roles",
                "En Gestionar roles, compruebe la cuenta seleccionada y los roles registrados. Si confirma un cambio, vuelva a consultar la cuenta para verificarlo."),
            new("Compruebe la acción de acceso",
                "En Acceso de la cuenta, confirme que el usuario seleccionado sea el correcto; revise la fecha efectiva solo para la baja. Lea el resumen antes de pulsar Confirmar acción.")
        ]),

        [typeof(PantallaCrearRolViewModel)] = new("Consultar permisos y crear un rol", "administración seguridad rol perfil permiso incompatibilidad tope",
        [
            new("Consulte los perfiles registrados",
                "Filtre por nombre y seleccione un perfil existente para revisar sus accesos e incompatibilidades antes de crear uno parecido."),
            new("Prepare los permisos del rol",
                "Abra Crear nuevo rol y complete el nombre. Revise la lista Permisos y topes en centavos y contraste las incompatibilidades con el perfil que necesita."),
            new("Confirme la creación",
                "Antes de pulsar Crear rol, revise el conjunto de permisos y sus topes. Compruebe que el perfil figura en la consulta de perfiles registrados.")
        ]),

        [typeof(PantallaSuplenciaViewModel)] = new("Registrar o cerrar una suplencia de cumplimiento", "administración seguridad suplencia cumplimiento vigencia resolución período",
        [
            new("Consulte suplencias",
                "Use Solo vigentes para acotar la lista. Seleccione la fila que le interesa y compruebe el período, el motivo y el estado."),
            new("Prepare el registro propio",
                "En Registrar suplencia propia, revise el inicio, el fin, el motivo y la resolución si corresponde antes de pulsar Registrar suplencia."),
            new("Verifique el cierre",
                "Para cerrar o revocar una suplencia, seleccione la fila correcta, abra Cerrar suplencia y revise la acción antes de confirmarla.")
        ]),

        [typeof(PantallaInstitucionViewModel)] = new("Revisar y actualizar institución y oficina", "administración organización institución oficina parroquia RUC vínculo común",
        [
            new("Recupere la configuración",
                "Pulse Consultar al servidor y compare la denominación y el RUC en Configuración registrada. Use Configuración inicial solo si corresponde a una institución nueva."),
            new("Verifique los datos de oficina",
                "En Oficina única, seleccione la parroquia del catálogo y compruebe la dirección y el código de oficina antes de pulsar Guardar cambios de oficina."),
            new("Revise la vigencia del vínculo",
                "En Vínculo común, compare el historial con el documento de respaldo. Revise la fecha de inicio del nuevo vínculo y la de cierre del anterior antes de confirmar el cambio.")
        ]),

        [typeof(PantallaCajasViewModel)] = new("Configurar una caja", "cajas fondos oficina límite efectivo",
        [
            new("Verifique la oficina institucional",
                "En Cajas y fondos, confirme la oficina institucional antes de crear un registro. Si no aparece, revise primero la configuración de la institución y sus oficinas."),
            new("Abra Nueva caja",
                "En la cabecera de Cajas y fondos, elija Nueva caja. Este formulario registra una caja o un fondo; no abre un turno de ventanilla."),
            new("Complete el tipo y el límite",
                "Seleccione el tipo de caja e ingrese el límite de efectivo en USD. Revise los datos antes de usar el botón de guardar; el asistente no guarda por usted."),
            new("Compruebe el resultado",
                "Revise el mensaje de confirmación y use Consultar cajas para comprobar que el registro aparezca en el listado.")
        ]),

        [typeof(PantallaDivisionTerritorialViewModel)] = new("Consultar y mantener la división territorial", "organización catálogo provincia cantón parroquia relación",
        [
            new("Acote la consulta territorial",
                "En Consultar división territorial, utilice el código de provincia o cantón si lo conoce. Si necesita ver todo el catálogo, deje los filtros vacíos."),
            new("Revise el catálogo correcto",
                "Pulse Listar catálogos y compruebe las secciones Provincias, Cantones, Parroquias o Tipos de relación según los datos que busca."),
            new("Verifique antes de guardar cambios",
                "Si necesita modificar el catálogo, pulse Registrar o actualizar y revise el tipo de elemento y su relación territorial en el formulario antes de confirmar.")
        ]),

        [typeof(PantallaTiposTransaccionViewModel)] = new("Consultar y configurar tipos de transacción", "sistema catálogo transacción efectivo módulo naturaleza doble firma",
        [
            new("Filtre el catálogo",
                "Ingrese el código de transacción si lo conoce y decida si necesita Mostrar solo tipos permitidos. Pulse Consultar catálogo."),
            new("Revise las características del tipo",
                "Compare el módulo, la naturaleza y las columnas de efectivo y doble firma de la fila que necesita revisar."),
            new("Compruebe la configuración propuesta",
                "Si necesita cambiar ese tipo, abra Configurar tipo de transacción en la fila correcta y revise todos los campos antes de confirmar.")
        ]),

        [typeof(PantallaCatalogosExternosViewModel)] = new("Consultar catálogos externos y registrar una referencia", "sistema catálogo ente referencia homologación versión vigencia",
        [
            new("Busque los catálogos del ente",
                "En Filtrar por ente, ingrese el código si lo conoce, o déjelo vacío para consultar todos. Pulse Consultar catálogos."),
            new("Revise versión y vigencia",
                "Compare el ente, el número de catálogo, la versión y la fecha de vigencia en Catálogos registrados antes de elegir la referencia que necesita."),
            new("Compruebe una nueva referencia",
                "Si va a registrar una tabla, pulse Registrar tabla de referencia, compruebe los datos contra la fuente y revise el resultado después de guardar.")
        ]),

        [typeof(PantallaCargarCatalogoViewModel)] = new("Cargar valores y homologaciones de un catálogo", "sistema catálogo externo ente versión valores homologaciones verificación",
        [
            new("Identifique la fuente",
                "En Datos del catálogo, compare el ente, el número, la versión y la vigencia con la fuente. Revise si la versión existe: la carga puede agregar filas."),
            new("Prepare los valores y las homologaciones",
                "Pegue las filas sin encabezado y separe los campos con tabulaciones. Revise el orden de columnas que indica cada campo y las fechas."),
            new("Elija una traducción para verificar",
                "En Verificación previa, indique la lista, el valor interno y la fecha del hecho. Marque la casilla de revisión solamente si comprobó los datos, antes de pulsar Cargar y verificar.")
        ]),

        [typeof(PantallaConsultarTraduccionViewModel)] = new("Consultar una homologación de códigos", "sistema traducción homologación código interno externo ente fecha",
        [
            new("Indique el código interno",
                "En Datos de la consulta, complete la lista interna, el código interno y la fecha del hecho para la que necesita la traducción."),
            new("Acote por ente o catálogo",
                "Si conoce la fuente, agregue el código del ente o el número de catálogo en Filtros opcionales. Pulse Consultar código externo."),
            new("Compare el resultado",
                "En Resultado de la consulta, compruebe el código externo, la descripción y el número de catálogo antes de utilizar la traducción.")
        ]),

        [typeof(PantallaListasControlViewModel)] = new("Consultar y registrar versiones de listas de control", "sistema cumplimiento lista control fuente versión",
        [
            new("Revise las listas registradas",
                "Consulte la tabla Listas de control registradas y compare la fuente y la fecha de versión con su respaldo."),
            new("Complete los datos de la versión",
                "En Datos de la versión, ingrese la fuente y la fecha que constan en el documento. Este formulario registra la versión; no descarga la lista ni ejecuta controles."),
            new("Confirme y consulte de nuevo",
                "Si los datos coinciden, pulse Registrar versión y compruebe el mensaje y la fila que corresponde a la nueva versión.")
        ]),

        [typeof(PantallaFactoresRiesgoViewModel)] = new("Registrar un factor de riesgo", "sistema riesgo factor dimensión peso millonésimas metodología",
        [
            new("Consulte la metodología registrada",
                "Revise Factores de riesgo registrados para identificar la dimensión y versión que va a usar como referencia."),
            new("Complete los datos del factor",
                "Seleccione la dimensión e ingrese la versión de metodología y la descripción. Compruebe que el peso se expresa en millonésimas en el campo."),
            new("Revise y confirme",
                "Compare dimensión, peso y versión con la metodología aprobada antes de pulsar Registrar factor. Compruebe el resultado.")
        ]),

        [typeof(PantallaSenalesAlertaViewModel)] = new("Consultar y definir señales de alerta", "sistema cumplimiento señal alerta código tipología definición",
        [
            new("Consulte las señales registradas",
                "Compare el código, la descripción y la tipología en la consulta para verificar si la señal que necesita ya existe."),
            new("Prepare la definición",
                "En Datos de la señal, complete el código y la descripción y seleccione la tipología. Revise que describa la señal que desea registrar."),
            new("Verifique la definición guardada",
                "Pulse Registrar señal después de comprobar los datos. Esta acción guarda una definición: no genera alertas ni revisa personas.")
        ]),

        [typeof(PantallaParametrosInstitucionalesViewModel)] = new("Consultar y versionar parámetros institucionales", "sistema parámetro institucional vigencia código unidad",
        [
            new("Filtre por código si lo necesita",
                "Al abrir la pantalla se muestran las versiones registradas. Use la barra de búsqueda para acotar por código de parámetro."),
            new("Revise valor y vigencia",
                "Compare valor, unidad y rango de fechas desde y hasta antes de registrar un cambio."),
            new("Registre una nueva versión",
                "Pulse Nuevo parámetro, complete los campos obligatorios y confirme el guardado en el formulario.")
        ]),

        [typeof(PantallaParametrosNormativosViewModel)] = new("Consultar y versionar parámetros normativos", "sistema parámetro normativo vigencia artículo",
        [
            new("Ajuste la fecha de consulta",
                "Al ingresar se listan los parámetros vigentes. Cambie el código o la fecha de consulta y pulse Consultar parámetros."),
            new("Verifique el respaldo normativo",
                "Antes de versionar un parámetro, compruebe que la unidad, el valor y el artículo de respaldo coincidan con la norma."),
            new("Guarde la nueva vigencia",
                "Pulse Versionar parámetro para abrir el formulario, revise los datos y confirme la operación.")
        ]),

        [typeof(PantallaTasasAlivioRequisitosViewModel)] = new("Configurar tasas máximas, alivio y requisitos", "sistema tasa máxima alivio requisito cargo segmento norma",
        [
            new("Seleccione el bloque a configurar",
                "Elija entre tasa efectiva máxima por segmento, medida de alivio financiero o requisito de cargo."),
            new("Busque la norma de respaldo",
                "Use el selector buscable para encontrar rápidamente la norma aplicable escribiendo parte de su número o título."),
            new("Compruebe fechas y confirme",
                "Verifique las vigencias y los datos requeridos antes de pulsar el botón de registro de cada tarjeta.")
        ]),

        [typeof(PantallaCalendarioFeriadosViewModel)] = new("Administrar el calendario de feriados", "sistema feriado calendario hábil vigencia",
        [
            new("Consulte los feriados vigentes",
                "Al abrir se carga el calendario activo. Filtre por año, fecha de referencia o solo vigentes si requiere acotar."),
            new("Agregue un nuevo feriado",
                "Pulse Agregar feriado para abrir el formulario de alta, complete fecha, nombre, ámbito y vigencia."),
            new("Edite o dé de baja desde la tabla",
                "Use los iconos de la columna Acciones en cada fila para editar un feriado o programar su baja con la fila precargada.")
        ]),

        [typeof(PantallaParametrosYFeriadosViewModel)] = new("Consultar parámetros y registrar cambios de calendario", "sistema parámetro vigencia tasa alivio segmento feriado calendario",
        [
            new("Consulte los parámetros vigentes",
                "En Parámetros normativos, revise la fecha de consulta y use Solo vigentes si necesita acotar. Si va a versionar un parámetro, seleccione el artículo de respaldo y verifique vigencia, valor y unidad."),
            new("Revise tasas, alivio o requisitos",
                "En Tasas, alivio y requisitos, confirme el segmento, la norma o el grupo seleccionado según el formulario. Si usa Precargar desde sesión, compruebe los datos vinculados."),
            new("Verifique el feriado antes de cambiarlo",
                "En Calendario de feriados, consulte por año o fecha de referencia. Si va a corregir o dar de baja un feriado, seleccione el registro y verifique las fechas antes de confirmar.")
        ]),

        [typeof(PantallaPoliticasRiesgoViewModel)] = new("Consultar y revisar políticas de riesgo y cumplimiento", "sistema riesgo provisión bandas reglas matriz segmento",
        [
            new("Defina los filtros de la consulta",
                "Seleccione Tipo de activo y, si corresponde, segmento, matriz o grupo de caja. Revise la fecha de referencia y la opción Solo vigentes."),
            new("Compare las reglas que encontró",
                "Pulse Consultar políticas y revise las secciones Bandas de calificación, Políticas de provisión y Reglas de cumplimiento."),
            new("Revise la política antes de guardarla",
                "Si va a registrar cambios, abra Fijar política y compruebe el alcance y la vigencia. Si usa Precargar desde sesión, confirme que coinciden las referencias antes de guardar.")
        ]),

        [typeof(PantallaNormasYAlertasViewModel)] = new("Consultar normas y dar seguimiento a alertas", "sistema cumplimiento norma artículo obligación alerta derogación",
        [
            new("Consulte normas y obligaciones",
                "En Normas y artículos, filtre por ente o norma y revise la fecha de referencia. Pulse Consultar normas y compruebe los artículos y las obligaciones de reporte."),
            new("Compruebe el artículo y el respaldo",
                "Para un cambio, abra Registrar norma o seleccione el artículo en Derogar artículo normativo, según corresponda. Compare el registro y la fecha con el respaldo antes de confirmar."),
            new("Verifique la gestión de una alerta",
                "En Alertas de cumplimiento, filtre por estado o responsable, y seleccione la alerta. Revise evidencia y acción correctiva; documente la justificación antes de confirmar un cierre.")
        ]),

        [typeof(PantallaSelladoYMigracionBaseViewModel)] = new("Sellar la bitácora y migrar el esquema", "sistema administración bitácora sellado hash migración esquema respaldo",
        [
            new("Revise los sellos existentes",
                "Al abrir la pantalla se cargan los sellos de bitácora disponibles. Filtre por fecha o pulse el icono de detalle para consultar el hash raíz."),
            new("Emita un nuevo sello desde el botón principal",
                "Pulse Emitir sello para abrir el formulario flotante, indique fecha o rango de eventos opcional y elija la política de retención."),
            new("Verifique el respaldo antes de migrar",
                "En la tarjeta de migración, ingrese la versión objetivo únicamente después de contar con un respaldo cifrado verificado.")
        ]),

        [typeof(PantallaProcesosFinancierosViewModel)] = new("Ejecutar procesos financieros por lote", "sistema administración devengo capitalización intereses mora débitos",
        [
            new("Elija el proceso y la fecha de corte",
                "Complete la fecha requerida en la tarjeta de devengo diario, capitalización mensual o generación de mora y débitos."),
            new("Confirme el efecto antes de ejecutar",
                "Revise el resumen en el diálogo de confirmación antes de autorizar cambios sobre saldos o cuotas vencidas."),
            new("Verifique el resultado en la sesión",
                "Compruebe las cifras registradas en la tabla de ejecuciones de esta sesión antes de lanzar otro proceso.")
        ]),

        [typeof(PantallaCuentasGrupoYCumplimientoViewModel)] = new("Evaluar cuentas, grupo normativo y reglas", "sistema administración cuentas inactivas reclasificación grupo cumplimiento alertas",
        [
            new("Defina la fecha de corte del proceso",
                "Use la tarjeta de cuentas inactivas, reclasificación de grupo o evaluación de reglas según la operación requerida."),
            new("Seleccione el responsable cuando evalúe reglas",
                "Elija el momento y, si corresponde, busque al responsable de la alerta y registre los valores medidos antes de ejecutar."),
            new("Revise evaluaciones y ejecuciones recientes",
                "Consulte el detalle en la tabla de evaluaciones y el resumen en las ejecuciones registradas en esta sesión.")
        ]),

        [typeof(PantallaNormativaViewModel)] = new("Consultar y gestionar productos de ahorro", "administración producto ahorro tasa saldo mínimo vigencia",
        [
            new("Consulte los productos",
                "Use Solo activos si necesita acotar la consulta y pulse Consultar productos. Revise el estado, la apertura, el saldo mínimo y la vigencia de la tasa."),
            new("Compare los datos antes de crear",
                "Para configurar otro producto, pulse Nuevo producto de ahorro y revise los importes y condiciones que permite el formulario antes de guardar."),
            new("Seleccione la acción en la fila correcta",
                "Compruebe el producto y su estado antes de usar Activar, Suspender, Fijar tasa o Retirar. Revise el resumen de la acción antes de confirmar.")
        ]),

        [typeof(PantallaProductosCreditoViewModel)] = new("Consultar productos de crédito y su ciclo de vida", "administración producto crédito catálogo evaluación riesgo activación suspensión retiro",
        [
            new("Consulte el producto",
                "Pulse Consultar productos y use Solo activos si corresponde. Verifique el producto y su estado antes de abrir Definir producto para un registro nuevo."),
            new("Revise la evaluación de riesgo",
                "En Riesgo y ciclo de vida, compruebe la fecha, el nivel de riesgo y los controles propuestos contra el respaldo disponible."),
            new("Verifique la decisión y la resolución",
                "Seleccione el Producto de crédito y la Resolución aprobatoria. Revise la vigencia antes de confirmar la activación, suspensión o el retiro que corresponda.")
        ]),

        [typeof(PantallaCanalesPagoViewModel)] = new("Configurar canales y revisar descuentos por nómina", "administración producto crédito canal pago imputación descuento nómina cédula RUC",
        [
            new("Consulte los canales",
                "En Consultar canales de pago, revise los registros de Canales configurados antes de preparar un cambio."),
            new("Seleccione el producto y la resolución",
                "En Configurar canal y orden de imputación, use los selectores del producto y de la resolución y revise el orden antes de pulsar Guardar configuración."),
            new("Compruebe una validación de descuento",
                "En Validar descuento por rol de pagos, busque al socio por cédula o RUC. Verifique el respaldo de autorización, la remuneración y el importe antes de pulsar Validar descuento.")
        ]),

        [typeof(PantallaManualCreditoViewModel)] = new("Consultar y versionar el manual de crédito", "administración crédito manual versión requisitos niveles aprobación vigencia",
        [
            new("Busque el manual aplicable",
                "En Consultar manual de crédito, ingrese una fecha de referencia para recuperar la versión que corresponde. Compruebe que la fecha coincide con la consulta."),
            new("Revise la versión encontrada",
                "Compare los niveles de aprobación, los requisitos documentales y el historial. Si usa Precargar desde sesión, verifique cuál versión se cargó."),
            new("Verifique antes de versionar",
                "Si necesita incorporar una versión, pulse Versionar manual y compare su vigencia y los cambios con el documento de respaldo antes de confirmar.")
        ])
    };
}
