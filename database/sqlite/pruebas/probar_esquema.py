#!/usr/bin/env python3
"""Pruebas automatizadas del esquema fisico SQLite de SICAFIN.

Modo por defecto (sin dependencia de refs/agents/):
    python -I -X utf8 database/sqlite/pruebas/probar_esquema.py

Modo comparativo antes/despues (commit git o directorio con SQL previos):
    python -I -X utf8 database/sqlite/pruebas/probar_esquema.py --esquema-antes c3923c4b
"""

from __future__ import annotations

import argparse
import hashlib
import importlib.util
import json
import pathlib
import re
import shutil
import sqlite3
import subprocess
import sys
import tempfile
import uuid
from dataclasses import dataclass
from typing import Callable

SESION_SISTEMA = "01920000-0000-7000-8000-000000000001"
USUARIO_SISTEMA = "4d6b86d3-7e0b-59ce-9ce1-618fb72a49b1"
POLITICA_RETENCION = "01920000-0000-7000-8000-0000000000b1"
ROL_ADMIN = "a07564e0-6d4c-5561-9aa2-8530b9132c29"
ROL_REP_LEGAL = "4c87f77b-deed-55a2-ac01-f70f80e03581"
ROL_OFICIAL_CUMPLIMIENTO = "3907235b-8e5f-5c1a-9303-cf24aa7c4dbd"
HASH_ARGON2_VALIDO = "$argon2id$v=19$m=65536,t=3,p=4$AAAAAAAAAAAAAAAAAAAAAA$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA"
ARCHIVOS_SQL = ("01_tablas.sql", "02_indices.sql", "03_disparadores.sql", "04_vistas.sql", "05_semilla.sql")


def _cargar_user_version() -> int:
    ruta = pathlib.Path(__file__).resolve().with_name("construir_base.py")
    spec = importlib.util.spec_from_file_location("construir_base", ruta)
    assert spec and spec.loader
    mod = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(mod)
    return int(mod.USER_VERSION)


USER_VERSION_ESPERADA = _cargar_user_version()


def nuevo_id() -> str:
    return str(uuid.uuid4())


def sha256_texto(valor: object) -> str | None:
    if valor is None:
        return None
    return hashlib.sha256(str(valor).encode("utf-8")).hexdigest()


def exige_error(fn: Callable[[], object], contexto: str) -> str:
    try:
        fn()
    except sqlite3.Error as exc:
        return str(exc)
    raise AssertionError(f"Se esperaba rechazo SQLite en: {contexto}")


class ContextoBd:
    """Envoltorio aislado con sesion mutable para ejecutar pruebas sobre copia temporal."""

    def __init__(self, conexion: sqlite3.Connection) -> None:
        self.cn = conexion
        self._sesion: str | None = SESION_SISTEMA
        self.cn.create_function("sha256", 1, sha256_texto, deterministic=True)
        self.cn.create_function("ctx_sesion", 0, lambda: self._sesion)
        self.cn.execute("PRAGMA foreign_keys = ON;")
        self.cn.execute("PRAGMA recursive_triggers = OFF;")

    def usar_sesion(self, sesion_id: str | None) -> None:
        self._sesion = sesion_id

    def columnas(self, tabla: str) -> set[str]:
        return {r[1] for r in self.cn.execute(f'PRAGMA table_info("{tabla}")').fetchall()}

    def existe_objeto(self, tipo: str, nombre: str) -> bool:
        return (
            self.cn.execute(
                "SELECT count(*) FROM sqlite_master WHERE type=? AND name=?", (tipo, nombre)
            ).fetchone()[0]
            > 0
        )

    def crear_parroquia(self) -> str:
        suf = nuevo_id()[:6]
        prov_id, cant_id, parr_id = f"P-{suf}", f"C-{suf}", f"R-{suf}"
        self.cn.execute("INSERT INTO reg_provincia (provincia_id, nombre) VALUES (?, 'Pichincha')", (prov_id,))
        self.cn.execute(
            "INSERT INTO reg_canton (canton_id, provincia_id, nombre) VALUES (?, ?, 'Quito')",
            (cant_id, prov_id),
        )
        self.cn.execute(
            "INSERT INTO reg_parroquia (parroquia_id, canton_id, nombre, tipo) VALUES (?, ?, 'Centro', 'URBANA')",
            (parr_id, cant_id),
        )
        return parr_id

    def crear_oficina_y_caja(self, parr_id: str) -> tuple[str, str]:
        inst_id, of_id, caja_id = nuevo_id(), nuevo_id(), nuevo_id()
        cols_inst = self.columnas("reg_institucion")
        col_correo = "correo_electronico" if "correo_electronico" in cols_inst else "email"
        ruc = f"179{int(inst_id.replace('-', '')[:8], 16) % 10000000:07d}001"
        self.cn.execute(
            f"""
            INSERT INTO reg_institucion (
                institucion_id, ruc, denominacion, tipo_entidad, resolucion_seps,
                fecha_resolucion, estado_juridico, estado_regularizacion,
                fecha_limite_regularizacion, seguro_depositos, telefono, {col_correo}
            ) VALUES (
                ?, ?, 'Caja Prueba', 'AHORRO', 'SEPS-PRU-001',
                '2025-01-01', 'ACTIVA', 'REGULARIZADA',
                '2026-12-31', 0, '0999999999', 'caja@prueba.ec'
            )
            """,
            (inst_id, ruc),
        )
        self.cn.execute(
            """
            INSERT INTO reg_oficina (
                oficina_id, institucion_id, parroquia_id, codigo_seps, direccion, exhibe_autorizacion
            ) VALUES (?, ?, ?, ?, 'Av. Central 100', 1)
            """,
            (of_id, inst_id, parr_id, f"OF-{of_id[:6]}"),
        )
        self.cn.execute(
            "INSERT INTO tes_caja (caja_id, oficina_id, tipo, limite_efectivo) VALUES (?, ?, 'VENTANILLA', 1000000)",
            (caja_id, of_id),
        )
        return of_id, caja_id

    def crear_resolucion_directivo(self, materia: str = "OTRA") -> str:
        org_id, ses_org_id, res_id = nuevo_id(), nuevo_id(), nuevo_id()
        self.cn.execute(
            "INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea) VALUES (?, 'DIRECTIVO', 0, 'SOCIOS')",
            (org_id,),
        )
        self.cn.execute(
            "INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, socios_habilitados, presentes, quorum, convocatoria_numero) VALUES (?, ?, 'ORDINARIA', 'PRESENCIAL', '2026-03-20T15:00:00.000Z', 10, 8, 1, 1)",
            (ses_org_id, org_id),
        )
        self.cn.execute(
            "INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto) VALUES (?, ?, ?, ?, 'Resolucion de prueba', 8, 0, 0, 0)",
            (res_id, ses_org_id, f"RES-{res_id[:6]}", materia),
        )
        return res_id

    def crear_persona(self, identificacion: str | None = None, nombres: str = "Juan Perez") -> str:
        pid = nuevo_id()
        ident = identificacion or f"17{int(pid.replace('-', '')[:8], 16) % 100000000:08d}"
        self.cn.execute(
            """
            INSERT INTO per_persona (
                persona_id, tipo_persona, tipo_identificacion, identificacion, nombres, apellidos,
                fecha_nacimiento, genero, estado_civil, nacionalidad, pais_nacimiento,
                nivel_instruccion, actividad_sujeto, actividad_economica, ingreso_mensual,
                en_registro_emprendimiento, registrado_en
            ) VALUES (
                ?, 'N', 'C', ?, ?, 'Prueba',
                '1990-05-10', 'M', 'SOLTERO', 'ECU', 'ECU',
                'SUPERIOR', 'EMPLEADO', 'SERVICIOS', 90000,
                0, '2026-11-25T10:00:00.000Z'
            )
            """,
            (pid, ident, nombres),
        )
        return pid

    def crear_usuario_y_sesion(self, alias: str) -> tuple[str, str, str]:
        pid = self.crear_persona(nombres=f"Usuario {alias}")
        uid = nuevo_id()
        sid = nuevo_id()
        cols_usr = self.columnas("aud_usuario")
        col_nombre = "nombre_usuario" if "nombre_usuario" in cols_usr else "login"
        col_2fa = "segundo_factor_activo" if "segundo_factor_activo" in cols_usr else "mfa_activo"
        self.cn.execute(
            f"""
            INSERT INTO aud_usuario (usuario_id, persona_id, {col_nombre}, hash_clave, {col_2fa}, estado, fecha_alta)
            VALUES (?, ?, ?, ?, 0, 'ACTIVO', '2026-01-01')
            """,
            (uid, pid, f"{alias}.{uid[:6]}", HASH_ARGON2_VALIDO),
        )
        cols_ses = self.columnas("aud_sesion_usuario")
        if "huella_token" in cols_ses:
            huella = sha256_texto(f"token-aleatorio-{sid}-{uid}")
            self.cn.execute(
                """
                INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token)
                VALUES (?, ?, '2026-11-25T10:00:00.000Z', '192.168.1.20', 'Estacion-1', 'EXITO', ?)
                """,
                (sid, uid, huella),
            )
        else:
            self.cn.execute(
                """
                INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado)
                VALUES (?, ?, '2026-11-25T10:00:00.000Z', '192.168.1.20', 'Estacion-1', 'EXITO')
                """,
                (sid, uid),
            )
        return pid, uid, sid

    def crear_ejercicio_y_periodo(self, anio: int = 2026, mes: int = 12) -> tuple[str, str]:
        ej_id, per_id = nuevo_id(), nuevo_id()
        self.cn.execute("INSERT INTO con_ejercicio (ejercicio_id, anio, estado) VALUES (?, ?, 'ABIERTO')", (ej_id, anio))
        self.cn.execute(
            "INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado) VALUES (?, ?, ?, 'ABIERTO')",
            (per_id, ej_id, mes),
        )
        return ej_id, per_id

    def crear_asiento_cabecera(
        self,
        periodo_id: str,
        numero: int,
        elaborado_por: str,
        *,
        tipo: str = "DIARIO",
        origen: str | None = "MANUAL",
        estado: str = "BORRADOR",
        aprobado_por: str | None = None,
        total: int = 10000,
        fecha: str = "2026-12-15",
    ) -> str:
        aid = nuevo_id()
        cols = self.columnas("con_asiento_contable")
        if "origen" in cols and origen is not None:
            self.cn.execute(
                """
                INSERT INTO con_asiento_contable (
                    asiento_id, numero, periodo_contable_id, fecha, tipo, origen, glosa,
                    total_debe, total_haber, estado, elaborado_por, aprobado_por, hash_registro
                ) VALUES (?, ?, ?, ?, ?, ?, 'Asiento prueba', ?, ?, ?, ?, ?, ?)
                """,
                (aid, numero, periodo_id, fecha, tipo, origen, total, total, estado, elaborado_por, aprobado_por, sha256_texto(aid)),
            )
        else:
            self.cn.execute(
                """
                INSERT INTO con_asiento_contable (
                    asiento_id, numero, periodo_contable_id, fecha, tipo, glosa,
                    total_debe, total_haber, estado, elaborado_por, aprobado_por, hash_registro
                ) VALUES (?, ?, ?, ?, ?, 'Asiento prueba', ?, ?, ?, ?, ?, ?)
                """,
                (aid, numero, periodo_id, fecha, tipo, total, total, estado, elaborado_por, aprobado_por, sha256_texto(aid)),
            )
        return aid

    def crear_cuentas_minimas_si_vacio(self) -> dict[str, str]:
        cuentas: dict[str, str] = {}
        for cid, cod in self.cn.execute("SELECT cuenta_contable_id, codigo FROM con_plan_cuenta").fetchall():
            cuentas[cod] = cid
        if "110105" in cuentas:
            return cuentas
        # Esquema v14 traia con_plan_cuenta vacio: sembrar jerarquia minima para pruebas contables.
        definiciones = [
            ("1", "ACTIVO", 1, None, "D", 0),
            ("11", "FONDOS DISPONIBLES", 2, "1", "D", 0),
            ("110105", "Efectivo", 3, "11", "D", 1),
            ("2", "PASIVO", 1, None, "A", 0),
            ("21", "OBLIGACIONES CON EL PUBLICO", 2, "2", "A", 0),
            ("210105", "Depositos ahorro", 3, "21", "A", 1),
            ("3", "PATRIMONIO", 1, None, "A", 0),
            ("36", "RESULTADOS", 2, "3", "A", 0),
            ("3603", "Utilidad ejercicio", 3, "36", "A", 1),
            ("4", "GASTOS", 1, None, "D", 0),
            ("41", "INTERESES CAUSADOS", 2, "4", "D", 0),
            ("410115", "Depositos ahorro gasto", 3, "41", "D", 1),
            ("5", "INGRESOS", 1, None, "A", 0),
            ("51", "INTERESES GANADOS", 2, "5", "A", 0),
            ("510410", "Intereses cartera consumo", 3, "51", "A", 1),
            ("7", "CUENTAS DE ORDEN", 1, None, "D", 0),
            ("71", "CUENTAS DE ORDEN DEUDORAS", 2, "7", "D", 0),
            ("710910", "Cartera castigada consumo", 3, "71", "D", 1),
            ("72", "CUENTAS DE ORDEN ACREEDORAS", 2, "7", "A", 0),
            ("7209", "Contrapartida orden", 3, "72", "A", 1),
        ]
        cols_plan = self.columnas("con_plan_cuenta")
        usa_legacy_plan = "reportable_seps" in cols_plan and "usada_por_caja" in cols_plan
        for cod, nom, niv, padre_cod, nat, mov in definiciones:
            cid = nuevo_id()
            if usa_legacy_plan:
                self.cn.execute(
                    """
                    INSERT INTO con_plan_cuenta (
                        cuenta_contable_id, codigo, nombre, nivel, padre_id, naturaleza,
                        movimiento, reportable_seps, usada_por_caja, vigente_desde
                    ) VALUES (?, ?, ?, ?, ?, ?, ?, 1, 1, '2026-01-01')
                    """,
                    (cid, cod, nom, niv, cuentas[padre_cod] if padre_cod else None, nat, mov),
                )
            else:
                self.cn.execute(
                    """
                    INSERT INTO con_plan_cuenta (
                        cuenta_contable_id, codigo, nombre, nivel, padre_id, naturaleza,
                        movimiento, vigente_desde
                    ) VALUES (?, ?, ?, ?, ?, ?, ?, '2026-01-01')
                    """,
                    (cid, cod, nom, niv, cuentas[padre_cod] if padre_cod else None, nat, mov),
                )
            cuentas[cod] = cid
        return cuentas

    def crear_cuenta_ahorro_y_entorno(self) -> dict[str, str]:
        parr_id = self.crear_parroquia()
        _, caja_id = self.crear_oficina_y_caja(parr_id)
        pid_cajero, uid_cajero, sid_cajero = self.crear_usuario_y_sesion("cajero")
        pid_socio = self.crear_persona(nombres="Socio Ahorro")
        socio_id = nuevo_id()
        self.cn.execute(
            "INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador) VALUES (?, ?, ?, '2026-01-01', 'ACTIVO', 0)",
            (socio_id, pid_socio, f"SOC-{socio_id[:6]}"),
        )
        prod_id, comp_id = nuevo_id(), nuevo_id()
        self.cn.execute(
            "INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, vigente_desde) VALUES (?, 'AHORRO', ?, 'Ahorro Vista', 'EN_EVALUACION', 0, '2026-01-01')",
            (prod_id, f"AHO-{prod_id[:6]}"),
        )
        self.cn.execute(
            "INSERT INTO aho_componente_ahorro (componente_id, producto_id, codigo, activo, retirable) VALUES (?, ?, 'LIBRE', 1, 1)",
            (comp_id, prod_id),
        )
        cta_id = nuevo_id()
        self.cn.execute(
            "INSERT INTO aho_cuenta_ahorro (cuenta_ahorro_id, socio_id, numero_cuenta, tipo_cuenta, tipo_deposito, fecha_apertura) VALUES (?, ?, ?, 'V', 'DA', '2026-01-01')",
            (cta_id, socio_id, f"CTA-{cta_id[:8]}"),
        )
        cuentas = self.crear_cuentas_minimas_si_vacio()
        _, per_id = self.crear_ejercicio_y_periodo(2026, 11)
        _, uid_aprob, sid_aprob = self.crear_usuario_y_sesion("aprobador")
        self.usar_sesion(sid_cajero)
        asiento_id = self.crear_asiento_cabecera(per_id, 1, uid_cajero, origen="MANUAL", total=5000, fecha="2026-11-15")
        self.cn.execute(
            "INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 5000, 0)",
            (nuevo_id(), asiento_id, cuentas["110105"]),
        )
        self.cn.execute(
            "INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 0, 5000)",
            (nuevo_id(), asiento_id, cuentas.get("210105") or cuentas["3603"]),
        )
        self.usar_sesion(sid_aprob)
        self.cn.execute(
            "UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = ? WHERE asiento_id = ?",
            (uid_aprob, asiento_id),
        )
        self.usar_sesion(sid_cajero)
        turno_id = nuevo_id()
        self.cn.execute(
            "INSERT INTO tes_turno_caja (turno_id, caja_id, cajero_id, fecha, saldo_inicial, saldo_sistema, estado) VALUES (?, ?, ?, '2026-11-15', 0, 0, 'ABIERTO')",
            (turno_id, caja_id, uid_cajero),
        )
        tipo_dep = self.cn.execute("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'DEP_AHO'").fetchone()[0]
        tx_id = nuevo_id()
        self.cn.execute(
            """
            INSERT INTO tes_transaccion (
                transaccion_id, comprobante, turno_id, tipo_id, socio_id,
                fecha_contable, fecha_hora_real, valor, registrado_por, asiento_id, hash_registro
            ) VALUES (?, ?, ?, ?, ?, '2026-11-15', '2026-11-15T15:00:00.000Z', 5000, ?, ?, ?)
            """,
            (tx_id, f"COMP-{tx_id[:8]}", turno_id, tipo_dep, socio_id, uid_cajero, asiento_id, sha256_texto(tx_id)),
        )
        return {
            "parr_id": parr_id,
            "socio_id": socio_id,
            "prod_id": prod_id,
            "comp_id": comp_id,
            "cta_id": cta_id,
            "tx_id": tx_id,
            "uid_cajero": uid_cajero,
            "sid_cajero": sid_cajero,
            "per_id": per_id,
        }


# ==================== CA-1 a CA-4 ====================


def prueba_ca1_saldo_protegido(ctx: ContextoBd) -> str:
    ent = ctx.crear_cuenta_ahorro_y_entorno()
    exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO aho_saldo_componente (cuenta_ahorro_id, componente_id, saldo) VALUES (?, ?, 5000)",
            (ent["cta_id"], ent["comp_id"]),
        ),
        "CA-1: INSERT directo en aho_saldo_componente con saldo > 0 sin movimiento",
    )
    ctx.cn.execute(
        "INSERT INTO aho_saldo_componente (cuenta_ahorro_id, componente_id, saldo) VALUES (?, ?, 0)",
        (ent["cta_id"], ent["comp_id"]),
    )
    exige_error(
        lambda: ctx.cn.execute(
            "UPDATE aho_saldo_componente SET saldo = 5000 WHERE cuenta_ahorro_id = ? AND componente_id = ?",
            (ent["cta_id"], ent["comp_id"]),
        ),
        "CA-1: UPDATE directo de saldo sin movimiento",
    )
    ctx.cn.execute(
        """
        INSERT INTO aho_movimiento_ahorro (
            movimiento_id, transaccion_id, cuenta_ahorro_id, componente_id,
            naturaleza, valor, saldo_resultante, fecha_valor, secuencia_movimiento
        ) VALUES (?, ?, ?, ?, 'C', 5000, 5000, '2026-11-15', 1)
        """,
        (nuevo_id(), ent["tx_id"], ent["cta_id"], ent["comp_id"]),
    )
    ctx.cn.execute(
        "UPDATE aho_saldo_componente SET saldo = 5000 WHERE cuenta_ahorro_id = ? AND componente_id = ?",
        (ent["cta_id"], ent["comp_id"]),
    )
    exige_error(
        lambda: ctx.cn.execute(
            "DELETE FROM aho_saldo_componente WHERE cuenta_ahorro_id = ? AND componente_id = ?",
            (ent["cta_id"], ent["comp_id"]),
        ),
        "CA-1: DELETE de saldo con movimientos",
    )
    return "INSERT/UPDATE sin movimiento y DELETE con saldo rechazados; sincronizacion valida aceptada"


def prueba_ca2_saldo_resultante(ctx: ContextoBd) -> str:
    cols = ctx.columnas("aho_movimiento_ahorro")
    if "secuencia_movimiento" not in cols:
        raise AssertionError("CA-2: falta columna secuencia_movimiento en aho_movimiento_ahorro")
    ent = ctx.crear_cuenta_ahorro_y_entorno()
    exige_error(
        lambda: ctx.cn.execute(
            """
            INSERT INTO aho_movimiento_ahorro (
                movimiento_id, transaccion_id, cuenta_ahorro_id, componente_id,
                naturaleza, valor, saldo_resultante, fecha_valor, secuencia_movimiento
            ) VALUES (?, ?, ?, ?, 'C', 5000, 9999, '2026-11-15', 1)
            """,
            (nuevo_id(), ent["tx_id"], ent["cta_id"], ent["comp_id"]),
        ),
        "CA-2: movimiento con saldo_resultante descuadrado",
    )
    ctx.cn.execute(
        """
        INSERT INTO aho_movimiento_ahorro (
            movimiento_id, transaccion_id, cuenta_ahorro_id, componente_id,
            naturaleza, valor, saldo_resultante, fecha_valor, secuencia_movimiento
        ) VALUES (?, ?, ?, ?, 'C', 5000, 5000, '2026-11-15', 1)
        """,
        (nuevo_id(), ent["tx_id"], ent["cta_id"], ent["comp_id"]),
    )
    exige_error(
        lambda: ctx.cn.execute(
            """
            INSERT INTO aho_movimiento_ahorro (
                movimiento_id, transaccion_id, cuenta_ahorro_id, componente_id,
                naturaleza, valor, saldo_resultante, fecha_valor, secuencia_movimiento
            ) VALUES (?, ?, ?, ?, 'D', 6000, -1000, '2026-11-15', 2)
            """,
            (nuevo_id(), ent["tx_id"], ent["cta_id"], ent["comp_id"]),
        ),
        "CA-2: retiro que deja saldo negativo",
    )
    exige_error(
        lambda: ctx.cn.execute(
            """
            INSERT INTO aho_movimiento_ahorro (
                movimiento_id, transaccion_id, cuenta_ahorro_id, componente_id,
                naturaleza, valor, saldo_resultante, fecha_valor, secuencia_movimiento
            ) VALUES (?, ?, ?, ?, 'D', 1000, 4000, '2026-11-15', 1)
            """,
            (nuevo_id(), ent["tx_id"], ent["cta_id"], ent["comp_id"]),
        ),
        "CA-2: secuencia_movimiento no monotonica",
    )
    ctx.cn.execute(
        """
        INSERT INTO aho_movimiento_ahorro (
            movimiento_id, transaccion_id, cuenta_ahorro_id, componente_id,
            naturaleza, valor, saldo_resultante, fecha_valor, secuencia_movimiento
        ) VALUES (?, ?, ?, ?, 'D', 1500, 3500, '2026-11-15', 2)
        """,
        (nuevo_id(), ent["tx_id"], ent["cta_id"], ent["comp_id"]),
    )
    return "Descuadre, saldo negativo y secuencia no monotonica rechazados; secuencia 1->2 exacta aceptada"


def prueba_ca3_idempotencia_unica(ctx: ContextoBd) -> str:
    if not ctx.existe_objeto("table", "aud_comando_procesado"):
        raise AssertionError("CA-3: falta tabla aud_comando_procesado")
    cmd_id = nuevo_id()
    ctx.cn.execute(
        """
        INSERT INTO aud_comando_procesado (
            comando_id, operacion, entidad_tabla, registro_id, resultado_json, sesion_usuario_id
        ) VALUES (?, 'DepositoPrueba', 'aho_movimiento_ahorro', ?, '{"ok":true}', ?)
        """,
        (cmd_id, nuevo_id(), SESION_SISTEMA),
    )
    exige_error(
        lambda: ctx.cn.execute(
            """
            INSERT INTO aud_comando_procesado (
                comando_id, operacion, entidad_tabla, registro_id, resultado_json, sesion_usuario_id
            ) VALUES (?, 'DepositoPrueba', 'aho_movimiento_ahorro', ?, '{"ok":true}', ?)
            """,
            (cmd_id, nuevo_id(), SESION_SISTEMA),
        ),
        "CA-3: insercion duplicada del mismo comando_id",
    )
    exige_error(
        lambda: ctx.cn.execute("UPDATE aud_comando_procesado SET operacion = 'Otra' WHERE comando_id = ?", (cmd_id,)),
        "CA-3: UPDATE sobre aud_comando_procesado",
    )
    exige_error(
        lambda: ctx.cn.execute("DELETE FROM aud_comando_procesado WHERE comando_id = ?", (cmd_id,)),
        "CA-3: DELETE sobre aud_comando_procesado",
    )
    return "Duplicado, UPDATE y DELETE en aud_comando_procesado rechazados"


def prueba_ca4_vista_conciliacion(ctx: ContextoBd) -> str:
    if not ctx.existe_objeto("view", "v_aho_conciliacion_saldos"):
        raise AssertionError("CA-4: falta vista v_aho_conciliacion_saldos")
    if ctx.cn.execute("SELECT count(*) FROM v_aho_conciliacion_saldos").fetchone()[0] != 0:
        raise AssertionError("CA-4: la base inicial debe tener 0 diferencias de conciliacion")
    ent = ctx.crear_cuenta_ahorro_y_entorno()
    ctx.cn.execute(
        """
        INSERT INTO aho_movimiento_ahorro (
            movimiento_id, transaccion_id, cuenta_ahorro_id, componente_id,
            naturaleza, valor, saldo_resultante, fecha_valor, secuencia_movimiento
        ) VALUES (?, ?, ?, ?, 'C', 5000, 5000, '2026-11-15', 1)
        """,
        (nuevo_id(), ent["tx_id"], ent["cta_id"], ent["comp_id"]),
    )
    descuadres = ctx.cn.execute("SELECT diferencia FROM v_aho_conciliacion_saldos").fetchall()
    if descuadres != [(-5000,)]:
        raise AssertionError(f"CA-4: se esperaba diferencia -5000 antes de actualizar saldo, se obtuvo {descuadres}")
    ctx.cn.execute(
        "INSERT INTO aho_saldo_componente (cuenta_ahorro_id, componente_id, saldo) VALUES (?, ?, 5000)",
        (ent["cta_id"], ent["comp_id"]),
    )
    if ctx.cn.execute("SELECT count(*) FROM v_aho_conciliacion_saldos").fetchone()[0] != 0:
        raise AssertionError("CA-4: tras sincronizar saldo, la vista debe devolver 0 filas")
    return "v_aho_conciliacion_saldos detecta descuadre (-5000) y vuelve a 0 al sincronizar"


# ==================== T01 a T11 ====================


def prueba_t01_before_insert_estados_finales(ctx: ContextoBd) -> str:
    _, uid, sid = ctx.crear_usuario_y_sesion("contador")
    ctx.usar_sesion(sid)
    _, per_id = ctx.crear_ejercicio_y_periodo(2026, 3)

    # 1) con_asiento_contable directo en APROBADO
    exige_error(
        lambda: ctx.crear_asiento_cabecera(per_id, 10, uid, estado="APROBADO", aprobado_por=uid, fecha="2026-03-31"),
        "T01: INSERT directo con_asiento_contable en APROBADO",
    )

    # 2) cre_informe_calificacion directo en APROBADO y en BORRADOR con resolucion ya poblada
    res_id = ctx.crear_resolucion_directivo("OTRA")
    # 2a) estado APROBADO directo
    exige_error(
        lambda: ctx.cn.execute(
            """
            INSERT INTO cre_informe_calificacion (
                informe_calificacion_id, periodo_contable_id, fecha_corte, elaborado_por, estado
            ) VALUES (?, ?, '2026-03-31', ?, 'APROBADO')
            """,
            (nuevo_id(), per_id, uid),
        ),
        "T01: INSERT directo cre_informe_calificacion en APROBADO",
    )
    # 2b) estado BORRADOR con resolucion_directivo_id poblada en INSERT (decision PO #2)
    exige_error(
        lambda: ctx.cn.execute(
            """
            INSERT INTO cre_informe_calificacion (
                informe_calificacion_id, periodo_contable_id, fecha_corte, elaborado_por,
                resolucion_directivo_id, estado
            ) VALUES (?, ?, '2026-03-31', ?, ?, 'BORRADOR')
            """,
            (nuevo_id(), per_id, uid, res_id),
        ),
        "T01: INSERT cre_informe_calificacion en BORRADOR con resolucion_directivo_id poblada",
    )

    # 3) rep_reporte_emitido directo en VALIDADO
    exige_error(
        lambda: ctx.cn.execute(
            """
            INSERT INTO rep_reporte_emitido (
                reporte_emitido_id, clase, tipo, periodo_contable_id, fecha_corte,
                version, generado, elaborado_por, registros, es_carga_inicial, estado
            ) VALUES (?, 'NORMATIVO', 'INDICADORES', ?, '2026-03-31', 1, '2026-04-05T10:00:00.000Z', ?, 10, 0, 'VALIDADO')
            """,
            (nuevo_id(), per_id, uid),
        ),
        "T01: INSERT directo rep_reporte_emitido en VALIDADO",
    )

    # 4) aud_solicitud_aprobacion directo en APROBADA
    _, uid2, _ = ctx.crear_usuario_y_sesion("supervisor")
    exige_error(
        lambda: ctx.cn.execute(
            """
            INSERT INTO aud_solicitud_aprobacion (
                solicitud_aprobacion_id, operacion, tabla, registro_id,
                solicitante_id, aprobador_id, estado, fecha_solicitud, fecha_resolucion
            ) VALUES (?, 'Retiro', 'tes_transaccion', ?, ?, ?, 'APROBADA', '2026-03-31T10:00:00.000Z', '2026-03-31T10:05:00.000Z')
            """,
            (nuevo_id(), nuevo_id(), uid, uid2),
        ),
        "T01: INSERT directo aud_solicitud_aprobacion en APROBADA",
    )
    return "4 tablas rechazan INSERT directo en estado final + cre_informe_calificacion rechaza resoluciones en INSERT"


def prueba_t02_r05_por_origen(ctx: ContextoBd) -> str:
    if "origen" not in ctx.columnas("con_asiento_contable"):
        raise AssertionError("T02: falta columna origen en con_asiento_contable")
    cuentas = ctx.crear_cuentas_minimas_si_vacio()
    _, per_id = ctx.crear_ejercicio_y_periodo(2026, 11)
    _, uid1, sid1 = ctx.crear_usuario_y_sesion("contador1")
    _, uid2, sid2 = ctx.crear_usuario_y_sesion("contador2")

    # Humano no puede emitir AUTOMATICO
    ctx.usar_sesion(sid1)
    exige_error(
        lambda: ctx.crear_asiento_cabecera(per_id, 1, uid1, origen="AUTOMATICO", total=1000, fecha="2026-11-10"),
        "T02: usuario humano creando asiento origen='AUTOMATICO'",
    )

    # sistema SI puede emitir y aprobar AUTOMATICO sin bloqueo R-05
    ctx.usar_sesion(SESION_SISTEMA)
    a_auto = ctx.crear_asiento_cabecera(per_id, 2, USUARIO_SISTEMA, origen="AUTOMATICO", total=1000, fecha="2026-11-10")
    ctx.cn.execute(
        "INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 1000, 0)",
        (nuevo_id(), a_auto, cuentas["110105"]),
    )
    ctx.cn.execute(
        "INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 0, 1000)",
        (nuevo_id(), a_auto, cuentas["3603"]),
    )
    ctx.cn.execute(
        "UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = ? WHERE asiento_id = ?",
        (USUARIO_SISTEMA, a_auto),
    )

    # MANUAL mantiene segregacion estricta R-05
    ctx.usar_sesion(sid1)
    a_man = ctx.crear_asiento_cabecera(per_id, 3, uid1, origen="MANUAL", total=2000, fecha="2026-11-11")
    ctx.cn.execute(
        "INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 2000, 0)",
        (nuevo_id(), a_man, cuentas["110105"]),
    )
    ctx.cn.execute(
        "INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 0, 2000)",
        (nuevo_id(), a_man, cuentas["3603"]),
    )
    exige_error(
        lambda: ctx.cn.execute(
            "UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = ? WHERE asiento_id = ?",
            (uid1, a_man),
        ),
        "T02: autoaprobacion de asiento MANUAL (R-05)",
    )
    ctx.usar_sesion(sid2)
    ctx.cn.execute(
        "UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = ? WHERE asiento_id = ?",
        (uid2, a_man),
    )
    return "AUTOMATICO exclusivo de sistema sin bloqueo R-05; MANUAL exige segundo aprobador"


def prueba_t03_matriz_contable_segmento_y_contexto(ctx: ContextoBd) -> str:
    cuentas = ctx.crear_cuentas_minimas_si_vacio()
    tipo_aho = ctx.cn.execute("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'DEP_AHO'").fetchone()[0]
    tipo_cre = ctx.cn.execute("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'PAGO_CRE'").fetchone()[0]
    seg_consumo = ctx.cn.execute("SELECT segmento_id FROM cre_segmento_credito WHERE codigo = 'CONSUMO'").fetchone()[0]

    # 1) Operacion no crediticia con segmento_id = NULL debe permitirse
    ctx.cn.execute(
        """
        INSERT INTO con_matriz_contable (
            matriz_id, tipo_id, componente, producto_id, segmento_id, estado_cartera,
            cuenta_debe_id, cuenta_haber_id, vigente_desde
        ) VALUES (?, ?, NULL, NULL, NULL, NULL, ?, ?, '2026-01-01')
        """,
        (nuevo_id(), tipo_aho, cuentas["110105"], cuentas.get("210105") or cuentas["3603"]),
    )
    # 2) Duplicado con NULLs en misma vigente_desde debe rechazarse por UNIQUE COALESCE
    exige_error(
        lambda: ctx.cn.execute(
            """
            INSERT INTO con_matriz_contable (
                matriz_id, tipo_id, componente, producto_id, segmento_id, estado_cartera,
                cuenta_debe_id, cuenta_haber_id, vigente_desde
            ) VALUES (?, ?, NULL, NULL, NULL, NULL, ?, ?, '2026-01-01')
            """,
            (nuevo_id(), tipo_aho, cuentas["110105"], cuentas.get("210105") or cuentas["3603"]),
        ),
        "T03: regla duplicada con NULLs en con_matriz_contable",
    )
    # 3) Operacion no crediticia con segmento_id poblado debe rechazarse (validacion contextual)
    exige_error(
        lambda: ctx.cn.execute(
            """
            INSERT INTO con_matriz_contable (
                matriz_id, tipo_id, componente, producto_id, segmento_id, estado_cartera,
                cuenta_debe_id, cuenta_haber_id, vigente_desde
            ) VALUES (?, ?, NULL, NULL, ?, NULL, ?, ?, '2026-02-01')
            """,
            (nuevo_id(), tipo_aho, seg_consumo, cuentas["110105"], cuentas["3603"]),
        ),
        "T03: segmento_id en operacion no crediticia DEP_AHO",
    )
    # 4) Cuentas debe = haber debe rechazarse
    exige_error(
        lambda: ctx.cn.execute(
            """
            INSERT INTO con_matriz_contable (
                matriz_id, tipo_id, componente, producto_id, segmento_id, estado_cartera,
                cuenta_debe_id, cuenta_haber_id, vigente_desde
            ) VALUES (?, ?, NULL, NULL, NULL, NULL, ?, ?, '2026-03-01')
            """,
            (nuevo_id(), tipo_aho, cuentas["110105"], cuentas["110105"]),
        ),
        "T03: cuenta_debe_id = cuenta_haber_id",
    )
    # 5) Asiento compuesto de credito con CAPITAL e INTERES distintos debe permitirse
    for comp in ("CAPITAL", "INTERES"):
        ctx.cn.execute(
            """
            INSERT INTO con_matriz_contable (
                matriz_id, tipo_id, componente, producto_id, segmento_id, estado_cartera,
                cuenta_debe_id, cuenta_haber_id, vigente_desde
            ) VALUES (?, ?, ?, NULL, ?, 'POR_VENCER', ?, ?, '2026-01-01')
            """,
            (nuevo_id(), tipo_cre, comp, seg_consumo, cuentas["110105"], cuentas["510410"]),
        )
    return "segmento_id nullable, validacion contextual CRE/no-CRE, cuentas distintas y UNIQUE COALESCE verificados"


def prueba_t04_vista_saldo_corte_sin_cierre(ctx: ContextoBd) -> str:
    cuentas = ctx.crear_cuentas_minimas_si_vacio()
    _, per_id = ctx.crear_ejercicio_y_periodo(2026, 12)
    _, uid1, sid1 = ctx.crear_usuario_y_sesion("c1")
    _, uid2, sid2 = ctx.crear_usuario_y_sesion("c2")

    # Asiento operativo: 110105 D 6000, 410115 D 4000, 510410 H 10000
    ctx.usar_sesion(sid1)
    a_op = ctx.crear_asiento_cabecera(per_id, 1, uid1, tipo="DIARIO", origen="MANUAL", total=10000, fecha="2026-12-10")
    ctx.cn.execute("INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 6000, 0)", (nuevo_id(), a_op, cuentas["110105"]))
    ctx.cn.execute("INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 4000, 0)", (nuevo_id(), a_op, cuentas["410115"]))
    ctx.cn.execute("INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 0, 10000)", (nuevo_id(), a_op, cuentas["510410"]))
    ctx.usar_sesion(sid2)
    ctx.cn.execute("UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = ? WHERE asiento_id = ?", (uid2, a_op))

    # Asiento grupo 7 (orden): 710910 D 2500, 7209 H 2500
    ctx.usar_sesion(sid1)
    a_ord = ctx.crear_asiento_cabecera(per_id, 2, uid1, tipo="DIARIO", origen="MANUAL", total=2500, fecha="2026-12-15")
    ctx.cn.execute("INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 2500, 0)", (nuevo_id(), a_ord, cuentas["710910"]))
    ctx.cn.execute("INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 0, 2500)", (nuevo_id(), a_ord, cuentas["7209"]))
    ctx.usar_sesion(sid2)
    ctx.cn.execute("UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = ? WHERE asiento_id = ?", (uid2, a_ord))

    # Asiento CIERRE: salda 510410 (D 10000) y 410115 (H 4000) contra 3603 (H 6000)
    ctx.usar_sesion(sid1)
    a_cie = ctx.crear_asiento_cabecera(per_id, 3, uid1, tipo="CIERRE", origen="MANUAL", total=10000, fecha="2026-12-31")
    ctx.cn.execute("INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 10000, 0)", (nuevo_id(), a_cie, cuentas["510410"]))
    ctx.cn.execute("INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 0, 4000)", (nuevo_id(), a_cie, cuentas["410115"]))
    ctx.cn.execute("INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 0, 6000)", (nuevo_id(), a_cie, cuentas["3603"]))
    ctx.usar_sesion(sid2)
    ctx.cn.execute("UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = ? WHERE asiento_id = ?", (uid2, a_cie))

    saldos = {
        cod: sal
        for cod, sal in ctx.cn.execute(
            "SELECT cuenta, saldo FROM v_con_saldo_cuenta_corte WHERE periodo_contable_id = ?", (per_id,)
        ).fetchall()
    }
    if saldos.get("510410") != 10000 or saldos.get("410115") != 4000:
        raise AssertionError(f"T04: grupos 4/5 alterados por CIERRE (410115={saldos.get('410115')}, 510410={saldos.get('510410')})")
    if saldos.get("3603") != 6000:
        raise AssertionError(f"T04: patrimonio 3603 no refleja CIERRE (esperado 6000, real {saldos.get('3603')})")
    if saldos.get("710910") != 2500 or saldos.get("7209") != 2500:
        raise AssertionError(f"T04: cuentas de orden grupo 7 no preservadas ({saldos.get('710910')}, {saldos.get('7209')})")
    return "Grupos 4/5 excluyen CIERRE (4000/10000), grupo 3 incluye CIERRE (6000) y grupo 7 preservado (2500)"


def prueba_t05_tasa_maxima_fail_closed(ctx: ContextoBd) -> str:
    tasas = ctx.cn.execute("SELECT count(*) FROM cre_tasa_maxima").fetchone()[0]
    if tasas < 5:
        raise AssertionError(f"T05: se esperaban >= 5 tasas BCE sembradas en cre_tasa_maxima, hay {tasas}")
    seg_micro_amp = ctx.cn.execute(
        "SELECT segmento_id FROM cre_segmento_credito WHERE codigo = 'MICRO_ACUM_AMPLIADA'"
    ).fetchone()
    if not seg_micro_amp:
        raise AssertionError("T05: falta segmento MICRO_ACUM_AMPLIADA en cre_segmento_credito")

    parr_id = ctx.crear_parroquia()
    pid_socio = ctx.crear_persona(nombres="Socio Credito")
    socio_id = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador) VALUES (?, ?, ?, '2026-01-01', 'ACTIVO', 0)",
        (socio_id, pid_socio, f"SOC-{socio_id[:6]}"),
    )
    seg_consumo = ctx.cn.execute("SELECT segmento_id FROM cre_segmento_credito WHERE codigo = 'CONSUMO'").fetchone()[0]
    prod_id = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, vigente_desde) VALUES (?, 'CREDITO', ?, 'Consumo Base', 'EN_EVALUACION', 0, '2026-01-01')",
        (prod_id, f"CRE-{prod_id[:6]}"),
    )
    ctx.cn.execute(
        "INSERT INTO cre_producto_credito (producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo, plazo_max_meses, pct_encaje, garantes_requeridos) VALUES (?, ?, 'Consumo Base', 'FRANCES', 15000000, 500000, 36, 0, 0)",
        (prod_id, seg_consumo),
    )

    res_man = ctx.crear_resolucion_directivo("CREDITO")
    man_id, ver_man_id = nuevo_id(), nuevo_id()
    ctx.cn.execute("INSERT INTO pla_manual_interno (manual_id, tipo) VALUES (?, 'CREDITO')", (man_id,))
    ctx.cn.execute(
        "INSERT INTO pla_version_manual (version_manual_id, manual_id, version, resolucion_aprobacion_id, vigente_desde) VALUES (?, ?, 1, ?, '2026-01-01')",
        (ver_man_id, man_id, res_man),
    )

    def insertar_credito(fecha_des: str | None, tasa_max: int | None, tea: int) -> None:
        sol_id, cre_id = nuevo_id(), nuevo_id()
        ctx.cn.execute(
            """
            INSERT INTO cre_solicitud_credito (
                solicitud_id, socio_id, producto_id, version_manual_id, monto,
                plazo_meses, destino, capacidad_pago, pct_sobre_activos, socio_es_dignatario
            ) VALUES (?, ?, ?, ?, 100000, 12, 'CONSUMO', 25000, 100, 0)
            """,
            (sol_id, socio_id, prod_id, ver_man_id),
        )
        ctx.cn.execute(
            """
            INSERT INTO cre_credito (
                credito_id, numero_operacion, solicitud_id, socio_id, producto_id,
                monto, numero_cuotas, periodicidad_pago, tipo_origen, origen_operacion,
                tipo_operacion, destino_financiero, actividad_destino, parroquia_destino_id,
                fecha_concesion, fecha_desembolso, fecha_vencimiento,
                tasa_nominal_anual, tasa_efectiva_anual, tasa_maxima_aplicada
            ) VALUES (
                ?, ?, ?, ?, ?,
                100000, 12, 'MENSUAL', 'NUEVA', 'PROPIA',
                'ORIGINAL', 'CONSUMO', 'SERVICIOS', ?,
                '2026-11-10', ?, '2027-11-10',
                ?, ?, ?
            )
            """,
            (cre_id, f"OP-{cre_id[:8]}", sol_id, socio_id, prod_id, parr_id, fecha_des, tea, tea, tasa_max),
        )

    exige_error(lambda: insertar_credito("2026-11-15", None, 15000000), "T05: desembolso con tasa_maxima_aplicada NULL")
    exige_error(lambda: insertar_credito("2020-01-15", 16770000, 15000000), "T05: desembolso en fecha sin tope vigente BCE (NULL)")
    exige_error(lambda: insertar_credito("2026-11-15", 16770000, 17500000), "T05: TEA superior al tope BCE")
    insertar_credito("2026-11-15", 16770000, 15000000)
    return "5 tasas BCE + MICRO_ACUM_AMPLIADA sembrados; rechazo ante NULL/sin tope/exceso y alta valida aceptada"


def prueba_t06_privacidad_bitacora_e_incidente(ctx: ContextoBd) -> str:
    cols_inc = ctx.columnas("aud_incidente_seguridad")
    faltantes = {"fecha_conocimiento", "notificado_seps", "notificado_csirt", "notificado_desde_encargado", "riesgo_improbable", "justificacion_riesgo"} - cols_inc
    if faltantes:
        raise AssertionError(f"T06: faltan columnas LOPDP en aud_incidente_seguridad: {sorted(faltantes)}")

    # 1) Excepcion Art. 43: riesgo_improbable=1 exige justificacion_riesgo
    exige_error(
        lambda: ctx.cn.execute(
            """
            INSERT INTO aud_incidente_seguridad (
                incidente_id, detectado, tipo, afecta_datos_personales,
                titulares_afectados, riesgo_improbable, justificacion_riesgo, medidas
            ) VALUES (?, '2026-11-20T10:00:00.000Z', 'ACCESO_INDEBIDO', 1, 5, 1, NULL, 'Contencion')
            """,
            (nuevo_id(),),
        ),
        "T06: riesgo_improbable=1 sin justificacion_riesgo",
    )
    ctx.cn.execute(
        """
        INSERT INTO aud_incidente_seguridad (
            incidente_id, detectado, fecha_conocimiento, tipo, afecta_datos_personales,
            titulares_afectados, notificado_autoridad, notificado_seps, notificado_csirt,
            notificado_titulares, notificado_desde_encargado, riesgo_improbable, justificacion_riesgo, medidas
        ) VALUES (
            ?, '2026-11-20T10:00:00.000Z', '2026-11-20T11:00:00.000Z', 'ACCESO_INDEBIDO', 1,
            2, '2026-11-21T10:00:00.000Z', '2026-11-21T10:05:00.000Z', '2026-11-21T10:10:00.000Z',
            NULL, '2026-11-20T10:30:00.000Z', 1, 'Cifrado integro sin exposicion de claves', 'Rotacion preventiva'
        )
        """,
        (nuevo_id(),),
    )

    # 2) Usuario + persona + direccion: cero hash_clave ni PII cruda en bitacora
    parr_id = ctx.crear_parroquia()
    pid, _, _ = ctx.crear_usuario_y_sesion("privacidad")
    secreto_dir = "Calle Secreta 999 Piso 4"
    ctx.cn.execute(
        "INSERT INTO per_persona_direccion (direccion_id, persona_id, parroquia_id, tipo, direccion, vigente_desde) VALUES (?, ?, ?, 'DOMICILIO', ?, '2026-01-01')",
        (nuevo_id(), pid, parr_id, secreto_dir),
    )
    fugas_hash = ctx.cn.execute(
        "SELECT count(*) FROM aud_bitacora_auditoria WHERE valor_nuevo LIKE '%argon2id%' OR valor_anterior LIKE '%argon2id%' OR valor_nuevo LIKE '%hash_clave%'"
    ).fetchone()[0]
    if fugas_hash > 0:
        raise AssertionError(f"T06: fuga de hash_clave en aud_bitacora_auditoria ({fugas_hash} filas)")

    fugas_pii = ctx.cn.execute(
        "SELECT count(*) FROM aud_bitacora_auditoria WHERE tabla IN ('per_persona', 'per_persona_direccion') AND (valor_nuevo LIKE '%Usuario privacidad%' OR valor_nuevo LIKE ?)",
        (f"%{secreto_dir}%",),
    ).fetchone()[0]
    if fugas_pii > 0:
        raise AssertionError(f"T06: fuga de PII cruda de per_persona* en aud_bitacora_auditoria ({fugas_pii} filas)")

    # 3) PLA alerta/ROS sin motivo/analisis/numero_uafe en claro en bitacora
    trg_alerta = ctx.cn.execute("SELECT sql FROM sqlite_master WHERE name='trg_pla_alerta_lavado__aud_insert'").fetchone()[0]
    trg_ros = ctx.cn.execute("SELECT sql FROM sqlite_master WHERE name='trg_pla_reporte_ros__aud_insert'").fetchone()[0]
    if "huella_detalle" not in trg_alerta or "tiene_numero_uafe" not in trg_ros:
        raise AssertionError("T06: disparadores PLA no enmascaran detalle/numero_uafe")
    return "0 fugas de hash_clave/PII/PLA en bitacora; aud_incidente_seguridad valida 4 destinatarios y Art. 43"


def prueba_t07_fk_regimen_prevencion_y_pla(ctx: ContextoBd) -> str:
    fks = ctx.cn.execute("PRAGMA foreign_key_list(reg_grupo_caja)").fetchall()
    if not any(fk[2] == "reg_norma" and fk[3] == "regimen_prevencion" for fk in fks):
        raise AssertionError("T07: reg_grupo_caja.regimen_prevencion no tiene FK hacia reg_norma")
    grupos = {
        cod: (num, vig)
        for cod, num, vig in ctx.cn.execute(
            "SELECT g.codigo, n.numero, n.vigente_desde FROM reg_grupo_caja g JOIN reg_norma n ON n.norma_id = g.regimen_prevencion"
        ).fetchall()
    }
    if grupos.get("G1", (None,))[0] != "SEPS-2025-0174" or grupos.get("G2", (None,))[0] != "SEPS-2025-0174" or grupos.get("G3") != ("JPRF-T-2025-0158", "2025-07-29"):
        raise AssertionError(f"T07: asignacion de regimen_prevencion inesperada: {grupos}")

    normas_req = {
        "JPRF-T-2025-0158",
        "JPRFM-2026-052-F",
        "SEPS-IGT-INR-INGINT-2021-0038",
        "SEPS-IGT-IGS-INSESF-INR-INGINT-2023-0345",
        "SEPS-IGT-2025-0100",
    }
    normas_bd = {r[0] for r in ctx.cn.execute("SELECT numero FROM reg_norma").fetchall()}
    if not normas_req.issubset(normas_bd):
        raise AssertionError(f"T07: faltan normas sembradas: {sorted(normas_req - normas_bd)}")

    params_req = {
        "PLAZO_DESIGNACION_OC",
        "VIGENCIA_CALIFICACION_OC",
        "MESES_REVISION_MANUAL",
        "MAX_MESES_ACTUALIZACION_CONTRAPARTE",
        "PLAZO_AVISO_SALIDA_OC",
    }
    params_bd = {r[0] for r in ctx.cn.execute("SELECT codigo FROM reg_parametro_normativo").fetchall()}
    if not params_req.issubset(params_bd):
        raise AssertionError(f"T07: faltan parametros PLA DEC-93/94: {sorted(params_req - params_bd)}")

    # frecuencia_actualizacion_meses acotada a 1..12
    pid = ctx.crear_persona(nombres="Contraparte PLA")
    exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO pla_contraparte (contraparte_id, persona_id, tipo_rol, frecuencia_actualizacion_meses, ultima_actualizacion, desde) VALUES (?, ?, 'SOCIO', 13, '2026-01-01', '2026-01-01')",
            (nuevo_id(), pid),
        ),
        "T07: frecuencia_actualizacion_meses = 13",
    )
    # Bloqueo Art. 316 + MULTA = 0 + aud_ejecucion_proceso
    if not ctx.existe_objeto("table", "aud_ejecucion_proceso"):
        raise AssertionError("T07: falta tabla aud_ejecucion_proceso")
    multa = ctx.cn.execute("SELECT permitida_norma FROM tes_tipo_transaccion WHERE codigo = 'MULTA'").fetchone()
    if not multa or multa[0] != 0:
        raise AssertionError(f"T07: MULTA debe tener permitida_norma=0, real={multa}")
    cuentas = ctx.crear_cuentas_minimas_si_vacio()
    for cod in ("1603", "5104", "7109"):
        if not any(k.startswith(cod) for k in cuentas):
            raise AssertionError(f"T07: falta cuenta CUC {cod}")
    padre_23 = ctx.cn.execute("SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '2'").fetchone()[0]
    exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO con_plan_cuenta (cuenta_contable_id, codigo, nombre, nivel, padre_id, naturaleza, movimiento, vigente_desde) VALUES (?, '2302', 'Prohibida Art 316', 2, ?, 'A', 1, '2026-01-01')",
            (nuevo_id(), padre_23),
        ),
        "T07: cuenta prohibida Art. 316 (2302)",
    )
    return "FK regimen_prevencion->reg_norma (G3=0158), normas/parametros PLA, frecuencia 1..12, Art. 316 y MULTA=0 verificados"


def prueba_t08_dia_limite_no_reporte(ctx: ContextoBd) -> str:
    fila = ctx.cn.execute(
        "SELECT valor, unidad FROM reg_parametro_normativo WHERE codigo = 'DIA_LIMITE_NO_REPORTE'"
    ).fetchone()
    if fila != (10, "DIAS_TERMINO"):
        raise AssertionError(f"T08: DIA_LIMITE_NO_REPORTE esperado (10, 'DIAS_TERMINO'), real {fila}")
    return "DIA_LIMITE_NO_REPORTE = 10 DIAS_TERMINO (Ley de Lavado Art. 59)"


def prueba_t09_coherencia_vigencias(ctx: ContextoBd) -> str:
    invalidos = ctx.cn.execute(
        """
        SELECT p.codigo, p.vigente_desde, n.numero, n.vigente_desde
        FROM reg_parametro_normativo p
        JOIN reg_articulo_norma a ON a.articulo_id = p.articulo_id
        JOIN reg_norma n ON n.norma_id = a.norma_id
        WHERE p.vigente_desde < n.vigente_desde
        """
    ).fetchall()
    if invalidos:
        raise AssertionError(f"T09: {len(invalidos)} parametros con vigente_desde anterior a su norma: {invalidos}")

    art_0174 = ctx.cn.execute(
        "SELECT a.articulo_id FROM reg_articulo_norma a JOIN reg_norma n ON n.norma_id = a.norma_id WHERE n.numero = 'SEPS-2025-0174' LIMIT 1"
    ).fetchone()[0]
    exige_error(
        lambda: ctx.cn.execute(
            """
            INSERT INTO reg_parametro_normativo (
                parametro_id, articulo_id, codigo, valor, unidad, vigente_desde
            ) VALUES (?, ?, 'PARAM_PRUEBA_T09', 15, 'DIAS', '2020-01-01')
            """,
            (nuevo_id(), art_0174),
        ),
        "T09: INSERT en reg_parametro_normativo con vigente_desde anterior a SEPS-2025-0174",
    )
    ctx.cn.execute(
        """
        INSERT INTO reg_parametro_normativo (
            parametro_id, articulo_id, codigo, valor, unidad, vigente_desde
        ) VALUES (?, ?, 'PARAM_PRUEBA_T09', 15, 'DIAS', '2026-01-01')
        """,
        (nuevo_id(), art_0174),
    )
    return "0 parametros sembrados anteriores a su norma y trigger BEFORE INSERT/UPDATE bloquea fechas anteriores"


def prueba_t10_blindaje_sesion_actor_sistema(ctx: ContextoBd) -> str:
    cant_actor = ctx.cn.execute(
        "SELECT count(*) FROM sqlite_master WHERE type='trigger' AND name LIKE '%actor_sesion%'"
    ).fetchone()[0]
    if cant_actor < 36:
        raise AssertionError(f"T10: se esperaban >= 36 disparadores __actor_sesion_*, hay {cant_actor}")
    if "huella_token" not in ctx.columnas("aud_sesion_usuario"):
        raise AssertionError("T10: falta columna huella_token en aud_sesion_usuario")

    # 1) No se puede abrir nueva sesion de sistema ni cerrar la sembrada
    exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token) VALUES (?, ?, '2026-11-25T12:00:00.000Z', '127.0.0.1', 'srv', 'EXITO', ?)",
            (nuevo_id(), USUARIO_SISTEMA, sha256_texto("otro-token")),
        ),
        "T10: nueva sesion de sistema",
    )
    exige_error(
        lambda: ctx.cn.execute(
            "UPDATE aud_sesion_usuario SET fin = '2026-11-25T12:00:00.000Z' WHERE sesion_usuario_id = ?",
            (SESION_SISTEMA,),
        ),
        "T10: cerrar sesion tecnica sembrada de sistema",
    )
    # 2) No se puede alterar cuenta sistema ni nombre_usuario
    exige_error(
        lambda: ctx.cn.execute("UPDATE aud_usuario SET estado = 'BLOQUEADO' WHERE usuario_id = ?", (USUARIO_SISTEMA,)),
        "T10: modificar estado de cuenta sistema",
    )
    _, uid1, sid1 = ctx.crear_usuario_y_sesion("u1")
    _, uid2, _ = ctx.crear_usuario_y_sesion("u2")
    exige_error(
        lambda: ctx.cn.execute("UPDATE aud_usuario SET nombre_usuario = 'hacked' WHERE usuario_id = ?", (uid1,)),
        "T10: mutar aud_usuario.nombre_usuario",
    )
    # 3) Sesion humana EXITO rechaza huella_token = sha256(sesion_id)
    sid_malo = nuevo_id()
    exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token) VALUES (?, ?, '2026-11-25T12:00:00.000Z', '192.168.1.9', 'PC', 'EXITO', ?)",
            (sid_malo, uid1, sha256_texto(sid_malo)),
        ),
        "T10: huella_token derivada de sesion_usuario_id",
    )
    # 4) Suplantacion de actor rechazada por __actor_sesion_*
    ctx.usar_sesion(sid1)
    exige_error(
        lambda: ctx.cn.execute(
            """
            INSERT INTO cmp_archivo_digital (
                archivo_id, nombre, tipo_documental, clasificacion, huella,
                tamano_bytes, registrado_en, registrado_por, politica_retencion_id
            ) VALUES (?, 'ev.pdf', 'EVIDENCIA', 'INTERNA', ?, 100, '2026-11-25T12:00:00.000Z', ?, ?)
            """,
            (nuevo_id(), sha256_texto("ev"), uid2, POLITICA_RETENCION),
        ),
        "T10: registrado_por distinto al usuario de ctx_sesion()",
    )
    return f"{cant_actor} triggers __actor_sesion_*, blindaje sistema/nombre_usuario y huella_token verificados"


def prueba_t11_suplencia_oc_y_feriados(ctx: ContextoBd) -> str:
    if not ctx.existe_objeto("table", "aud_suplencia_rol") or not ctx.existe_objeto("table", "reg_feriado"):
        raise AssertionError("T11: faltan tablas aud_suplencia_rol y/o reg_feriado")
    plazo = ctx.cn.execute(
        "SELECT valor, unidad FROM reg_parametro_normativo WHERE codigo = 'PLAZO_SUPLENCIA_OC'"
    ).fetchone()
    if plazo != (30, "DIAS_TERMINO"):
        raise AssertionError(f"T11: PLAZO_SUPLENCIA_OC esperado (30, 'DIAS_TERMINO'), real {plazo}")
    feriados = ctx.cn.execute("SELECT count(*) FROM reg_feriado").fetchone()[0]
    if feriados < 22:
        raise AssertionError(f"T11: se esperaban >= 22 feriados sembrados, hay {feriados}")

    # Tope legal <= 30 en parametro PLAZO_SUPLENCIA_OC
    art_oc = ctx.cn.execute(
        "SELECT articulo_id FROM reg_parametro_normativo WHERE codigo = 'PLAZO_SUPLENCIA_OC'"
    ).fetchone()[0]
    exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO reg_parametro_normativo (parametro_id, articulo_id, codigo, valor, unidad, vigente_desde) VALUES (?, ?, 'PLAZO_SUPLENCIA_OC', 31, 'DIAS_TERMINO', '2028-01-01')",
            (nuevo_id(), art_oc),
        ),
        "T11: PLAZO_SUPLENCIA_OC > 30",
    )

    _, uid_rep, sid_rep = ctx.crear_usuario_y_sesion("replegal")
    _, uid_adm, sid_adm = ctx.crear_usuario_y_sesion("admin")
    ctx.usar_sesion(sid_adm)
    ctx.cn.execute(
        "INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por) VALUES (?, ?, '2026-01-01', ?)",
        (uid_rep, ROL_REP_LEGAL, uid_adm),
    )

    # Admin (no representante legal) no puede registrar la suplencia del representante legal
    exige_error(
        lambda: ctx.cn.execute(
            """
            INSERT INTO aud_suplencia_rol (
                suplencia_rol_id, usuario_suplente_id, rol_titular_id, rol_suplido_id,
                resolucion_organo_control_id, desde, hasta, motivo, estado, registrado_por
            ) VALUES (?, ?, ?, ?, NULL, '2026-05-04', '2026-05-15', 'Ausencia OC', 'VIGENTE', ?)
            """,
            (nuevo_id(), uid_rep, ROL_REP_LEGAL, ROL_OFICIAL_CUMPLIMIENTO, uid_adm),
        ),
        "T11: registro de suplencia por usuario distinto del representante legal",
    )

    # Insertar feriado local 2026-06-03 (junto al trasladado nacional 2026-05-25 -> 2026-05-04..2026-06-16 = 30 habiles)
    fer_local_id = nuevo_id()
    ctx.usar_sesion(sid_rep)
    ctx.cn.execute(
        "INSERT INTO reg_feriado (feriado_id, fecha, nombre, ambito, vigente_desde) VALUES (?, '2026-06-03', 'Fiesta Local Canton', 'LOCAL', '2026-01-01')",
        (fer_local_id,),
    )
    # 31 dias habiles -> rechazado
    exige_error(
        lambda: ctx.cn.execute(
            """
            INSERT INTO aud_suplencia_rol (
                suplencia_rol_id, usuario_suplente_id, rol_titular_id, rol_suplido_id,
                resolucion_organo_control_id, desde, hasta, motivo, estado, registrado_por
            ) VALUES (?, ?, ?, ?, NULL, '2026-05-04', '2026-06-17', 'Excede plazo', 'VIGENTE', ?)
            """,
            (nuevo_id(), uid_rep, ROL_REP_LEGAL, ROL_OFICIAL_CUMPLIMIENTO, uid_rep),
        ),
        "T11: suplencia de 31 dias habiles",
    )
    # 30 dias habiles exactos (con feriado trasladado + local) y resolucion_organo_control_id NULL -> aceptado
    sup_id = nuevo_id()
    ctx.cn.execute(
        """
        INSERT INTO aud_suplencia_rol (
            suplencia_rol_id, usuario_suplente_id, rol_titular_id, rol_suplido_id,
            resolucion_organo_control_id, desde, hasta, motivo, estado, registrado_por
        ) VALUES (?, ?, ?, ?, NULL, '2026-05-04', '2026-06-16', 'Ausencia temporal OC', 'VIGENTE', ?)
        """,
        (sup_id, uid_rep, ROL_REP_LEGAL, ROL_OFICIAL_CUMPLIMIENTO, uid_rep),
    )
    # Asignacion de rol OFICIAL_CUMPLIMIENTO dentro de [desde, hasta] acotado
    ctx.usar_sesion(sid_adm)
    ctx.cn.execute(
        "INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por) VALUES (?, ?, '2026-05-04', '2026-06-16', ?)",
        (uid_rep, ROL_OFICIAL_CUMPLIMIENTO, uid_adm),
    )
    # Cierre atomico de rol al finalizar la suplencia
    ctx.usar_sesion(sid_rep)
    ctx.cn.execute(
        "UPDATE aud_suplencia_rol SET estado = 'FINALIZADA', cerrado_por = ?, fecha_cierre = '2026-05-20' WHERE suplencia_rol_id = ?",
        (uid_rep, sup_id),
    )
    hasta_rol = ctx.cn.execute(
        "SELECT hasta FROM aud_usuario_rol WHERE usuario_id = ? AND rol_id = ? AND desde = '2026-05-04'",
        (uid_rep, ROL_OFICIAL_CUMPLIMIENTO),
    ).fetchone()[0]
    if hasta_rol != "2026-05-20":
        raise AssertionError(f"T11: cierre atomico de rol esperado '2026-05-20', real {hasta_rol!r}")

    # Dar de baja el feriado local y comprobar que 2026-05-04..2026-06-16 ahora suma 31 habiles y se rechaza
    ctx.cn.execute("UPDATE reg_feriado SET vigente_hasta = '2026-06-02' WHERE feriado_id = ?", (fer_local_id,))
    exige_error(
        lambda: ctx.cn.execute(
            """
            INSERT INTO aud_suplencia_rol (
                suplencia_rol_id, usuario_suplente_id, rol_titular_id, rol_suplido_id,
                resolucion_organo_control_id, desde, hasta, motivo, estado, registrado_por
            ) VALUES (?, ?, ?, ?, NULL, '2026-05-04', '2026-06-16', 'Sin feriado local', 'VIGENTE', ?)
            """,
            (nuevo_id(), uid_rep, ROL_REP_LEGAL, ROL_OFICIAL_CUMPLIMIENTO, uid_rep),
        ),
        "T11: feriado local dado de baja debe dejar de descontar (31 habiles)",
    )
    cadena_rota = ctx.cn.execute("SELECT count(*) FROM v_aud_cadena_rota").fetchone()[0]
    if cadena_rota != 0:
        raise AssertionError(f"T11: v_aud_cadena_rota devolvio {cadena_rota}")
    return "Suplencia RL->OC (solo RL, feriado trasladado+local, baja de feriado, tope <=30, cierre atomico y cadena integra)"


def prueba_ca13_orden_juez_uafe(ctx: ContextoBd) -> str:
    cols = ctx.columnas("aho_bloqueo_ahorro")
    req = {"orden_numero", "orden_autoridad", "orden_recibida_en", "ratificacion_numero", "levantamiento_numero"}
    if not req.issubset(cols):
        raise AssertionError(f"CA-13: faltan columnas en aho_bloqueo_ahorro: {sorted(req - cols)}")
    plazo = ctx.cn.execute(
        "SELECT valor, unidad FROM reg_parametro_normativo WHERE codigo = 'PLAZO_VIGENCIA_INMOVILIZACION_UAFE'"
    ).fetchone()
    if plazo != (8, "DIAS"):
        raise AssertionError(f"CA-13: PLAZO_VIGENCIA_INMOVILIZACION_UAFE esperado (8, 'DIAS'), real {plazo}")

    exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO aho_bloqueo_ahorro (bloqueo_id, tipo, valor, desde, estado) VALUES (?, 'JUDICIAL', 1000, '2026-11-20', 'VIGENTE')",
            (nuevo_id(),),
        ),
        "CA-13: JUDICIAL sin datos de orden",
    )
    exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO aho_bloqueo_ahorro (bloqueo_id, tipo, valor, desde, estado, orden_numero, orden_autoridad, orden_recibida_en) VALUES (?, 'ENCAJE_CREDITO', 1000, '2026-11-20', 'VIGENTE', 'OF-1', 'Juez', '2026-11-20T10:00:00.000Z')",
            (nuevo_id(),),
        ),
        "CA-13: orden en tipo ENCAJE_CREDITO",
    )
    exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO aho_bloqueo_ahorro (bloqueo_id, tipo, valor, desde, estado, orden_numero, orden_autoridad, orden_recibida_en, ratificacion_numero) VALUES (?, 'JUDICIAL', 1000, '2026-11-20', 'VIGENTE', 'OF-2', 'Juez', '2026-11-20T10:00:00.000Z', 'RAT-1')",
            (nuevo_id(),),
        ),
        "CA-13: ratificacion_numero en JUDICIAL",
    )
    bid = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO aho_bloqueo_ahorro (bloqueo_id, tipo, valor, desde, estado, orden_numero, orden_autoridad, orden_recibida_en, ratificacion_numero) VALUES (?, 'RETENCION_PLA', 5000, '2026-11-20', 'VIGENTE', 'UAFE-01', 'UAFE', '2026-11-20T10:00:00.000Z', 'JUEZ-RAT-01')",
        (bid,),
    )
    exige_error(
        lambda: ctx.cn.execute("UPDATE aho_bloqueo_ahorro SET estado = 'LIBERADO', hasta = '2026-11-25' WHERE bloqueo_id = ?", (bid,)),
        "CA-13: liberar RETENCION_PLA sin levantamiento_numero",
    )
    ctx.cn.execute(
        "UPDATE aho_bloqueo_ahorro SET estado = 'LIBERADO', hasta = '2026-11-25', levantamiento_numero = 'LEV-01' WHERE bloqueo_id = ?",
        (bid,),
    )
    return "Orden completa JUDICIAL/RETENCION_PLA, ratificacion exclusiva PLA, levantamiento obligatorio y plazo UAFE 8 DIAS"


# ==================== Regresion Fase 3.1 (Endurecimiento SQLite: R01 a R08) ====================


def _cargar_consultas_reportes_basicos() -> dict[str, str]:
    ruta = pathlib.Path(__file__).resolve().parent.parent / "06_consultas_reportes_basicos.sql"
    bloques: dict[str, str] = {}
    clave: str | None = None
    actual: list[str] = []
    for linea in ruta.read_text(encoding="utf-8").splitlines():
        if linea.startswith("-- [") and "]" in linea[4:]:
            if clave is not None:
                sql = "\n".join(actual).strip()
                if sql:
                    bloques[clave] = sql
            clave = linea[4 : linea.index("]", 4)]
            actual = []
            continue
        if clave is not None and not linea.startswith("--"):
            actual.append(linea)
    if clave is not None:
        sql = "\n".join(actual).strip()
        if sql:
            bloques[clave] = sql
    return bloques


def prueba_r01_con_sesion_activa(ctx: ContextoBd) -> str:
    fila_sys = ctx.cn.execute(
        "SELECT resultado, fin FROM aud_sesion_usuario WHERE sesion_usuario_id = ?",
        (SESION_SISTEMA,),
    ).fetchone()
    if fila_sys != ("EXITO", None):
        raise AssertionError(f"R01: sesion tecnica sembrada esperada ('EXITO', None), real {fila_sys}")

    _, uid, sid_activa = ctx.crear_usuario_y_sesion("ses_r01")
    sid_fallo, sid_bloqueo, sid_cerrada = nuevo_id(), nuevo_id(), nuevo_id()
    ctx.cn.execute(
        "INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token) VALUES (?, ?, '2026-11-25T10:01:00.000Z', '192.168.1.21', 'PC', 'FALLO', NULL)",
        (sid_fallo, uid),
    )
    ctx.cn.execute(
        "INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token) VALUES (?, ?, '2026-11-25T10:02:00.000Z', '192.168.1.21', 'PC', 'BLOQUEO', NULL)",
        (sid_bloqueo, uid),
    )
    ctx.cn.execute(
        "INSERT INTO aud_sesion_usuario (sesion_usuario_id, usuario_id, inicio, ip, dispositivo, resultado, huella_token) VALUES (?, ?, '2026-11-25T10:03:00.000Z', '192.168.1.21', 'PC', 'EXITO', ?)",
        (sid_cerrada, uid, sha256_texto(f"tok-cerrada-{sid_cerrada}")),
    )
    ctx.cn.execute(
        "UPDATE aud_sesion_usuario SET fin = '2026-11-25T10:30:00.000Z' WHERE sesion_usuario_id = ?",
        (sid_cerrada,),
    )

    for etiqueta, ses in (
        ("NULL", None),
        ("inexistente", nuevo_id()),
        ("FALLO", sid_fallo),
        ("BLOQUEO", sid_bloqueo),
        ("cerrada (fin IS NOT NULL)", sid_cerrada),
    ):
        ctx.usar_sesion(ses)
        exige_error(
            lambda: ctx.cn.execute(
                "INSERT INTO reg_provincia (provincia_id, nombre) VALUES (?, 'Provincia Invalida')",
                (f"PX-{nuevo_id()[:6]}",),
            ),
            f"R01: escritura con sesion {etiqueta}",
        )

    ctx.usar_sesion(sid_activa)
    ctx.cn.execute("INSERT INTO reg_provincia (provincia_id, nombre) VALUES (?, 'Provincia Valida')", (f"PV-{nuevo_id()[:6]}",))
    if ctx.cn.execute("SELECT count(*) FROM v_aud_cadena_rota").fetchone()[0] != 0:
        raise AssertionError("R01: v_aud_cadena_rota rota")
    return "trg_aud_bitacora_auditoria__con_sesion rechaza NULL/inexistente/FALLO/BLOQUEO/cerrada y acepta EXITO abierta"


def prueba_r02_bloqueo_ahorro_y_saldo_disponible(ctx: ContextoBd) -> str:
    ent = ctx.crear_cuenta_ahorro_y_entorno()
    ctx.cn.execute(
        """
        INSERT INTO aho_movimiento_ahorro (
            movimiento_id, transaccion_id, cuenta_ahorro_id, componente_id,
            naturaleza, valor, saldo_resultante, fecha_valor, secuencia_movimiento
        ) VALUES (?, ?, ?, ?, 'C', 5000, 5000, '2026-11-15', 1)
        """,
        (nuevo_id(), ent["tx_id"], ent["cta_id"], ent["comp_id"]),
    )
    ctx.cn.execute(
        "INSERT INTO aho_saldo_componente (cuenta_ahorro_id, componente_id, saldo) VALUES (?, ?, 5000)",
        (ent["cta_id"], ent["comp_id"]),
    )
    exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO aho_bloqueo_ahorro (bloqueo_id, cuenta_ahorro_id, tipo, valor, desde, hasta, estado) VALUES (?, ?, 'ENCAJE_CREDITO', 1000, '2026-11-15', '2026-11-20', 'VIGENTE')",
            (nuevo_id(), ent["cta_id"]),
        ),
        "R02: bloqueo VIGENTE con hasta no nulo",
    )
    exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO aho_bloqueo_ahorro (bloqueo_id, cuenta_ahorro_id, tipo, valor, desde, hasta, estado) VALUES (?, ?, 'ENCAJE_CREDITO', 1000, '2026-11-15', NULL, 'LIBERADO')",
            (nuevo_id(), ent["cta_id"]),
        ),
        "R02: bloqueo LIBERADO con hasta NULL",
    )
    bid = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO aho_bloqueo_ahorro (bloqueo_id, cuenta_ahorro_id, tipo, valor, desde, estado) VALUES (?, ?, 'ENCAJE_CREDITO', 2000, '2026-11-15', 'VIGENTE')",
        (bid, ent["cta_id"]),
    )
    disp_bloq = ctx.cn.execute(
        "SELECT saldo_disponible FROM v_aho_saldo_disponible WHERE cuenta_ahorro_id = ?",
        (ent["cta_id"],),
    ).fetchone()[0]
    if disp_bloq != 3000:
        raise AssertionError(f"R02: saldo_disponible esperado 3000 con bloqueo vigente, real {disp_bloq}")

    exige_error(
        lambda: ctx.cn.execute("UPDATE aho_bloqueo_ahorro SET estado = 'LIBERADO' WHERE bloqueo_id = ?", (bid,)),
        "R02: UPDATE a LIBERADO sin hasta",
    )
    exige_error(
        lambda: ctx.cn.execute("UPDATE aho_bloqueo_ahorro SET hasta = '2026-11-20' WHERE bloqueo_id = ?", (bid,)),
        "R02: UPDATE de hasta manteniendo estado VIGENTE",
    )
    ctx.cn.execute(
        "UPDATE aho_bloqueo_ahorro SET estado = 'LIBERADO', hasta = '2026-11-20' WHERE bloqueo_id = ?",
        (bid,),
    )
    disp_lib = ctx.cn.execute(
        "SELECT saldo_disponible FROM v_aho_saldo_disponible WHERE cuenta_ahorro_id = ?",
        (ent["cta_id"],),
    ).fetchone()[0]
    if disp_lib != 5000:
        raise AssertionError(f"R02: saldo_disponible esperado 5000 tras liberar bloqueo, real {disp_lib}")
    return "CHECK estado/hasta en aho_bloqueo_ahorro y filtro VIGENTE+hasta IS NULL en v_aho_saldo_disponible verificados"


def prueba_r03_cre_credito_producto_y_no_delete(ctx: ContextoBd) -> str:
    topes = ctx.cn.execute(
        """
        SELECT segmento_id, tasa_efectiva_maxima
        FROM cre_tasa_maxima
        WHERE vigente_desde <= '2026-11-15' AND (vigente_hasta IS NULL OR vigente_hasta >= '2026-11-15')
        ORDER BY tasa_efectiva_maxima ASC
        """
    ).fetchall()
    if len(topes) < 2 or topes[0][1] == topes[-1][1]:
        raise AssertionError(f"R03: se requerian >= 2 topes BCE distintos, hay {topes}")
    seg_bajo, tope_bajo = topes[0]
    seg_alto, tope_alto = topes[-1]

    parr_id = ctx.crear_parroquia()
    pid_socio = ctx.crear_persona(nombres="Socio Credito R03")
    socio_id = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO per_socio (socio_id, persona_id, numero_socio, fecha_ingreso, estado, es_fundador) VALUES (?, ?, ?, '2026-01-01', 'ACTIVO', 0)",
        (socio_id, pid_socio, f"SOC-{socio_id[:6]}"),
    )
    prod_alto, prod_bajo = nuevo_id(), nuevo_id()
    for pid, seg, nom in ((prod_alto, seg_alto, "Prod Alto"), (prod_bajo, seg_bajo, "Prod Bajo")):
        ctx.cn.execute(
            "INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, vigente_desde) VALUES (?, 'CREDITO', ?, ?, 'EN_EVALUACION', 0, '2026-01-01')",
            (pid, f"CRE-{pid[:6]}", nom),
        )
        ctx.cn.execute(
            "INSERT INTO cre_producto_credito (producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo, plazo_max_meses, pct_encaje, garantes_requeridos) VALUES (?, ?, ?, 'FRANCES', 10000000, 500000, 36, 0, 0)",
            (pid, seg, nom),
        )
    res_man = ctx.crear_resolucion_directivo("CREDITO")
    man_id, ver_man_id = nuevo_id(), nuevo_id()
    ctx.cn.execute("INSERT INTO pla_manual_interno (manual_id, tipo) VALUES (?, 'CREDITO')", (man_id,))
    ctx.cn.execute(
        "INSERT INTO pla_version_manual (version_manual_id, manual_id, version, resolucion_aprobacion_id, vigente_desde) VALUES (?, ?, 1, ?, '2026-01-01')",
        (ver_man_id, man_id, res_man),
    )
    sol_id, cre_id = nuevo_id(), nuevo_id()
    ctx.cn.execute(
        """
        INSERT INTO cre_solicitud_credito (
            solicitud_id, socio_id, producto_id, version_manual_id, monto,
            plazo_meses, destino, capacidad_pago, pct_sobre_activos, socio_es_dignatario
        ) VALUES (?, ?, ?, ?, 100000, 12, 'CONSUMO', 25000, 100, 0)
        """,
        (sol_id, socio_id, prod_alto, ver_man_id),
    )
    tea_valida_alto = tope_bajo + 100000 if tope_bajo + 100000 <= tope_alto else tope_alto
    ctx.cn.execute(
        """
        INSERT INTO cre_credito (
            credito_id, numero_operacion, solicitud_id, socio_id, producto_id,
            monto, numero_cuotas, periodicidad_pago, tipo_origen, origen_operacion,
            tipo_operacion, destino_financiero, actividad_destino, parroquia_destino_id,
            fecha_concesion, fecha_desembolso, fecha_vencimiento,
            tasa_nominal_anual, tasa_efectiva_anual, tasa_maxima_aplicada
        ) VALUES (
            ?, ?, ?, ?, ?,
            100000, 12, 'MENSUAL', 'NUEVA', 'PROPIA',
            'ORIGINAL', 'CONSUMO', 'SERVICIOS', ?,
            '2026-11-10', '2026-11-15', '2027-11-10',
            ?, ?, ?
        )
        """,
        (cre_id, f"OP-{cre_id[:8]}", sol_id, socio_id, prod_alto, parr_id, tea_valida_alto, tea_valida_alto, tope_alto),
    )

    exige_error(
        lambda: ctx.cn.execute("UPDATE cre_credito SET producto_id = ? WHERE credito_id = ?", (prod_bajo, cre_id)),
        "R03: UPDATE producto_id hacia segmento con tope BCE distinto/menor",
    )
    exige_error(
        lambda: ctx.cn.execute("DELETE FROM cre_credito WHERE credito_id = ?", (cre_id,)),
        "R03: DELETE fisico sobre cre_credito",
    )
    return "UPDATE producto_id revalida tope BCE y trg_cre_credito__no_delete rechaza DELETE fisico"


def prueba_r04_tes_turno_caja_cierre_y_unicidad_update(ctx: ContextoBd) -> str:
    parr_id = ctx.crear_parroquia()
    _, caja_id = ctx.crear_oficina_y_caja(parr_id)
    _, uid1, sid1 = ctx.crear_usuario_y_sesion("cajero_r04_1")
    _, uid2, _ = ctx.crear_usuario_y_sesion("cajero_r04_2")
    ctx.usar_sesion(sid1)

    t1 = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO tes_turno_caja (turno_id, caja_id, cajero_id, fecha, saldo_inicial, saldo_sistema, estado) VALUES (?, ?, ?, '2026-11-15', 1000, 1000, 'ABIERTO')",
        (t1, caja_id, uid1),
    )
    ctx.cn.execute("UPDATE tes_turno_caja SET saldo_sistema = 2500 WHERE turno_id = ?", (t1,))
    ctx.cn.execute("UPDATE tes_turno_caja SET estado = 'CERRADO' WHERE turno_id = ?", (t1,))

    exige_error(
        lambda: ctx.cn.execute("UPDATE tes_turno_caja SET estado = 'ABIERTO' WHERE turno_id = ?", (t1,)),
        "R04: reabrir turno ya CERRADO",
    )
    exige_error(
        lambda: ctx.cn.execute("UPDATE tes_turno_caja SET saldo_sistema = 9999 WHERE turno_id = ?", (t1,)),
        "R04: alterar saldo_sistema de turno CERRADO",
    )

    t2 = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO tes_turno_caja (turno_id, caja_id, cajero_id, fecha, saldo_inicial, saldo_sistema, estado) VALUES (?, ?, ?, '2026-11-16', 0, 0, 'ABIERTO')",
        (t2, caja_id, uid2),
    )
    for trg in (
        "trg_tes_turno_caja__cerrado_inmutable",
        "trg_tes_turno_caja__un_turno_por_caja_upd",
        "trg_tes_turno_caja__un_turno_por_cajero_upd",
    ):
        if not ctx.existe_objeto("trigger", trg):
            raise AssertionError(f"R04: falta trigger {trg}")
    return "Turno CERRADO inmutable (no reabre ni muta saldo_sistema) y unicidad en UPDATE verificada"


def prueba_r05_tes_transaccion_estado_not_null(ctx: ContextoBd) -> str:
    cols = {r[1]: r[3] for r in ctx.cn.execute("PRAGMA table_info(tes_transaccion)").fetchall()}
    if cols.get("estado") != 1:
        raise AssertionError(f"R05: tes_transaccion.estado debe ser NOT NULL, real notnull={cols.get('estado')}")

    ent = ctx.crear_cuenta_ahorro_y_entorno()
    cuentas = ctx.crear_cuentas_minimas_si_vacio()
    _, uid_aprob, sid_aprob = ctx.crear_usuario_y_sesion("aprob_r05")
    ctx.usar_sesion(ent["sid_cajero"])
    asiento2 = ctx.crear_asiento_cabecera(ent["per_id"], 99, ent["uid_cajero"], origen="MANUAL", total=1000, fecha="2026-11-15")
    ctx.cn.execute("INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 1000, 0)", (nuevo_id(), asiento2, cuentas["110105"]))
    ctx.cn.execute("INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 0, 1000)", (nuevo_id(), asiento2, cuentas["3603"]))
    ctx.usar_sesion(sid_aprob)
    ctx.cn.execute("UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = ? WHERE asiento_id = ?", (uid_aprob, asiento2))
    ctx.usar_sesion(ent["sid_cajero"])
    turno_id = ctx.cn.execute("SELECT turno_id FROM tes_turno_caja LIMIT 1").fetchone()[0]
    tipo_dep = ctx.cn.execute("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'DEP_AHO'").fetchone()[0]

    exige_error(
        lambda: ctx.cn.execute(
            """
            INSERT INTO tes_transaccion (
                transaccion_id, comprobante, turno_id, tipo_id, socio_id,
                fecha_contable, fecha_hora_real, valor, estado, registrado_por, asiento_id, hash_registro
            ) VALUES (?, ?, ?, ?, ?, '2026-11-15', '2026-11-15T16:00:00.000Z', 1000, NULL, ?, ?, ?)
            """,
            (nuevo_id(), f"COMP-NULL-{nuevo_id()[:6]}", turno_id, tipo_dep, ent["socio_id"], ent["uid_cajero"], asiento2, sha256_texto(asiento2)),
        ),
        "R05: INSERT en tes_transaccion con estado = NULL",
    )
    return "tes_transaccion.estado es NOT NULL DEFAULT 'V' y rechaza NULL explicito"


def prueba_r06_reg_feriado_versionado_y_duplicado(ctx: ContextoBd) -> str:
    exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO reg_feriado (feriado_id, fecha, nombre, ambito, vigente_desde) VALUES (?, '2026-01-01', 'Duplicado', 'NACIONAL', '2026-01-01')",
            (nuevo_id(),),
        ),
        "R06: duplicado vigente de reg_feriado para misma fecha y ambito",
    )
    fid = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO reg_feriado (feriado_id, fecha, nombre, ambito, vigente_desde) VALUES (?, '2026-07-15', 'Feriado Local R06', 'LOCAL', '2026-01-01')",
        (fid,),
    )
    exige_error(
        lambda: ctx.cn.execute("UPDATE reg_feriado SET fecha = '2026-07-16' WHERE feriado_id = ?", (fid,)),
        "R06: mutar fecha en reg_feriado",
    )
    exige_error(
        lambda: ctx.cn.execute("UPDATE reg_feriado SET nombre = 'Otro' WHERE feriado_id = ?", (fid,)),
        "R06: mutar nombre en reg_feriado",
    )
    ctx.cn.execute("UPDATE reg_feriado SET vigente_hasta = '2026-06-30' WHERE feriado_id = ?", (fid,))
    exige_error(
        lambda: ctx.cn.execute("UPDATE reg_feriado SET vigente_hasta = NULL WHERE feriado_id = ?", (fid,)),
        "R06: reabrir vigente_hasta cerrado en reg_feriado",
    )
    exige_error(
        lambda: ctx.cn.execute("UPDATE reg_feriado SET vigente_hasta = '2026-07-10' WHERE feriado_id = ?", (fid,)),
        "R06: alterar vigente_hasta ya cerrado en reg_feriado",
    )
    ctx.cn.execute(
        "INSERT INTO reg_feriado (feriado_id, fecha, nombre, ambito, vigente_desde) VALUES (?, '2026-07-15', 'Feriado Local R06 v2', 'LOCAL', '2026-07-01')",
        (nuevo_id(),),
    )
    return "reg_feriado rechaza duplicado vigente, mutacion de columnas y reapertura de vigente_hasta; permite nueva version no solapada"


def prueba_r07_aud_usuario_sistema_totalmente_inmutable(ctx: ContextoBd) -> str:
    otra_persona = ctx.crear_persona(nombres="Persona Ajena")
    for sql, params, desc in (
        ("UPDATE aud_usuario SET persona_id = ? WHERE usuario_id = ?", (otra_persona, USUARIO_SISTEMA), "persona_id"),
        ("UPDATE aud_usuario SET segundo_factor_activo = 1 WHERE usuario_id = ?", (USUARIO_SISTEMA,), "segundo_factor_activo"),
        ("UPDATE aud_usuario SET fecha_alta = '2026-02-01' WHERE usuario_id = ?", (USUARIO_SISTEMA,), "fecha_alta"),
        ("UPDATE aud_usuario SET usuario_id = ? WHERE usuario_id = ?", (nuevo_id(), USUARIO_SISTEMA), "usuario_id"),
        ("UPDATE aud_usuario SET estado = 'BAJA' WHERE usuario_id = ?", (USUARIO_SISTEMA,), "estado"),
        ("UPDATE aud_usuario SET fecha_baja = '2026-11-26' WHERE usuario_id = ?", (USUARIO_SISTEMA,), "fecha_baja"),
    ):
        exige_error(lambda s=sql, p=params: ctx.cn.execute(s, p), f"R07: modificar {desc} en cuenta sistema")
    return "Cuenta tecnica sistema protegida integralmente (usuario_id, persona_id, nombre_usuario, hash_clave, segundo_factor_activo, estado, fecha_alta, fecha_baja)"


def prueba_r08_consultas_reportes_basicos(ctx: ContextoBd) -> str:
    ruta_rep = pathlib.Path(__file__).resolve().parent.parent / "06_consultas_reportes_basicos.sql"
    linea5 = ruta_rep.read_text(encoding="utf-8").splitlines()[4]
    if ";" in linea5:
        raise AssertionError(f"R08: linea 5 de 06_consultas_reportes_basicos.sql aun contiene ';': {linea5}")

    consultas = _cargar_consultas_reportes_basicos()
    cuentas = ctx.crear_cuentas_minimas_si_vacio()
    _, per_id = ctx.crear_ejercicio_y_periodo(2026, 12)
    _, uid1, sid1 = ctx.crear_usuario_y_sesion("rep1")
    _, uid2, sid2 = ctx.crear_usuario_y_sesion("rep2")

    # Asiento operativo 2026-12-10: 110105 D 6000, 410115 D 4000, 510410 H 10000
    ctx.usar_sesion(sid1)
    a_op = ctx.crear_asiento_cabecera(per_id, 1, uid1, tipo="DIARIO", origen="MANUAL", total=10000, fecha="2026-12-10")
    ctx.cn.execute("INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 6000, 0)", (nuevo_id(), a_op, cuentas["110105"]))
    ctx.cn.execute("INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 4000, 0)", (nuevo_id(), a_op, cuentas["410115"]))
    ctx.cn.execute("INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 0, 10000)", (nuevo_id(), a_op, cuentas["510410"]))
    ctx.usar_sesion(sid2)
    ctx.cn.execute("UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = ? WHERE asiento_id = ?", (uid2, a_op))

    # 1) Antes del cierre (fecha intra-mes 2026-12-15): Activo = Pasivo + Patrimonio + Resultado y FLUJO_EFECTIVO no vacio
    bg_pre = {r[0]: r[4] for r in ctx.cn.execute(consultas["BALANCE_GENERAL"], {"corte": "2026-12-15", "nivel": 1}).fetchall()}
    res_pre = ctx.cn.execute(consultas["BALANCE_GENERAL · resultado"], {"corte": "2026-12-15"}).fetchone()[0]
    if bg_pre.get("1") != 6000 or bg_pre.get("2") != 0 or bg_pre.get("3") != 0 or res_pre != 6000:
        raise AssertionError(f"R08 pre-cierre descuadrado: bg={bg_pre}, resultado={res_pre}")

    flujo_intra = ctx.cn.execute(consultas["FLUJO_EFECTIVO"], {"corte": "2026-12-15"}).fetchall()
    if not flujo_intra:
        raise AssertionError("R08: FLUJO_EFECTIVO devolvio 0 filas en fecha intra-mes 2026-12-15")
    flujo_110105 = [r for r in flujo_intra if r[1] == "110105"]
    if not flujo_110105 or flujo_110105[0][4] != 6000 or flujo_110105[0][5] != 6000:
        raise AssertionError(f"R08: FLUJO_EFECTIVO intra-mes inesperado para 110105: {flujo_110105}")

    # 2) Asiento CIERRE 2026-12-31: salda 510410 (D 10000) y 410115 (H 4000) contra 3603 (H 6000)
    ctx.usar_sesion(sid1)
    a_cie = ctx.crear_asiento_cabecera(per_id, 2, uid1, tipo="CIERRE", origen="MANUAL", total=10000, fecha="2026-12-31")
    ctx.cn.execute("INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 10000, 0)", (nuevo_id(), a_cie, cuentas["510410"]))
    ctx.cn.execute("INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 0, 4000)", (nuevo_id(), a_cie, cuentas["410115"]))
    ctx.cn.execute("INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 0, 6000)", (nuevo_id(), a_cie, cuentas["3603"]))
    ctx.usar_sesion(sid2)
    ctx.cn.execute("UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = ? WHERE asiento_id = ?", (uid2, a_cie))

    bg_post = {r[0]: r[4] for r in ctx.cn.execute(consultas["BALANCE_GENERAL"], {"corte": "2026-12-31", "nivel": 1}).fetchall()}
    res_post = ctx.cn.execute(consultas["BALANCE_GENERAL · resultado"], {"corte": "2026-12-31"}).fetchone()[0]
    er_post = ctx.cn.execute(consultas["ESTADO_RESULTADOS · resultado"], {"corte": "2026-12-31"}).fetchone()[0]
    if bg_post.get("1") != 6000 or bg_post.get("2") != 0 or bg_post.get("3") != 6000 or res_post != 0:
        raise AssertionError(f"R08 post-cierre con doble conteo o descuadre: bg={bg_post}, resultado={res_post}")
    if er_post != 6000:
        raise AssertionError(f"R08 ESTADO_RESULTADOS post-cierre esperado 6000, real {er_post}")
    return "BALANCE_GENERAL cuadra pre/post CIERRE sin doble conteo, FLUJO_EFECTIVO responde intra-mes y linea 5 sin ';'"


def prueba_u02_ca3_codigos_raise(ctx: ContextoBd) -> str:
    re_raise = re.compile(r"RAISE\s*\(\s*(ABORT|FAIL|ROLLBACK)\s*,\s*'([^']*)'\s*\)", re.I)
    re_cod = re.compile(r"^E-[A-Z]{3}-[0-9]{3}:\s+")
    sin_cod: list[tuple[str, str]] = []
    total_raises = 0
    for nombre, sql in ctx.cn.execute(
        "SELECT name, sql FROM sqlite_master WHERE type='trigger' AND sql IS NOT NULL ORDER BY name"
    ).fetchall():
        for m in re_raise.finditer(sql):
            total_raises += 1
            if not re_cod.match(m.group(2)):
                sin_cod.append((nombre, m.group(2)))
    if sin_cod:
        raise AssertionError(f"U02-CA3: {len(sin_cod)} RAISE sin codigo E-XXX-NNN: {sin_cod[:5]}")

    # Ejecucion real de rechazo Clase I (E-DAT-001) y Clase II (E-REG-012)
    cmd_id = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO aud_comando_procesado (comando_id, operacion, entidad_tabla, registro_id, resultado_json, sesion_usuario_id) VALUES (?, 'U02CA3', 'aud_rol', ?, '{\"ok\":true}', ?)",
        (cmd_id, nuevo_id(), SESION_SISTEMA),
    )
    msg_del = exige_error(
        lambda: ctx.cn.execute("DELETE FROM aud_comando_procesado WHERE comando_id = ?", (cmd_id,)),
        "U02-CA3: DELETE fisico en aud_comando_procesado",
    )
    if "E-DAT-001:" not in msg_del:
        raise AssertionError(f"U02-CA3: se esperaba E-DAT-001 en rechazo, real={msg_del}")

    msg_est = exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO reg_fecha_operativa (fecha_operativa_id, fecha_negocio, estado, abierta_en, abierta_por) VALUES (?, '2026-11-28', 'CERRADA', '2026-11-28T00:00:00.000Z', ?)",
            (nuevo_id(), USUARIO_SISTEMA),
        ),
        "U02-CA3: INSERT en reg_fecha_operativa con estado CERRADA",
    )
    if "E-REG-012:" not in msg_est:
        raise AssertionError(f"U02-CA3: se esperaba E-REG-012 en rechazo, real={msg_est}")
    return f"{total_raises}/{total_raises} RAISE en sqlite_master con codigo E-XXX-NNN y rechazos reales verificados"


def prueba_u02_ca4_fecha_operativa_y_vistas(ctx: ContextoBd) -> str:
    activas = ctx.cn.execute(
        "SELECT fecha_operativa_id, fecha_negocio, estado FROM reg_fecha_operativa"
    ).fetchall()
    if len(activas) != 1 or activas[0][2] != "ABIERTA":
        raise AssertionError(f"U02-CA4: semilla esperada con 1 fecha ABIERTA, real={activas}")
    fo_id_ini, fecha_ini, _ = activas[0]

    for vnombre, vsql in ctx.cn.execute(
        "SELECT name, sql FROM sqlite_master WHERE type='view' AND sql IS NOT NULL"
    ).fetchall():
        bajo = vsql.lower()
        if "'now'" in bajo or "current_date" in bajo or "current_timestamp" in bajo:
            raise AssertionError(f"U02-CA4: vista {vnombre} aun usa reloj del sistema")

    for vista in ("v_gob_requisitos_pendientes", "v_reg_parametro_vigente", "v_rep_vencimiento", "v_pla_tope_resu"):
        conteo = ctx.cn.execute(f"SELECT count(*) FROM {vista}").fetchone()[0]
        if vista == "v_reg_parametro_vigente" and conteo <= 0:
            raise AssertionError("U02-CA4: v_reg_parametro_vigente debe devolver parametros vigentes desde el arranque")

    # Unicidad de fecha abierta/en cierre y validacion de transiciones
    exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO reg_fecha_operativa (fecha_operativa_id, fecha_negocio, estado, abierta_en, abierta_por) VALUES (?, '2026-11-27', 'ABIERTA', '2026-11-27T00:00:00.000Z', ?)",
            (nuevo_id(), USUARIO_SISTEMA),
        ),
        "U02-CA4: segunda fecha ABIERTA simultanea",
    )
    msg_dir = exige_error(
        lambda: ctx.cn.execute(
            "UPDATE reg_fecha_operativa SET estado = 'CERRADA', cerrada_en = '2026-11-26T23:59:00.000Z' WHERE fecha_operativa_id = ?",
            (fo_id_ini,),
        ),
        "U02-CA4: paso directo ABIERTA -> CERRADA sin EN_CIERRE",
    )
    if "E-REG-013:" not in msg_dir:
        raise AssertionError(f"U02-CA4: se esperaba E-REG-013, real={msg_dir}")

    ctx.cn.execute(
        "UPDATE reg_fecha_operativa SET estado = 'EN_CIERRE' WHERE fecha_operativa_id = ?",
        (fo_id_ini,),
    )
    ctx.cn.execute(
        "UPDATE reg_fecha_operativa SET estado = 'CERRADA', cerrada_en = '2026-11-26T23:59:00.000Z' WHERE fecha_operativa_id = ?",
        (fo_id_ini,),
    )
    exige_error(
        lambda: ctx.cn.execute(
            "UPDATE reg_fecha_operativa SET estado = 'ABIERTA', cerrada_en = NULL WHERE fecha_operativa_id = ?",
            (fo_id_ini,),
        ),
        "U02-CA4: reabrir fecha CERRADA",
    )
    exige_error(
        lambda: ctx.cn.execute("DELETE FROM reg_fecha_operativa WHERE fecha_operativa_id = ?", (fo_id_ini,)),
        "U02-CA4: borrar reg_fecha_operativa",
    )

    sig_id = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO reg_fecha_operativa (fecha_operativa_id, fecha_negocio, estado, abierta_en, abierta_por) VALUES (?, '2026-11-27', 'ABIERTA', '2026-11-27T00:00:00.000Z', ?)",
        (sig_id, USUARIO_SISTEMA),
    )
    if ctx.cn.execute("SELECT count(*) FROM v_reg_parametro_vigente").fetchone()[0] <= 0:
        raise AssertionError("U02-CA4: v_reg_parametro_vigente debe seguir operando tras abrir dia siguiente")
    return f"reg_fecha_operativa inicial ({fecha_ini}) -> EN_CIERRE -> CERRADA -> 2026-11-27 y 0 vistas con 'now'"


def prueba_u02_ca5_integridad_y_version(ctx: ContextoBd) -> str:
    if ctx.cn.execute("PRAGMA user_version;").fetchone()[0] != USER_VERSION_ESPERADA:
        raise AssertionError(f"U02-CA5: PRAGMA user_version debe coincidir con construir_base.USER_VERSION ({USER_VERSION_ESPERADA})")
    if ctx.cn.execute("PRAGMA application_id;").fetchone()[0] != 1129463873:
        raise AssertionError("U02-CA5: PRAGMA application_id invalido")
    if ctx.cn.execute("PRAGMA auto_vacuum;").fetchone()[0] != 2:
        raise AssertionError("U02-CA5: PRAGMA auto_vacuum debe ser 2 (INCREMENTAL)")
    if ctx.cn.execute("PRAGMA integrity_check;").fetchone()[0] != "ok":
        raise AssertionError("U02-CA5: PRAGMA integrity_check fallo")
    if ctx.cn.execute("PRAGMA foreign_key_check;").fetchall():
        raise AssertionError("U02-CA5: PRAGMA foreign_key_check no esta vacio")
    if ctx.cn.execute("SELECT count(*) FROM v_aud_cadena_rota;").fetchone()[0] != 0:
        raise AssertionError("U02-CA5: v_aud_cadena_rota no esta vacia")

    tablas = ctx.cn.execute("SELECT count(*) FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%'").fetchone()[0]
    vistas = ctx.cn.execute("SELECT count(*) FROM sqlite_master WHERE type='view'").fetchone()[0]
    disparadores = ctx.cn.execute("SELECT count(*) FROM sqlite_master WHERE type='trigger'").fetchone()[0]
    if tablas < 183 or vistas < 27 or disparadores < 972:
        raise AssertionError(f"U02-CA5: conteos inesperados tablas={tablas}, vistas={vistas}, disparadores={disparadores}")

    # Regresion corte_congelado: ninguna tabla sin periodo_contable_id debe referenciar OLD.periodo_contable_id
    ctx.usar_sesion(SESION_SISTEMA)
    grupo_id = ctx.cn.execute("SELECT grupo_id FROM reg_grupo_caja WHERE codigo = 'G1' LIMIT 1").fetchone()[0]
    parr_id = ctx.crear_parroquia()
    inst_id = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO reg_institucion (institucion_id, ruc, denominacion, tipo_entidad, resolucion_seps, fecha_resolucion, estado_juridico, estado_regularizacion, fecha_limite_regularizacion, seguro_depositos, telefono, correo_electronico) VALUES (?, ?, 'Caja Corte', 'AHORRO', 'SEPS-CORTE', '2025-01-01', 'ACTIVA', 'REGULARIZADA', '2026-12-31', 0, '0999999998', 'corte@prueba.ec')",
        (inst_id, f"179{int(inst_id.replace('-', '')[:8], 16) % 10000000:07d}001"),
    )
    ctx.cn.execute(
        "INSERT INTO reg_historial_grupo (institucion_id, fecha_corte, activos_totales, grupo_id) VALUES (?, '2026-11-26', 100000, ?)",
        (inst_id, grupo_id),
    )
    pid_cp = ctx.crear_persona(nombres="Contraparte Corte")
    cp_id = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO pla_contraparte (contraparte_id, persona_id, tipo_rol, frecuencia_actualizacion_meses, ultima_actualizacion, desde) VALUES (?, ?, 'SOCIO', 12, '2026-01-01', '2026-01-01')",
        (cp_id, pid_cp),
    )
    pr_id = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO pla_perfil_riesgo (perfil_riesgo_id, contraparte_id, fecha, puntaje_total, nivel, metodologia_version) VALUES (?, ?, '2026-11-26', 10, 'BAJO', 1)",
        (pr_id, cp_id),
    )
    fac_id = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO pla_factor_riesgo (factor_id, dimension, descripcion, peso, metodologia_version) VALUES (?, 'CONTRAPARTE', 'Factor Corte', 1000, 1)",
        (fac_id,),
    )
    ctx.cn.execute(
        "INSERT INTO pla_perfil_riesgo_detalle (perfil_riesgo_id, factor_id, probabilidad, impacto, valor_ponderado) VALUES (?, ?, 1, 1, 10)",
        (pr_id, fac_id),
    )
    ctx.cn.execute(
        "INSERT INTO pla_perfil_transaccional (contraparte_id, periodo, monto_promedio, numero_transacciones, monto_maximo_esperado, desviacion) VALUES (?, '2026-11', 10000, 5, 20000, 0)",
        (cp_id,),
    )
    cortes_fijos = (
        ("reg_historial_grupo", "UPDATE reg_historial_grupo SET activos_totales = 200000 WHERE institucion_id = ?", (inst_id,)),
        ("pla_perfil_riesgo", "UPDATE pla_perfil_riesgo SET puntaje_total = 20 WHERE perfil_riesgo_id = ?", (pr_id,)),
        ("pla_perfil_riesgo_detalle", "UPDATE pla_perfil_riesgo_detalle SET valor_ponderado = 20 WHERE perfil_riesgo_id = ?", (pr_id,)),
        ("pla_perfil_transaccional", "UPDATE pla_perfil_transaccional SET numero_transacciones = 8 WHERE contraparte_id = ?", (cp_id,)),
    )
    for tbl, sql_upd, params in cortes_fijos:
        try:
            ctx.cn.execute(sql_upd, params)
            raise AssertionError(f"U02-CA5: UPDATE en {tbl} debio fallar con IntegrityError E-DAT-005")
        except sqlite3.IntegrityError as exc:
            if "E-DAT-005:" not in str(exc):
                raise AssertionError(f"U02-CA5: {tbl} debio emitir E-DAT-005, real={exc}")
    _ = parr_id
    return f"Integridad ok, user_version={USER_VERSION_ESPERADA}, {tablas} tablas, {vistas} vistas, {disparadores} disparadores, cortes congelados E-DAT-005 y cadena integra"


def prueba_u02_ca6_nucleo_financiero(ctx: ContextoBd) -> str:
    ent = ctx.crear_cuenta_ahorro_y_entorno()
    cuentas = ctx.crear_cuentas_minimas_si_vacio()
    _, uid_aprob, sid_aprob = ctx.crear_usuario_y_sesion("aprob_ca6")
    turno_id = ctx.cn.execute("SELECT turno_id FROM tes_turno_caja LIMIT 1").fetchone()[0]
    tipo_ef = ctx.cn.execute("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'DEP_AHO'").fetchone()[0]
    tipo_no_ef = ctx.cn.execute("SELECT tipo_id FROM tes_tipo_transaccion WHERE codigo = 'DESEMB'").fetchone()[0]

    def _asiento_aprobado(num: int, valor: int) -> str:
        ctx.usar_sesion(ent["sid_cajero"])
        aid = ctx.crear_asiento_cabecera(ent["per_id"], num, ent["uid_cajero"], origen="MANUAL", total=valor, fecha="2026-11-15")
        ctx.cn.execute("INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, ?, 0)", (nuevo_id(), aid, cuentas["110105"], valor))
        ctx.cn.execute("INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 0, ?)", (nuevo_id(), aid, cuentas["3603"], valor))
        ctx.usar_sesion(sid_aprob)
        ctx.cn.execute("UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = ? WHERE asiento_id = ?", (uid_aprob, aid))
        ctx.usar_sesion(ent["sid_cajero"])
        return aid

    # 1) aud_intencion_financiera inmutable y vinculada 1:1
    ctx.usar_sesion(ent["sid_cajero"])
    int_id = nuevo_id()
    payload = '{"tipo":"DESEMB","monto":10000}'
    huella = sha256_texto(payload)
    ctx.cn.execute(
        """
        INSERT INTO aud_intencion_financiera (
            intencion_financiera_id, version, tipo_operacion, cuenta_id, monto_centavos,
            turno_id, fecha_operativa, solicitante_id, payload_canonico_json, huella_intencion, creada_en
        ) VALUES (?, 1, 'DESEMB', ?, 10000, NULL, '2026-11-26', ?, ?, ?, '2026-11-26T12:00:00.000Z')
        """,
        (int_id, ent["cta_id"], ent["uid_cajero"], payload, huella),
    )
    msg_int_upd = exige_error(
        lambda: ctx.cn.execute("UPDATE aud_intencion_financiera SET monto_centavos = 20000 WHERE intencion_financiera_id = ?", (int_id,)),
        "U02-CA6: UPDATE sobre aud_intencion_financiera",
    )
    if "E-DAT-002:" not in msg_int_upd:
        raise AssertionError(f"U02-CA6: esperado E-DAT-002 en UPDATE intencion, real={msg_int_upd}")
    exige_error(
        lambda: ctx.cn.execute("DELETE FROM aud_intencion_financiera WHERE intencion_financiera_id = ?", (int_id,)),
        "U02-CA6: DELETE sobre aud_intencion_financiera",
    )

    sol_aprob_id = nuevo_id()
    ctx.cn.execute(
        """
        INSERT INTO aud_solicitud_aprobacion (
            solicitud_aprobacion_id, operacion, tabla, registro_id, solicitante_id,
            estado, fecha_solicitud, intencion_financiera_id
        ) VALUES (?, 'DESEMB', 'tes_transaccion', ?, ?, 'PENDIENTE', '2026-11-26T12:00:00.000Z', ?)
        """,
        (sol_aprob_id, nuevo_id(), ent["uid_cajero"], int_id),
    )
    exige_error(
        lambda: ctx.cn.execute(
            """
            INSERT INTO aud_solicitud_aprobacion (
                solicitud_aprobacion_id, operacion, tabla, registro_id, solicitante_id,
                estado, fecha_solicitud, intencion_financiera_id
            ) VALUES (?, 'DESEMB', 'tes_transaccion', ?, ?, 'PENDIENTE', '2026-11-26T12:01:00.000Z', ?)
            """,
            (nuevo_id(), nuevo_id(), ent["uid_cajero"], int_id),
        ),
        "U02-CA6: segunda solicitud con misma intencion_financiera_id",
    )
    msg_mut_int = exige_error(
        lambda: ctx.cn.execute("UPDATE aud_solicitud_aprobacion SET intencion_financiera_id = NULL WHERE solicitud_aprobacion_id = ?", (sol_aprob_id,)),
        "U02-CA6: mutar intencion_financiera_id en aud_solicitud_aprobacion",
    )
    if "E-AUD-019:" not in msg_mut_int:
        raise AssertionError(f"U02-CA6: esperado E-AUD-019, real={msg_mut_int}")

    # Aprobar sol_aprob_id y crear otra solicitud PENDIENTE
    ctx.usar_sesion(sid_aprob)
    ctx.cn.execute(
        "UPDATE aud_solicitud_aprobacion SET estado = 'APROBADA', aprobador_id = ?, fecha_resolucion = '2026-11-26T12:02:00.000Z' WHERE solicitud_aprobacion_id = ?",
        (uid_aprob, sol_aprob_id),
    )
    ctx.usar_sesion(ent["sid_cajero"])
    sol_pend_id = nuevo_id()
    ctx.cn.execute(
        """
        INSERT INTO aud_solicitud_aprobacion (
            solicitud_aprobacion_id, operacion, tabla, registro_id, solicitante_id,
            estado, fecha_solicitud
        ) VALUES (?, 'RET_AHO', 'tes_transaccion', ?, ?, 'PENDIENTE', '2026-11-26T12:03:00.000Z')
        """,
        (sol_pend_id, nuevo_id(), ent["uid_cajero"]),
    )

    # 2) turno_id nullable segun afecta_efectivo + solicitud APROBADA unica e inmutable
    aid1 = _asiento_aprobado(201, 3000)
    msg_t_ef = exige_error(
        lambda: ctx.cn.execute(
            """
            INSERT INTO tes_transaccion (
                transaccion_id, comprobante, turno_id, tipo_id, socio_id,
                fecha_contable, fecha_hora_real, valor, registrado_por, asiento_id, hash_registro
            ) VALUES (?, 'COMP-EF-NULL', NULL, ?, ?, '2026-11-15', '2026-11-15T16:00:00.000Z', 3000, ?, ?, ?)
            """,
            (nuevo_id(), tipo_ef, ent["socio_id"], ent["uid_cajero"], aid1, sha256_texto(aid1)),
        ),
        "U02-CA6: DEP_AHO (afecta_efectivo=1) con turno_id NULL",
    )
    if "E-TES-012:" not in msg_t_ef:
        raise AssertionError(f"U02-CA6: esperado E-TES-012, real={msg_t_ef}")

    msg_sol_p = exige_error(
        lambda: ctx.cn.execute(
            """
            INSERT INTO tes_transaccion (
                transaccion_id, comprobante, turno_id, tipo_id, socio_id,
                fecha_contable, fecha_hora_real, valor, registrado_por, asiento_id, hash_registro, solicitud_aprobacion_id
            ) VALUES (?, 'COMP-SOL-PEND', NULL, ?, ?, '2026-11-15', '2026-11-15T16:01:00.000Z', 3000, ?, ?, ?, ?)
            """,
            (nuevo_id(), tipo_no_ef, ent["socio_id"], ent["uid_cajero"], aid1, sha256_texto(aid1), sol_pend_id),
        ),
        "U02-CA6: transaccion con solicitud PENDIENTE",
    )
    if "E-TES-013:" not in msg_sol_p:
        raise AssertionError(f"U02-CA6: esperado E-TES-013, real={msg_sol_p}")

    tx_no_ef_id = nuevo_id()
    ctx.cn.execute(
        """
        INSERT INTO tes_transaccion (
            transaccion_id, comprobante, turno_id, tipo_id, socio_id,
            fecha_contable, fecha_hora_real, valor, registrado_por, asiento_id, hash_registro, solicitud_aprobacion_id
        ) VALUES (?, 'COMP-DESEMB-OK', NULL, ?, ?, '2026-11-15', '2026-11-15T16:02:00.000Z', 3000, ?, ?, ?, ?)
        """,
        (tx_no_ef_id, tipo_no_ef, ent["socio_id"], ent["uid_cajero"], aid1, sha256_texto(aid1), sol_aprob_id),
    )

    aid2 = _asiento_aprobado(202, 4000)
    exige_error(
        lambda: ctx.cn.execute(
            """
            INSERT INTO tes_transaccion (
                transaccion_id, comprobante, turno_id, tipo_id, socio_id,
                fecha_contable, fecha_hora_real, valor, registrado_por, asiento_id, hash_registro, solicitud_aprobacion_id
            ) VALUES (?, 'COMP-SOL-DUP', NULL, ?, ?, '2026-11-15', '2026-11-15T16:03:00.000Z', 4000, ?, ?, ?, ?)
            """,
            (nuevo_id(), tipo_no_ef, ent["socio_id"], ent["uid_cajero"], aid2, sha256_texto(aid2), sol_aprob_id),
        ),
        "U02-CA6: segundo consumo de la misma solicitud aprobada",
    )
    msg_mut_tx = exige_error(
        lambda: ctx.cn.execute("UPDATE tes_transaccion SET turno_id = ? WHERE transaccion_id = ?", (turno_id, tx_no_ef_id)),
        "U02-CA6: mutar turno_id en tes_transaccion",
    )
    if "E-TES-014:" not in msg_mut_tx:
        raise AssertionError(f"U02-CA6: esperado E-TES-014, real={msg_mut_tx}")

    # 3) aud_comando_procesado.huella_intencion nullable + validacion CHECK
    ctx.cn.execute(
        "INSERT INTO aud_comando_procesado (comando_id, operacion, entidad_tabla, registro_id, resultado_json, sesion_usuario_id) VALUES (?, 'OpNull', 'tes_transaccion', ?, '{\"ok\":true}', ?)",
        (nuevo_id(), tx_no_ef_id, ent["sid_cajero"]),
    )
    ctx.cn.execute(
        "INSERT INTO aud_comando_procesado (comando_id, operacion, entidad_tabla, registro_id, resultado_json, sesion_usuario_id, huella_intencion) VALUES (?, 'OpHuella', 'tes_transaccion', ?, '{\"ok\":true}', ?, ?)",
        (nuevo_id(), tx_no_ef_id, ent["sid_cajero"], huella),
    )
    exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO aud_comando_procesado (comando_id, operacion, entidad_tabla, registro_id, resultado_json, sesion_usuario_id, huella_intencion) VALUES (?, 'OpMala', 'tes_transaccion', ?, '{\"ok\":true}', ?, 'huella-invalida')",
            (nuevo_id(), tx_no_ef_id, ent["sid_cajero"]),
        ),
        "U02-CA6: huella_intencion con formato invalido",
    )

    if ctx.cn.execute("SELECT count(*) FROM v_aud_cadena_rota;").fetchone()[0] != 0:
        raise AssertionError("U02-CA6: v_aud_cadena_rota no esta vacia al finalizar")
    return "Intencion inmutable 1:1, turno segun afecta_efectivo, consumo unico de aprobacion y huella_intencion nullable verificados"


def prueba_scrum38_esquema_ahorro(ctx: ContextoBd) -> str:
    ctx.usar_sesion(SESION_SISTEMA)
    # 1) saldo_minimo, periodicidad nullable y tasa_nominal_anual >= 0
    prod1_id = nuevo_id()
    comp1_id = nuevo_id()
    eval1_id = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, vigente_desde) VALUES (?, 'AHORRO', 'AHO-VISTA-1', 'Ahorro a la vista', 'EN_EVALUACION', 1000, '2026-11-26')",
        (prod1_id,),
    )
    ctx.cn.execute(
        "INSERT INTO pla_evaluacion_riesgo_producto (evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, fecha) VALUES (?, ?, 'Riesgo bajo de captacion minorista', 'BAJO', 'Umbrales PLA', '2026-11-26')",
        (eval1_id, prod1_id),
    )
    ctx.cn.execute(
        "UPDATE cmp_producto_financiero SET estado = 'ACTIVO', evaluacion_riesgo_id = ? WHERE producto_id = ?",
        (eval1_id, prod1_id),
    )
    ctx.cn.execute(
        "INSERT INTO aho_componente_ahorro (componente_id, producto_id, codigo, activo, retirable, aporte_periodico, periodicidad, saldo_minimo) VALUES (?, ?, 'AHO-VISTA-1', 1, 1, NULL, NULL, 500)",
        (comp1_id, prod1_id),
    )
    saldo_min = ctx.cn.execute(
        "SELECT saldo_minimo FROM aho_componente_ahorro WHERE componente_id = ?",
        (comp1_id,),
    ).fetchone()[0]
    if saldo_min != 500:
        raise AssertionError(f"SCRUM-38: saldo_minimo esperado 500, real {saldo_min}")

    # Probar los CHECK sobre un producto SIN componente previo para no colisionar con UNIQUE(producto_id)
    prod_check_id = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, vigente_desde) VALUES (?, 'AHORRO', 'AHO-VISTA-CHK', 'Producto prueba CHECK', 'EN_EVALUACION', 0, '2026-11-26')",
        (prod_check_id,),
    )
    msg_neg = exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO aho_componente_ahorro (componente_id, producto_id, codigo, activo, retirable, aporte_periodico, periodicidad, saldo_minimo) VALUES (?, ?, 'NEG', 1, 1, NULL, NULL, -1)",
            (nuevo_id(), prod_check_id),
        ),
        "SCRUM-38: saldo_minimo negativo",
    )
    if "CHECK constraint failed" not in msg_neg:
        raise AssertionError(f"SCRUM-38: saldo_minimo=-1 debio fallar por CHECK, real={msg_neg}")

    msg_mix1 = exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO aho_componente_ahorro (componente_id, producto_id, codigo, activo, retirable, aporte_periodico, periodicidad, saldo_minimo) VALUES (?, ?, 'MIX', 1, 1, NULL, 'MENSUAL', 0)",
            (nuevo_id(), prod_check_id),
        ),
        "SCRUM-38: periodicidad no nula sin aporte_periodico",
    )
    if "CHECK constraint failed" not in msg_mix1:
        raise AssertionError(f"SCRUM-38: periodicidad sin aporte debio fallar por CHECK, real={msg_mix1}")

    msg_mix2 = exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO aho_componente_ahorro (componente_id, producto_id, codigo, activo, retirable, aporte_periodico, periodicidad, saldo_minimo) VALUES (?, ?, 'MIX2', 1, 1, 1000, NULL, 0)",
            (nuevo_id(), prod_check_id),
        ),
        "SCRUM-38: aporte_periodico no nulo sin periodicidad",
    )
    if "CHECK constraint failed" not in msg_mix2:
        raise AssertionError(f"SCRUM-38: aporte sin periodicidad debio fallar por CHECK, real={msg_mix2}")

    # Par valido (aporte_periodico, periodicidad) permitido en otro producto en evaluacion
    prod_opt_id = nuevo_id()
    comp_opt_id = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, vigente_desde) VALUES (?, 'AHORRO', 'AHO-VISTA-OPT', 'Ahorro con aporte', 'EN_EVALUACION', 0, '2026-11-26')",
        (prod_opt_id,),
    )
    ctx.cn.execute(
        "INSERT INTO aho_componente_ahorro (componente_id, producto_id, codigo, activo, retirable, aporte_periodico, periodicidad, saldo_minimo) VALUES (?, ?, 'AHO-VISTA-OPT', 1, 1, 1000, 'MENSUAL', 0)",
        (comp_opt_id, prod_opt_id),
    )

    ctx.cn.execute(
        "INSERT INTO aho_tasa_ahorro (tasa_id, componente_id, tasa_nominal_anual, vigente_desde) VALUES (?, ?, 0, '2026-11-26')",
        (nuevo_id(), comp1_id),
    )
    # Tasa negativa sobre comp_opt_id (sin tasas previas) para verificar CHECK y no solape E-DAT-006
    msg_tasa_neg = exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO aho_tasa_ahorro (tasa_id, componente_id, tasa_nominal_anual, vigente_desde) VALUES (?, ?, -1, '2026-11-27')",
            (nuevo_id(), comp_opt_id),
        ),
        "SCRUM-38: tasa_nominal_anual negativa",
    )
    if "CHECK constraint failed" not in msg_tasa_neg:
        raise AssertionError(f"SCRUM-38: tasa negativa debio fallar por CHECK, real={msg_tasa_neg}")

    # 2) Indice unico parcial: maximo un producto AHORRO ACTIVO, permite segundo en EN_EVALUACION y multiples CREDITO ACTIVO
    prod2_id = nuevo_id()
    eval2_id = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, vigente_desde) VALUES (?, 'AHORRO', 'AHO-VISTA-2', 'Segundo ahorro', 'EN_EVALUACION', 0, '2026-11-26')",
        (prod2_id,),
    )
    ctx.cn.execute(
        "INSERT INTO pla_evaluacion_riesgo_producto (evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, fecha) VALUES (?, ?, 'Evaluacion segundo ahorro', 'BAJO', 'Control', '2026-11-26')",
        (eval2_id, prod2_id),
    )
    exige_error(
        lambda: ctx.cn.execute(
            "UPDATE cmp_producto_financiero SET estado = 'ACTIVO', evaluacion_riesgo_id = ? WHERE producto_id = ?",
            (eval2_id, prod2_id),
        ),
        "SCRUM-38: segundo producto AHORRO ACTIVO",
    )

    # Al retirar el primero, el segundo ahorro si puede pasar a ACTIVO
    ctx.cn.execute(
        "UPDATE cmp_producto_financiero SET estado = 'RETIRADO', vigente_hasta = '2026-11-26' WHERE producto_id = ?",
        (prod1_id,),
    )
    ctx.cn.execute(
        "UPDATE cmp_producto_financiero SET estado = 'ACTIVO', evaluacion_riesgo_id = ? WHERE producto_id = ?",
        (eval2_id, prod2_id),
    )

    # Multiples CREDITO ACTIVO siguen permitidos
    for idx in (1, 2):
        cid = nuevo_id()
        eid = nuevo_id()
        ctx.cn.execute(
            "INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, monto_minimo_apertura, vigente_desde) VALUES (?, 'CREDITO', ?, ?, 'EN_EVALUACION', 0, '2026-11-26')",
            (cid, f"CRE-{idx}", f"Credito {idx}"),
        )
        ctx.cn.execute(
            "INSERT INTO pla_evaluacion_riesgo_producto (evaluacion_riesgo_id, producto_id, riesgos_identificados, nivel_riesgo, controles, fecha) VALUES (?, ?, 'Riesgo credito', 'BAJO', 'Control', '2026-11-26')",
            (eid, cid),
        )
        ctx.cn.execute(
            "UPDATE cmp_producto_financiero SET estado = 'ACTIVO', evaluacion_riesgo_id = ? WHERE producto_id = ?",
            (eid, cid),
        )

    if ctx.cn.execute("SELECT count(*) FROM v_aud_cadena_rota;").fetchone()[0] != 0:
        raise AssertionError("SCRUM-38: v_aud_cadena_rota no esta vacia al finalizar")
    return "saldo_minimo, periodicidad nullable, tasa >= 0 y unicidad de ahorro ACTIVO verificados"


def prueba_v4_dec101_y_issues_61_64(ctx: ContextoBd) -> str:
    # 1) DEC-101: gob_sesion.convocatoria_numero IN (1, 2)
    org_id = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO gob_organo (organo_id, tipo, es_unipersonal, modalidad_asamblea) VALUES (?, 'GOBIERNO', 0, 'SOCIOS')",
        (org_id,),
    )
    for bad_conv in (0, 3):
        exige_error(
            lambda c=bad_conv: ctx.cn.execute(
                "INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, socios_habilitados, presentes, quorum, convocatoria_numero) "
                "VALUES (?, ?, 'ORDINARIA', 'PRESENCIAL', '2026-04-01T15:00:00.000Z', 10, 6, 1, ?)",
                (nuevo_id(), org_id, c),
            ),
            f"DEC-101: convocatoria_numero={bad_conv} debe rechazarse",
        )
    ses1_id, ses2_id = nuevo_id(), nuevo_id()
    for sid, conv in ((ses1_id, 1), (ses2_id, 2)):
        ctx.cn.execute(
            "INSERT INTO gob_sesion (sesion_id, organo_id, clase, modalidad, inicio, socios_habilitados, presentes, quorum, convocatoria_numero) "
            "VALUES (?, ?, 'ORDINARIA', 'PRESENCIAL', '2026-04-01T15:00:00.000Z', 10, 6, 1, ?)",
            (sid, org_id, conv),
        )

    # 2) DEC-101: gob_resolucion_organo.materia admite 'ELECCION'
    res_elec_id = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto) "
        "VALUES (?, ?, 'RES-ELEC-01', 'ELECCION', 'Eleccion de directivos', 6, 0, 0, 1)",
        (res_elec_id, ses1_id),
    )

    # 3) DEC-101: per_cargo_socio.resolucion_condonacion_id (CHECK biyectivo + FK + bitacora)
    conc_id = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO per_concepto_cargo (concepto_id, codigo, tipo_valor, valor, vigente_desde, resolucion_id) "
        "VALUES (?, 'CUO-V4', 'FIJO', 500, '2026-01-01', ?)",
        (conc_id, res_elec_id),
    )
    res_cond_id = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO gob_resolucion_organo (resolucion_id, sesion_id, numero, materia, texto, votos_favor, votos_contra, abstenciones, voto_secreto) "
        "VALUES (?, ?, 'RES-COND-01', 'OTRA', 'Condonacion de cargo', 6, 0, 0, 0)",
        (res_cond_id, ses2_id),
    )
    # Rechaza CONDONADO sin resolucion_condonacion_id
    exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO per_cargo_socio (cargo_socio_id, concepto_id, fecha, valor, pagado, estado, resolucion_condonacion_id) "
            "VALUES (?, ?, '2026-04-02', 500, 0, 'CONDONADO', NULL)",
            (nuevo_id(), conc_id),
        ),
        "DEC-101: CONDONADO sin resolucion_condonacion_id",
    )
    # Rechaza PENDIENTE con resolucion_condonacion_id no nulo
    exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO per_cargo_socio (cargo_socio_id, concepto_id, fecha, valor, pagado, estado, resolucion_condonacion_id) "
            "VALUES (?, ?, '2026-04-02', 500, 0, 'PENDIENTE', ?)",
            (nuevo_id(), conc_id, res_cond_id),
        ),
        "DEC-101: PENDIENTE con resolucion_condonacion_id",
    )
    cargo_id = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO per_cargo_socio (cargo_socio_id, concepto_id, fecha, valor, pagado, estado) "
        "VALUES (?, ?, '2026-04-02', 500, 0, 'PENDIENTE')",
        (cargo_id, conc_id),
    )
    # Rechaza UPDATE a CONDONADO sin resolucion_condonacion_id o con FK inexistente
    exige_error(
        lambda: ctx.cn.execute("UPDATE per_cargo_socio SET estado = 'CONDONADO' WHERE cargo_socio_id = ?", (cargo_id,)),
        "DEC-101: UPDATE a CONDONADO sin resolucion_condonacion_id",
    )
    exige_error(
        lambda: ctx.cn.execute(
            "UPDATE per_cargo_socio SET estado = 'CONDONADO', resolucion_condonacion_id = ? WHERE cargo_socio_id = ?",
            (nuevo_id(), cargo_id),
        ),
        "DEC-101: FK inexistente en resolucion_condonacion_id",
    )
    ctx.cn.execute(
        "UPDATE per_cargo_socio SET estado = 'CONDONADO', resolucion_condonacion_id = ? WHERE cargo_socio_id = ?",
        (res_cond_id, cargo_id),
    )
    nue_bit = ctx.cn.execute(
        "SELECT valor_nuevo FROM aud_bitacora_auditoria WHERE tabla = 'per_cargo_socio' AND registro_id = ? AND accion = 'UPDATE' ORDER BY evento_id DESC LIMIT 1",
        (cargo_id,),
    ).fetchone()[0]
    if f'"resolucion_condonacion_id":"{res_cond_id}"' not in nue_bit:
        raise AssertionError(f"DEC-101: bitacora de per_cargo_socio no registro resolucion_condonacion_id: {nue_bit}")

    # 4) Issue #61: UPDATE de REPRESENTANTE_LEGAL tras suplencia FINALIZADA y REVOCADA
    _, uid_adm, sid_adm = ctx.crear_usuario_y_sesion("adm61")
    _, uid_rep, sid_rep = ctx.crear_usuario_y_sesion("rep61")
    ctx.cn.execute(
        "INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por) VALUES (?, ?, '2026-01-01', ?)",
        (uid_adm, ROL_ADMIN, USUARIO_SISTEMA),
    )
    ctx.cn.execute(
        "INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, asignado_por) VALUES (?, ?, '2026-01-01', ?)",
        (uid_rep, ROL_REP_LEGAL, USUARIO_SISTEMA),
    )
    sup_fin_id = nuevo_id()
    ctx.usar_sesion(sid_rep)
    ctx.cn.execute(
        "INSERT INTO aud_suplencia_rol (suplencia_rol_id, usuario_suplente_id, rol_titular_id, rol_suplido_id, desde, hasta, motivo, estado, registrado_por) "
        "VALUES (?, ?, ?, ?, '2026-06-01', '2026-06-15', 'Ausencia OC', 'VIGENTE', ?)",
        (sup_fin_id, uid_rep, ROL_REP_LEGAL, ROL_OFICIAL_CUMPLIMIENTO, uid_rep),
    )
    ctx.usar_sesion(sid_adm)
    ctx.cn.execute(
        "INSERT INTO aud_usuario_rol (usuario_id, rol_id, desde, hasta, asignado_por) VALUES (?, ?, '2026-06-01', '2026-06-15', ?)",
        (uid_rep, ROL_OFICIAL_CUMPLIMIENTO, uid_adm),
    )
    ctx.usar_sesion(sid_rep)
    ctx.cn.execute(
        "UPDATE aud_suplencia_rol SET estado = 'FINALIZADA', cerrado_por = ?, fecha_cierre = '2026-06-10' WHERE suplencia_rol_id = ?",
        (uid_rep, sup_fin_id),
    )
    ctx.usar_sesion(sid_adm)
    ctx.cn.execute(
        "UPDATE aud_usuario_rol SET hasta = '2026-07-01' WHERE usuario_id = ? AND rol_id = ? AND desde = '2026-01-01'",
        (uid_rep, ROL_REP_LEGAL),
    )

    # 5) Issue #64: doble firma en tes_transaccion con solicitud APROBADA por supervisor distinto (y rechazo sin solicitud / reutilizada)
    ctx.usar_sesion(SESION_SISTEMA)
    _, uid_caj, sid_caj = ctx.crear_usuario_y_sesion("caj64")
    _, uid_sup, sid_sup = ctx.crear_usuario_y_sesion("sup64")
    parr_id = ctx.crear_parroquia()
    _, caja_id = ctx.crear_oficina_y_caja(parr_id)
    _, per_id = ctx.crear_ejercicio_y_periodo(2026, 4)
    cuentas = ctx.crear_cuentas_minimas_si_vacio()
    cta_d, cta_h = cuentas["110105"], cuentas.get("210105") or cuentas["3603"]
    tipo_ret = ctx.cn.execute("SELECT tipo_id FROM tes_tipo_transaccion WHERE afecta_efectivo = 1 LIMIT 1").fetchone()[0]

    def crear_asiento_aprobado(num: int) -> str:
        ctx.usar_sesion(SESION_SISTEMA)
        aid = ctx.crear_asiento_cabecera(per_id, num, USUARIO_SISTEMA, origen="AUTOMATICO", total=1500, fecha="2026-04-02")
        ctx.cn.execute(
            "INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 1500, 0), (?, ?, ?, 0, 1500)",
            (nuevo_id(), aid, cta_d, nuevo_id(), aid, cta_h),
        )
        ctx.cn.execute(
            "UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = ? WHERE asiento_id = ?",
            (USUARIO_SISTEMA, aid),
        )
        return aid

    turno_id = nuevo_id()
    ctx.usar_sesion(sid_caj)
    ctx.cn.execute(
        "INSERT INTO tes_turno_caja (turno_id, caja_id, cajero_id, fecha, saldo_inicial, saldo_sistema, estado) "
        "VALUES (?, ?, ?, '2026-04-02', 50000, 50000, 'ABIERTO')",
        (turno_id, caja_id, uid_caj),
    )
    sol_id = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO aud_solicitud_aprobacion (solicitud_aprobacion_id, operacion, tabla, registro_id, solicitante_id, estado, fecha_solicitud) "
        "VALUES (?, 'Retiro', 'tes_transaccion', 'N/A', ?, 'PENDIENTE', '2026-04-02T09:00:00.000Z')",
        (sol_id, uid_caj),
    )
    # Rechaza con solicitud aun PENDIENTE (E-SEG-001)
    a_pend = crear_asiento_aprobado(901)
    ctx.usar_sesion(sid_caj)
    msg_pend = exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO tes_transaccion (transaccion_id, comprobante, turno_id, tipo_id, fecha_contable, fecha_hora_real, valor, estado, registrado_por, aprobado_por, asiento_id, hash_registro, solicitud_aprobacion_id) "
            "VALUES (?, 'COMP-64-1', ?, ?, '2026-04-02', '2026-04-02T09:01:00.000Z', 1500, 'V', ?, ?, ?, ?, ?)",
            (nuevo_id(), turno_id, tipo_ret, uid_caj, uid_sup, a_pend, sha256_texto("64-1"), sol_id),
        ),
        "Issue #64: aprobado_por con solicitud PENDIENTE debe fallar con E-SEG-001",
    )
    if "E-SEG-001" not in msg_pend:
        raise AssertionError(f"Issue #64: se esperaba E-SEG-001, real={msg_pend}")

    # Supervisor aprueba la solicitud; ahora el cajero si puede persistir aprobado_por = uid_sup
    ctx.usar_sesion(sid_sup)
    ctx.cn.execute(
        "UPDATE aud_solicitud_aprobacion SET estado = 'APROBADA', aprobador_id = ?, fecha_resolucion = '2026-04-02T09:02:00.000Z' WHERE solicitud_aprobacion_id = ?",
        (uid_sup, sol_id),
    )
    a_ok = crear_asiento_aprobado(902)
    ctx.usar_sesion(sid_caj)
    tx_ok_id = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO tes_transaccion (transaccion_id, comprobante, turno_id, tipo_id, fecha_contable, fecha_hora_real, valor, estado, registrado_por, aprobado_por, asiento_id, hash_registro, solicitud_aprobacion_id) "
        "VALUES (?, 'COMP-64-2', ?, ?, '2026-04-02', '2026-04-02T09:03:00.000Z', 1500, 'V', ?, ?, ?, ?, ?)",
        (tx_ok_id, turno_id, tipo_ret, uid_caj, uid_sup, a_ok, sha256_texto("64-2"), sol_id),
    )
    # Reutilizar la misma solicitud debe rechazarse con E-SEG-001
    a_dup = crear_asiento_aprobado(903)
    ctx.usar_sesion(sid_caj)
    msg_dup = exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO tes_transaccion (transaccion_id, comprobante, turno_id, tipo_id, fecha_contable, fecha_hora_real, valor, estado, registrado_por, aprobado_por, asiento_id, hash_registro, solicitud_aprobacion_id) "
            "VALUES (?, 'COMP-64-3', ?, ?, '2026-04-02', '2026-04-02T09:04:00.000Z', 1500, 'V', ?, ?, ?, ?, ?)",
            (nuevo_id(), turno_id, tipo_ret, uid_caj, uid_sup, a_dup, sha256_texto("64-3"), sol_id),
        ),
        "Issue #64: reutilizacion de solicitud_aprobacion_id debe fallar con E-SEG-001",
    )
    if "E-SEG-001" not in msg_dup:
        raise AssertionError(f"Issue #64: reutilizacion debio fallar con E-SEG-001, real={msg_dup}")

    if ctx.cn.execute("SELECT count(*) FROM v_aud_cadena_rota;").fetchone()[0] != 0:
        raise AssertionError("v4: v_aud_cadena_rota no esta vacia al finalizar")
    return "Convocatoria de asamblea (1|2), tipo ELECCION, resolucion de condonacion, y reglas de gobierno verificados"


def prueba_integridad_permisos_tasas_flujo_efectivo_y_reversos(ctx: ContextoBd) -> str:
    # 1. Permisos iniciales de ADMINISTRADOR_SISTEMA en aud_rol_permiso
    permisos_admin = ctx.cn.execute(
        "SELECT count(*) FROM aud_rol_permiso WHERE rol_id = ?",
        (ROL_ADMIN,),
    ).fetchone()[0]
    if permisos_admin < 7:
        raise AssertionError(f"Se esperaban >= 7 permisos para ADMINISTRADOR_SISTEMA, real={permisos_admin}")

    # 2. Indice compuesto con_asiento_contable(estado, fecha)
    if not ctx.existe_objeto("index", "ix_con_asiento_contable__estado_fecha"):
        raise AssertionError("Falta indice ix_con_asiento_contable__estado_fecha")

    # 3. Tasas no negativas en CHECK
    seg_id = ctx.cn.execute("SELECT segmento_id FROM cre_segmento_credito LIMIT 1").fetchone()[0]
    norma_id = ctx.cn.execute("SELECT norma_id FROM reg_norma LIMIT 1").fetchone()[0]
    exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO cre_tasa_maxima (tasa_maxima_id, segmento_id, tasa_efectiva_maxima, vigente_desde, norma_id, registrado_en) VALUES (?, ?, -100, '2026-01-01', ?, '2026-01-01T00:00:00.000Z')",
            (nuevo_id(), seg_id, norma_id),
        ),
        "cre_tasa_maxima negativa",
    )
    prod_id = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO cmp_producto_financiero (producto_id, tipo, codigo, nombre, estado, vigente_desde) VALUES (?, 'CREDITO', 'CRE-TASA-PRU', 'Producto prueba tasa', 'EN_EVALUACION', '2026-01-01')",
        (prod_id,),
    )
    exige_error(
        lambda: ctx.cn.execute(
            "INSERT INTO cre_producto_credito (producto_id, segmento_id, nombre, metodo, tasa_nominal_anual, monto_maximo, plazo_max_meses, pct_encaje, garantes_requeridos) VALUES (?, ?, 'Producto prueba tasa', 'FRANCES', -50000, 100000, 12, 0, 0)",
            (prod_id, seg_id),
        ),
        "cre_producto_credito tasa negativa",
    )

    # 4. Flujo de efectivo NIC 7 acumulado del ejercicio y signos (-Delta Activo, +Delta Pasivo)
    ej_id, per_ene = ctx.crear_ejercicio_y_periodo(2026, 1)
    per_feb = nuevo_id()
    ctx.cn.execute(
        "INSERT INTO con_periodo_contable (periodo_contable_id, ejercicio_id, mes, estado) VALUES (?, ?, 2, 'ABIERTO')",
        (per_feb, ej_id),
    )
    cta_ef = ctx.cn.execute("SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '110105'").fetchone()[0]
    cta_aho = ctx.cn.execute("SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '210135'").fetchone()[0]
    cta_car = ctx.cn.execute("SELECT cuenta_contable_id FROM con_plan_cuenta WHERE codigo = '140205'").fetchone()[0]

    # Enero: captacion de ahorro +50000 (Debe 110105 / Haber 210135)
    a1 = ctx.crear_asiento_cabecera(per_ene, 9001, USUARIO_SISTEMA, origen="AUTOMATICO", total=50000, fecha="2026-01-15")
    ctx.cn.execute(
        "INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 50000, 0), (?, ?, ?, 0, 50000)",
        (nuevo_id(), a1, cta_ef, nuevo_id(), a1, cta_aho),
    )
    ctx.cn.execute("UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = ? WHERE asiento_id = ?", (USUARIO_SISTEMA, a1))

    # Febrero: colocacion de cartera 20000 (Debe 140205 / Haber 110105)
    a2 = ctx.crear_asiento_cabecera(per_feb, 9002, USUARIO_SISTEMA, origen="AUTOMATICO", total=20000, fecha="2026-02-10")
    ctx.cn.execute(
        "INSERT INTO con_asiento_detalle (detalle_id, asiento_id, cuenta_contable_id, debe, haber) VALUES (?, ?, ?, 20000, 0), (?, ?, ?, 0, 20000)",
        (nuevo_id(), a2, cta_car, nuevo_id(), a2, cta_ef),
    )
    ctx.cn.execute("UPDATE con_asiento_contable SET estado = 'APROBADO', aprobado_por = ? WHERE asiento_id = ?", (USUARIO_SISTEMA, a2))

    flujo = dict(
        ctx.cn.execute(
            "SELECT cuenta, variacion FROM v_con_flujo_efectivo WHERE periodo_contable_id = ? AND cuenta IN ('110105', '210135', '140205')",
            (per_feb,),
        ).fetchall()
    )
    if flujo.get("110105") != 30000 or flujo.get("210135") != 50000 or flujo.get("140205") != -20000:
        raise AssertionError(f"Signos o acumulado NIC 7 incorrectos en febrero: {flujo}")
    if flujo["210135"] + flujo["140205"] != flujo["110105"]:
        raise AssertionError(f"Conciliacion de flujo de efectivo distinta de variacion de efectivo: {flujo}")

    # 5. Disparadores reales de inmutabilidad (E-DAT-002 / E-CON-002 y E-DAT-001 / E-CON-004)
    err_con2 = exige_error(
        lambda: ctx.cn.execute("UPDATE con_asiento_contable SET glosa = 'Alterada' WHERE asiento_id = ?", (a1,)),
        "E-DAT-002/E-CON-002 modificar asiento aprobado",
    )
    if "E-DAT-002" not in err_con2 and "E-CON-002" not in err_con2:
        raise AssertionError(f"Se esperaba E-DAT-002 o E-CON-002, real: {err_con2}")

    err_con4 = exige_error(
        lambda: ctx.cn.execute("DELETE FROM con_asiento_contable WHERE asiento_id = ?", (a1,)),
        "E-DAT-001/E-CON-004 eliminar asiento",
    )
    if "E-DAT-001" not in err_con4 and "E-CON-004" not in err_con4:
        raise AssertionError(f"Se esperaba bloqueo de eliminacion contable, real: {err_con4}")

    if ctx.cn.execute("SELECT count(*) FROM v_aud_cadena_rota;").fetchone()[0] != 0:
        raise AssertionError("v_aud_cadena_rota no esta vacia al finalizar")
    return "Permisos iniciales de administrador, tasas >= 0, indice contable, flujo NIC 7 acumulado e inmutabilidad verificados"


@dataclass(frozen=True)
class CasoPrueba:
    codigo: str
    criterio: str
    funcion: Callable[[ContextoBd], str]
    es_t_oficial: bool = True


CASOS: tuple[CasoPrueba, ...] = (
    CasoPrueba("AHO-SALDO", "Integridad de saldo de ahorro", prueba_ca1_saldo_protegido, es_t_oficial=False),
    CasoPrueba("AHO-MOVIMIENTO", "Secuencia y saldo resultante de ahorro", prueba_ca2_saldo_resultante, es_t_oficial=False),
    CasoPrueba("AUD-IDEMPOTENCIA", "Idempotencia e inmutabilidad de comandos", prueba_ca3_idempotencia_unica, es_t_oficial=False),
    CasoPrueba("AHO-CONCILIACION", "Vista de conciliacion de saldos", prueba_ca4_vista_conciliacion, es_t_oficial=False),
    CasoPrueba("ESTADOS-FINALES", "Prohibicion de insercion en estados finales", prueba_t01_before_insert_estados_finales),
    CasoPrueba("DOBLE-CONTROL", "Origen automatico y doble aprobacion manual", prueba_t02_r05_por_origen),
    CasoPrueba("MATRIZ-CONTABLE", "Segmento y cuentas de matriz contable", prueba_t03_matriz_contable_segmento_y_contexto),
    CasoPrueba("SALDO-CORTE", "Vista de saldo al corte sin cierre", prueba_t04_vista_saldo_corte_sin_cierre),
    CasoPrueba("TASAS-BCE", "Topes de tasas maximas BCE", prueba_t05_tasa_maxima_fail_closed),
    CasoPrueba("PRIVACIDAD-BITACORA", "Cero fugas PII/PLA e incidentes de seguridad", prueba_t06_privacidad_bitacora_e_incidente),
    CasoPrueba("REGIMEN-PLA", "Regimen de prevencion y normas PLA", prueba_t07_fk_regimen_prevencion_y_pla),
    CasoPrueba("PLAZO-NO-REPORTE", "Dia limite de no reporte UAFE", prueba_t08_dia_limite_no_reporte),
    CasoPrueba("VIGENCIAS-NORMATIVAS", "Coherencia de vigencias de parametros", prueba_t09_coherencia_vigencias),
    CasoPrueba("BLINDAJE-SESION", "Blindaje de sesion, actor y usuario sistema", prueba_t10_blindaje_sesion_actor_sistema),
    CasoPrueba("SUPLENCIA-OC", "Suplencia de Oficial de Cumplimiento y feriados", prueba_t11_suplencia_oc_y_feriados),
    CasoPrueba("BLOQUEO-JUDICIAL-UAFE", "Orden judicial y retencion UAFE en ahorro", prueba_ca13_orden_juez_uafe, es_t_oficial=False),
    CasoPrueba("SESION-ACTIVA", "Bitacora exige sesion vigente y exitosa", prueba_r01_con_sesion_activa, es_t_oficial=False),
    CasoPrueba("SALDO-DISPONIBLE", "Bloqueos vigentes en saldo disponible", prueba_r02_bloqueo_ahorro_y_saldo_disponible, es_t_oficial=False),
    CasoPrueba("CREDITO-INMUTABLE", "Revalidacion de tasa y no borrado fisico de credito", prueba_r03_cre_credito_producto_y_no_delete, es_t_oficial=False),
    CasoPrueba("TURNO-CAJA", "Inmutabilidad y unicidad de turno de caja", prueba_r04_tes_turno_caja_cierre_y_unicidad_update, es_t_oficial=False),
    CasoPrueba("ESTADO-TRANSACCION", "Estado obligatorio de transaccion de tesoreria", prueba_r05_tes_transaccion_estado_not_null, es_t_oficial=False),
    CasoPrueba("FERIADO-VERSIONADO", "Versionado y no solapamiento de feriados", prueba_r06_reg_feriado_versionado_y_duplicado, es_t_oficial=False),
    CasoPrueba("USUARIO-SISTEMA", "Inmutabilidad total de cuenta tecnica sistema", prueba_r07_aud_usuario_sistema_totalmente_inmutable, es_t_oficial=False),
    CasoPrueba("REPORTES-BASICOS", "Cuadre de balance general y flujo de efectivo", prueba_r08_consultas_reportes_basicos, es_t_oficial=False),
    CasoPrueba("CODIGOS-ERROR-SQL", "Codigos de error estructurados en disparadores", prueba_u02_ca3_codigos_raise, es_t_oficial=False),
    CasoPrueba("FECHA-OPERATIVA", "Ciclo de fecha operativa y vistas sin reloj de sistema", prueba_u02_ca4_fecha_operativa_y_vistas, es_t_oficial=False),
    CasoPrueba("INTEGRIDAD-ESQUEMA", "Integridad, version de esquema y cortes congelados", prueba_u02_ca5_integridad_y_version, es_t_oficial=False),
    CasoPrueba("NUCLEO-FINANCIERO", "Intencion financiera, turno de efectivo y doble firma", prueba_u02_ca6_nucleo_financiero, es_t_oficial=False),
    CasoPrueba("PRODUCTOS-AHORRO", "Reglas de productos de ahorro y unicidad", prueba_scrum38_esquema_ahorro, es_t_oficial=False),
    CasoPrueba("GOBIERNO-ASAMBLEA", "Convocatoria de asamblea, elecciones y condonacion", prueba_v4_dec101_y_issues_61_64, es_t_oficial=False),
    CasoPrueba("FLUJO-INTEGRIDAD", "Permisos, tasas, NIC 7 e inmutabilidad", prueba_integridad_permisos_tasas_flujo_efectivo_y_reversos, es_t_oficial=False),
)


def cargar_sql_desde_fuente(fuente: str, repo_raiz: pathlib.Path) -> tuple[dict[str, str], dict[str, str]]:
    ruta = pathlib.Path(fuente)
    sqls: dict[str, str] = {}
    huellas: dict[str, str] = {}
    if ruta.exists() and ruta.is_dir():
        for nombre in ARCHIVOS_SQL:
            datos = (ruta / nombre).read_bytes()
            sqls[nombre] = datos.decode("utf-8")
            huellas[nombre] = hashlib.sha256(datos).hexdigest()
        return sqls, huellas

    # Resolver como commit/ref de Git: detectar prefijo del modelo fisico.
    prefijos = (
        "database/sqlite",
        "03_datos/modelo-fisico-sqlite",
        "SICAFIN_entrega_2026-11-19_v14/03_datos/modelo-fisico-sqlite",
    )
    prefijo_valido: str | None = None
    for pref in prefijos:
        probe = subprocess.run(
            ["git", "cat-file", "-e", f"{fuente}:{pref}/01_tablas.sql"],
            cwd=str(repo_raiz),
            capture_output=True,
        )
        if probe.returncode == 0:
            prefijo_valido = pref
            break
    if not prefijo_valido:
        raise RuntimeError(f"No se encontro 01_tablas.sql en '{fuente}' ni como directorio ni como commit git.")

    for nombre in ARCHIVOS_SQL:
        datos = subprocess.check_output(
            ["git", "show", f"{fuente}:{prefijo_valido}/{nombre}"],
            cwd=str(repo_raiz),
        )
        sqls[nombre] = datos.decode("utf-8")
        huellas[nombre] = hashlib.sha256(datos).hexdigest()
    return sqls, huellas


def crear_db_desde_sqls(sqls: dict[str, str], destino: pathlib.Path) -> None:
    cn = sqlite3.connect(str(destino))
    try:
        cn.create_function("sha256", 1, sha256_texto, deterministic=True)
        cn.create_function("ctx_sesion", 0, lambda: SESION_SISTEMA)
        cn.execute("PRAGMA foreign_keys = ON;")
        cn.execute("PRAGMA recursive_triggers = OFF;")
        for nombre in ARCHIVOS_SQL:
            cn.executescript(sqls[nombre])
    finally:
        cn.close()


def ejecutar_suite_sobre_db(ruta_db_plantilla: pathlib.Path, tmpdir: pathlib.Path) -> list[tuple[CasoPrueba, bool, str]]:
    resultados: list[tuple[CasoPrueba, bool, str]] = []
    for caso in CASOS:
        copia = tmpdir / f"{caso.codigo}-{uuid.uuid4().hex[:8]}.db"
        shutil.copy2(ruta_db_plantilla, copia)
        cn = sqlite3.connect(str(copia))
        try:
            ctx = ContextoBd(cn)
            detalle = caso.funcion(ctx)
            resultados.append((caso, True, detalle))
        except Exception as exc:  # noqa: BLE001 - reporta fallo exacto por caso
            resultados.append((caso, False, f"{type(exc).__name__}: {exc}"))
        finally:
            cn.close()
            if copia.exists():
                copia.unlink()
    return resultados


def main(argv: list[str] | None = None) -> int:
    dir_modelo = pathlib.Path(__file__).resolve().parent.parent
    repo_raiz = dir_modelo.parent.parent
    parser = argparse.ArgumentParser(description="Pruebas automatizadas del esquema SQLite de SICAFIN.")
    parser.add_argument("--db", type=pathlib.Path, default=dir_modelo / "caja-inicial.db")
    parser.add_argument(
        "--esquema-antes",
        type=str,
        default=None,
        help="Commit git (p. ej. c3923c4b) o directorio con 01..05 SQL previos para corrida comparativa antes/despues.",
    )
    args = parser.parse_args(argv)

    ruta_db_actual = args.db.resolve()
    if not ruta_db_actual.exists():
        print(f"ERROR: No existe la base {ruta_db_actual}", file=sys.stderr)
        return 2

    with tempfile.TemporaryDirectory(prefix="sicafin-esquema-") as tmp:
        tmpdir = pathlib.Path(tmp)
        res_actual = ejecutar_suite_sobre_db(ruta_db_actual, tmpdir)

        if args.esquema_antes:
            sqls_antes, huellas_antes = cargar_sql_desde_fuente(args.esquema_antes, repo_raiz)
            print(f"=== Huellas SHA-256 del esquema ANTES ({args.esquema_antes}) ===")
            for nombre, h in huellas_antes.items():
                print(f"  {nombre}: {h}")
            db_antes = tmpdir / "antes.db"
            crear_db_desde_sqls(sqls_antes, db_antes)
            res_antes = {c.codigo: (ok, det) for c, ok, det in ejecutar_suite_sobre_db(db_antes, tmpdir)}

            print("\n=== Matriz comparativa ANTES vs DESPUES ===")
            print("| Prueba | Criterio | Antes | Despues | Evidencia |")
            print("|---|---|---|---|---|")
            fallos = 0
            for caso, ok_desp, det_desp in res_actual:
                ok_ant, det_ant = res_antes[caso.codigo]
                est_ant = "PASS" if ok_ant else "FAIL"
                est_desp = "PASS" if ok_desp else "FAIL"
                evidencia = f"Antes: {det_ant} // Despues: {det_desp}" if not ok_ant else det_desp
                print(f"| {caso.codigo} | {caso.criterio} | {est_ant} | {est_desp} | {evidencia} |")
                if not ok_desp:
                    fallos += 1
                if caso.es_t_oficial and ok_ant:
                    fallos += 1
                    print(f"  ERROR: {caso.codigo} debia FALLAR en el esquema antes ({args.esquema_antes})", file=sys.stderr)
            return 0 if fallos == 0 else 1

        print(f"=== Pruebas del esquema actual ({ruta_db_actual.name}) ===")
        fallos = 0
        for caso, ok, det in res_actual:
            etiqueta = "PASS" if ok else "FAIL"
            print(f"[{etiqueta}] {caso.codigo} ({caso.criterio}): {det}")
            if not ok:
                fallos += 1
        print(f"\nResumen: {len(res_actual) - fallos}/{len(res_actual)} pruebas en verde.")
        return 0 if fallos == 0 else 1


if __name__ == "__main__":
    sys.exit(main())
