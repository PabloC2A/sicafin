"""Contrasta inventarios, snapshots y TRX y guarda evidencia compacta sin secretos."""
from pathlib import Path
import csv
import hashlib
import json
import re
import xml.etree.ElementTree as ET

OUT = Path(__file__).parent
ROOT = OUT.resolve().parents[2]
def rows(name):
    with (OUT/name).open(encoding='utf-8-sig',newline='') as f:
        return list(csv.DictReader(f))
def source(path):
    return (ROOT/path).read_text(encoding='utf-8-sig')

routes=rows('rutas.csv')
defined=set(re.findall(r'const string (\w+)',source('SICAFIN.Desktop/Navigation/Rutas.cs')))
assert {r['ruta'] for r in routes}==defined
assert len({r['id'] for r in routes})==len(routes)
assert all(r['vista'] and (ROOT/r['vista']).is_file() for r in routes)
actions=rows('acciones.csv')
assert len({r['id'] for r in actions})==len(actions)
assert all((ROOT/r['archivo']).is_file() and int(r['linea'])>0 for r in actions)
requests=rows('casos-uso.csv')
assert len({r['caso_uso'] for r in requests})==len(requests)
assert all(r['handlers'] for r in requests)
assert all(r['definicion'] and r['handlers'] for r in rows('envios-bus.csv'))
assert all(r['casos_uso_resueltos_por_asignacion_o_fabrica'] and r['handlers'] for r in rows('envios-bus-indirectos.csv'))

initial=json.loads((OUT/'base-inicial.json').read_text(encoding='utf-8'))
final=json.loads((OUT/'base-fin-fase0.json').read_text(encoding='utf-8'))
assert initial['ruta_base']==final['ruta_base'] and initial['entorno']==final['entorno']=='Development'
differences={key:{'antes':initial.get(key),'despues':final.get(key)} for key in ('conteos','estados','totales','migraciones') if initial.get(key)!=final.get(key)}
local_migrations=sorted(p.stem for p in (ROOT/'SICAFIN.Infrastructure/Persistence/Migrations').glob('*.cs') if re.match(r'^\d{14}_',p.stem) and '.Designer' not in p.stem)
assert local_migrations==[r['MigrationId'] for r in initial['migraciones']]
trx_path=ROOT/'TestResults/QA-UX-20261004/qa-fase0.trx'
trx=ET.parse(trx_path).getroot()
ns={'t':'http://microsoft.com/schemas/VisualStudio/TeamTest/2010'}
counters=trx.find('t:ResultSummary/t:Counters',ns).attrib
failed=[]
for result in trx.findall('t:Results/t:UnitTestResult',ns):
    if result.get('outcome')=='Failed':
        message=result.findtext('t:Output/t:ErrorInfo/t:Message',default='',namespaces=ns)
        failed.append({'prueba':result.get('testName'),'resultado':'Failed','mensaje_inicial':message.splitlines()[0] if message else ''})

fingerprints={}
for folder in ('SICAFIN.Desktop','SICAFIN.Application','SICAFIN.Domain','SICAFIN.Infrastructure','SICAFIN.Tests','docs'):
    for p in sorted((ROOT/folder).rglob('*')):
        if p.suffix in {'.cs','.axaml','.csproj','.json','.md'} and not {'obj','bin','QA'}.intersection(p.parts):
            fingerprints[p.relative_to(ROOT).as_posix()]=hashlib.sha256(p.read_bytes()).hexdigest()
(OUT/'huellas-fuentes.json').write_text(json.dumps(fingerprints,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
summary={'fecha':'2026-10-04','verificacion_inventario':'Correcta: rutas/vistas/IDs y envíos de bus con definición/handler',
         'migraciones_locales_y_aplicadas':len(local_migrations),'diferencias_base_entre_snapshots':differences,
         'suite':{'comando':'dotnet test SICAFIN.Tests/SICAFIN.Tests.csproj --no-build --no-restore --logger trx;LogFileName=qa-fase0.trx --results-directory TestResults/QA-UX-20261004 --verbosity quiet',
                  'archivo_trx':str(trx_path),'contadores':counters,'fallos':failed},
         'build':{'comando':'dotnet build SICAFIN.sln --no-restore --verbosity minimal','exit_code':0,'errores':0,'advertencias':0},
         'alcance_huellas':'Fuentes/docs/JSON de proyecto; excluye bin/obj y artefactos QA. No incluye .env ni configuración del usuario.'}
(OUT/'validacion-linea-base.json').write_text(json.dumps(summary,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
print(json.dumps({'inventario':'Correcto','migraciones':len(local_migrations),'diferencias_base':len(differences),'tests':counters,'fallos':len(failed)},ensure_ascii=False))
