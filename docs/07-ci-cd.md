# CI/CD de SICAFIN

## Integración continua

La integración continua está definida en
[`.github/workflows/ci.yml`](../.github/workflows/ci.yml). Se ejecuta en
`master`, en pull requests dirigidos a `master` y manualmente.

El workflow restaura dependencias, compila en `Release`, ejecuta la suite
completa de pruebas con cobertura y conserva los resultados como artefactos
durante 14 días.

## Publicación continua

La publicación está definida en
[`.github/workflows/release.yml`](../.github/workflows/release.yml).

Cuando se publica un GitHub Release:

1. Se descarga el código del tag del Release.
2. Se restauran dependencias y se compila la solución.
3. Se ejecutan todas las pruebas.
4. Se publica `SICAFIN.Desktop` como aplicación autocontenida `win-x64`.
5. Se genera un ZIP con el binario publicado.
6. El ZIP se sube como asset del Release.

El nombre del paquete es:

```text
SICAFIN-vX.Y.Z-win-x64.zip
```

La publicación también puede ejecutarse manualmente desde GitHub Actions
indicando el tag de un Release existente. El token automático de GitHub solo
tiene permiso `contents: write` en este workflow y no se requieren secretos
adicionales.

## Condición de publicación

La publicación se detiene si falla el build o cualquier prueba. Los fallos
actuales de la suite deben corregirse antes de usar este workflow para
publicaciones reales.
