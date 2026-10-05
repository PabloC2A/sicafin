"""Inspección local de solo lectura: configuración del proceso y totales SQLCipher.

No inicializa SICAFIN, no aplica migraciones y no muestra credenciales ni registros personales.
Uso: python inspeccionar_base.py PID
"""
import ctypes as c
from ctypes import wintypes as w
import json
import os
from pathlib import Path
import re
import sys

ROOT = Path(__file__).resolve().parents[3]
OUT = Path(__file__).parent
kernel = c.WinDLL('kernel32', use_last_error=True)
kernel.OpenProcess.argtypes = [w.DWORD, w.BOOL, w.DWORD]
kernel.OpenProcess.restype = w.HANDLE
kernel.ReadProcessMemory.argtypes = [w.HANDLE, c.c_void_p, c.c_void_p, c.c_size_t, c.POINTER(c.c_size_t)]
kernel.ReadProcessMemory.restype = w.BOOL
kernel.CloseHandle.argtypes = [w.HANDLE]
kernel.QueryFullProcessImageNameW.argtypes = [w.HANDLE, w.DWORD, w.LPWSTR, c.POINTER(w.DWORD)]
kernel.QueryFullProcessImageNameW.restype = w.BOOL
nt = c.WinDLL('ntdll')

class PBI(c.Structure):
    _fields_ = [('reserved', c.c_void_p), ('peb', c.c_void_p), ('r2', c.c_void_p * 2),
                ('pid', c.c_size_t), ('r3', c.c_void_p)]

nt.NtQueryInformationProcess.argtypes = [w.HANDLE, w.ULONG, c.c_void_p, w.ULONG, c.POINTER(w.ULONG)]
nt.NtQueryInformationProcess.restype = c.c_long

def process_configuration(pid):
    handle = kernel.OpenProcess(0x410, False, pid)
    if not handle:
        raise RuntimeError('No se pudo leer la configuración del proceso SICAFIN.')
    def read(address, size):
        buf = c.create_string_buffer(size)
        count = c.c_size_t()
        if not kernel.ReadProcessMemory(handle, address, buf, size, c.byref(count)):
            raise RuntimeError('No se pudo leer memoria de configuración del proceso.')
        return buf.raw[:count.value]
    try:
        image_path = c.create_unicode_buffer(32768)
        image_size = w.DWORD(len(image_path))
        if not kernel.QueryFullProcessImageNameW(handle, 0, image_path, c.byref(image_size)):
            raise RuntimeError('No se pudo verificar el ejecutable del proceso.')
        expected = ROOT / 'SICAFIN.Desktop/bin/Debug/net10.0/SICAFIN.Desktop.exe'
        if Path(image_path.value).resolve() != expected.resolve():
            raise RuntimeError('El proceso no es el ejecutable SICAFIN de este repositorio.')
        info = PBI()
        if nt.NtQueryInformationProcess(handle, 0, c.byref(info), c.sizeof(info), None) != 0:
            raise RuntimeError('No se pudo resolver la configuración del proceso.')
        params = int.from_bytes(read(info.peb + 0x20, 8), 'little')
        env_ptr = int.from_bytes(read(params + 0x80, 8), 'little')
        descriptor = read(params + 0x70, 16)
        length = int.from_bytes(descriptor[:2], 'little')
        command = read(int.from_bytes(descriptor[8:16], 'little'), length).decode('utf-16-le')
        raw = b''
        # Read page-bounded fragments, stopping at the UTF-16 environment terminator.
        for _ in range(256):
            size = 4096 - ((env_ptr + len(raw)) % 4096)
            raw += read(env_ptr + len(raw), size)
            terminator = next((i for i in range(0, len(raw)-3, 2) if raw[i:i+4] == b'\0\0\0\0'), None)
            if terminator is not None:
                raw = raw[:terminator]
                break
        else:
            raise RuntimeError('Bloque de entorno no terminado; inspección interrumpida.')
        environment = {}
        for item in raw.decode('utf-16-le').split('\0'):
            if '=' in item and not item.startswith('='):
                name, value = item.split('=', 1)
                environment[name.upper()] = value
        return command, environment
    finally:
        kernel.CloseHandle(handle)

pid = int(sys.argv[1])
command, environment = process_configuration(pid)
def arg(name):
    found = re.findall(r'--' + re.escape(name) + r'(?:=|\s+)(?:"([^"]*)"|(\S+))', command, re.I)
    return (found[-1][0] or found[-1][1]) if found else None

effective_env = arg('environment') or environment.get('SICAFIN_ENVIRONMENT') or environment.get('DOTNET_ENVIRONMENT') or 'Production'
if effective_env.lower() != 'development':
    raise RuntimeError('Solo se permite inspeccionar la base del proceso Development.')
bin_path = ROOT / 'SICAFIN.Desktop/bin/Debug/net10.0'
configuration = {}
for name in ['appsettings.json', 'appsettings.Development.json']:
    path = bin_path / name
    if path.exists():
        configuration.update(json.loads(path.read_text(encoding='utf-8-sig')).get('Database', {}))
db_path = arg('Database:Path') or environment.get('SICAFIN_DATABASE__PATH') or configuration.get('Path')
if not db_path:
    db_path = str(Path(environment.get('APPDATA', os.environ['APPDATA'])) / 'Sicafin/sicafin.db')
if not Path(db_path).is_absolute():
    raise RuntimeError('Ruta relativa: se requiere resolver el directorio del proceso antes de inspeccionar.')
db_path = str(Path(db_path).resolve())
if not Path(db_path).is_file():
    raise RuntimeError('No existe la base efectiva; no se creará.')
key = environment.get('SICAFIN_DB_KEY') or arg('Database:Key')
if not key:
    source = (ROOT / 'SICAFIN.Infrastructure/RutaBaseDatos.cs').read_text(encoding='utf-8-sig')
    key = re.search(r'ClaveRespaldoDesarrollo\s*=\s*"([^"]+)"', source).group(1)

sql = c.CDLL(str(bin_path / 'runtimes/win-x64/native/e_sqlcipher.dll'))
sql.sqlite3_open_v2.argtypes = [c.c_char_p, c.POINTER(c.c_void_p), c.c_int, c.c_char_p]
sql.sqlite3_open_v2.restype = c.c_int
sql.sqlite3_key.argtypes = [c.c_void_p, c.c_void_p, c.c_int]
sql.sqlite3_key.restype = c.c_int
callback_type = c.CFUNCTYPE(c.c_int, c.c_void_p, c.c_int, c.POINTER(c.c_char_p), c.POINTER(c.c_char_p))
sql.sqlite3_exec.argtypes = [c.c_void_p, c.c_char_p, callback_type, c.c_void_p, c.POINTER(c.c_char_p)]
sql.sqlite3_exec.restype = c.c_int
sql.sqlite3_free.argtypes = [c.c_void_p]
sql.sqlite3_close.argtypes = [c.c_void_p]
db = c.c_void_p()
if sql.sqlite3_open_v2(db_path.encode(), c.byref(db), 1, None) != 0:
    raise RuntimeError('No se pudo abrir SQLCipher en modo READONLY.')
try:
    key_bytes = key.encode()
    if sql.sqlite3_key(db, key_bytes, len(key_bytes)) != 0:
        raise RuntimeError('No se pudo configurar SQLCipher.')
    def query(statement):
        rows = []
        @callback_type
        def callback(_, columns, values, names):
            rows.append({names[i].decode(): values[i].decode() if values[i] else None for i in range(columns)})
            return 0
        error = c.c_char_p()
        code = sql.sqlite3_exec(db, statement.encode(), callback, None, c.byref(error))
        if error:
            sql.sqlite3_free(error)
        if code != 0:
            raise RuntimeError('Falló una consulta de diagnóstico de solo lectura (código %s).' % code)
        return rows
    query('PRAGMA query_only=ON')
    query('BEGIN')
    tables = query("SELECT name FROM sqlite_master WHERE type='table' AND name NOT LIKE 'sqlite_%' ORDER BY name")
    counts, states, totals = {}, {}, {}
    for table in tables:
        name = table['name']
        quoted = '"' + name.replace('"', '""') + '"'
        counts[name] = int(query(f'SELECT COUNT(*) AS cantidad FROM {quoted}')[0]['cantidad'])
        columns = {r['name'] for r in query(f'PRAGMA table_info({quoted})')}
        if 'Estado' in columns:
            states[name] = query(f'SELECT Estado,COUNT(*) AS cantidad FROM {quoted} GROUP BY Estado ORDER BY Estado')
        if name in ('CuentasAhorro', 'CuentasAporte', 'TurnosCaja', 'AsientosContables', 'Creditos'):
            allowed = [col for col in ('Saldo', 'SaldoApertura', 'SaldoActual', 'TotalDebe', 'TotalHaber', 'MontoSolicitado', 'MontoAprobado') if col in columns]
            if allowed:
                totals[name] = query('SELECT ' + ','.join(f'SUM("{col}") AS "{col}"' for col in allowed) + f' FROM {quoted}')[0]
    snapshot = {'fecha': '2026-10-04', 'pid': pid, 'entorno': effective_env, 'ruta_base': db_path,
                'fuente': 'CLI y entorno del proceso + JSON de salida; conexión independiente READONLY y query_only',
                'database_list': query('PRAGMA database_list'), 'cipher_version': query('PRAGMA cipher_version'),
                'migraciones': query('SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId'),
                'conteos': counts, 'estados': states, 'totales': totals}
    query('ROLLBACK')
finally:
    sql.sqlite3_close(db)
output = sys.argv[2] if len(sys.argv) > 2 else 'base-inicial.json'
if output not in ('base-inicial.json', 'base-fin-fase1.json'):
    raise RuntimeError('Nombre de evidencia no admitido.')
if output == 'base-inicial.json' and (OUT / output).exists():
    raise RuntimeError('La línea base inicial ya existe; conservarla y usar base-fin-fase1.json.')
(OUT / output).write_text(json.dumps(snapshot, ensure_ascii=False, indent=2) + '\n', encoding='utf-8')
print(json.dumps({'entorno': effective_env, 'ruta_base': db_path, 'tablas': len(counts), 'conteos': counts, 'totales': totals}, ensure_ascii=False))
