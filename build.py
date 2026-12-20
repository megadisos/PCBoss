"""Empaqueta PCBoss para Windows x64. Requiere Python 3.10+ y dotnet 8."""
import hashlib
import os
import shutil
import subprocess
import urllib.request
import zipfile
from pathlib import Path

os.chdir(Path(__file__).resolve().parent)
deps = Path('../deps')
deps.mkdir(exist_ok=True)
out = Path('../pack/PCBoss')
out.mkdir(parents=True, exist_ok=True)
sources = {
    'microsoft.netframework.referenceassemblies.net48': '1.0.3',
    'microsoft.net.compilers.toolset': '4.8.0',
    'microsoft.web.webview2': '1.0.3351.48',
    'naudio': '1.10.0', 'qr': '1.6.0', 'vosk': '0.3.38', 'model': '0.42'
}
checksums = {line.split()[1]: line.split()[0] for line in Path('SHA256SUMS').read_text().splitlines()}
for name, version in sources.items():
    package = 'qrcoder' if name == 'qr' else name
    url = f'https://api.nuget.org/v3-flatcontainer/{package}/{version}/{package}.{version}.nupkg'
    if name == 'model':
        url = f'https://alphacephei.com/vosk/models/vosk-model-small-es-{version}.zip'
    source = deps / (name + '.zip')
    if not source.exists():
        print('Descargando', name)
        urllib.request.urlretrieve(url, source)
    if hashlib.sha256(source.read_bytes()).hexdigest() != checksums[source.name]:
        raise ValueError(f'Comprueba el origen y la versión de {source}')
    with zipfile.ZipFile(source) as archive:
        archive.extractall(deps if name == 'model' else deps/name)

wv = deps/'microsoft.web.webview2'
for path in [wv/'build/native/x64/WebView2Loader.dll', deps/'qr/lib/net40/QRCoder.dll',
             deps/'naudio/lib/net35/NAudio.dll', *list((deps/'vosk/build/lib/win-x64').glob('*.dll'))]:
    shutil.copy2(path, out)
shutil.copytree(deps/'vosk-model-small-es-0.42', out/'voz', dirs_exist_ok=True)
shutil.copytree('licenses', out/'Licencias', dirs_exist_ok=True)
for notice in ['NOTICE.txt', 'LICENSE.txt']:
    shutil.copy2(wv/notice, out/'Licencias')
for lib in ['Core', 'WinForms']:
    shutil.copy2(wv/f'lib/net462/Microsoft.Web.WebView2.{lib}.dll', out)
if Path('LEEME.txt').exists():
    shutil.copy2('LEEME.txt', out)

ui = Path('ui')
html = (ui/'index.html').read_text(encoding='utf-8')
for key, name in [('CSS','style.css'), ('ART','art.js'), ('JS','main.js')]:
    html = html.replace('/*'+key+'*/', (ui/name).read_text(encoding='utf-8'))
Path('panel.html').write_text(html, encoding='utf-8')
ref = deps/'microsoft.netframework.referenceassemblies.net48/build/.NETFramework/v4.8'
assemblies = ['mscorlib', 'System', 'System.Core', 'System.Drawing', 'System.Web.Extensions',
              'System.Windows.Forms', 'System.Net.Http', 'System.Web', 'System.Xml']
args = ['-r:'+str(ref/(x+'.dll')) for x in assemblies]
args += ['-r:'+str(out/(x+'.dll')) for x in
         ['Microsoft.Web.WebView2.WinForms', 'Microsoft.Web.WebView2.Core', 'NAudio', 'QRCoder']]
subprocess.run([os.getenv('DOTNET','dotnet'),
                str(deps/'microsoft.net.compilers.toolset/tasks/netcore/bincore/csc.dll'),
                '-nologo','-nostdlib','-target:winexe','-platform:x64','-optimize+',
                '-utf8output','-out:'+str(out/'PCBoss.exe'),'-resource:panel.html,panel',
                '-resource:remote.html,remote','-win32icon:icon.ico', *args,
                *map(str, sorted(Path('.').glob('*.cs')))], check=True)
print('Listo:', (out/'PCBoss.exe').resolve())
