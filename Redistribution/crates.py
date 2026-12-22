import concurrent.futures, hashlib, re, subprocess, tarfile, tomllib
from pathlib import Path

root = Path(__file__).resolve().parent
cache = root/'Upstream'/'crates'
cache.mkdir(exist_ok=True)
with tarfile.open(root/'Upstream'/'resvg.tar.gz') as archive:
    packages = tomllib.loads(archive.extractfile('resvg-0.51.0/Cargo.lock').read().decode())['package']

def collect(p):
    if 'source' not in p:
        return ''
    name,version=p['name'],p['version']
    assert re.fullmatch(r'[\w.-]+',name) and re.fullmatch(r'[\w.+-]+',version)
    file=cache/f'{name}-{version}.crate'
    if not file.exists():
        subprocess.run(['curl.exe','-fsSL','--retry','2','--max-time','60','-o',str(file),f'https://static.crates.io/crates/{name}/{file.name}'],check=True)
    assert hashlib.sha256(file.read_bytes()).hexdigest()==p['checksum'],file
    with tarfile.open(file) as a:
        meta=tomllib.loads(a.extractfile(f'{file.stem}/Cargo.toml').read().decode())['package']
        result=[f"{file.stem}   {meta.get('license','See upstream files')}\nhttps://crates.io/crates/{name}/{version}"]
        for item in a:
            if item.isfile() and re.match(r'^(license|licence|notice|copyright|copying|unlicense)([-_.].*)?$',Path(item.name).name,re.I):
                result.append(item.name+'\n'+a.extractfile(item).read().decode('utf-8','replace'))
        if len(result)==1:
            print('Metadata only:',file.stem)
        return '\n\n'.join(result)
with concurrent.futures.ThreadPoolExecutor(6) as pool:
    entries=list(pool.map(collect,packages))
(root/'resvg-dependencies.txt').write_text('resvg 0.51.0 • Cargo.lock dependency notices, including optional and build dependencies\n\n'+'\n\n'.join(entries),encoding='utf-8')
print(sum(bool(e) for e in entries),'dependency archives checked')
