import zipfile, pathlib, hashlib, shutil, sys
z=pathlib.Path("vendor.zip")
with z.open('rb') as f:
    if hashlib.file_digest(f,'sha256').hexdigest()!='97c5ded39a9437069cb24fd4ee59fe9775c1ebcf2700e3fd6305c9e424396bf0':
        raise ValueError('Unexpected native runtime hash')
installer = len(sys.argv)==3 and sys.argv[1]=="--installer"
out=pathlib.Path(sys.argv[2] if installer else "app")
with zipfile.ZipFile(z) as a:
    for name in a.namelist():
        if name.endswith('/') or '/' not in name: continue
        p=name.split('/',1)[1]
        if not (p.startswith(('Wireless/','licenses/')) or p.endswith('.dll') and 'VirtualCamera' not in p and '/' not in p or p in ('LICENSE','THIRD_PARTY_NOTICES.md','iPhoneMirror.UsbConfigurationSwitch.exe')): continue
        if installer and p.startswith("Wireless/UxPlay/"): continue
        f=out/p
        if not f.resolve().is_relative_to(out.resolve()): raise ValueError(p)
        f.parent.mkdir(exist_ok=True,parents=True)
        with a.open(name) as src,f.open('wb') as dest: shutil.copyfileobj(src,dest)
print('Selected runtime ready')
