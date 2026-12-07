# Arquitectura, claves y revisión

Orientación propia de esta skill; no es parte de la documentación de SQLite3MC.

## Qué protege el cifrado y qué no

| Protege | No protege |
|---|---|
| Archivo, WAL, journal y copias robadas | Una aplicación o usuario con la base abierta |
| Manipulación del archivo (solo esquemas autenticados) | Inyección SQL, permisos de la aplicación |
| | Memoria, volcados, hibernación |
| | Borrado o sustitución por una versión anterior |

Definir el modelo de amenaza antes de elegir.

## Gestión de claves

1. Generar una clave aleatoria de 32 bytes; las frases humanas solo si el usuario debe teclearlas, con Argon2id.
2. Protegerla con el mecanismo del sistema (DPAPI, Keystore, Keychain, gestor de secretos).
3. Separar la clave del archivo y de las copias.
4. Tener **recuperación** independiente (custodios, sobre sellado): sin clave no hay datos.
5. Rotar con `rekey` ante compromiso o por política, con copia previa.
6. Guardar junto al registro de la clave: esquema, parámetros, versión de la biblioteca y sal.

## Aplicación local cifrada

- Un solo componente abre la base; los demás van por una API.
- Esquema y parámetros fijados en un único lugar del código y cubiertos por pruebas.
- Al arrancar: verificar versión, cifrado y que la cabecera no sea texto plano; fallar cerrado.
- No sincronizar el archivo por carpetas de red; para sincronizar entre equipos, intercambiar datos, no el archivo.
- Copias cifradas, probadas restaurándolas.

## Rendimiento y portabilidad

| Eje | Coste |
|---|---|
| Derivación de clave | Se paga en cada apertura |
| Bytes reservados | Menos espacio útil por página |
| Esquema nativo (AEAD) | Solo lo abre SQLite3MC |
| `sqlcipher` `legacy=4` | Portable a SQLCipher, a cambio de modo heredado |
| Cambiar parámetros | La base deja de abrir con la configuración anterior |

## Lista de revisión

- [ ] Versión de la biblioteca anotada y sin funciones no liberadas.
- [ ] Cifrado autenticado; sin `rc4`, `aes128cbc` ni `aes256cbc`.
- [ ] `legacy` solo con una razón de compatibilidad escrita.
- [ ] Cifrado configurado antes de la clave (URI).
- [ ] `hmac_use` y `hmac_check` activos.
- [ ] Parámetros de derivación no inferiores a los predeterminados.
- [ ] Clave fuera de código, configuración en claro y logs.
- [ ] Arranque que verifica y falla cerrado.
- [ ] Copias cifradas y restauración probada.
- [ ] Procedimiento de rotación y recuperación escrito.
