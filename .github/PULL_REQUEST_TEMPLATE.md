## Historia Jira

- Clave: `SCRUM-`
- Estado en Jira y alcance incluido (ej. backend, frontend, QA):

## Issues de GitHub

<!-- Use `Closes #<numero>` por cada issue de GitHub que este PR resuelve para que se cierre automáticamente al fusionar en `master`. Si no aplica, indique `Sin issues vinculados`. -->
Closes #

## Resumen

-

## Verificación

- [ ] `dotnet restore SICAFIN.slnx --locked-mode`
- [ ] `dotnet format SICAFIN.slnx --verify-no-changes --no-restore`
- [ ] `dotnet build SICAFIN.slnx --configuration Release --no-restore -warnaserror`
- [ ] `dotnet test --project tests/SICAFIN.Pruebas --configuration Release --no-build -- --filter-not-trait "Categoria=Carga"`
