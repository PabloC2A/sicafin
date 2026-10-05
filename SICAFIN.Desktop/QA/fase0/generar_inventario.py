"""Inventario estático reproducible para QA; no ejecuta comandos de negocio.

Los enlaces de pruebas y las cadenas transitivas son candidatos de revisión,
no afirmaciones de cobertura ni de funcionamiento en tiempo de ejecución.
"""
from pathlib import Path
import csv
from functools import lru_cache
import json
import re
import xml.etree.ElementTree as ET

ROOT = Path(__file__).resolve().parents[3]
DESKTOP = ROOT / 'SICAFIN.Desktop'
OUT = Path(__file__).parent
X = '{http://schemas.microsoft.com/winfx/2006/xaml}'

def text(path):
    return path.read_text(encoding='utf-8-sig')

def rel(path):
    return path.relative_to(ROOT).as_posix()

def line(source, offset):
    return source.count('\n', 0, offset) + 1

def write_csv(name, rows):
    if not rows:
        return
    with (OUT / name).open('w', newline='', encoding='utf-8-sig') as f:
        writer = csv.DictWriter(f, fieldnames=list(rows[0]))
        writer.writeheader()
        writer.writerows(rows)

def doc_phase(vm, route=''):
    if route in {'DepositoPlazoFijo', 'PagosPlazoFijo', 'InteresAnticipado', 'MenuDPF'}:
        return 6, 'docs/04-referencia-fineract/01-mapa-conceptual-fineract.md; docs/03-estandares-de-codigo/01-diseno-dominio-ddd.md'
    if 'Socio' in vm and 'Selector' not in vm:
        return 3, 'docs/04-referencia-fineract/02-analisis-cliente-socio.md'
    if any(x in vm for x in ('Ahorro', 'CaptacionesLanding')):
        return 5, 'docs/04-referencia-fineract/01-mapa-conceptual-fineract.md'
    if 'Aporte' in vm:
        return 7, 'docs/04-referencia-fineract/01-mapa-conceptual-fineract.md'
    if any(x in vm for x in ('CreditoCartera', 'CreditoCobranza')):
        return 9, 'docs/04-referencia-fineract/01-mapa-conceptual-fineract.md'
    if 'Credito' in vm:
        return 8, 'docs/04-referencia-fineract/01-mapa-conceptual-fineract.md'
    if any(x in vm for x in ('Ventanilla', 'CajaApertura', 'CajaArqueo', 'CajaHistorial', 'CajaLanding')):
        return 4, 'docs/04-referencia-fineract/01-mapa-conceptual-fineract.md'
    if any(x in vm for x in ('PlanCuentas', 'LibroDiario', 'AsientoManual', 'PeriodoContable', 'Balance', 'ContabilidadLanding')):
        return 10, 'docs/01-arquitectura/03-servicios-transversales.md; docs/04-referencia-fineract/01-mapa-conceptual-fineract.md'
    if any(x in vm for x in ('Reportes', 'Home')) or route == 'CatalogosProcesos':
        return 11, 'docs/01-arquitectura/02-responsabilidades-por-capa.md; docs/04-referencia-fineract/01-mapa-conceptual-fineract.md'
    if any(x in vm for x in ('Personal', 'Usuarios', 'Roles', 'Producto', 'Configuracion', 'Sucursal', 'Catalogo', 'AdminLanding')):
        return 2, 'docs/01-arquitectura/03-servicios-transversales.md; docs/04-referencia-fineract/01-mapa-conceptual-fineract.md'
    return 1, 'docs/01-arquitectura/04-contrato-startup-y-ciclo-vida.md; docs/01-arquitectura/02-responsabilidades-por-capa.md'

tests = {rel(p): text(p) for p in sorted((ROOT / 'SICAFIN.Tests').rglob('*.cs')) if not {'bin', 'obj'}.intersection(p.parts)}
@lru_cache(maxsize=None)
def test_candidates(symbol):
    return '; '.join(p for p, s in tests.items() if re.search(r'\b' + re.escape(symbol) + r'\b', s))

# Partial classes and their request usages, aggregated across source files.
classes = {}
for folder in ('ViewModels', 'Shell', 'Navigation'):
    for p in sorted((DESKTOP / folder).rglob('*.cs')):
        s = text(p)
        declarations = list(re.finditer(r'\bclass\s+(\w+)(?:<[^>]+>)?(?:\s*:\s*([\w.]+))?', s))
        for index, found in enumerate(declarations):
            name, base = found.groups()
            end = declarations[index+1].start() if index+1 < len(declarations) else len(s)
            chunk = s[found.start():end]
            item = classes.setdefault(name, {'files': [], 'requests': set(), 'commands': [], 'command_properties': set(), 'base': None, 'source': ''})
            item['files'].append(rel(p))
            item['source'] += '\n' + chunk
            item['base'] = (base or '').split('.')[-1] or item['base']
            item['requests'].update(name.split('.')[-1] for name in re.findall(r'\bSend\s*\(\s*new\s+([\w.]+)', chunk))
            item['command_properties'].update(re.findall(r'\bI(?:AsyncRelay|Relay)?Command(?:<[^>]+>)?\s+(\w+Command)\s*\{', chunk))
            for m in re.finditer(r'\[RelayCommand([^\]]*)\](?:\s*\[[^\]]+\])*\s*(?:public|private|protected|internal)\s+(?:async\s+)?[\w<>?,.\[\]]+\s+(\w+)\s*\(', chunk):
                options, method = m.groups()
                command = re.sub(r'Async$', '', method) + 'Command'
                item['commands'].append({'comando': command, 'metodo': method, 'opciones': options.strip(), 'archivo': rel(p), 'linea': line(s, found.start()+m.start())})

def inherited(name, field, seen=None):
    seen = set() if seen is None else seen
    if name not in classes or name in seen:
        return []
    seen.add(name)
    item = classes[name]
    return list(item[field]) + inherited(item['base'], field, seen)

handlers = {}
requests = []
for p in sorted((ROOT / 'SICAFIN.Application').rglob('*.cs')):
    if {'obj', 'bin'}.intersection(p.parts):
        continue
    s = text(p)
    for name in re.findall(r'(?:IManejadorComando|IManejadorConsulta|IRequestHandler)\s*<\s*(\w+)', s):
        handlers.setdefault(name, []).append(rel(p))
    declarations = list(re.finditer(r'\brecord\s+(\w+)\s*(?=\(|:)', s))
    for index, m in enumerate(declarations):
        end = declarations[index+1].start() if index+1 < len(declarations) else len(s)
        if not re.search(r'(?:^\s*|\)\s*):\s*I(?:Comando|Consulta)\s*<', s[m.end():end]):
            continue
        name = m.group(1)
        permissions = re.findall(r'\[RequierePermiso\(([^\]]+)\)\]', s[:m.start()].split(';')[-1])
        requests.append({'caso_uso': name, 'tipo': 'Comando' if '/Comandos/' in rel(p) else 'Consulta', 'archivo': rel(p),
                         'permiso': '; '.join(permissions), 'handlers': '', 'pruebas_candidatas': test_candidates(name)})
for row in requests:
    row['handlers'] = '; '.join(handlers.get(row['caso_uso'], []))
request_names={r['caso_uso'] for r in requests}
for item in classes.values():
    item['requests'].update(name.split('.')[-1] for name in re.findall(r'\bnew\s+([\w.]+)\s*\(',item['source']) if name.split('.')[-1] in request_names)
write_csv('casos-uso.csv', requests)

source = text(DESKTOP / 'Shell/ShellNavigator.Rutas.cs')
factories = text(DESKTOP / 'Shell/ShellNavigator.Fabricas.cs')
permission_source = text(DESKTOP / 'Shell/PermisosPorRuta.cs')
perms = dict(re.findall(r'\[Rutas\.(\w+)\]\s*=\s*Permisos\.(\w+)', permission_source))
modules = dict(re.findall(r'\[Rutas\.(\w+)\]\s*=\s*Modulos\.(\w+)', source))
factory_vms = {}
for m in re.finditer(r'private\s+([\w.]+)\s+(\w+)\s*\(', factories):
    factory_vms[m.group(2)] = m.group(1).split('.')[-1]
routes = []
legacy = {'Clientes','PadronClientes','RegistrarCliente','ActualizarCliente','FichaCliente','Prestamos','NuevoCredito','Seguridad'}
for m in re.finditer(r'_routeFactories\[Rutas\.(\w+)\]\s*=\s*([^;]+);', source):
    name, expression = m.groups()
    landing = re.search(r'CrearLanding<([\w.]+)>', expression)
    factory = re.search(r'(Crear\w+|Obtener\w+)', expression)
    vm = landing.group(1).split('.')[-1] if landing else factory_vms.get(factory.group(1) if factory else '', '')
    kind = 'Portada' if landing else ('Alias de compatibilidad' if name in legacy else 'Operativa')
    phase, docs = doc_phase(vm, name)
    view = next((rel(p) for p in DESKTOP.rglob(vm.replace('ViewModel', 'View') + '.axaml') if not {'bin', 'obj'}.intersection(p.parts)), '')
    routes.append({'id': 'R-%03d' % (len(routes)+1), 'ruta': name, 'modulo': modules.get(name, 'Inicio'),
                   'tipo': kind, 'fabrica': expression.strip(), 'viewmodel': vm, 'vista': view,
                   'permiso_ruta': perms.get(name, 'Solo sesión'), 'fase': phase, 'documentacion': docs,
                   'comandos_vm': '; '.join(sorted({r['comando'] for r in inherited(vm, 'commands')})),
                   'bus_en_vm_y_bases': '; '.join(sorted(set(inherited(vm, 'requests')))),
                   'pruebas_candidatas': test_candidates(vm), 'estado_funcional': 'Pendiente de prueba conectada'})
defined = set(re.findall(r'const string (\w+)', text(DESKTOP / 'Navigation/Rutas.cs')))
registered = {r['ruta'] for r in routes}
write_csv('rutas.csv', routes)

actions, views = [], []
interactive = {'Button','ToggleButton','RadioButton','CheckBox','MenuItem','TextBox','ComboBox','CalendarDatePicker','NumericUpDown','AccessibleNumericUpDown','PasswordField','SearchBox','DateField','AmountInput','DataGrid','ListBox','StepperWizard','PaginationControl','FilterBar','CrudTable','EntityListRow','ModuleLanding','FormDialogShell','NotificationsTray'}
events = {'Click','KeyDown','DoubleTapped','Tapped','SelectionChanged','Checked','Unchecked','TextChanged','LostFocus','GotFocus'}
for folder in ('Views','Controls','Shell','Navigation'):
    for p in sorted((DESKTOP / folder).rglob('*.axaml')):
        s = text(p)
        root = ET.fromstring(s)
        root_vm = root.attrib.get(X+'DataType', '').split(':')[-1]
        view_name = root.attrib.get(X+'Class', p.stem).split('.')[-1]
        phase, docs = doc_phase(root_vm)
        current = []
        for tag in re.finditer(r'<([\w:]+)\b([^<>]*?)(?:/?>)', s, re.S):
            tag_name, attrs_source = tag.groups()
            attrs = dict(re.findall(r'([\w:.]+)\s*=\s*"([^"]*)"', attrs_source))
            command_attrs = {k:v for k,v in attrs.items() if k.endswith('Command') and k != 'CommandParameter'}
            event_attrs = {k:v for k,v in attrs.items() if k in events}
            local_name = tag_name.split(':')[-1]
            if not command_attrs and not event_attrs and local_name not in interactive:
                continue
            label = next((attrs.get(k) for k in ('AutomationProperties.Name','Content','Text','Title','Header','Watermark','x:Name') if attrs.get(k)), '')
            controls = sorted(re.findall(r'\b(\w+Command)\b', '; '.join(command_attrs.values())))
            known = {r['comando'] for r in inherited(root_vm,'commands')} | set(inherited(root_vm,'command_properties'))
            status = 'Propiedad de comando detectada en VM/base' if controls and all(x in known for x in controls) else ('Binding/evento/propiedad a revisar' if command_attrs or event_attrs else 'Entrada/selección/control compuesto')
            current.append({'id': 'A-%04d' % (len(actions)+len(current)+1), 'archivo': rel(p), 'linea': line(s,tag.start()),
                            'pantalla_control': view_name, 'vm_raiz': root_vm, 'control': tag_name, 'etiqueta': label,
                            'comandos_binding': json.dumps(command_attrs,ensure_ascii=False), 'eventos': json.dumps(event_attrs,ensure_ascii=False),
                            'propiedades_entrada': '; '.join(k+'='+v for k,v in attrs.items() if k in {'Text','SelectedItem','SelectedIndex','SelectedDate','SelectedTabIndex','IsChecked','Value'}),
                            'parametro': attrs.get('CommandParameter',''), 'clasificacion': status, 'fase': phase,
                            'documentacion': docs, 'estado_funcional': 'Pendiente', 'evidencia': ''})
        actions.extend(current)
        views.append({'archivo':rel(p),'pantalla_control':view_name,'vm_raiz':root_vm,'tipo':'Pantalla' if folder=='Views' else 'Compartido/Shell',
                      'rutas':'; '.join(r['ruta'] for r in routes if r['vista']==rel(p)), 'acciones_entradas_declaradas':len(current),
                      'fase':phase,'documentacion':docs,'bus_candidato_vm_y_bases':'; '.join(sorted(set(inherited(root_vm,'requests')))),
                      'pruebas_candidatas':test_candidates(root_vm) if root_vm else '', 'estado_funcional':'Pendiente'})
write_csv('acciones.csv', actions)
write_csv('pantallas-controles.csv', views)
commands = []
for name,item in sorted(classes.items()):
    for command in item['commands']:
        commands.append({'viewmodel_clase':name,**command,'bus_candidato_clase':'; '.join(sorted(set(inherited(name,'requests')))),
                         'pruebas_candidatas':test_candidates(name),'estado_funcional':'Pendiente'})
write_csv('comandos-vm.csv',commands)
bus_sites=[]
for p in sorted(DESKTOP.rglob('*.cs')):
    if {'bin','obj','QA'}.intersection(p.parts):
        continue
    s=text(p)
    owner=re.search(r'\bclass\s+(\w+)',s)
    for m in re.finditer(r'\bSend\s*\(\s*new\s+([\w.]+)',s):
        request=m.group(1).split('.')[-1]
        request_row=next((r for r in requests if r['caso_uso']==request),{})
        bus_sites.append({'clase':owner.group(1) if owner else '', 'caso_uso':request,'archivo':rel(p),'linea':line(s,m.start()),
                          'definicion':request_row.get('archivo',''),'tipo':request_row.get('tipo',''),
                          'permiso_caso_uso':request_row.get('permiso',''),'handlers':'; '.join(handlers.get(request,[])),
                          'pruebas_candidatas':test_candidates(request),'estado_funcional':'Pendiente'})
write_csv('envios-bus.csv',bus_sites)
indirect=[]
for p in sorted(DESKTOP.rglob('*.cs')):
    if {'bin','obj','QA'}.intersection(p.parts):
        continue
    s=text(p)
    for m in re.finditer(r'\bSend(?:<[^>]+>)?\s*\((?!\s*new\s)',s):
        candidates=[]
        if 'ProductosViewModel.' in p.name:
            assignments=list(re.finditer(r'\bvar\s+comando\s*=\s*new\s+([\w.]+)',s[:m.start()]))
            if assignments:
                candidates=[assignments[-1].group(1).split('.')[-1]]
        elif p.name=='SocioFichaViewModel.cs':
            candidates=re.findall(r'\(id, usuario\)\s*=>\s*new\s+(\w+)',s)
        indirect.append({'archivo':rel(p),'linea':line(s,m.start()),'fragmento':s[m.start():s.find('\n',m.start())].strip(),
                         'casos_uso_resueltos_por_asignacion_o_fabrica':'; '.join(candidates),
                         'handlers':'; '.join(path for name in candidates for path in handlers.get(name,[])),
                         'clasificacion':'Envío por variable/expresión; trazar manualmente','estado_funcional':'Pendiente'})
write_csv('envios-bus-indirectos.csv',indirect)
dynamic=[]
for p in sorted(DESKTOP.rglob('*.cs')):
    if {'bin','obj','QA'}.intersection(p.parts):
        continue
    s=text(p)
    for m in re.finditer(r'new\s+(?:Async)?RelayCommand(?:<[^>]+>)?\s*\(',s):
        dynamic.append({'archivo':rel(p),'linea':line(s,m.start()),'fragmento':s[m.start():s.find('\n',m.start())].strip(),
                        'clasificacion':'Comando explícito/dinámico a revisar','estado_funcional':'Pendiente'})
write_csv('comandos-dinamicos.csv',dynamic)
consumers=[]
control_names={v['pantalla_control'] for v in views if v['tipo']!='Pantalla'}
for v in views:
    s=text(ROOT/v['archivo'])
    for tag in re.finditer(r'<([\w:]+)\b',s):
        name=tag.group(1).split(':')[-1]
        if name in control_names and name!=v['pantalla_control']:
            consumers.append({'control':name,'consumidor':v['archivo'],'linea':line(s,tag.start())})
write_csv('consumidores-controles.csv',consumers)
source_usages=[]
for p in sorted(DESKTOP.rglob('*')):
    if p.suffix not in ('.cs','.axaml') or {'bin','obj','QA'}.intersection(p.parts):
        continue
    for i,s in enumerate(text(p).splitlines(),1):
        refs=re.findall(r'Rutas\.(\w+)|new LandingLink\([^\n]*,\s*"(\w+)"\)',s)
        for pair in refs:
            name=pair[0] or pair[1]
            source_usages.append({'ruta':name,'archivo':rel(p),'linea':i,'registrada':name in registered})
write_csv('referencias-rutas.csv',source_usages)
instantiated=set().union(*(item['requests'] for item in classes.values()))
uninstantiated=[{**r,'clasificacion':'Sin instancia detectada en VM/Shell/Navigation; revisar proceso/servicio o brecha UI'} for r in requests if r['caso_uso'] not in instantiated]
write_csv('casos-uso-sin-instancia-vm.csv',uninstantiated)
stats={'rutas_definidas':len(defined),'rutas_registradas':len(routes),'rutas_sin_registrar':sorted(defined-registered),
       'rutas_sin_constante':sorted(registered-defined),'vistas_controles_axaml':len(views),
       'vistas_en_Views':sum(v['tipo']=='Pantalla' for v in views),'acciones_entradas_declaradas':len(actions),
       'relay_commands_declarados':len(commands),'casos_uso_application':len(requests),
       'envios_bus_declarados':len(bus_sites),'comandos_dinamicos_declarados':len(dynamic),
       'envios_bus_indirectos':len(indirect),
       'casos_uso_usados_por_vm':len(set().union(*(v['requests'] for v in classes.values()))),
       'casos_uso_sin_instancia_vm':len(uninstantiated),
       'rutas_sin_vista_detectada':[r['ruta'] for r in routes if not r['vista']],
       'casos_uso_sin_handler_detectado':[r['caso_uso'] for r in requests if not r['handlers']],
       'elementos_por_clasificacion':{kind:sum(a['clasificacion']==kind for a in actions) for kind in sorted({a['clasificacion'] for a in actions})}}
(OUT/'resumen-inventario.json').write_text(json.dumps(stats,ensure_ascii=False,indent=2)+'\n',encoding='utf-8')
md=['# Matriz de rutas — fase 0','', 'Generada desde el código local el 04/10/2026. Inventario estático; todos los flujos conectados están pendientes.', '',
    'Cada ruta tiene una fila detallada en `rutas.csv`; cada control/entrada/acción declarada, en `acciones.csv`. Los comandos y pruebas son candidatos por clase y referencias, no una cadena causal probada ni cobertura medida.', '',
    '| ID | Módulo | Ruta | Tipo | ViewModel | Permiso | Fase |','|---|---|---|---|---|---|---|']
md += ['| '+ ' | '.join(str(r[k]).replace('|','/') for k in ('id','modulo','ruta','tipo','viewmodel','permiso_ruta','fase'))+' |' for r in routes]
md += ['', '## Pantallas y controles', '', '| Archivo | VM raíz | Declaraciones interactivas | Fase |', '|---|---|---|---|']
md += ['| '+ ' | '.join(str(v[k]).replace('|','/') for k in ('archivo','vm_raiz','acciones_entradas_declaradas','fase'))+' |' for v in views]
(OUT/'MATRIZ-RUTAS-Y-PANTALLAS.md').write_text('\n'.join(md)+'\n',encoding='utf-8')
print(json.dumps(stats,ensure_ascii=False))
