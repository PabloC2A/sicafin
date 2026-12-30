## Resumen

- Qué cambia y por qué:
- Issue / referencia relacionada (ej. `Closes #123` o `N/A`):

## Revisar primero

- Archivo, decisión o riesgo principal (esquema `database/sqlite/`, contratos `.proto`, cálculos financieros, seguridad o CI):

## Verificación

- [ ] `dotnet restore SICAFIN.slnx --locked-mode`
- [ ] `dotnet format SICAFIN.slnx --verify-no-changes --no-restore`
- [ ] `dotnet build SICAFIN.slnx --configuration Release --no-restore -warnaserror`
- [ ] `dotnet test --project tests/SICAFIN.Pruebas --configuration Release --no-build -- --filter-not-trait "Categoria=Carga" --filter-not-trait "Categoria=Medicion"`

- Notas de pruebas o pendientes (si aplica):
