"""Reattach only the original Chat button and panel shell, never its local inference tree."""
import sys
from pathlib import Path
sys.path.insert(0,str(Path(__file__).resolve().parents[1]/'_精简'))
from scene import *
button='2086786342873105486'
panel='4562921240047602740'
pending=[]
for path in [main,main.with_name('Mate Engine Update.unity')]:
    upstream=unpack((src/path).read_text('utf8'))
    text=(dst/path).read_text('utf8')
    obj=unpack(text)
    if button in obj and panel in obj:continue
    for key in [button,'2086786342859233330','2086786342859457544','2086786342883856260','2086786342883878386',panel,'8116750886231050087','3468814829208270925','1510536875020844074']:
        assert key not in obj
        v=upstream[key].replace('  - isBigScreenAlarm\n','').replace('  - component: {fileID: 8116750886231050088}\n','')
        if key=='8116750886231050087':
            v=re.sub('  m_Children:.*?  m_Father:', '  m_Children: []\n  m_Father:',v,flags=re.S)
        obj[key]=v
    for k,v in {'234665254':'2086786342859233330','4140997637248918758':'8116750886231050087'}.items():
        assert '  m_Children:\n' in obj[k]
        obj[k]=obj[k].replace('  m_Children:\n','  m_Children:\n  - {fileID: '+v+'}\n',1)
    for k in ('1495899420','147838013'):
        needle='  - menu: {fileID: 838252687}'
        assert needle in obj[k]
        obj[k]=obj[k].replace(needle,'  - menu: {fileID: '+panel+'}\n    blockMovement: 1\n    blockHandTracking: 1\n    blockReaction: 1\n'+needle)
    for k,v in list(obj.items()):
        if '  blockObjects:\n' in v and '  - {fileID: '+panel+'}' in upstream.get(k,''):
            obj[k]=v.replace('  blockObjects:\n','  blockObjects:\n  - {fileID: '+panel+'}\n')
    follow=upstream['2051773362'].split('  follows:\n')[1].split('  - label:',2)[1]
    assert panel in follow
    obj['2051773362']=obj['2051773362'].replace('  follows:\n','  follows:\n  - label:'+follow)
    k='1096526317'
    original=upstream[k]
    pat=r"(?m)^    - target: [^\n]+\n      propertyPath: 'Buttons.Array.data\[\d+\]'\n      value: [^\n]*\n      objectReference: \{fileID: (\d+)\}\n"
    ids=[]
    def radial(m):
        if m[1] not in obj:return ''
        ids.append(m[1])
        return re.sub(r'Buttons.Array.data\[\d+\]',f'Buttons.Array.data[{len(ids)-1}]',m[0])
    new=re.sub(pat,radial,original).replace('Buttons.Array.size\n      value: 10','Buttons.Array.size\n      value: 8')
    assert button in ids and len(ids)==8
    assert re.sub(pat,'',new).replace('Buttons.Array.size\n      value: 8','Buttons.Array.size\n      value: 7')==re.sub(pat,'',obj[k])
    obj[k]=new
    rebuilt=text[:text.index('--- !u!')]+''.join(obj[k] for k in upstream if k in obj)
    assert len(unpack(rebuilt))==len(obj)
    pending.append((dst/path,rebuilt))
for p,text in pending:
    p.write_bytes(text.encode('utf8'))
    print(p.name,'Chat restored')
