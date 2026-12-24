from pathlib import Path
import json,re,collections
r=Path('PenroseAudit')
h=json.loads((r/'verified.json').read_text())
scripts={'Anomalies':'AnomalyDetector AnomalyManager','Gameplay':'EndingTrigger StaircaseLoopTrigger','UI':'FPSCounter HomeMenu MobileJoystick MobileLookArea','Managers':'StaircaseLoopManager','Core':'GameSettings','Player':'PlayerBehaviour WeaponMotion','Utilities':'WallpaperChanger'}
rows=[]
refs=set()
for s in h:
 p=Path(s)
 if p.suffix.lower() in ['.meta','.asset','.mat','.unity','.controller','.anim','.prefab','.playable']:
  with p.open('rb') as f:
   if f.read(5)==b'%YAML' or p.suffix=='.meta':refs.update(re.findall(rb'guid: ([a-f0-9]{32})',f.read()))
 if p.parts[1] not in ('Prefabs','Scripts') or s.endswith('.meta'):continue
 n=p.stem
 d={'.mat':'Art/Materials','.anim':'Art/Animations','.controller':'Art/Animations','.fbx':'Art/Models/'+{'HauntedEnemy':'Characters','concreate Stair':'Environment'}.get(n,'Props'),'.prefab':'Prefabs/'+{'Player':'Player','Battery':'Props','Slender Prefab':'Enemies'}.get(n,'')}.get(p.suffix)
 if n=='Example 4':continue
 if p.suffix=='.cs':d='Scripts/'+next(k for k,v in scripts.items() if n in v.split())
 if p.suffix in ('.png','.jpg','.jpeg'):d='UI/Sprites' if '  textureType: 8' in Path(s+'.meta').read_text() else 'Art/Textures'
 if d=='Art/Animations':d+='/'+{'Scripts':'UI','Materials':'Intro','source':'Bodies','Prefabs':'Enemy'}[p.parent.name]
 if n.startswith('flashlight0417_'):d+='/Flashlight'
 if n.startswith('Ghoul_') and d=='Art/Textures':d+='/Ghoul'
 if n.startswith('hanging_doll') and d=='Art/Textures':d+='/Hanging Doll'
 if n.startswith(('asset','RudraCloth')):d+='/HauntedEnemy'
 dest='Assets/'+d+'/'+p.name
 assert not Path(dest).exists() and len(dest)<170
 guid=re.search(r'^guid: (\w+)',Path(s+'.meta').read_text(),re.M)[1]
 rows.append((s,dest,guid,h[s],h[s+'.meta']))
assert len(set(x[1].lower() for x in rows))==len(rows)
(r/'plan.tsv').write_text(''.join('\t'.join(x)+'\n' for x in rows))
(r/'refs.txt').write_bytes(b'\n'.join(sorted(refs)))
print(len(rows),len(refs),collections.Counter(x[1].split('/')[1] for x in rows))
