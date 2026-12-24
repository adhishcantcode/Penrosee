from pathlib import Path
import hashlib,json
r=Path('PenroseAudit')
assert (r/'state.txt').read_text()=='passed'
plan=[l.split('\t') for l in (r/'plan.tsv').read_text().splitlines()]
moves={a+s:b+s for a,b,*_ in plan for s in ('','.meta')}
assert (r/'manifest.tsv').read_text().splitlines()==['\t'.join(l[:3]) for l in plan]
h=json.loads((r/'verified.json').read_text())
bad=[]
for a,v in h.items():
 b=moves.get(a,a)
 if not Path(b).is_file() or (a!=b and Path(a).exists()):bad.append(a);continue
 with open(b,'rb') as f:
  if hashlib.file_digest(f,'sha256').hexdigest()!=v: bad.append(a)
print(len(h),len(bad),bad[:4])
(r/'integrity.json').write_text(json.dumps(dict(checked=len(h),mismatches=bad)))
(r/'duplicates-current.json').write_text(json.dumps([[moves.get(p,p) for p in g] for g in json.loads((r/'duplicates.json').read_text())],indent=2))
