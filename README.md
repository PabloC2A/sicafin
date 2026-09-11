# SICAFIN

Sistema Contable Financiero para Cajas de Ahorro.

SICAFIN es una aplicacion de escritorio para cajas de ahorro ecuatorianas. Toma como referencia funcional y conceptual a Apache Fineract, pero implementa un dominio reducido en C#/.NET con Clean Architecture.

## Estado actual

- Build 0 errores/warnings; tests **306/306** (`dotnet test SICAFIN.Tests`).
- 5 migraciones EF Core al día (`Inicial`, `Fase5`, `FaseD3Mora`, `FaseD4Cartera`, `FaseD6Cierre`); sin cambios pendientes del modelo.
- 157 comandos/consultas con manejador; 49 registros en DI; MediatR cableado al ensamblado de Application (conectores listos para la UI).
- Plataforma: **.NET 10.0** (`net10.0`) con **C# 14** (`<LangVersion>latest</LangVersion>`).
- Paquetes al día: Avalonia 12.1.2, EF Core 10.0.12, QuestPDF 2026.8.0, ClosedXML 0.105.1, xunit 2.9.3, NSubstitute 6.2.0.
- Fases de endurecimiento del dominio completadas (F-D1 a F-D6): colecciones `IReadOnlyList`, dinero en `decimal` puro con `AwayFromZero`, mora con base configurable 360/365, garante que amortiza, reestructura con foto histórica, RUC de personas naturales y jurídicas, fecha valor en movimientos.
- Desktop con 10 pantallas (tablero, ventanilla, socios, colocaciones, captaciones, aportes, contabilidad, seguridad, turno, login); capa congelada durante las fases de backend.

## Objetivo del MVP

- Gestionar clientes (ficha, identificadores, direcciones, familiares, cargos).
- **Multiusuario**: sesión local, roles (Administrador/Gerente/Contador/Cajero) y auditoría por usuario.
- Padrón operativo: alta con validación de cédula y RUC (naturales y jurídicas), ficha y aprobación/rechazo desde ventanilla; sucursales sin ciclos.
- Configurar productos de ahorro, crédito (con base de mora 360/365) y aportes.
- Administrar cuentas de ahorro (depósitos, retiros, interés base 365, cargos, retención SRI, fecha valor) y certificados de aportación (dividendo con movimiento de pago).
- Registrar solicitudes, aprobaciones con día hábil, desembolsos y pagos de crédito.
- Generar amortización francesa en decimal puro; cobrar con imputación mora → cargos → interés → capital, excedente a favor del socio, y revertir el último pago (cargos en LIFO).
- Pliego de cargos del crédito con asiento separado; calificación de mora A1–E (rango abierto incluido) con pausa y provisión mensual de asiento único.
- Reestructura 4-ojos con regeneración de tabla y foto de cuotas retiradas; garante que amortiza deuda y prenda con avalúo/cobertura; excedentes de asamblea prorrateados; buzón, historial de oficial y buró.
- Operar ventanilla: cajas, turnos con fondo, movimientos y cierre con diferencia.
- Registrar contabilidad de doble partida (plan SEPS 63 cuentas, 22 mapeos) manual y automática por operación, con período, reversos, candado por agencia+fecha y libro de auditoría.
- Ventanilla operativa (turno con cajero), cobro de cartera con tabla y PDF, libreta de ahorros, reportes PDF/XLSX y respaldo del libro.
- Emitir reportes financieros y contables: libro diario, balance, cartera vencida y tabla de amortización (PDF/XLSX).

## Arquitectura

```text
SICAFIN.Desktop
        |
SICAFIN.Application
        |
SICAFIN.Domain
        ^
SICAFIN.Infrastructure
```

## Principios

- El dominio no depende de Avalonia, EF Core, SQLite ni librerias de reportes.
- Las operaciones financieras se ejecutan mediante casos de uso.
- Las operaciones monetarias son atomicas y auditables (quién/qué/cuándo).
- Un asiento publicado no se edita; se revierte mediante una nueva operacion.
- El efectivo siempre pasa por un turno de caja abierto.
- La interfaz desktop consume Application y no accede directamente a la base de datos.
- Oficina única, USD, 2 decimales; sin datos legacy en el dominio.

## Documentacion

- [Convención de código](docs/00-convencion-codigo.md)
- [Arquitectura del MVP](docs/01-arquitectura-mvp.md)
- [Mapa Fineract a SICAFIN](docs/02-mapa-fineract-sicafin.md)
- [Análisis Fineract vs SICAFIN](docs/03-analisis-fineract-vs-sicafin.md)
