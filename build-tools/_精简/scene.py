from pathlib import Path
import re,collections,sys
root=Path(__file__).resolve().parents[1]
src=root/'Mate-Engine'
dst=root/'Mate-Engine-Lite'
main=Path('Assets/MATE ENGINE - Scenes/Mate Engine Main.unity')
def match(v,pat,default=''):
 m=re.search(pat,v)
 return m[1] if m else default
def fid(v,key,default='0'):
 return match(v,r'\n  '+key+r': \{fileID: (-?\d+)',default)
def unpack(t):
 return {m[1]:m[0] for m in re.finditer(r'^--- !u!\d+ &(-?\d+).*?(?=^--- !u!|\Z)',t,flags=re.M|re.S)}
def classes(project):
 scripts={}
 for p in (project/'Assets').rglob('*.cs.meta'):
  scripts[match(p.read_text('utf-8-sig',errors='ignore'),r'guid: (\w+)')]=p.name[:-8]
 return scripts
def guid(v):
 return match(v,r'm_Script: \{fileID: [^,]+, guid: (\w+)')
def typ(v):return match(v,r'^--- !u!(\d+)')
class Scene:
 def __init__(self,t,scripts):
  self.t=t;self.o=o=unpack(t);self.names={};self.up={};self.comps=collections.defaultdict(list);self.owner={};self.types={}
  for k,v in o.items():
   g=fid(v,'m_GameObject')
   self.owner[k]=g
   if typ(v)=='1':self.names[k]=match(v,r'\n  m_Name: (.*)').strip()
   if g!='0':
    self.comps[g].append(k)
    if typ(v) in ('4','224'): self.up[g]=fid(o.get(fid(v,'m_Father'),''),'m_GameObject')
   if guid(v) in scripts:self.types[k]=scripts[guid(v)]
 def path(self,g):
  p=[]
  while g in self.names and len(p)<50:
   p.append(self.names[g]);g=self.up.get(g)
  return '/'.join(p[::-1])
if __name__=='__main__':
 import json
 s=Scene((src/main).read_text('utf8'),classes(src))
 info={g:[s.path(g),{c:s.types.get(c,'') for c in s.comps[g] if c in s.types},[x for c in s.comps[g] for x in re.findall('m_MethodName: (.+)',s.o[c])],fid(s.o[g],'m_GameObject')] for g in s.names}
 Path(__file__).with_name('index.json').write_text(json.dumps(info,ensure_ascii=False),encoding='utf8')
 print(len(s.o),len(info));print(collections.Counter(s.types.values()).most_common(140))
