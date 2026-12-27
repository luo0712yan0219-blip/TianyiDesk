"""Verify the trimmed source snapshot against the unmodified Mate Engine reference."""
from base import *
import yaml
from collections import Counter
scripts=classes(dst)
excluded=json.loads((here/'omittedGuids.json').read_text('utf8'))
excluded={x for x,n in excluded.items() if Path(n).name not in ('1,2,4_White.png','Ramp13.png')}
removed_types=cut|{'ChatBot','LLM','LLMCharacter'}
def ids(t):return set(re.findall(r'\{fileID: (-?\d+)\}',t))-{'0'}
def check_scene(rel):
 text=(dst/rel).read_text('utf8')
 sc=Scene(text,scripts)
 old=Scene((src/rel).read_text('utf8'),scripts)
 assert len(sc.o)==len(re.findall('^--- !u!',text,re.M))
 data=list(yaml.load_all(re.sub(r'^--- !u!\d+ &-?\d+.*','---',text,flags=re.M),Loader=getattr(yaml,'CSafeLoader',yaml.SafeLoader)))
 assert len(data)==len(sc.o)
 assert not ids(text)-set(sc.o),ids(text)-set(sc.o)
 for g in sc.names:
  ref=set(re.findall(r'component: \{fileID: (-?\d+)\}',sc.o[g]))
  assert ref==set(sc.comps[g]),(g,ref ^ set(sc.comps[g]))
 for k,v in sc.o.items():
  if typ(v) in ('224','4') and ' stripped' not in v.splitlines()[0]:
   parent=fid(v,'m_Father')
   if parent!='0' and ' stripped' not in sc.o[parent].splitlines()[0]:
    assert ('- {fileID: '+k+'}') in sc.o[parent],(k,parent)
 assert not set(sc.types.values()) & removed_types
 print(rel.name,len(data),'YAML documents, object graph OK')
 if rel.suffix!='.unity':return
 by_type=lambda name: [sc.o[k] for k,n in sc.types.items() if n==name]
 def one(name):
  a=by_type(name)
  assert len(a)==1,(name,len(a))
  return a[0]
 for name in ('VRMLoader','AvatarScaleController','AvatarAnimatorController','AvatarDancePlayer','AvatarSyncDanceTools','AvatarParticleHandler','AvatarRandomMessages','AvatarDragSoundHandler','PetVoiceReactionHandler','AvatarFoodController','AvatarBigScreenScreenSaver','SettingsHandlerBigScreen','SystemTray','TutorialMenu','UniWindowController','UniWindowMoveHandle','SettingsHandlerToggles','SaveLoadHandler','SteamVersionObjects','AccessoiresHandler','SettingsHandlerAccessory','RuntimeModelStats'):
  one(name)
 assert 'm_MethodName: OpenFileDialogAndLoadVRM' in text
 assert 'methodName: OpenFileDialogAndLoadVRM' in one('SystemTray')
 assert 'm_Name: Model\n' in sc.o[fid(one('VRMLoader'),'customModelOutput')]
 assert 'm_Name: CustomVRM\n' in sc.o[fid(one('VRMLoader'),'componentTemplatePrefab')]
 assert 'fileID: 1255658987}' in one('AvatarRandomMessages')
 assert 'themeTag:' in one('AvatarParticleHandler') and 'hoverObject:' not in one('PetVoiceReactionHandler')
 assert len(by_type('MenuActions'))==2
 for k in ('1096526317','118233474'):
  def circle(v):return re.findall(r"Buttons.Array.data\[\d+\]'\n      value: .*\n      objectReference: \{fileID: (\d+)",v)
  if k=='118233474':
   assert old.o[k]==sc.o[k]  # unedited food menu has stale overrides beyond the declared size
   assert 'Buttons.Array.size\n      value: 2\n' in sc.o[k]
   continue
  orig=circle(old.o[k])
  kept=[g for g in orig if g not in ('58419290','1967850333')]
  assert '2086786342873105486' in kept and '4562921240047602740' in sc.names
  assert not any(sc.path(g).startswith('Settings/Message Canvas/ChatMenuPanel/') for g in sc.names)
  assert all('menu: {fileID: 4562921240047602740}' in v for v in by_type('MenuActions'))
  assert circle(sc.o[k])==kept
  assert 'Buttons.Array.size\n      value: '+str(len(kept))+'\n' in sc.o[k]
 for g in sc.names:
  if not sc.path(g).startswith(('MateEngineAPI/CircleMenu','MateEngineAPI/FoodMenu','Settings/SettingsMenuCanvas','Settings/Welcome Window')):continue
  for k in sc.comps[g]:
   if typ(sc.o[k])=='224':
    layout=lambda v:re.findall(r'^  (?:m_Anchor\w+|m_AnchoredPosition|m_SizeDelta|m_Pivot|m_Local\w+): .*',v,flags=re.M)
    assert layout(sc.o[k])==layout(old.o[k]),k
 assert not re.search(r'\b(?:ChibiToggle|isBigScreenAlarm|AvatarBigScreenTimer|AvatarMinecraftMessages|TakeScreenshot|enableRandomAvatar|LLMCharacter|MEModHandler|SteamWorkshopHandler|AvatarLibraryMenu|enableDiscordRPC)\b',text)
 print('  Existing VRM import, scale, shared features, menu ordering and layout OK')
for f in [main,main.with_name('Mate Engine Update.unity'),Path('Assets/MATE ENGINE - Scripts/CustomVRM.prefab')]:check_scene(f)
bad=[]
for p in (dst/'Assets').rglob('*'):
 if p.suffix not in {'.asset','.mat','.unity','.prefab','.controller','.anim','.asmdef','.asmref','.overrideController'}:continue
 for gg in set(re.findall(rb'guid: ([0-9a-f]{32})',p.read_bytes())):
  if gg.decode() in excluded:bad.append((p.name,gg))
assert not bad,bad[:10]
print('No references to removed GUIDs in checked assets')
for t in ('VRMLoader','SaveLoadHandler','PetVoiceReactionHandler','MenuActions','AvatarDancePlayer','SettingsHandlerBigScreen','SettingsHandlerDropdowns','SettingsHandlerToggles'):
 f=next((dst/'Assets/MATE ENGINE - Scripts').rglob(t+'.cs'))
 code=f.read_text('utf-8-sig')
 for name in removed_types:assert not re.search(r'\b'+name+r'\b',code),(t,name)
 if t=='VRMLoader':
  assert all(s in code for s in ('Vrm10Importer','VRMImporterContext','settings.data.selectedModelPath = path','avatarSize','GetCurrentModel','OpenFileDialogAndLoadVRM'))
  assert not any(s in code for s in ('".me"','AssetBundle','Directory.Delete','RandomAvatar','mainModel'))
 if t=='AvatarDancePlayer':assert 'streamingSubfolder' in code and 'modsFolderName' not in code
for t in ('AvatarScaleController','AvatarDanceSync','AvatarSyncDanceTools','AvatarParticleHandler','AvatarBigScreenHandler','AvatarBigScreenTouchHandler','AvatarAnimatorController','CircleSelector','SettingsHandlerAccessory','AvatarDragSoundHandler','AvatarMouseTracking','HandHolder','SteamDRM','SteamVersionObjects'):
  p=next((src/'Assets/MATE ENGINE - Scripts').rglob(t+'.cs'))
  out=dst/p.relative_to(src)
  if t=='AvatarAnimatorController':
    body=out.read_text('utf8')
    for old,new in [('TianyiDance.BlockMusic(this)','MenuActions.IsMovementBlocked()'),
                    ('void OnDisable() { TianyiSinging.Release(this); CleanupAudioResources(); }','void OnDisable() => CleanupAudioResources();'),
                    ('TianyiDance.PickStart(0, DANCE_CLIP_COUNT, this)','Random.Range(0, DANCE_CLIP_COUNT)'),
                    ('        if (TianyiDance.Preview(this)) return;\n',''),
                    ('animator.SetFloat(isFemaleParam, TianyiDance.UseHusbando(this) ? 0f : 1f);','animator.SetFloat(isFemaleParam, enableHusbandoMode ? 0f : 1f);'),
                    ('animator.SetFloat(isMaleParam, TianyiDance.UseHusbando(this) ? 1f : 0f);','animator.SetFloat(isMaleParam, enableHusbandoMode ? 1f : 0f);'),
                    ('TianyiDance.Advance(danceState + 1, DANCE_CLIP_COUNT, this)','(danceState + 1) % DANCE_CLIP_COUNT'),
                    ('!TianyiDance.Blend(nextDance, this)) animator.SetFloat(danceIndexParam, nextDance)','nextDance == 0) animator.SetFloat(danceIndexParam, 0)')]:
      assert body.count(old)==1,old
      body=body.replace(old,new)
    assert body==p.read_text('utf8'),t
  else:assert p.read_bytes()==out.read_bytes(),t
print('Preserved feature sources OK')

