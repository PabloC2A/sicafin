# 04 — Referencia y Alineación con Apache Fineract

Este apartado documenta la correspondencia técnica, conceptual y funcional entre **Apache Fineract** (el estándar abierto líder mundial para core bancario y microfinanzas) y su implementación nativa en C# 14 / .NET 10 con Clean Architecture en **SICAFIN**.

---

## 1. Contexto de Interoperabilidad

Apache Fineract provee un modelo maduro y probado internacionalmente para carteras de crédito, captaciones de ahorro, contabilidad financiera y auditoría. SICAFIN adapta este modelo estándar al entorno regulatorio ecuatoriano de la **SEPS** y a las tecnologías más avanzadas del ecosistema .NET:

```text
┌────────────────────────────────────────────────────────┐
│             APACHE FINERACT (ESTÁNDAR CORE)            │
│  Modelos relacionales, tablas m_*, invariantes contables│
└───────────────────────────┬────────────────────────────┘
                            │ Traducción e ingeniería inversa
                            ▼
┌────────────────────────────────────────────────────────┐
│                 SICAFIN (.NET 10 / C# 14)              │
│  Clean Architecture, DDD Rico, Inmutabilidad, EF Core  │
└────────────────────────────────────────────────────────┘
```

---

## 2. Documentos en esta Sección

1. **[01. Mapa Conceptual: Apache Fineract a SICAFIN](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/04-referencia-fineract/01-mapa-conceptual-fineract.md)**:
   Tabla exhaustiva de equivalencias entre tablas/servicios de Fineract (`m_client`, `m_loan`, `m_savings_account`, `m_acc_gl_journal_entry`, etc.) y las entidades, agregados y contratos de SICAFIN, además de invariantes de negocio heredados.

2. **[02. Análisis Comparativo: Fineract Client vs SICAFIN Cliente / Socio](file:///c:/Users/Pablo/Desktop/dev_sicafin/SICAFIN/docs/04-referencia-fineract/02-analisis-cliente-socio.md)**:
   Comparativa detallada de capacidades, identificadores legales con algoritmo de Cédula/RUC ecuatoriano, ciclo de vida con métodos verbo y auditoría de transiciones.

3. **[05. Trazabilidad de reglas](05-trazabilidad-de-reglas.md)**:
   Qué referencia tenía cada comentario del código y de las pruebas antes de retirarlas, para rastrear el origen de una regla o de un valor esperado.
