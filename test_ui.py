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
