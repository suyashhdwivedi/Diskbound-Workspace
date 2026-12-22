import concurrent.futures,csv,hashlib,tarfile,subprocess,re
from pathlib import Path
root=Path(__file__).resolve().parent
target=root/'Upstream'/'vlc-contrib'
target.mkdir(exist_ok=True)
items={}
with tarfile.open(root/'Upstream'/'VLC.tar.xz') as t:
    for entry in t:
        if entry.name.endswith('/SHA512SUMS') and '/contrib/src/' in entry.name:
            package=entry.name.split('/')[-2]
            for line in t.extractfile(entry).read().decode().splitlines():
                match=re.fullmatch(r'([0-9a-fA-F]{128})\s+\*?([\w.+-]+)',line.strip())
                if match:
                    checksum,name=match.groups()
                    items[name]=(package,checksum)
def fetch(name):
    package,checksum=items[name]
    file=target/name
    if file.is_file() and hashlib.sha512(file.read_bytes()).hexdigest()==checksum:
        return name,package,checksum,'verified'
    tmp=file.with_suffix(file.suffix+'.part')
    for url in [f'https://download.videolan.org/pub/contrib/{package}/{name}',f'https://download.videolan.org/pub/contrib/{name}']:
        if subprocess.call(['curl.exe','-fsL','--connect-timeout','10','--max-time','50','-o',str(tmp),url])==0 and hashlib.sha512(tmp.read_bytes()).hexdigest()==checksum:
            tmp.replace(file)
            return name,package,checksum,'verified'
    return name,package,checksum,'unavailable'
with concurrent.futures.ThreadPoolExecutor(8) as pool:
    rows=list(pool.map(fetch,items))
with (root/'VLC-dependencies.csv').open('w',newline='') as f:
    writer=csv.writer(f)
    writer.writerow(['Name','Package','SHA512','Status'])
    writer.writerows(rows)
print(len(rows),sum(row[-1]=='verified' for row in rows))
