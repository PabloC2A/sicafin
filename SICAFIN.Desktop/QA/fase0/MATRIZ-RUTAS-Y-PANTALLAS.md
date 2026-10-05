# Matriz de rutas — fase 0

Generada desde el código local el 04/10/2026. Inventario estático; todos los flujos conectados están pendientes.

Cada ruta tiene una fila detallada en `rutas.csv`; cada control/entrada/acción declarada, en `acciones.csv`. Los comandos y pruebas son candidatos por clase y referencias, no una cadena causal probada ni cobertura medida.

| ID | Módulo | Ruta | Tipo | ViewModel | Permiso | Fase |
|---|---|---|---|---|---|---|
| R-001 | Inicio | Dashboard | Operativa | HomeViewModel | Solo sesión | 11 |
| R-002 | Socios | Socios | Operativa | SociosListViewModel | ClientesConsultar | 3 |
| R-003 | Socios | RegistrarSocio | Operativa | SocioRegistroViewModel | ClientesCrear | 3 |
| R-004 | Socios | FichaSocio | Operativa | SocioFichaViewModel | ClientesConsultar | 3 |
| R-005 | Socios | EditarSocio | Operativa | SocioEditarViewModel | ClientesEditar | 3 |
| R-006 | Socios | Clientes | Alias de compatibilidad | SociosListViewModel | ClientesConsultar | 3 |
| R-007 | Socios | PadronClientes | Alias de compatibilidad | SociosListViewModel | ClientesConsultar | 3 |
| R-008 | Socios | RegistrarCliente | Alias de compatibilidad | SocioRegistroViewModel | ClientesCrear | 3 |
| R-009 | Socios | ActualizarCliente | Alias de compatibilidad | SocioFichaViewModel | ClientesConsultar | 3 |
| R-010 | Socios | FichaCliente | Alias de compatibilidad | SocioFichaViewModel | ClientesConsultar | 3 |
| R-011 | Captaciones | Ahorros | Operativa | AhorroFichaViewModel | AhorrosConsultar | 5 |
| R-012 | Captaciones | AperturaAhorro | Operativa | AhorroAperturaViewModel | AhorrosOperar | 5 |
| R-013 | Captaciones | DepositoAhorro | Operativa | AhorroOperacionViewModel | AhorrosOperar | 5 |
| R-014 | Captaciones | RetiroAhorro | Operativa | AhorroOperacionViewModel | AhorrosOperar | 5 |
| R-015 | Captaciones | MantenimientoAhorro | Operativa | AhorroMantenimientoViewModel | AhorrosOperar | 5 |
| R-016 | Captaciones | LiquidacionAhorro | Operativa | AhorroMantenimientoViewModel | AhorrosOperar | 5 |
| R-017 | Captaciones | DepositoPlazoFijo | Operativa | AhorroAperturaViewModel | AhorrosOperar | 6 |
| R-018 | Captaciones | PagosPlazoFijo | Operativa | AhorroFichaViewModel | AhorrosConsultar | 6 |
| R-019 | Captaciones | InteresAnticipado | Operativa | AhorroMantenimientoViewModel | AhorrosOperar | 6 |
| R-020 | Captaciones | Aportes | Operativa | AporteFichaViewModel | AhorrosConsultar | 7 |
| R-021 | Captaciones | AperturaAporte | Operativa | AporteAperturaViewModel | AhorrosOperar | 7 |
| R-022 | Captaciones | CompraCertificados | Operativa | AporteCompraViewModel | AhorrosOperar | 7 |
| R-023 | Captaciones | CierreAporte | Operativa | AporteMantenimientoViewModel | AhorrosOperar | 7 |
| R-024 | Captaciones | LiquidacionAporte | Operativa | AporteMantenimientoViewModel | AhorrosOperar | 7 |
| R-025 | Captaciones | ExcedentesAporte | Operativa | AporteMantenimientoViewModel | ContabilidadRegistrar | 7 |
| R-026 | Creditos | Creditos | Operativa | CreditoFichaViewModel | CreditosConsultar | 8 |
| R-027 | Creditos | Prestamos | Alias de compatibilidad | CreditoFichaViewModel | CreditosConsultar | 8 |
| R-028 | Creditos | SolicitudCredito | Operativa | CreditoSolicitudViewModel | CreditosSolicitar | 8 |
| R-029 | Creditos | NuevoCredito | Alias de compatibilidad | CreditoSolicitudViewModel | CreditosSolicitar | 8 |
| R-030 | Creditos | CobroCredito | Operativa | CreditoCobranzaViewModel | AhorrosOperar | 9 |
| R-031 | Creditos | AprobacionCredito | Operativa | CreditoAprobacionViewModel | CreditosAprobar | 8 |
| R-032 | Creditos | CarteraCredito | Operativa | CreditoCarteraViewModel | CreditosConsultar | 9 |
| R-033 | Creditos | Restructuracion | Operativa | CreditoCarteraViewModel | CreditosConsultar | 9 |
| R-034 | Creditos | CobranzaRecuperacion | Operativa | CreditoCarteraViewModel | CreditosConsultar | 9 |
| R-035 | Reportes | Reportes | Operativa | ReportesViewModel | ReportesVer | 11 |
| R-036 | Contabilidad | LibroDiario | Operativa | LibroDiarioViewModel | ContabilidadConsultar | 10 |
| R-037 | Contabilidad | Balance | Operativa | BalanceViewModel | ContabilidadConsultar | 10 |
| R-038 | Contabilidad | AsientoManual | Operativa | AsientoManualViewModel | ContabilidadRegistrar | 10 |
| R-039 | Contabilidad | PeriodoContable | Operativa | PeriodoContableViewModel | ContabilidadCerrar | 10 |
| R-040 | Contabilidad | PlanCuentas | Operativa | PlanCuentasViewModel | ContabilidadConsultar | 10 |
| R-041 | Admin | Seguridad | Alias de compatibilidad | UsuariosViewModel | AdminUsuarios | 2 |
| R-042 | Admin | UsuariosSistema | Operativa | UsuariosViewModel | AdminUsuarios | 2 |
| R-043 | Admin | RolesPermisos | Operativa | RolesViewModel | AdminRoles | 2 |
| R-044 | Admin | CambiarClave | Operativa | ClaveViewModel | Solo sesión | 1 |
| R-045 | Admin | Productos | Operativa | ProductosViewModel | CatalogosGestionar | 2 |
| R-046 | Admin | ProductosCredito | Operativa | ProductosViewModel | CatalogosGestionar | 2 |
| R-047 | Admin | ProductosAhorro | Operativa | ProductosViewModel | CatalogosGestionar | 2 |
| R-048 | Admin | ProductosAporte | Operativa | ProductosViewModel | CatalogosGestionar | 2 |
| R-049 | Caja | TurnoCaja | Operativa | VentanillaViewModel | AhorrosOperar | 4 |
| R-050 | Caja | AperturaTurno | Operativa | CajaAperturaViewModel | AhorrosOperar | 4 |
| R-051 | Caja | ArqueoCaja | Operativa | CajaArqueoViewModel | AhorrosOperar | 4 |
| R-052 | Caja | HistorialTurnos | Operativa | CajaHistorialViewModel | AhorrosOperar | 4 |
| R-053 | Admin | TerminalesCaja | Operativa | ConfiguracionCajasViewModel | CatalogosGestionar | 2 |
| R-054 | Admin | Personal | Operativa | PersonalViewModel | AdminUsuarios | 2 |
| R-055 | Admin | Sucursales | Operativa | SucursalesViewModel | CatalogosGestionar | 2 |
| R-056 | Socios | MenuSocios | Portada | SociosLandingViewModel | Solo sesión | 3 |
| R-057 | Creditos | MenuPrestamos | Portada | CreditosLandingViewModel | Solo sesión | 8 |
| R-058 | Captaciones | MenuAhorros | Portada | CaptacionesLandingViewModel | Solo sesión | 5 |
| R-059 | Captaciones | MenuAportes | Portada | CaptacionesLandingViewModel | Solo sesión | 5 |
| R-060 | Captaciones | MenuDPF | Portada | CaptacionesLandingViewModel | Solo sesión | 6 |
| R-061 | Caja | MenuVentanilla | Portada | CajaLandingViewModel | Solo sesión | 4 |
| R-062 | Admin | MenuProductos | Portada | AdminLandingViewModel | Solo sesión | 2 |
| R-063 | Admin | MenuPuntosCaja | Portada | AdminLandingViewModel | Solo sesión | 2 |
| R-064 | Admin | MenuCatalogos | Portada | AdminLandingViewModel | Solo sesión | 2 |
| R-065 | Caja | Caja | Portada | CajaLandingViewModel | Solo sesión | 4 |
| R-066 | Contabilidad | Contabilidad | Portada | ContabilidadLandingViewModel | Solo sesión | 10 |
| R-067 | Admin | Administracion | Portada | AdminLandingViewModel | Solo sesión | 2 |
| R-068 | Admin | CatalogosMediosPago | Operativa | ConfiguracionCatalogosViewModel | CatalogosGestionar | 2 |
| R-069 | Admin | CatalogosCalendario | Operativa | ConfiguracionCatalogosViewModel | CatalogosGestionar | 2 |
| R-070 | Admin | CatalogosRiesgo | Operativa | ConfiguracionCatalogosViewModel | CatalogosGestionar | 2 |
| R-071 | Admin | CatalogosProcesos | Operativa | ConfiguracionCatalogosViewModel | CatalogosGestionar | 11 |

## Pantallas y controles

| Archivo | VM raíz | Declaraciones interactivas | Fase |
|---|---|---|---|
| SICAFIN.Desktop/Views/Captaciones/Ahorros/AhorroAperturaView.axaml | AhorroAperturaViewModel | 11 | 5 |
| SICAFIN.Desktop/Views/Captaciones/Ahorros/AhorroFichaView.axaml | AhorroFichaViewModel | 11 | 5 |
| SICAFIN.Desktop/Views/Captaciones/Ahorros/AhorroMantenimientoView.axaml | AhorroMantenimientoViewModel | 10 | 5 |
| SICAFIN.Desktop/Views/Captaciones/Ahorros/AhorroOperacionView.axaml | AhorroOperacionViewModel | 17 | 5 |
| SICAFIN.Desktop/Views/Captaciones/Aportes/AporteAperturaView.axaml | AporteAperturaViewModel | 5 | 7 |
| SICAFIN.Desktop/Views/Captaciones/Aportes/AporteCompraView.axaml | AporteCompraViewModel | 15 | 7 |
| SICAFIN.Desktop/Views/Captaciones/Aportes/AporteFichaView.axaml | AporteFichaViewModel | 10 | 7 |
| SICAFIN.Desktop/Views/Captaciones/Aportes/AporteMantenimientoView.axaml | AporteMantenimientoViewModel | 12 | 7 |
| SICAFIN.Desktop/Views/Configuracion/Cajas/ConfiguracionCajasView.axaml | ConfiguracionCajasViewModel | 11 | 2 |
| SICAFIN.Desktop/Views/Configuracion/Catalogos/CatalogoDialogView.axaml | CatalogoDialogViewModel | 14 | 2 |
| SICAFIN.Desktop/Views/Configuracion/Catalogos/ConfiguracionCatalogosView.axaml | ConfiguracionCatalogosViewModel | 39 | 2 |
| SICAFIN.Desktop/Views/Configuracion/Productos/ProductoDialogView.axaml | ProductoDialogViewModel | 21 | 2 |
| SICAFIN.Desktop/Views/Configuracion/Productos/ProductosView.axaml | ProductosViewModel | 26 | 2 |
| SICAFIN.Desktop/Views/Configuracion/Sucursales/SucursalDialogView.axaml | SucursalDialogViewModel | 10 | 2 |
| SICAFIN.Desktop/Views/Configuracion/Sucursales/SucursalesView.axaml | SucursalesViewModel | 6 | 2 |
| SICAFIN.Desktop/Views/Contabilidad/AsientoManualView.axaml | AsientoManualViewModel | 7 | 10 |
| SICAFIN.Desktop/Views/Contabilidad/BalanceView.axaml | BalanceViewModel | 7 | 10 |
| SICAFIN.Desktop/Views/Contabilidad/LibroDiarioView.axaml | LibroDiarioViewModel | 10 | 10 |
| SICAFIN.Desktop/Views/Contabilidad/PeriodoContableView.axaml | PeriodoContableViewModel | 10 | 10 |
| SICAFIN.Desktop/Views/Contabilidad/PlanCuentasView.axaml | PlanCuentasViewModel | 25 | 10 |
| SICAFIN.Desktop/Views/Creditos/CreditoAprobacionView.axaml | CreditoAprobacionViewModel | 7 | 8 |
| SICAFIN.Desktop/Views/Creditos/CreditoCarteraView.axaml | CreditoCarteraViewModel | 53 | 9 |
| SICAFIN.Desktop/Views/Creditos/CreditoCobranzaView.axaml | CreditoCobranzaViewModel | 17 | 9 |
| SICAFIN.Desktop/Views/Creditos/CreditoFichaView.axaml | CreditoFichaViewModel | 17 | 8 |
| SICAFIN.Desktop/Views/Creditos/CreditoSolicitudView.axaml | CreditoSolicitudViewModel | 13 | 8 |
| SICAFIN.Desktop/Views/Dialogs/AppearanceDialogView.axaml | AppearanceDialogViewModel | 5 | 1 |
| SICAFIN.Desktop/Views/Dialogs/ConfirmationDialogView.axaml | ConfirmationDialogViewModel | 4 | 1 |
| SICAFIN.Desktop/Views/Dialogs/GlobalSearchView.axaml | GlobalSearchViewModel | 3 | 1 |
| SICAFIN.Desktop/Views/Dialogs/KeyboardShortcutsDialogView.axaml | KeyboardShortcutsDialogViewModel | 5 | 1 |
| SICAFIN.Desktop/Views/Dialogs/SocioSelectorDialogView.axaml | SocioSelectorDialogViewModel | 14 | 1 |
| SICAFIN.Desktop/Views/Home/HomeView.axaml | HomeViewModel | 4 | 11 |
| SICAFIN.Desktop/Views/Navigation/AdminLandingView.axaml | AdminLandingViewModel | 1 | 2 |
| SICAFIN.Desktop/Views/Navigation/CajaLandingView.axaml | CajaLandingViewModel | 1 | 4 |
| SICAFIN.Desktop/Views/Navigation/CaptacionesLandingView.axaml | CaptacionesLandingViewModel | 1 | 5 |
| SICAFIN.Desktop/Views/Navigation/ContabilidadLandingView.axaml | ContabilidadLandingViewModel | 1 | 10 |
| SICAFIN.Desktop/Views/Navigation/CreditosLandingView.axaml | CreditosLandingViewModel | 1 | 8 |
| SICAFIN.Desktop/Views/Navigation/SimpleModuleDashboardView.axaml | SimpleModuleDashboardViewModel | 0 | 1 |
| SICAFIN.Desktop/Views/Navigation/SociosLandingView.axaml | SociosLandingViewModel | 1 | 3 |
| SICAFIN.Desktop/Views/Personal/PersonalDialogView.axaml | PersonalDialogViewModel | 12 | 2 |
| SICAFIN.Desktop/Views/Personal/PersonalView.axaml | PersonalViewModel | 7 | 2 |
| SICAFIN.Desktop/Views/Reportes/ReportesView.axaml | ReportesViewModel | 4 | 11 |
| SICAFIN.Desktop/Views/Seguridad/ClaveView.axaml | ClaveViewModel | 4 | 1 |
| SICAFIN.Desktop/Views/Seguridad/LoginView.axaml | LoginViewModel | 3 | 1 |
| SICAFIN.Desktop/Views/Seguridad/RolesView.axaml | RolesViewModel | 11 | 2 |
| SICAFIN.Desktop/Views/Seguridad/UsuariosView.axaml | UsuariosViewModel | 19 | 2 |
| SICAFIN.Desktop/Views/Socios/SocioDialogView.axaml | SocioDialogViewModel | 38 | 3 |
| SICAFIN.Desktop/Views/Socios/SocioEditarView.axaml | SocioEditarViewModel | 12 | 3 |
| SICAFIN.Desktop/Views/Socios/SocioFichaView.axaml | SocioFichaViewModel | 33 | 3 |
| SICAFIN.Desktop/Views/Socios/SocioRegistroView.axaml | SocioRegistroViewModel | 17 | 3 |
| SICAFIN.Desktop/Views/Socios/SociosListView.axaml | SociosListViewModel | 20 | 3 |
| SICAFIN.Desktop/Views/Ventanilla/CajaAperturaView.axaml | CajaAperturaViewModel | 12 | 4 |
| SICAFIN.Desktop/Views/Ventanilla/CajaArqueoView.axaml | CajaArqueoViewModel | 6 | 4 |
| SICAFIN.Desktop/Views/Ventanilla/CajaHistorialView.axaml | CajaHistorialViewModel | 9 | 4 |
| SICAFIN.Desktop/Views/Ventanilla/VentanillaView.axaml | VentanillaViewModel | 11 | 4 |
| SICAFIN.Desktop/Controls/Accounting/JournalEntryTable.axaml | JournalEntryTable | 6 | 1 |
| SICAFIN.Desktop/Controls/Caja/MovimientosCajaTable.axaml |  | 2 | 1 |
| SICAFIN.Desktop/Controls/Cards/KpiCard.axaml |  | 0 | 1 |
| SICAFIN.Desktop/Controls/Cards/ReportDownloadCard.axaml |  | 1 | 1 |
| SICAFIN.Desktop/Controls/Charts/BarChart.axaml |  | 0 | 1 |
| SICAFIN.Desktop/Controls/Charts/DonutChart.axaml |  | 0 | 1 |
| SICAFIN.Desktop/Controls/Charts/LineChart.axaml |  | 0 | 1 |
| SICAFIN.Desktop/Controls/Dialogs/AuditTab.axaml |  | 0 | 1 |
| SICAFIN.Desktop/Controls/Dialogs/DialogHeader.axaml | DialogHeader | 1 | 1 |
| SICAFIN.Desktop/Controls/Dialogs/FormDialogShell.axaml |  | 3 | 1 |
| SICAFIN.Desktop/Controls/Forms/AmountInput.axaml |  | 1 | 1 |
| SICAFIN.Desktop/Controls/Forms/DateField.axaml |  | 1 | 1 |
| SICAFIN.Desktop/Controls/Forms/PasswordField.axaml |  | 2 | 1 |
| SICAFIN.Desktop/Controls/Forms/SearchBox.axaml |  | 4 | 1 |
| SICAFIN.Desktop/Controls/Layout/AccountHeaderCard.axaml |  | 0 | 1 |
| SICAFIN.Desktop/Controls/Layout/DetailTabs.axaml |  | 0 | 1 |
| SICAFIN.Desktop/Controls/Layout/FilterBar.axaml |  | 3 | 1 |
| SICAFIN.Desktop/Controls/Layout/Header.axaml | MainShellViewModel | 101 | 1 |
| SICAFIN.Desktop/Controls/Layout/PageHeader.axaml |  | 2 | 1 |
| SICAFIN.Desktop/Controls/Layout/ReciboOperacion.axaml |  | 0 | 1 |
| SICAFIN.Desktop/Controls/Navigation/ModuleLanding.axaml | ModuleLandingViewModel | 1 | 1 |
| SICAFIN.Desktop/Controls/Navigation/Sidebar.axaml | SidebarViewModel | 8 | 1 |
| SICAFIN.Desktop/Controls/Notifications/NotificacionCard.axaml |  | 2 | 1 |
| SICAFIN.Desktop/Controls/Notifications/NotificationsTray.axaml |  | 9 | 1 |
| SICAFIN.Desktop/Controls/PaginationControl.axaml | IPaginable | 5 | 1 |
| SICAFIN.Desktop/Controls/Primitives/EmptyState.axaml |  | 1 | 1 |
| SICAFIN.Desktop/Controls/Primitives/IconLabel.axaml |  | 0 | 1 |
| SICAFIN.Desktop/Controls/Primitives/SkeletonBlock.axaml |  | 0 | 1 |
| SICAFIN.Desktop/Controls/Primitives/StatusBadge.axaml |  | 0 | 1 |
| SICAFIN.Desktop/Controls/StandardTable.axaml |  | 0 | 1 |
| SICAFIN.Desktop/Controls/Tables/CrudTable.axaml |  | 1 | 1 |
| SICAFIN.Desktop/Controls/Tables/EntityListRow.axaml |  | 0 | 1 |
| SICAFIN.Desktop/Controls/Wizard/StepperWizard.axaml | StepperWizard | 5 | 1 |
| SICAFIN.Desktop/Shell/MainShellView.axaml | MainShellViewModel | 3 | 1 |
