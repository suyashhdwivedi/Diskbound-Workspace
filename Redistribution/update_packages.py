from pathlib import Path
import hashlib, zipfile, csv, re, os
p=Path.cwd()
def digest(f):
    return hashlib.file_digest(f,'sha256').hexdigest().upper()
def filehash(f):
    with f.open('rb') as s: return digest(s)
archives=[p/'Diskbound-Windows-preview.zip',p.parent/'Diskbound - Complete backup.zip']
baseline=list(csv.DictReader(open('Redistribution/Inventory.csv',encoding='utf-8-sig')))
replace=['Install.ps1','README.md','LICENSE','app/licenses/Diskbound-MIT.txt','app/licenses/resvg-dependencies.txt','Redistribution/Current.md']
pattern=re.compile(r'app/(office/program|qpdf)/(vcruntime|msvcp|vccorlib|concrt)140[^/]*\.dll$',re.I)
for arc,col in zip(archives,['Windows','Backup']):
    stage=arc.with_suffix('.staging.zip')
    with zipfile.ZipFile(arc) as src, zipfile.ZipFile(stage,'w',zipfile.ZIP_DEFLATED,compresslevel=1) as dst:
        names=src.namelist()
        assert sum(bool(pattern.fullmatch(n)) for n in names)==18
        for item in src.infolist():
            if item.filename not in replace and not pattern.fullmatch(item.filename):
                dst.writestr(item,src.read(item),compresslevel=1)
        for n in replace: dst.write(n,n)
    with zipfile.ZipFile(stage) as z:
        expected={r['File']:r[col] for r in baseline if r[col] and not pattern.fullmatch(r['File'])}
        expected.update({n:filehash(p/n) for n in replace})
        assert len(z.namelist())==len(expected) and set(expected)==set(z.namelist())
        for n,h in expected.items():
            with z.open(n) as s: assert digest(s)==h,(arc,n)
    os.replace(stage,arc)
    print('Verified',arc,flush=True)
