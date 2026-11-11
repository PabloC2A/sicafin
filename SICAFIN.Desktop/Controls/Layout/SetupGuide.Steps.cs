using SICAFIN.Desktop.Navigation.Routes;

namespace SICAFIN.Desktop.Controls.Layout;

public sealed partial class SetupGuide
{
    private sealed record GuideStep(string Target, string Description, string? Route = null, string? Anchor = null);
    private readonly GuideStep[] mainSteps =
    [
        new("Institución", "Aquí encontrará socios, créditos, ahorros, aportes y caja. Abra cada grupo para consultar o registrar operaciones."),
        new("Contabilidad", "Consulte movimientos y balances, registre asientos y gestione las cuentas y el período contable."),
        new("Reportes", "Acceda a los reportes disponibles, incluidos balances y créditos atrasados."),
        new("Administración", "Gestione usuarios y permisos, sucursales, personal, productos y configuración del sistema."),
        new("Búsqueda global", "Busque rápidamente socios y créditos desde cualquier pantalla."),
        new("Mi cuenta", "Cambie su contraseña, ajuste la apariencia y consulte o personalice los atajos del teclado.")
    ];
    private GuideStep[] steps = [];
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
}
