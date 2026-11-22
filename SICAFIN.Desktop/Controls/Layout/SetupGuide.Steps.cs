using SICAFIN.Desktop.Navigation.Routes;

namespace SICAFIN.Desktop.Controls.Layout;

public sealed partial class SetupGuide
{
    private sealed record GuideStep(string Target, string Description, string? Route = null, string? Anchor = null,
        bool RequiereFichaSocio = false);
    private static readonly GuideStep[] mainSteps =
    [
        new("Inicio", "Revise su turno y los indicadores de su rol. Los gráficos históricos pueden seguir cargando mientras consulta los datos actuales.", Rutas.Inicio),
        new("Centro de notificaciones", "Consulte los avisos pendientes y su historial. Marcar un aviso como leído lo conserva en el historial.", Rutas.CentroNotificaciones),
        new("Institución", "Aquí encontrará socios, créditos, ahorros, aportes y caja. Abra cada grupo para consultar o registrar operaciones."),
        new("Contabilidad", "Consulte movimientos y balances, registre asientos y gestione las cuentas y el período contable."),
        new("Reportes", "Acceda a los reportes disponibles, incluidos balances y créditos atrasados."),
        new("Administración", "Gestione usuarios y permisos, sucursales, personal, productos y configuración del sistema."),
        new("Búsqueda global", "Busque rápidamente socios y créditos desde cualquier pantalla."),
        new("Mi cuenta", "Cambie su contraseña, ajuste la apariencia y consulte o personalice los atajos del teclado.")
    ];
    private GuideStep[] steps = [];
    private static readonly GuideStep[] sociosSteps =
    [
        new("Menú Socios", "Desde este menú puede consultar el padrón o iniciar un registro, según sus permisos.", Rutas.MenuSocios),
        new("Buscar socios", "Busque al socio y utilice el filtro de estado para acotar el padrón. Limpie los filtros para consultar nuevamente los resultados.", Rutas.Socios, "GuideFilter"),
        new("Seleccionar un socio", "Seleccione una fila del padrón. Para abrir su ficha, pulse Enter o haga doble clic en la fila.", Rutas.Socios, "SociosTable"),
        new("Abrir la ficha", "Abra la ficha con Enter o doble clic en el socio seleccionado. Allí podrá consultar sus datos, productos e historial; las acciones disponibles dependen de sus permisos.", Rutas.Socios, "GuideSociosFicha")
    ];
    private static readonly GuideStep[] organizationSteps =
    [
        new("Sucursales", "Revise las oficinas de su institución, su ubicación, jerarquía y estado.", Rutas.Sucursales, "GuidePageHeader"),
        new("Nueva sucursal", "Este botón abre el formulario de registro. Complete los datos de la oficina y guarde cuando esté listo.", Rutas.Sucursales),
        new("Cambiar jerarquía", "Permite organizar la relación entre la oficina principal y sus sucursales.", Rutas.Sucursales),
        new("Buscar sucursales", "Busque por código, nombre o ciudad. Limpie el filtro para consultar nuevamente todas las oficinas.", Rutas.Sucursales, "GuideFilter"),
        new("Personal", "Consulte los integrantes de la institución y su sucursal asignada.", Rutas.Personal, "GuidePageHeader"),
        new("Nuevo integrante", "Abra este formulario para registrar un integrante del personal con los datos y opciones disponibles.", Rutas.Personal),
        new("Buscar personal", "Filtre por nombres, cédula, celular o sucursal. Active Mostrar inactivos si necesita consultar personal desactivado.", Rutas.Personal, "GuideFilter"),
        new("Gestionar personal", "En cada fila encontrará las acciones para editar o desactivar un integrante, según sus permisos. Salga de la guía para utilizarlas.", Rutas.Personal, "GuideTable")
    ];
    private static readonly GuideStep[] systemSteps =
    [
        new("Usuarios del sistema", "Consulte las cuentas que pueden iniciar sesión, su estado y los roles asignados.", Rutas.UsuariosSistema, "GuidePageHeader"),
        new("Nuevo usuario", "Abra el formulario para registrar código, nombres, clave inicial y rol. La guía no crea cuentas ni modifica credenciales.", Rutas.UsuariosSistema),
        new("Buscar usuarios", "Busque una cuenta antes de realizar cambios en su acceso.", Rutas.UsuariosSistema, "GuideFilter"),
        new("Administrar acceso", "Seleccione un usuario para bloquearlo, desbloquearlo o desactivarlo. Estas acciones se realizan al salir de la guía.", Rutas.UsuariosSistema, "GuideAccessActions"),
        new("Roles y permisos", "Los roles reúnen los permisos de cada perfil de trabajo. Revise los accesos antes de asignar un rol a un usuario.", Rutas.RolesPermisos, "GuidePageHeader"),
        new("Nuevo rol", "Este botón inicia la creación de un perfil. Asigne su nombre y seleccione los permisos necesarios antes de guardar.", Rutas.RolesPermisos),
        new("Buscar roles", "Busque por nombre o descripción y seleccione un perfil para consultar sus permisos.", Rutas.RolesPermisos, "GuideRoleSearch"),
        new("Buscar permisos", "Busque un permiso o módulo. En la consulta verá los accesos del perfil; al crear un rol podrá seleccionar los permisos.", Rutas.RolesPermisos, "GuidePermissionSearch"),
        new("Formas de pago", "Consulte los medios disponibles para registrar pagos. Cada apartado de Sistema tiene su propio listado.", Rutas.CatalogosMediosPago, "GuidePageHeader"),
        new("Buscar en catálogos", "Filtre los catálogos por nombre y limpie la búsqueda para ver nuevamente todos los registros.", Rutas.CatalogosMediosPago, "GuideFilter"),
        new("Nuevo medio", "Abra el formulario para registrar una forma de pago. Salga de la guía para utilizar esta acción.", Rutas.CatalogosMediosPago),
        new("Calendario y feriados", "Consulte los feriados y sus fechas. Puede registrar, desactivar o reactivar un feriado con las acciones disponibles.", Rutas.CatalogosCalendario, "GuideSections"),
        new("Riesgo y atrasos", "Revise los tramos de atraso y sus porcentajes de provisión en este apartado.", Rutas.CatalogosRiesgo, "GuideSections"),
        new("Procesos registrados", "Consulte los procesos registrados. La programación no los ejecuta automáticamente; revise las condiciones antes de ejecutar un cierre.", Rutas.CatalogosProcesos, "GuideSections")
    ];
    private static readonly GuideStep[] accountingSteps =
    [
        new("Cuentas contables", "Consulte el plan de cuentas y las secciones de equivalencias contables y medios de pago.", Rutas.PlanCuentas, "GuidePageHeader"),
        new("Buscar cuentas", "Filtre las cuentas por código o nombre antes de revisar su configuración.", Rutas.PlanCuentas, "GuideFilter"),
        new("Plan de cuentas", "Revise el código, nombre y estado de las cuentas registradas. Las acciones disponibles dependen de sus permisos.", Rutas.PlanCuentas, "GuideTable"),
        new("Movimientos contables", "Consulte el diario contable y compare los importes del período seleccionado.", Rutas.LibroDiario, "GuidePageHeader"),
        new("Período de consulta", "Seleccione las fechas Desde y Hasta y pulse Consultar al salir de la guía.", Rutas.LibroDiario, "GuidePeriod"),
        new("Exportar PDF", "El PDF incluye el período consultado completo. La búsqueda solo reduce las filas visibles en pantalla.", Rutas.LibroDiario),
        new("Balance de comprobación", "Revise los saldos deudores y acreedores del año y mes consultados.", Rutas.Balance, "GuidePageHeader"),
        new("Consultar balance", "Elija el año y mes y pulse Consultar. Si cambia el período, actualice la consulta antes de exportar.", Rutas.Balance, "GuidePeriod"),
        new("Exportar Excel", "Exporte el balance cuando la consulta esté disponible. La guía no genera archivos automáticamente.", Rutas.Balance),
        new("Registro manual", "Complete los datos del asiento y sus partidas. Revise los importes antes de guardar.", Rutas.AsientoManual, "GuidePageHeader"),
        new("Totales del asiento", "Compare Debe y Haber mientras prepara las partidas. El sistema valida el registro al guardar.", Rutas.AsientoManual, "GuideTotals"),
        new("Guardar registro", "Este botón registra el asiento una vez completados y validados los datos. Salga de la guía para realizar la operación.", Rutas.AsientoManual),
        new("Período contable", "Consulte las acciones del período mensual y el registro de cierre por sucursal.", Rutas.PeriodoContable, "GuidePageHeader"),
        new("Cerrar período", "El cierre impide registrar movimientos en el mes indicado. Revise el año y mes antes de realizar esta acción.", Rutas.PeriodoContable),
        new("Reabrir", "Permite reabrir el período indicado si un cierre fue erróneo, con los permisos correspondientes.", Rutas.PeriodoContable)
    ];
    private static readonly GuideStep[] productSteps =
    [
        new("Productos financieros", "Las condiciones de los productos se utilizan al solicitar créditos o abrir cuentas. Aquí puede consultar los catálogos existentes.", Rutas.ProductosCredito, "GuidePageHeader"),
        new("Buscar productos", "Busque por nombre o descripción y limpie el filtro para consultar nuevamente todos los productos.", Rutas.ProductosCredito, "GuideFilter"),
        new("Líneas de crédito", "Revise las tasas, plazos y demás condiciones de las líneas disponibles. Las acciones de cada fila permiten editar o desactivar según sus permisos.", Rutas.ProductosCredito, "GuideCreditProducts"),
        new("Nueva línea de crédito", "Abre el formulario para registrar una línea de crédito. Complete y revise sus condiciones antes de guardar.", Rutas.ProductosCredito),
        new("Productos de ahorro", "Consulte los productos de ahorro y sus condiciones. En cada fila encontrará las acciones disponibles para editar la tasa o desactivar.", Rutas.ProductosAhorro, "GuideSavingsProducts"),
        new("Nuevo producto de ahorro", "Abre el formulario de un producto de ahorro. Registre sus condiciones al salir de la guía.", Rutas.ProductosAhorro),
        new("Certificados de aportación", "Revise el valor nominal, el mínimo de certificados y el estado de los productos de aporte.", Rutas.ProductosAporte, "GuideShareProducts"),
        new("Nuevo certificado", "Abre el formulario para configurar un producto de aportación. La guía no crea certificados ni cuentas.", Rutas.ProductosAporte),
        new("Volver a Productos", "Use la ruta superior para regresar al menú y abrir otro listado.", Rutas.ProductosAporte, "GuideProductsBreadcrumb"),
        new("Cargos", "Consulte el monto, a qué operación aplica y cuándo se cobra cada cargo. Las acciones de cada fila permiten editar o desactivar.", Rutas.CatalogosCargos, "GuideSections"),
        new("Nuevo cargo", "Abra el formulario para configurar un cargo. Revise su monto y aplicación antes de guardar al salir de la guía.", Rutas.CatalogosCargos)
    ];
    // Las rutas de este catálogo solo abren pantallas; las operaciones se describen sin ejecutarlas.
    private static readonly GuideStep[] creditSteps =
    [
        new("Créditos", "Consulte las opciones de crédito y el estado de las operaciones de la institución.", Rutas.MenuPrestamos),
        new("Consultar créditos", "Ingrese el número de operación y pulse Consultar, o busque por socio para seleccionar uno de sus créditos.", Rutas.Creditos, "GuideCreditSearch"),
        new("Revisar el crédito", "Tras consultar una operación, revise el titular, el estado y los importes; use las pestañas de la ficha para consultar su plan de pagos y movimientos.", Rutas.Creditos, "GuideCreditHeader"),
        new("Solicitud de crédito", "Prepare la solicitud con el socio, producto y condiciones correspondientes. Revise los datos antes de guardar.", Rutas.SolicitudCredito),
        new("Buscar o cambiar socio", "Seleccione al solicitante. Compruebe que sea el socio correcto antes de ingresar las condiciones del crédito.", Rutas.SolicitudCredito),
        new("Condiciones del crédito", "Elija la línea de crédito, ingrese el monto y revise el plazo y las condiciones del producto.", Rutas.SolicitudCredito, "campoProducto"),
        new("Registrar solicitud", "Revise el resumen y adjunte las garantías o garantes que correspondan. Cierre la guía antes de registrar.", Rutas.SolicitudCredito),
        new("Aprobación y desembolso", "Consulte las solicitudes y revise sus condiciones antes de aprobar o desembolsar, según sus permisos.", Rutas.AprobacionCredito),
        new("Cobro de cuota", "Busque el crédito y revise el importe y la forma de pago antes de registrar el cobro.", Rutas.CobroCredito),
        new("Cartera y recuperación", "Consulte los créditos atrasados y actualice la cartera cuando necesite datos recientes.", Rutas.CarteraCredito, "GuideCarteraHeader"),
        new("Filtrar cartera", "Busque por número de crédito o titular y elija un rango de días de atraso. Los filtros se aplican automáticamente; puede limpiarlos para ampliar la consulta.", Rutas.CarteraCredito, "GuideFilter"),
        new("Revisar resultados", "Compare las operaciones, el saldo de capital y el total adeudado del filtro actual. El PDF incluye la cartera consultada completa.", Rutas.CarteraCredito, "GuideCarteraTotals")
    ];
    private static readonly GuideStep[] captacionSteps =
    [
        new("Captaciones", "Desde este menú acceda a ahorros, aportes y plazo fijo.", Rutas.MenuAhorros),
        new("Libretas de ahorro", "Ingrese el número de libreta y pulse Consultar, o use Buscar por socio para seleccionarla.", Rutas.Ahorros, "campoBusqueda"),
        new("Revisar la libreta", "Después de consultar, compruebe el titular y el estado; las pestañas permiten revisar movimientos, fondos y datos de la cuenta.", Rutas.Ahorros, "GuideSavingsHeader"),
        new("Abrir ahorro", "Seleccione el socio y producto y revise las condiciones antes de abrir una cuenta.", Rutas.AperturaAhorro),
        new("Solicitudes de ahorro", "Consulte las solicitudes de cuentas de ahorro y su estado.", Rutas.SolicitudesAhorro),
        new("Depósitos y retiros", "Busque la cuenta y compruebe el monto y los datos antes de registrar un depósito o retiro.", Rutas.DepositoAhorro),
        new("Retiro de ahorro", "Consulte la cuenta y revise el importe y la disponibilidad antes de registrar un retiro.", Rutas.RetiroAhorro),
        new("Transferencias", "Revise las cuentas de origen y destino y el importe antes de confirmar una transferencia.", Rutas.TransferenciaAhorro),
        new("Consultar libreta de origen", "Consulte primero la libreta de la que saldrán los fondos y compruebe su saldo disponible.", Rutas.TransferenciaAhorro),
        new("Consultar libreta de destino", "Consulte la libreta que recibirá los fondos y verifique que corresponda al titular esperado.", Rutas.TransferenciaAhorro),
        new("Aportes", "Ingrese el número de cuenta y pulse Consultar, o busque por socio para seleccionarla.", Rutas.Aportes, "campoBusqueda"),
        new("Revisar aportes", "Después de consultar, compruebe el titular, los certificados y el capital social de la cuenta.", Rutas.Aportes, "GuideShareHeader"),
        new("Abrir aportación", "Seleccione el socio y producto y revise las condiciones antes de abrir la cuenta.", Rutas.AperturaAporte),
        new("Compra de certificados", "Consulte la cuenta y revise la cantidad y el valor antes de registrar una compra.", Rutas.CompraCertificados),
        new("Plazo fijo", "Consulte las opciones y condiciones de apertura para depósitos a plazo fijo.", Rutas.DepositoPlazoFijo)
    ];
    private static readonly GuideStep[] cajaSteps =
    [
        new("Primer uso de caja", "Ingrese con su propia cuenta. Si este puesto opera en red, verifique con el administrador que conecta al servicio y a la agencia previstos antes de abrir un turno.", Rutas.Caja),
        new("Preparar la caja", "Antes de operar en una instalación nueva, revise la sucursal, el personal, los usuarios y sus permisos. Un administrador debe comprobar la configuración de los puntos de caja.", Rutas.Organizacion),
        new("Puntos de caja", "Revise o configure el punto de caja y su sucursal. Confirme que esté disponible para el trabajo de ventanilla.", Rutas.TerminalesCaja),
        new("Permisos de caja", "Compruebe que el usuario tenga acceso a ventanilla y a las operaciones que realizará. La asignación se hace desde Administración.", Rutas.RolesPermisos),
        new("Ventanilla", "Entre a ventanilla y compruebe el estado del turno antes de realizar operaciones.", Rutas.TurnoCaja),
        new("Abrir turno", "Seleccione el equipo de caja y el cajero responsable. Si faltan equipos o cajeros, solicite su configuración y recargue.", Rutas.AperturaTurno, "campoCaja"),
        new("Fondo inicial", "Ingrese el efectivo inicial, que puede ser cero, y revise el resumen antes de confirmar la apertura al salir de la guía.", Rutas.AperturaTurno, "fondoInput"),
        new("Operaciones y consulta", "Con el turno abierto, acceda a depósitos, retiros o cobros desde las opciones disponibles. Compruebe cuenta, importe y medio de pago antes de registrar cada movimiento.", Rutas.TurnoCaja),
        new("Conteo y cierre", "Con un turno abierto, ingrese el efectivo contado o use el total del desglose por denominación. Ingrese cero si la caja está vacía.", Rutas.ArqueoCaja, "conteoInput"),
        new("Historial de turnos", "Busque por cajero o estado y seleccione un equipo; pulse Consultar para aplicar los filtros o Restablecer para quitarlos.", Rutas.HistorialTurnos, "GuideHistoryFilter"),
        new("Detalle del turno", "Seleccione una fila para revisar debajo el fondo inicial, el saldo del sistema, el conteo y los movimientos del turno.", Rutas.HistorialTurnos, "GuideHistoryList")
    ];
    private static readonly GuideStep[] reportSteps =
    [
        new("Reportes", "Explore el catálogo de reportes y seleccione el que corresponda a su consulta.", Rutas.Reportes),
        new("Movimientos contables", "Consulte el diario por período y exporte el resultado disponible.", Rutas.LibroDiario),
        new("Balance de comprobación", "Seleccione el año y mes para consultar los saldos y exportar el balance disponible.", Rutas.Balance),
        new("Créditos atrasados", "Consulte la cartera para revisar el seguimiento de créditos atrasados.", Rutas.CarteraCredito)
    ];
    private static readonly GuideStep[] accountingExtraSteps =
    [
        new("Contabilidad", "Desde esta portada acceda a consultas, registro contable y períodos.", Rutas.Contabilidad),
        new("Cierres por agencia", "Consulte el historial de cierres contables por sucursal.", Rutas.CierresContables),
        new("Resúmenes anuales", "Consulte los resúmenes contables disponibles por año.", Rutas.ResumenesAnuales)
    ];
    private static readonly GuideStep[] administrationExtraSteps =
    [
        new("Administración", "Acceda a usuarios, organización, sistema y productos desde esta portada.", Rutas.Administracion),
        new("Organización", "Consulte las opciones de sucursales, personal y puntos de caja.", Rutas.Organizacion),
        new("Sistema", "Consulte los catálogos y opciones de configuración disponibles.", Rutas.Sistema),
        new("Productos", "Seleccione el catálogo de productos financieros que desea revisar.", Rutas.Productos),
        new("Catálogos financieros", "Revise los parámetros financieros disponibles para las operaciones.", Rutas.CatalogosFinancieros),
        new("Servicios externos", "Consulte la configuración disponible para servicios externos.", Rutas.ServiciosExternos),
        new("Configuración general", "Revise los parámetros generales de la institución antes de modificarlos.", Rutas.ConfiguracionGeneral),
        new("Respaldos", "Consulte las opciones disponibles para respaldar y recuperar información. Revise el destino y las instrucciones antes de iniciar una acción.", Rutas.Respaldos)
    ];
    // Ayuda de la pantalla abierta. Puede depender de un registro, una operación o un formulario en curso.
    private static readonly GuideStep[] contextSteps =
    [
        new("Registrar socio", "Complete la identificación y los campos obligatorios. Revise el resumen del registro antes de enviarlo.", Rutas.RegistrarSocio),
        new("Consultar socio", "Abra Consultar otra ficha y busque por número de socio, documento o apellidos para seleccionar la ficha que desea revisar.", Rutas.FichaSocio, "GuideSocioSearch"),
        new("Identificar al socio", "Compruebe el nombre, número y estado del socio antes de revisar sus datos o productos.", Rutas.FichaSocio, "SocioIdentityGrid", RequiereFichaSocio: true),
        new("Consultar cuentas", "En General revise el resumen financiero y filtre las cuentas por créditos, ahorros o aportes. Abra la cuenta que necesite consultar.", Rutas.FichaSocio, "GuideSocioGeneral", RequiereFichaSocio: true),
        new("Explorar la ficha", "Use las pestañas para consultar datos personales, direcciones, familiares, identificadores y cargos.", Rutas.FichaSocio, "GuideSocioPersonal", RequiereFichaSocio: true),
        new("Consultar historial", "Abra Historial para comprobar la actividad del socio. Elija las fechas y pulse Filtrar fechas, o use Todo el historial para ampliar la consulta.", Rutas.FichaSocio, "GuideSocioHistory", RequiereFichaSocio: true),
        new("Acciones del socio", "Abra este menú para revisar las acciones disponibles para su perfil y el estado del socio. Salga de la guía para utilizarlas.", Rutas.FichaSocio, "GuideSocioActions", RequiereFichaSocio: true),
        new("Editar socio", "Revise la sección que desea modificar y confirme los cambios al salir de la guía.", Rutas.EditarSocio),
        new("Mantenimiento de ahorro", "Compruebe la cuenta seleccionada y el efecto de la acción antes de registrarla.", Rutas.MantenimientoAhorro),
        new("Liquidar ahorro", "Revise el saldo, los cargos pendientes y el importe de la liquidación antes de confirmarla.", Rutas.LiquidacionAhorro),
        new("Pagos de plazo fijo", "Seleccione la cuenta y revise su vencimiento, condiciones y movimientos.", Rutas.PagosPlazoFijo),
        new("Interés anticipado", "Compruebe las condiciones de la cuenta antes de registrar un ajuste o consultar sus movimientos.", Rutas.InteresAnticipado),
        new("Cerrar aportación", "Revise la cuenta, sus certificados y las condiciones de cierre antes de confirmar.", Rutas.CierreAporte),
        new("Liquidación de aportes", "Verifique el titular, los certificados y el valor de la liquidación antes de confirmar.", Rutas.LiquidacionAporte),
        new("Excedentes de aportación", "Consulte el detalle de la cuenta y verifique el concepto y el período del importe.", Rutas.ExcedentesAporte),
        new("Ajustes de cobranza", "Compruebe el crédito y el movimiento que corresponde revisar. Verifique el importe y deje constancia del motivo cuando se solicite.", Rutas.AjustesCobranzaCredito),
        new("Reestructuración de crédito", "Revise el estado del crédito y las solicitudes. Compare las condiciones antes de registrar o aprobar un cambio.", Rutas.Restructuracion),
        new("Cambiar contraseña", "Confirme su contraseña actual y escriba una nueva. Complete la operación al cerrar la guía.", Rutas.CambiarClave)
    ];

}
