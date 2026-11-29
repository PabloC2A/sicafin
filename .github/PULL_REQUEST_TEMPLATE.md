## Historia Jira

- Clave: `SCRUM-`
- Estado en Jira y alcance incluido (ej. backend, frontend, QA):

## Issues de GitHub

<!-- Use `Closes #<numero>` por cada issue de GitHub que este PR resuelve para que se cierre automáticamente al fusionar en `master`. Si no aplica, indique `Sin issues vinculados`. -->
<!-- Closes #<n> solo para un issue resuelto; si no, indicar «Sin issues vinculados» o enlazar el seguimiento sin cierre. -->

## Resumen

- Resultado observable y exclusiones:
- Ficha, revisión y página del diagrama (si aplica):
- Revisar primero (archivo/decisión y motivo):

## Verificación

- SHA verificado, criterios cubiertos y evidencia:
- Windows 10/11 x64 si aplica: edición/build, hash del artefacto y resultado por destino:
- No ejecutado, riesgo residual o decisión humana pendiente:

- [ ] `dotnet restore SICAFIN.slnx --locked-mode`
- [ ] `dotnet format SICAFIN.slnx --verify-no-changes --no-restore`
- [ ] `dotnet build SICAFIN.slnx --configuration Release --no-restore -warnaserror`
- [ ] `dotnet test --project tests/SICAFIN.Pruebas --configuration Release --no-build -- --filter-not-trait "Categoria=Carga"`
