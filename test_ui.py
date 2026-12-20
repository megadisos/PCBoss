"""Smoke tests for the Windows panel, using a simulated native bridge."""
import os
import pathlib
from playwright.sync_api import sync_playwright

os.chdir(pathlib.Path(__file__).resolve().parent)
p=sync_playwright().start()
b=p.chromium.launch(executable_path=os.getenv('CHROMIUM'),args=['--disable-gpu','--disable-dev-shm-usage'])
t=b.new_page(viewport={'width':1366,'height':768})
errors=[]
t.on('pageerror',lambda e:errors.append(e))
t.evaluate("window.calls=[]; window.chrome={};window.chrome.webview={postMessage:x=>calls.push(x),addEventListener:()=>{}}")
t.set_content(pathlib.Path('panel.html').read_text())
ev=t.evaluate
ev('receive({type:"ready"})')
assert len(t.query_selector_all('.tile'))==11
# The phone catalog may never contain local paths, account URLs or thumbnail data.
snapshot = ev("calls.find(c=>c.action==='sync')")
import json
assert 'https:' not in snapshot['catalog'] and 'path' not in snapshot['catalog']
assert len([item for item in json.loads(snapshot['tiles']) if item['kind']=='web'])==7
# Render a page with markers on all four edges and test an actual JPEG capture.
import base64
sample=b.new_page(viewport={'width':960,'height':540})
sample.set_content("""<style>body{background:#eaf1f9;border:9px solid #3180ca;
height:calc(100vh - 18px);margin:0;font:35px Arial;color:#173d75}
main{padding:6%;display:grid;gap:20px}b{background:white;border-radius:12px;padding:24px}
span{font-size:18px}</style><main>PCBoss <span>Prueba de miniatura</span>
<b>Ventana completa</b><b>Vista de escritorio</b></main>""")
frame=base64.b64encode(sample.screenshot(type='jpeg')).decode()
sample.close()
ev("receive({type:'preview',id:'shop',status:'loading'})")
assert t.locator('[data-id=shop]').evaluate("el=>el.classList.contains('loading')")
ev("data=>receive({type:'preview',id:'shop',status:'ready',data})",frame)
ev("data=>receive({type:'camera',data})",frame)
t.wait_for_function("[...document.querySelectorAll('.preview')].filter(i=>i.naturalWidth===960).length===2")
ev("receive({type:'folders',path:'',list:[{dir:true,name:'Documentos'},{dir:true,name:'Descargas'}]})")
assert t.inner_text('.folders').find('Documentos')>=0
assert ev("getComputedStyle(document.querySelector('.preview')).objectFit")== 'contain'
assert ev("getComputedStyle(document.querySelector('.preview')).maskImage")=='none'
t.click('[data-id=shop] .open')
assert ev('current.id')=='shop' and ev("JSON.parse(calls.filter(c=>c.action==='sync').at(-1).tiles).length")==0
for phrase in ['cambio pantalla','cambia de pantalla','cambiar pantalla','siguiente pantalla']:
    ev("s=>command(s)",phrase)
    assert ev("calls.at(-1).action")=='display' and ev('current.id')=='shop'
ev("receive({type:'speech',mobile:true,text:'Cambio pantalla.'})")
assert ev("calls.at(-1).action")=='display'
ev("receive({type:'display',number:2,count:2,notify:true})")
assert t.inner_text('#monitor')=='2/2'
t.click('#back')
assert t.locator('[data-id=shop] img').count()==1
ev("command('actualiza el mosaico')")
assert ev("calls.at(-1).action")=='refresh'
t.click('#monitor')
assert ev("calls.at(-1).action")=='display'
t.click('#edit0');t.check('#privacy');t.click('#ok')
assert ev("JSON.parse(calls.filter(c=>c.action==='sync').at(-1).tiles).every(x=>x.id!=='shop')")
ev("data=>receive({type:'preview',id:'shop',status:'ready',data})",frame)
assert t.locator('[data-id=shop] img').count()==0
t.click('#edit0');t.uncheck('#privacy');t.click('#ok')
t.click('#prefs');t.uncheck('#previews');t.click('#ok')
assert t.locator('.preview').count()==0 and ev("JSON.parse(calls.filter(c=>c.action==='sync').at(-1).tiles).length")==0
t.click('#prefs');t.check('#previews');t.select_option('#interval','60');t.click('#ok')
assert ev("calls.filter(c=>c.action==='sync').at(-1).interval")==60
print('Initial thumbnails, monitor switching commands, access controls and refresh ok')

for text,expected in [('abre ventana cámaras','cam'),('vuelve a mosaico',None),('abre la ventana de cámaras','cam'),('vuelve al mosaico',None),('abre el asistente','chat'),('abre chat GPT','chat'),('abre dónde jugar','play'),('abre ventana dos','google'),('abre notas','notes')]:
 ev('s=>command(s)',text)
 assert ev("current?.id")==expected,(text,ev("current?.id"))
print('Voice mapping ok')
t.fill('textarea','Panel activo. <b>Hola</b>');t.click('#back');assert t.inner_text('.note')=='Panel activo. <b>Hola</b>'
t.click('#add');t.fill('#name','Mi panel');t.fill('#address','https://example.org');t.click('#ok')
t.click('#more');t.fill('#name','Prueba');t.select_option('#kind','app');ev(r'receive({type:"picked",path:"C:\\apps\\test.exe",name:"Test"})');t.click('#ok')
assert ev('page')==1 and ev('state.items.length')==13
t.click('.open');assert ev('calls.at(-1).action')=='launch';t.click('#back');t.click('.dots');t.click('#remove');t.click('#yes')
assert ev('page')==0 and ev('state.items.length')==12
print('Notes, web, pagination, app and deletion ok')
t.click('#phone');ev('receive({type:"adapters",ips:["192.168.1.5"]})');t.check('#share');t.click('#start');assert ev('calls.at(-1).share')
ev('receive({type:"paired",key:"abc",host:"127.0.0.1",qr:"abcd",share:true})');ev('receive({type:"speech",text:"abre cámaras",mobile:true})');assert ev("current.id")=='cam'
ev('receive({type:"remote",id:"home"})');t.click('#phone');t.click('#stop');t.click('#prefs');t.click('#ok')
ev("receive({type:'stats',cpu:20,ram:40,disk:60})")
print('Remote and settings ok')
for w,h in [(1280,720),(1920,1080),(1024,600),(1536,864)]:
 t.set_viewport_size({'width':w,'height':h})
 assert ev("Array.from(document.querySelectorAll('section')).every(e=>e.getBoundingClientRect().bottom<innerHeight && e.querySelector('b').scrollWidth<=e.querySelector('b').clientWidth)"),w
print('layouts ok')

assert not errors, errors
b.close()
p.stop()
