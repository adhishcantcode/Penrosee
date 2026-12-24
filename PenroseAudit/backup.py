from pathlib import Path
import hashlib,json,zipfile,collections,os
root=Path('PenroseAudit')
def digest(f):
 with f:return hashlib.file_digest(f,'sha256').hexdigest()
def files():return sorted(p.as_posix() for p in Path('Assets').rglob('*') if p.is_file())
f=files()
h={}
with zipfile.ZipFile(root/'Assets-before.zip','x') as z:
 for p in f:
  h[p]=digest(open(p,'rb'))
  z.write(p)
with zipfile.ZipFile(root/'Assets-before.zip') as z:
 assert f==files()==z.namelist()
 for p in f:assert digest(z.open(p))==h[p]==digest(open(p,'rb')),p
groups=collections.defaultdict(list)
for p,v in h.items():
 if not p.endswith('.meta'):groups[v].append(p)
dups=[g for g in groups.values() if len(g)>1]
(root/'duplicates.json').write_text(json.dumps(dups,indent=2))
(root/'verified.json').write_text(json.dumps(h,indent=2))
print(len(f),len(groups),len(dups),sum(map(len,dups)))
