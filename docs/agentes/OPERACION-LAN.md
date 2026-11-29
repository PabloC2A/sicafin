# Entrega Windows/LAN
DevOps prepara el expediente; instalar en un entorno real es una operación aparte que requiere destino, identidad y autorización.

**Antes:** identificar versión, SHA de origen, hash del paquete win-x64, cuenta de servicio prevista, versión anterior y procedimiento de recuperación. Si cambia almacenamiento o cifrado, exigir respaldo recuperable antes de proceder.

**Durante una intervención autorizada:** comprobar inicio del servicio, conexión del cliente al puerto TLS configurado, confianza en la CA interna y disponibilidad de la función afectada. No publicar bases, respaldos, material de custodia ni logs sin sanear.

**Si falla:** detener la distribución. No reemplazar una base ni volver a un binario anterior por iniciativa del agente: comprobar compatibilidad de formato y autorización. Registrar último paso correcto, síntoma y estado del servicio.

**Entrega:** versión y hash | entorno | control ejecutado | resultado observado | recuperación disponible | decisión pendiente. Un CI verde acredita el build observado, no una instalación o restauración.
