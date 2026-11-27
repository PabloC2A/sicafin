#!/usr/bin/env python3
"""Suite automatizada para verificar guard_seguridad.py y check_encoding.py en formatos Antigravity y Claude Code."""

from __future__ import annotations

import json
import os
import pathlib
import subprocess
import sys
import tempfile
import time

DIR_HOOKS = pathlib.Path(__file__).resolve().parent
GUARD = DIR_HOOKS / "guard_seguridad.py"
ENCODING = DIR_HOOKS / "check_encoding.py"
REPO_RAIZ = DIR_HOOKS.parents[1]


def ejecutar_hook(
    script: pathlib.Path,
    payload: dict[str, object],
    env_extra: dict[str, str] | None = None,
) -> tuple[int, str, str, float]:
    env = os.environ.copy()
    env.pop("SICAFIN_EXCEPCION_AUTORIZADA", None)
    if env_extra:
        env.update(env_extra)
    t0 = time.perf_counter()
    proc = subprocess.run(
        [sys.executable, "-I", "-X", "utf8", str(script)],
        input=json.dumps(payload, ensure_ascii=False),
        text=True,
        encoding="utf-8",
        capture_output=True,
        cwd=str(DIR_HOOKS.parent),
        env=env,
        check=False,
    )
    dt_ms = (time.perf_counter() - t0) * 1000.0
    return proc.returncode, proc.stdout.strip(), proc.stderr.strip(), dt_ms


def agy_payload(name: str, args: dict[str, object], cwd: str | None = None) -> dict[str, object]:
    return {
        "toolCall": {"id": "toolu_test", "name": name, "args": args},
        "cwd": cwd or str(REPO_RAIZ),
        "workspacePaths": [str(REPO_RAIZ)],
    }


def cc_payload(name: str, tool_input: dict[str, object], cwd: str | None = None) -> dict[str, object]:
    return {
        "tool_name": name,
        "tool_input": tool_input,
        "cwd": cwd or str(REPO_RAIZ),
    }


def probar_guard_secretos() -> int:
    pruebas = 0
    rutas_secreto = [
        ".env",
        ".env.local",
        "config/.env.production",
        "certs/servidor.key",
        "certs/cliente.pfx",
        "certs/ca.pem",
        "certs/almacen.p12",
        str(REPO_RAIZ / ".env"),
        "C:\\tmp\\secreto.pfx",
    ]
    for ruta in rutas_secreto:
        for h_agy, h_cc, arg_cc in (
            ("read_file", "Read", "file_path"),
            ("view_file", "Read", "file_path"),
            ("edit_file", "Edit", "file_path"),
            ("write_file", "Write", "file_path"),
            ("write_to_file", "Write", "TargetFile"),
            ("replace_file_content", "Edit", "TargetFile"),
            ("multi_replace_file_content", "Edit", "TargetFile"),
        ):
            rc, out, _, _ = ejecutar_hook(
                GUARD,
                agy_payload(h_agy, {"Path": ruta} if arg_cc == "file_path" else {"TargetFile": ruta}),
                env_extra={"SICAFIN_EXCEPCION_AUTORIZADA": "1"},
            )
            assert rc == 0, f"Agy secreto {ruta} rc={rc}"
            data = json.loads(out)
            assert data["decision"] == "deny", f"Agy secreto {h_agy} {ruta} -> {data}"

            rc2, _, err2, _ = ejecutar_hook(
                GUARD,
                cc_payload(h_cc, {arg_cc: ruta}),
                env_extra={"SICAFIN_EXCEPCION_AUTORIZADA": "1"},
            )
            assert rc2 == 2 and err2, f"CC secreto {h_cc} {ruta} -> rc={rc2} err={err2}"
            pruebas += 2
    return pruebas


def probar_guard_rutas_protegidas() -> int:
    pruebas = 0
    rutas_protegidas = [
        "database/sqlite/01_tablas.sql",
        "DATABASE\\SQLite\\03_disparadores.sql",
        "src/../database/sqlite/caja-inicial.db",
        "docs/LICENCIAS_TERCEROS.md",
        "packages.lock.json",
        "src/SICAFIN.Aplicacion/packages.lock.json",
        "Directory.Packages.props",
        "00_gobernanza/ADR.md",
        "../Planificacion/07_especificaciones_ia/unidades/U-00.md",
        "Leyes/LOEPS.pdf",
    ]
    for ruta in rutas_protegidas:
        # Lectura permitida
        rc, out, _, _ = ejecutar_hook(GUARD, agy_payload("read_file", {"Path": ruta}))
        assert rc == 0 and json.loads(out)["decision"] == "allow", f"Agy lectura {ruta} -> {out}"
        rc_cc, _, _, _ = ejecutar_hook(GUARD, cc_payload("Read", {"file_path": ruta}))
        assert rc_cc == 0, f"CC lectura {ruta} rc={rc_cc}"

        # Escritura bloqueada / ask sin excepción
        for h_agy, h_cc in (
            ("edit_file", "Edit"),
            ("write_file", "Write"),
            ("write_to_file", "Write"),
            ("replace_file_content", "Edit"),
            ("multi_replace_file_content", "Edit"),
        ):
            rc, out, _, _ = ejecutar_hook(GUARD, agy_payload(h_agy, {"Path": ruta}))
            assert rc == 0 and json.loads(out)["decision"] == "ask", f"Agy {h_agy} {ruta} -> {out}"
            rc_cc, _, err_cc, _ = ejecutar_hook(GUARD, cc_payload(h_cc, {"file_path": ruta}))
            assert rc_cc == 2 and err_cc, f"CC {h_cc} {ruta} -> rc={rc_cc}"

        # Excepción autorizada permite escritura en rutas protegidas (no secretos)
        rc, out, _, _ = ejecutar_hook(
            GUARD,
            agy_payload("edit_file", {"Path": ruta}),
            env_extra={"SICAFIN_EXCEPCION_AUTORIZADA": "1"},
        )
        assert rc == 0 and json.loads(out)["decision"] == "allow", f"Excepcion Agy {ruta} -> {out}"
        rc_cc, _, _, _ = ejecutar_hook(
            GUARD,
            cc_payload("Edit", {"file_path": ruta}),
            env_extra={"SICAFIN_EXCEPCION_AUTORIZADA": "1"},
        )
        assert rc_cc == 0, f"Excepcion CC {ruta} rc={rc_cc}"
        pruebas += 8
    return pruebas


def probar_guard_comandos_y_falsos_positivos() -> int:
    pruebas = 0
    comandos_bloqueados = [
        'git commit -m "feat: x\n\nCo-Authored-By: Bot <bot@example.com>"',
        'git commit -m "co-authored-by: test"',
        'git commit --no-verify -m "feat: saltando hook"',
        'git commit -n -m "feat: flag corto"',
        'git commit -anm "feat: flags combinados"',
        'git commit -S -n -m "feat: bypass con -S"',
        'git commit -a -S -n -m x',
        'git commit --gpg-sign -n -m "feat: bypass con --gpg-sign"',
        'git commit -u -n -m "feat: bypass con -u"',
        'git commit --untracked-files -n -m "feat: bypass con --untracked-files"',
        '& git commit -n -m "feat: operador llamada powershell"',
        'pwsh -Command "& git commit -n -m test"',
        'echo ok & git commit -n -m x',
        'cmd /c "echo ok & git commit -n -m x"',
        'git add . && git commit -n -m "encadenado"',
        "git push --force origin master",
        "git push -f origin master",
        "git push origin +master",
        "git -C . push --force origin HEAD:master",
        "git push -fu origin refs/heads/master",
        "git push --force-with-lease origin master",
    ]
    for cmd in comandos_bloqueados:
        rc, out, _, _ = ejecutar_hook(GUARD, agy_payload("run_command", {"CommandLine": cmd}))
        assert rc == 0 and json.loads(out)["decision"] == "deny", f"Agy cmd debe bloquear: {cmd} -> {out}"
        rc_cc, _, err_cc, _ = ejecutar_hook(GUARD, cc_payload("Bash", {"command": cmd}))
        assert rc_cc == 2 and err_cc, f"CC cmd debe bloquear: {cmd} -> rc={rc_cc}"
        pruebas += 2

    # Verificar git push --force origin HEAD segun la rama actual de .git/HEAD
    with tempfile.TemporaryDirectory(prefix="sicafin-git-head-") as tmp_git:
        raiz_git = pathlib.Path(tmp_git)
        (raiz_git / ".git").mkdir()
        (raiz_git / ".git" / "HEAD").write_text("ref: refs/heads/master\n", encoding="utf-8")
        for cmd in ("git push --force origin HEAD", "git push -f origin @"):
            rc, out, _, _ = ejecutar_hook(GUARD, agy_payload("run_command", {"CommandLine": cmd}, cwd=str(raiz_git)))
            assert rc == 0 and json.loads(out)["decision"] == "deny", f"Agy HEAD=master debe bloquear {cmd}: {out}"
            rc_cc, _, _, _ = ejecutar_hook(GUARD, cc_payload("Bash", {"command": cmd}, cwd=str(raiz_git)))
            assert rc_cc == 2, f"CC HEAD=master debe bloquear {cmd}: rc={rc_cc}"
            pruebas += 2

        (raiz_git / ".git" / "HEAD").write_text("ref: refs/heads/chore/arquitectura-agentes\n", encoding="utf-8")
        rc, out, _, _ = ejecutar_hook(
            GUARD,
            agy_payload("run_command", {"CommandLine": "git push --force origin HEAD"}, cwd=str(raiz_git)),
        )
        assert rc == 0 and json.loads(out)["decision"] == "allow", f"HEAD en rama no master permitida: {out}"
        pruebas += 1

    comandos_permitidos = [
        'dotnet test --project tests/SICAFIN.Pruebas -- --filter-trait "Historia=U-00"',
        "git log -n 5 --oneline",
        'git commit -m "docs: explica por que no usar -n ni --no-verify"',
        'git commit -mnote -a',
        'git commit -Sno -m "gpg key llamado no"',
        'git commit -unormal -m "untracked mode normal"',
        'git commit -m "msg" 2>&1',
        "git push --force-with-lease origin chore/arquitectura-agentes",
        "git push origin feat/master-fix",
        "python -I -X utf8 database/sqlite/pruebas/verificar_entrega.py",
    ]
    for cmd in comandos_permitidos:
        rc, out, _, _ = ejecutar_hook(GUARD, agy_payload("run_command", {"CommandLine": cmd}))
        assert rc == 0 and json.loads(out)["decision"] == "allow", f"Agy cmd falso positivo: {cmd} -> {out}"
        rc_cc, _, err_cc, _ = ejecutar_hook(GUARD, cc_payload("Bash", {"command": cmd}))
        assert rc_cc == 0 and not err_cc, f"CC cmd falso positivo: {cmd} -> rc={rc_cc} err={err_cc}"
        pruebas += 2

    rutas_permitidas = [
        "src/SICAFIN.Dominio/Entidades/Socio.cs",
        "src/SICAFIN.Infraestructura.Datos/database_helper.cs",
        "src/SICAFIN.Servicio/TecladoKeyService.cs",
        "src/SICAFIN.Escritorio/PemHelper.cs",
        "docs/adr/ADR-001_base-en-equipo-principal.md",
        ".mcp.example.json",
    ]
    for ruta in rutas_permitidas:
        rc, out, _, _ = ejecutar_hook(GUARD, agy_payload("edit_file", {"Path": ruta}))
        assert rc == 0 and json.loads(out)["decision"] == "allow", f"Agy falso positivo ruta {ruta} -> {out}"
        rc_cc, _, _, _ = ejecutar_hook(GUARD, cc_payload("Edit", {"file_path": ruta}))
        assert rc_cc == 0, f"CC falso positivo ruta {ruta} rc={rc_cc}"
        pruebas += 2

    # Herramienta no interceptada
    rc, out, _, _ = ejecutar_hook(GUARD, agy_payload("search_web", {"query": ".env"}))
    assert rc == 0 and json.loads(out)["decision"] == "allow"
    pruebas += 1
    return pruebas


def probar_check_encoding() -> int:
    pruebas = 0
    with tempfile.TemporaryDirectory(prefix="sicafin-hooks-test-") as tmp:
        raiz_tmp = pathlib.Path(tmp)
        (raiz_tmp / "src").mkdir(parents=True)
        (raiz_tmp / "database" / "sqlite").mkdir(parents=True)
        (raiz_tmp / ".github" / "workflows").mkdir(parents=True)
        (raiz_tmp / ".agents" / "hooks").mkdir(parents=True)

        casos = [
            ("src/Valido.cs", b"\xef\xbb\xbfnamespace Sicafin;\r\n", False),
            ("src/SinBom.cs", b"namespace Sicafin;\r\n", True),
            ("src/ConLf.cs", b"\xef\xbb\xbfnamespace Sicafin;\n", True),
            ("database/sqlite/valido.sql", b"PRAGMA foreign_keys = ON;\n", False),
            ("database/sqlite/con_bom.sql", b"\xef\xbb\xbfPRAGMA foreign_keys = ON;\n", True),
            ("database/sqlite/con_crlf.sql", b"PRAGMA foreign_keys = ON;\r\n", True),
            (".github/workflows/valido.yml", b"name: CI\r\non: push\r\n", False),
            (".github/workflows/con_bom.yml", b"\xef\xbb\xbfname: CI\r\n", True),
            (".github/workflows/con_lf.yml", b"name: CI\non: push\n", True),
            (".agents/nota_valida.md", b"# Titulo\n", False),
            (".agents/nota_con_bom.md", b"\xef\xbb\xbf# Titulo\n", True),
            (".agents/nota_con_crlf.md", b"# Titulo\r\n", True),
            (".agents/config_valido.json", b"{}\n", False),
            (".agents/config_con_crlf.json", b"{}\r\n", True),
            (".agents/hooks/script_valido.py", b"print(1)\n", False),
            (".agents/hooks/script_con_bom.py", b"\xef\xbb\xbfprint(1)\n", True),
            ("src/inexistente.cs", None, False),
        ]

        for rel, contenido, espera_aviso in casos:
            archivo = raiz_tmp / rel
            if contenido is not None:
                archivo.write_bytes(contenido)

            rc, out, err, _ = ejecutar_hook(
                ENCODING,
                agy_payload("multi_replace_file_content", {"TargetFile": rel}, cwd=str(raiz_tmp)),
            )
            assert rc == 0 and out == "{}", f"Agy encoding {rel} -> rc={rc} out={out}"
            assert bool(err) == espera_aviso, f"Agy encoding {rel} espera_aviso={espera_aviso}, err={err!r}"

            rc_cc, _, err_cc, _ = ejecutar_hook(
                ENCODING,
                cc_payload("Write", {"file_path": str(archivo)}, cwd=str(raiz_tmp)),
            )
            assert rc_cc == 0, f"CC encoding {rel} -> rc={rc_cc}"
            assert bool(err_cc) == espera_aviso, f"CC encoding {rel} espera_aviso={espera_aviso}, err={err_cc!r}"
            pruebas += 2

        for crudo in ("", "{json invalido"):
            proc = subprocess.run(
                [sys.executable, "-I", "-X", "utf8", str(ENCODING)],
                input=crudo,
                text=True,
                encoding="utf-8",
                capture_output=True,
                cwd=str(DIR_HOOKS.parent),
                check=False,
            )
            assert proc.returncode == 0 and proc.stdout.strip() == "{}", f"Empty/bad JSON PostToolUse -> rc={proc.returncode} out={proc.stdout!r}"
            pruebas += 1

    return pruebas


def main() -> int:
    total = 0
    total += probar_guard_secretos()
    total += probar_guard_rutas_protegidas()
    total += probar_guard_comandos_y_falsos_positivos()
    total += probar_check_encoding()
    print(f"[PASS] probar_hooks.py: {total} aserciones ejecutadas en formatos Antigravity y Claude Code (100 % PASS).")
    return 0


if __name__ == "__main__":
    sys.exit(main())
