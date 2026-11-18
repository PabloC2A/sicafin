# Guía práctica para ejecutar QA en SICAFIN

**Propósito:** explicar, paso a paso y en lenguaje operativo, cómo utilizar el Plan Maestro y el catálogo de casos aunque sea la primera vez que se realiza un proceso QA formal.

## 1. Los cuatro documentos/resultados que no deben confundirse

| Elemento | Pregunta que responde | En SICAFIN |
|---|---|---|
| Plan de pruebas | ¿Qué se probará, por qué, dónde y cuándo se considera aprobado? | [Plan Maestro](<Plan Maestro de Pruebas QA — SICAFIN.md>) |
| Caso de prueba | ¿Qué pasos se ejecutan y qué resultado debe observarse? | `01-catalogo-casos-prueba.md` |
| Evidencia | ¿Cómo demuestro lo que ocurrió? | capturas, resultados, logs sanitizados y archivos generados |
| Informe | ¿Qué pasó en la corrida y se recomienda liberar? | se prepara al finalizar la ejecución |

## 2. Antes de comenzar

Complete esta ficha:

| Dato | Valor |
|---|---|
| Versión de SICAFIN | |
| Commit | |
| Fecha de inicio | |
| Responsable QA | |
| Ambiente | QA / Staging |
| Windows/arquitectura | |
| Ruta de evidencia | |
| Alcance de la corrida | Smoke / dirigida / completa / UAT |

No inicie la corrida formal si no puede identificar exactamente qué versión está probando.

## 3. Preparar el ambiente QA

1. Cierre cualquier instancia previa de SICAFIN.
2. Configure `SICAFIN_ENVIRONMENT=QA`.
3. Proporcione claves exclusivas de QA mediante variables de entorno.
4. Confirme que se utiliza `sicafin-qa.db`, nunca la base productiva.
5. Prepare los usuarios y datos sintéticos descritos en el catálogo.
6. Registre la fecha operativa y el estado inicial de saldos/periodos.
7. Compruebe que existe espacio para evidencia y respaldos.

Nunca coloque claves en capturas, documentos, comandos versionados o reportes de defectos.

## 4. Comprobar la versión antes de las pruebas manuales

Ejecute desde la raíz del repositorio:

```powershell
dotnet build SICAFIN.sln
dotnet test SICAFIN.Tests/SICAFIN.Tests.csproj --nologo -v q
```

Para cobertura:

```powershell
dotnet test SICAFIN.Tests/SICAFIN.Tests.csproj `
  --settings coverlet.runsettings `
  --collect:"XPlat Code Coverage" `
  --results-directory ./TestResults
```

Registre:

- comando utilizado;
- hora de inicio y fin;
- total aprobado, fallido, omitido y duración;
- ubicación del resultado original;
- cualquier diferencia respecto de la línea base.

Si build o suite completa fallan, la versión no cumple el criterio de entrada. Registre el bloqueo; no maquille la corrida continuando como si estuviera aprobada.

## 5. Elegir qué casos ejecutar

| Tipo de corrida | Cuándo | Selección mínima |
|---|---|---|
| Smoke | cada nueva compilación candidata | login, una consulta, una operación controlada, reporte y cierre |
| Dirigida | después de un cambio o corrección | casos del componente cambiado + dependencias + P0 relacionados |
| Regresión crítica | antes de integrar/liberar | todos los casos P0 del catálogo |
| Completa | versión candidata | P0, P1, no funcionales y recorridos manuales |
| UAT | antes de producción | escenarios acordados y ejecutados por usuarios de negocio |

No elija únicamente los casos que probablemente pasarán. La selección se justifica por impacto y riesgo.

## 6. Ejecutar correctamente un caso

Para cada caso:

1. Lea la traza y confirme qué comportamiento comprueba.
2. Prepare exactamente las precondiciones.
3. Registre saldos, estados o conteos iniciales cuando sea una operación financiera.
4. Ejecute los pasos sin improvisar acciones adicionales.
5. Compare cada resultado observable con el esperado.
6. Registre el estado real.
7. Adjunte evidencia suficiente.
8. Restaure o reinicie los datos si el siguiente caso requiere aislamiento.

Estados permitidos:

- **Aprobado:** todos los resultados esperados se observaron.
- **Fallido:** al menos un resultado fue diferente.
- **Bloqueado:** una dependencia impidió ejecutar; no equivale a aprobado.
- **No aplica:** existe una razón documentada y aprobada.
- **No ejecutado:** todavía no se realizó.

## 7. Guardar evidencias profesionales

Nombre recomendado:

```text
<caso>-<paso>-<descripcion>-<AAAA-MM-DD>.<extensión>
```

Ejemplo:

```text
CP-AHO-002-P04-asiento-balanceado-2026-10-29.png
```

Una evidencia debe mostrar o registrar:

- ID del caso;
- versión y ambiente;
- dato de entrada relevante;
- resultado observable;
- fecha/ejecutor;
- estado previo y posterior cuando existe dinero o cambio de estado.

Oculte contraseñas, claves, tokens y datos personales. Una captura del mensaje final no demuestra por sí sola que saldos y contabilidad quedaron correctos.

## 8. Reportar un defecto

Utilice esta estructura:

```markdown
# DEF-<NNN> — Título breve y observable

- Versión/commit:
- Ambiente:
- Caso relacionado:
- Severidad: S1 / S2 / S3 / S4
- Prioridad: P1 / P2 / P3 / P4
- Frecuencia: siempre / intermitente / una vez

## Precondiciones

## Pasos para reproducir
1.

## Resultado esperado

## Resultado actual

## Impacto

## Evidencia

## Datos adicionales sanitizados
```

El título debe describir el problema, por ejemplo: “El retiro rechazado reduce el saldo disponible”. Evite títulos como “No funciona”.

QA mantiene el defecto abierto hasta verificar la corrección en una nueva versión y ejecutar la regresión relacionada.

## 9. Reunión diaria breve de QA

Responda en 10–15 minutos:

1. ¿Qué casos se ejecutaron y con qué resultado?
2. ¿Qué defectos S1/S2 existen?
3. ¿Qué está bloqueado y quién puede resolverlo?
4. ¿Qué riesgo se probará a continuación?
5. ¿La fecha de liberación sigue siendo viable según evidencia?

## 10. Cerrar una corrida

Prepare un resumen:

| Métrica | Resultado |
|---|---|
| Casos planificados | |
| Aprobados | |
| Fallidos | |
| Bloqueados | |
| No ejecutados | |
| P0 aprobados / total P0 | |
| P1 aprobados / total P1 | |
| Defectos S1 abiertos | |
| Defectos S2 abiertos | |
| Riesgos aceptados | |

La conclusión debe ser una de estas:

- **Aprobado**.
- **Aprobado con riesgos aceptados**.
- **Rechazado**.

Explique la decisión utilizando los criterios del Plan Maestro. No decida solo por el porcentaje general.

## 11. Primer ciclo recomendado para aprender

Realice un ensayo controlado con cinco casos:

1. CP-SEG-001 — inicio de sesión válido.
2. CP-SEG-004 — autorización denegada.
3. CP-CAJ-001 — operación sin turno.
4. CP-AHO-002 — depósito contabilizado.
5. CP-CON-001 — asiento descuadrado.

El objetivo del ensayo es practicar preparación, ejecución, evidencia y reporte. No se considera todavía certificación de una versión completa.

## 12. Definición de una buena ejecución QA

Una ejecución es profesional cuando otra persona puede reconstruir:

- qué versión se probó;
- qué requisito/riesgo cubrió cada caso;
- qué datos y precondiciones se usaron;
- qué ocurrió realmente;
- dónde está la evidencia;
- qué defectos permanecen;
- por qué se aprobó o rechazó la versión.

Si esa reconstrucción depende de la memoria del ejecutor, la evidencia está incompleta.
