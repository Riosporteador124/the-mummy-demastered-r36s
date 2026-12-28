"""Instala The Mummy Demastered R3 con cámara 4:3 a partir de la copia del usuario."""
from pathlib import Path
import sys,os,hashlib,shutil,json,zipfile,signal,tarfile,subprocess,bz2,tempfile
tools=Path(__file__).resolve().parent
root=tools.parent
sys.path[:0]=[str(tools),str(root)]
import cleanup_sources as clean
src=root/'gamedata'
apk=root/'mummy.apk'
obb='main.1.com.portlandia.mummydemastered.obb'
meta='android_package.json'
work=root/'.mummy-install-r3'
receipt=root/'.mummy-r3.json'
data='assets/bin/Data/'
main='Managed/Assembly-CSharp.dll'
first='Managed/Assembly-CSharp-firstpass.dll'
recipe=json.loads((tools/'recipe/inputs.json').read_bytes())
def sha(d):return hashlib.sha256(d).hexdigest()
def digest(p):
    with p.open('rb') as f:return hashlib.file_digest(f,'sha256').hexdigest()
def need(test,msg):
    if not test:raise ValueError(msg)
def atomic(p,txt):
    tmp=p.with_name(p.name+'.part')
    need(not clean.linked(p) and not clean.linked(tmp),'Ruta enlazada.')
    tmp.write_text(txt,'utf8')
    tmp.replace(p)
def progress(p,title,detail='',code=0):
    print(f'{p}% {title} {detail}',flush=True)
    if os.environ.get('DANI_PREP_STATUS'):
        atomic(Path(os.environ['DANI_PREP_STATUS']),f'{p}\n{title}\n{detail}\n{code}\n')
def off(b):
    v=int.from_bytes(b,'little')
    return -(v-(1<<63)) if v>>63 else v
def patch(old,key):
    h=sha(old)
    expected=recipe['hashes'][key]
    if h==expected:return old
    d=tools/'recipe'/(h+'.r3')
    need(d.is_file(),'Revisión de '+key+' sin soporte. Usa Mummy_Data de PC.')
    raw=d.read_bytes()
    need(raw[:8]==b'BSDIFF40','Parche incorrecto.')
    x,y,n=[off(raw[i:i+8]) for i in (8,16,24)]
    need(n==recipe['sizes'][key] and 0<x<len(raw) and y>0,'Tamaño incorrecto.')
    i=32+x;j=i+y
    cmd,delta,more=map(bz2.decompress,(raw[32:i],raw[i:j],raw[j:]))
    out=bytearray()
    a=b=c=0
    for i in range(0,len(cmd),24):
        u,v,r=(off(cmd[k:k+8]) for k in (i,i+8,i+16))
        need(u>=0 and v>=0 and len(out)+u+v<=n and b+u<=len(delta) and c+v<=len(more),'Parche R3 incompleto.')
        out.extend(((old[a+t] if 0<=a+t<len(old) else 0)+delta[b+t])&255 for t in range(u))
        out.extend(more[c:c+v])
        a+=u+r;b+=u;c+=v
    need(sha(out)==expected,'Fallo al comprobar el parche R3 de '+key)
    return bytes(out)
def runtime():
    for name,ref in recipe['runtime'].items():
        f=root/name
        need(f.is_file() and not clean.linked(f) and digest(f)==ref,'Extrae de nuevo el adaptador. Falta o cambió '+name)
def check_apk(path,full=True):
    with zipfile.ZipFile(path) as z:
        names=set(z.namelist())
        need(len(names)==len(z.infolist()),'Entradas duplicadas.')
        for k in recipe['sizes']:
            name=data+k
            need(name in names and z.getinfo(name).file_size>0,'Falta un recurso de la edición requerida, '+k)
        for k in [main,first]:
            need(sha(z.read(data+k))==recipe['hashes'][k],'Falta la optimización R3.')
        if full:need(not z.testzip(),'Copia incompleta. Error CRC.')
def check_installed():
    runtime()
    check_apk(apk)
    info=json.loads((root/meta).read_bytes())
    need(info.get('unity_version')=='5.5.3p4' and info.get('apk')=='mummy.apk' and info.get('main_obb')==obb,'Metadatos de otra edición.')
    with zipfile.ZipFile(root/obb)as z:need(not z.testzip() and 'assets/'+info['build_id'] in z.namelist(),'OBB incompleto.')
def previous(source):
    progress(13,'VERIFICANDO PORT ANTERIOR')
    with zipfile.ZipFile(source)as z:
        keys=z.namelist()
        need(len(keys)==len(recipe['sizes']) and set(keys)=={data+k for k in recipe['sizes']},'La copia anterior no corresponde a The Mummy Demastered.')
        edits={data+k:patch(z.read(data+k),k)for k in (main,first)}
        if all(z.read(k)==v for k,v in edits.items()):return source
        target=work/'mummy-r3.apk'
        with zipfile.ZipFile(target,'w',compression=zipfile.ZIP_STORED)as dest:
            for i,key in enumerate(keys):
                if i%50==0:progress(21+i*56//len(keys),'APLICANDO R3',f'{i}/{len(keys)}')
                if key in edits:dest.writestr(key,edits[key])
                else:
                    with z.open(key)as inp,dest.open(key,'w')as out:shutil.copyfileobj(inp,out,1<<20)
    return target
def net():
    env=dict(os.environ,DOTNET_CLI_TELEMETRY_OPTOUT='1',DOTNET_SYSTEM_GLOBALIZATION_INVARIANT='1',DOTNET_NOLOGO='1',DOTNET_CLI_HOME=str(work))
    if os.name=='nt':exe=tools/'windows/dotnet/dotnet.exe'
    else:
        archive=tools/'dotnet-runtime.tar.gz'
        need(digest(archive)==recipe['dotnet'],'El runtime de preparación está incompleto.')
        folder=work/'dotnet'
        folder.mkdir(exist_ok=True)
        with tarfile.open(archive) as tar:tar.extractall(folder,filter='data')
        exe=folder/'dotnet'
        exe.chmod(0o755)
        env['DOTNET_ROOT']=str(folder)
    return [str(exe),str(tools/'managed/MummyPatch.dll')],env
def pc(source):
    import convert_graphics as cg
    from pmunity import unity_version,android_data,textures
    from pmunity.job import Job
    from pmunity.shaders import step
    need(str(unity_version.of_data(str(source)))=='5.5.3p4','Se necesita la edición de Windows con Unity 5.5.3p4.')
    need(digest(source/main)==recipe['original'],'Assembly-CSharp.dll no corresponde a la edición de PC requerida.')
    base=work/'base.dll'
    if base.exists():base.unlink()
    progress(10,'PREPARANDO CONTROLES Y PARTIDAS')
    exe,env=net()
    subprocess.run(exe+[str(source/main),str(base)],env=env,check=True)
    managed=work/'managed'
    managed.mkdir(exist_ok=True)
    for key,original in ((main,base),(first,source/first)):
        (managed/Path(key).name).write_bytes(patch(original.read_bytes(),key))
    cg.install_legacy_layout()
    overlay=work/'graphics'
    tool=tools/('windows/pmhlslcc.exe' if os.name=='nt' else 'pmhlslcc')
    job=Job(str(source),str(overlay),dict(version='5.5.3p4-mummy-1',textures=dict(scale=1.0,block=[4,4],quality='fastest',threads=3 if os.name=='nt' else 2)))
    progress(20,'CONVIRTIENDO SHADERS A GLES3')
    step.run(job,sources=('d3d11',),hlslcc=str(tool))
    need((overlay/'globalgamemanagers.assets').is_file() and (overlay/'Resources/unity_builtin_extra').is_file(),'No se pudo verificar la conversión de shaders.')
    progress(33,'OPTIMIZANDO TEXTURAS','SE PUEDE REANUDAR')
    def report(msg):
        print(msg,flush=True)
        if '/475)' in msg:
            try:progress(33+int(msg.rsplit('(',1)[1].split('/')[0])*33//475,'OPTIMIZANDO TEXTURAS')
            except (ValueError,IndexError):pass
    job._log=report
    textures.run(job)
    combined=work/'windows-data'
    combined.mkdir(exist_ok=True)
    shutil.copytree(root/data/'Managed/etc',combined/'Mono/etc',dirs_exist_ok=True)
    for file in source.rglob('*'):
        if not file.is_file():continue
        rel=file.relative_to(source)
        if not relevant(rel):continue
        dst=combined/rel
        dst.parent.mkdir(exist_ok=True,parents=True)
        actual=Path(job.path_in(str(rel)))
        if dst.exists():dst.unlink()
        shutil.copyfile(actual,dst)
    progress(69,'EMPAQUETANDO THE MUMMY DEMASTERED')
    player=work/'player'
    for n in ['player.json','Data/unity default resources','Variations/mono/Managed/UnityEngine.dll']:
        dest=player/n;dest.parent.mkdir(exist_ok=True,parents=True)
        shutil.copyfile(tools/'player'/n,dest)
    for n in ['libunity.so','libmain.so','libmono.so']:
        dest=player/'Variations/mono/Release/Libs/armeabi-v7a'/n
        dest.parent.mkdir(exist_ok=True,parents=True);shutil.copyfile(root/'lib'/n,dest)
    build=work/'build'
    android_data.main(['--src',str(combined),'--pkg',str(player),'--out',str(build),'--name','mummy','--package','com.portlandia.mummydemastered','--graphics-apis','11','--mt-rendering','off','--min-sdk','21','--plugin-map',str(tools/'plugin-map.json'),'--rewired-joysticks','0','--no-video-shader','--any-unity-version','--pack','all','--managed-file',str(managed/Path(main).name),'--managed-file',str(managed/Path(first).name)])
    return build/'zip/mummy.apk'
def relevant(rel):
    name=rel.as_posix()
    return name in recipe['sizes'] or name=='app.info' or name.endswith('.resS') and name[:-5] in recipe['sizes']


def prepare():
    progress(1,'VERIFICANDO ARCHIVOS')
    if not any(x.is_file() for x in (apk,src/'mummy.apk',src/'Mummy_Data'/main)):
        raise ValueError('Copia Mummy_Data de Windows 32 bits, Unity 5.5.3p4, dentro de gamedata.')
    runtime()
    if not (root/obb).exists() and not clean.linked(root/obb):
        build_id=json.loads((root/meta).read_bytes())['build_id']
        need(build_id=='93ab3baf-415f-14be-2e48-70b3dac31e93','Metadatos de otra revisión.')
        with zipfile.ZipFile(root/obb,'x') as marker:
            marker.writestr('assets/'+build_id,b'')
    if apk.is_file() and receipt.is_file() and not clean.pending(root):
        try:
            check_installed()
            atomic(receipt,'R3-43-'+str(apk.stat().st_size))
            return
        except (OSError,ValueError,zipfile.BadZipFile):pass
    if apk.is_file() and clean.pending(root):
        check_installed()
        clean.finish(root,verified=True)
        atomic(receipt,'R3-43-'+str(apk.stat().st_size))
        return
    need(src.is_dir() and not clean.linked(src),'Falta gamedata.')
    source=src/'Mummy_Data'
    old=src/'mummy.apk'
    if source.is_dir():
        need(not clean.linked(source) and not any(clean.linked(k) for k in source.rglob('*')),'No se admiten enlaces en Mummy_Data.')
        need((source/main).is_file() and (source/first).is_file() and (source/'globalgamemanagers').is_file(),'Mummy_Data está incompleta. Incluye la carpeta Managed.')
        mode='PC'
        consumed=[k for k in source.rglob('*') if k.is_file() and relevant(k.relative_to(source))]
        need(digest(source/main)==recipe['original'],'Edición incorrecta de Windows. Se conservan los originales.')
    elif old.is_file() and clean.eligible(root,old):
        source=old;mode='port';consumed=[source]
    elif apk.is_file() and not clean.linked(apk):
        source=apk;mode='installed';consumed=[]
    else:
        raise ValueError('Copia Mummy_Data de Windows 32 bits, Unity 5.5.3p4, dentro de gamedata.')
    plan=clean.capture(root,consumed)
    key=sha(json.dumps([mode,plan,clean.identity(source) if source.is_file() else None],sort_keys=True).encode())
    need(not clean.linked(work) and work.resolve().parent==root,'Carpeta temporal fuera del port.')
    marker=work/'recipe'
    if work.exists():
        need(marker.is_file() and marker.read_text('ascii').startswith('R3-') and not any(clean.linked(k) for k in work.rglob('*')),'El espacio temporal no es de este instalador.')
        if marker.read_text('ascii')!='R3-'+key:shutil.rmtree(work)
    work.mkdir(exist_ok=True)
    atomic(marker,'R3-'+key)
    if mode=='PC':
        need(shutil.disk_usage(root).free+sum(k.stat().st_size for k in work.rglob('*') if k.is_file())>=2*1024**3,'Reserva 2 GiB libres para la conversión de Windows.')
        candidate=pc(source)
    else:
        candidate=previous(source)
    progress(90,'VERIFICANDO LOS DATOS Y LOS PARCHES')
    check_apk(candidate)
    if mode=='PC':
        for name in (meta,obb):
            file=candidate.parent/name
            need(file.is_file(),'Faltan los metadatos de instalación.')
        info=json.loads((candidate.parent/meta).read_bytes())
        need(info.get('package')=='com.portlandia.mummydemastered' and info.get('main_obb')==obb,'Datos Unity no válidos.')
    if candidate==old:
        temp=work/'ready.apk';shutil.copyfile(candidate,temp);check_apk(temp);candidate=temp
    if candidate!=apk:
        need(not clean.linked(apk),'Ruta de instalación enlazada.')
        candidate.replace(apk)
    if mode=='PC':
        for name in (meta,obb):(work/'build/zip'/name).replace(root/name)
    progress(97,'COMPROBANDO LA INSTALACION')
    check_installed()
    if consumed:
        clean.store(root,plan)
        clean.finish(root,verified=True)
    shutil.rmtree(work)
    atomic(receipt,'R3-43-'+str(apk.stat().st_size))
def selftest():
    import UnityPy,astc_encoder
    import convert_graphics as cg
    from pmunity import unity_version,android_data,textures
    from pmunity.shaders import step
    cg.install_legacy_layout()
    runtime()
    if os.name=='nt':
        cmd,env=net()
        subprocess.run(cmd+['--check'],env=env,check=True)
    print('R3 | módulos y bibliotecas OK')
def cancelled(*args):raise KeyboardInterrupt
if __name__=='__main__':
    try:
        signal.signal(signal.SIGTERM,cancelled)
        if '--self-test' in sys.argv:selftest()
        elif '--check' in sys.argv:check_installed()
        else:
            prepare()
            progress(100,'INSTALACION COMPLETA','THE MUMMY DEMASTERED R3 4:3',1)
    except KeyboardInterrupt:
        progress(0,'PAUSA','VUELVE A ABRIR DESDE PORTS',2)
        raise SystemExit(125)
    except Exception as err:
        progress(0,'NO SE PUDO PREPARAR',str(err),2)
        raise SystemExit(2)

