# Estado de Windows al 2026-12-04

Verificado con búsqueda web en páginas de Microsoft. Volver a comprobar antes de decidir: cambia cada mes.

## Versión

- Windows 11 **26H2** (compilación 26300), disponible desde el 2026-09-29. https://learn.microsoft.com/en-us/windows/release-health/windows11-release-information
- Fin de actualizaciones: 2028-10-10 (Home y Pro), 2029-10-09 (Enterprise y Education).
- Problemas conocidos: https://learn.microsoft.com/en-us/windows/release-health/status-windows-11-26h2

## Smart App Control y la firma con CA interna

- En modo de aplicación, bloquea lo que su servicio en la nube no reconoce, salvo que esté firmado con un certificado de una CA del **programa de raíces de confianza de Microsoft**. Una CA interna no cumple ese requisito.
- Empieza en modo de evaluación; en equipos administrados por la empresa se desactiva. En equipos sin administración puede quedar activado.
- Comprobar en cada equipo: Seguridad de Windows, «Control de aplicaciones y navegador». Para organizaciones, Microsoft sugiere App Control for Business con una política propia.
- https://learn.microsoft.com/en-us/windows/apps/develop/smart-app-control/overview
- https://learn.microsoft.com/en-us/windows/security/application-security/application-control/smart-app-control

## Certificados de Windows

- Los certificados de arranque seguro de 2011 vencieron en 2026 (el último, el 2026-10-19). Los equipos siguen arrancando, pero sin los de 2023 no reciben nuevas protecciones de arranque. Las políticas de App Control ancladas a la CA anterior pueden bloquear actualizaciones. https://support.microsoft.com/en-us/servicing/os/secure-boot/2026/10/kb5132953-windows-production-ca-2011-expiration-bootloader-updates
- Los certificados que usa Windows Update vencen en mayo y junio de 2027. https://techcommunity.microsoft.com/blog/windows-itpro-blog/prepare-for-windows-update-certificate-rotation-in-2027/4562463
- En octubre de 2026 Microsoft bloqueó autoridades comprometidas (eMudhra). Los equipos **sin internet** no actualizan solos sus listas de confianza: https://learn.microsoft.com/en-us/windows-server/identity/ad-cs/configure-trusted-roots-disallowed-certificates

## Otros cambios de 26H2

- Sysmon integrado y «protección de administrador», ambos desactivados por defecto.
- Compatibilidad con algoritmos poscuánticos ML-KEM y ML-DSA.
- WMIC eliminado: usar PowerShell y CIM.
- Desde octubre de 2026, restricciones al uso de credenciales derivadas de NTLMv1.
- https://learn.microsoft.com/en-us/windows/whats-new/whats-new-windows-11-version-26h2
