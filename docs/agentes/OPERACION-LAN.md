# Operación Windows, liberación `win-x64` y red LAN

DevOps prepara el expediente técnico; instalar, firmar o operar en un entorno real requiere destino identificado, identidad autorizada y aprobación explícita.

## 1. Cadena de liberación `win-x64` (`publicar-release.yml`)

El workflow [publicar-release.yml](../../.github/workflows/publicar-release.yml) corre por `workflow_dispatch` (SemVer) o etiqueta `vX.Y.Z` y produce el expediente preliminar en CI:

1. Ejecuta `dotnet restore SICAFIN.slnx --locked-mode`, compilación `Release -warnaserror` y pruebas excluyendo `Categoria=Carga`.
2. Publica `SICAFIN.Servicio` y `SICAFIN.Escritorio` con `-r win-x64 --self-contained true` y verifica lockfiles con [verificar-lockfiles.ps1](../../.agents/skills/sicafin-devops-operacion/scripts/verificar-lockfiles.ps1).
3. Copia [LICENCIAS_TERCEROS.md](../LICENCIAS_TERCEROS.md) en ambos paquetes (complementando `AVISOS_TERCEROS.txt` exigido por `ADR-033` en el instalador y en «Acerca de SICAFIN»).
4. Genera el SBOM CycloneDX (`sicafin-<ver>-sbom.cdx.json`) y `SHA256SUMS.txt`. Al etiquetar `vX.Y.Z`, crea un **borrador preliminar sin firma** en GitHub Releases; una CI verde acredita el build, no la firma ni la instalación real.

## 2. Firma con CA interna (D3) e instalador Inno Setup (D4)

- **Firma gratuita con CA interna (D3, `DEC-88`, `ADR-032`):** antes de distribuir en cajas, descargar el expediente `win-x64`, verificar `SHA256SUMS.txt` y firmar binarios e instalador en entorno controlado interno con el certificado de firma emitido por la **CA interna de SICAFIN**. No subir llaves privadas ni `.pfx` al repositorio ni a CI; recalcular el `SHA-256` final del instalador distribuible para la matriz de [QA-WINDOWS.md](QA-WINDOWS.md).
- **Instalador Inno Setup (D4):** empaquetar con **Inno Setup** (gratuito, compatible con Windows 10 Pro y Windows 11 x64). El instalador despliega `SICAFIN.Servicio` como servicio Windows `SICAFIN` bajo la cuenta dedicada **`sicafin-srv`** sin privilegios interactivos y con `LoadUserProfile = true` para habilitar la custodia **DPAPI (`DataProtectionScope.CurrentUser`)** (`ADR-031`), e instala `SICAFIN.Escritorio` con el certificado raíz de la CA interna y configuración de pinning SPKI en las estaciones. Solo `SICAFIN.Servicio` abre `caja.db` local; queda prohibido compartir la base por SMB.

## 3. Ciclo de vida de certificados CA interna (`ADR-032`)

| Fase | Acción operativa obligatoria |
|---|---|
| **Emisión** | Emitir el certificado TLS de `SICAFIN.Servicio` (puerto `5443`) desde la CA interna con **SAN DNS e IP de la LAN**; distribuir en estaciones únicamente la parte pública y la huella **pinning SPKI** (SHA-256 de la clave pública de la CA). |
| **Vigencia** | Revisar la fecha de expiración antes de cada ventana de mantenimiento; no esperar al vencimiento ni desactivar pinning como solución temporal. |
| **Rotación** | Si rota el certificado del servidor bajo la misma CA, reemplazar el PKCS#12 custodiado con DPAPI en `sicafin-srv` y reiniciar el servicio comprobando conexión TLS; si rota la CA raíz, mantener transición con ambas huellas SPKI en el cliente antes de retirar la CA anterior. |

## 4. Logs locales rotados sin PII ni tokens

El servicio y las estaciones mantienen logs locales con **rotación automática** por tamaño y antigüedad. Los registros excluyen contraseñas, tokens `sicafin-sesion`, claves de base de datos, material criptográfico y datos personales crudos de socios (`LOPDP`). Ningún log se adjunta a PRs o issues sin saneamiento previo.

## 5. Actualización y rollback con respaldo cifrado previo

1. **Antes de actualizar o rotar clave:** ejecutar y comprobar un respaldo cifrado con `SqliteConnection.BackupDatabase` (`cipher=sqlcipher&legacy=4`), validando cabecera no texto plano, `PRAGMA integrity_check = ok`, `v_aud_cadena_rota` vacía y `SHA-256` del archivo de respaldo. Registrar versión previa, hash del artefacto nuevo y custodios disponibles.
2. **Durante intervención autorizada:** comprobar arranque del servicio `SICAFIN` bajo `sicafin-srv`, puerto TLS `5443`, confianza SPKI en las estaciones y flujo crítico afectado.
3. **Si falla (rollback controlado):** detener la distribución de inmediato. No reemplazar `caja.db` ni volver a un binario previo por iniciativa propia: validar primero compatibilidad de esquema entre versiones, conservar el último paso correcto y restaurar el respaldo cifrado verificado únicamente con autorización humana.

**Resumen operativo:** versión y hash | entorno | control ejecutado | resultado observado | respaldo cifrado verificado | decisión pendiente.

## 4. Objetivos de confiabilidad (RPO, RTO y SLOs de LAN)

| Indicador (SLI) | Objetivo (SLO) | Fuente de verificación |
|---|---|---|
| **RPO (pérdida máxima de datos)** | `<= 30 minutos` | Respaldo cifrado automático + custodia XOR (`ADR-031`, `RespaldoBase`). |
| **RTO (tiempo máximo de recuperación)** | `<= 60 minutos` en equipo alterno | Simulacro documentado en `docs/operacion/prueba-restauracion.md`. |
| **Disponibilidad del servicio gRPC** | `>= 99,5 %` en horario operativo de caja | RPC `ServicioComun.VerificarSalud` sobre TLS `5443`. |
| **Latencia p95 en ventanilla** | `<= 500 ms` por operación estándar | Logs RED (`InterceptorErroresGrpc`, `x-correlacion-id`) + `Categoria=Medicion`. |
| **Tasa de errores técnicos internos** | `< 0,1 %` de solicitudes autenticadas | Eventos `EventId=6001` (`StatusCode.Internal`) en el visor de eventos Windows. |
