## Historia Jira

- Clave: `SCRUM-`
- Estado en Jira y alcance incluido (ej. backend, frontend, QA):

## Issues de GitHub

<!-- Use `Closes #<n>` solo por cada issue que este PR resuelve al fusionar en `master`; si no aplica, indique `Sin issues vinculados` o enlace el seguimiento sin cierre. -->

## Resumen

- Resultado observable y exclusiones:
- Ficha, revisión y página del diagrama (si aplica):
- Revisar primero (archivo/decisión y motivo):

## Verificación

- SHA verificado, criterios cubiertos (`CA-n`) y evidencia:
- Windows 11/10 x64 (solo si aplica escritorio, instalación o servicio; D1: Win11 oficial, Win10 Pro sin soporte oficial con riesgo firmado): edición/build, SHA-256 del artefacto y resultado por destino:
- No ejecutado, riesgo residual o decisión humana pendiente:

- [ ] `dotnet restore SICAFIN.slnx --locked-mode`
- [ ] `dotnet format SICAFIN.slnx --verify-no-changes --no-restore`
- [ ] `dotnet build SICAFIN.slnx --configuration Release --no-restore -warnaserror`
- [ ] `dotnet test --project tests/SICAFIN.Pruebas --configuration Release --no-build -- --filter-not-trait "Categoria=Carga"`
