from base import *
scripts=classes(src)
exc=json.loads((here/'omittedGuids.json').read_text('utf8'))
# Shared textures referenced by retained scene materials, with their original GUIDs.
for rel in ['Assets/MATE ENGINE - Shaders/Invisible.mat','Assets/MATE ENGINE - Shaders/Transparency.mat','Assets/QuQu/Sakura_Halo/Material/Material 4.mat']:
 for h in re.findall('guid: ([0-9a-f]{32})',(src/rel).read_text('utf8')):
  if h not in exc:continue
  f=Path(exc[h])
  assert f.name in ['1,2,4_White.png','Ramp13.png']
  for suffix in ('','.meta'):
   shutil.copyfile(src/(str(f)+suffix),dst/'Assets/MATE ENGINE - Shaders'/(f.name+suffix))
# Only these disabled features' scene roots are removed. The talk panel and
# guarded food/accessory controls deliberately do not belong to this list.
roots=set('''
2411184301990817844 1356702465463885721 8519165174762437784 2229575762759152643
269300856 2067080812 2012830053 1727473401
58419290 927620804 971929985 6313297988267904684
2086786342873105486 4562921240047602740 1316794456 131839737 1197370321
1346985330 1967850333 16579843 6333305024989537009 2001911046 993943097
6136885323420232413 7652953015493119055
1126635226 1616482063783338407 6778937647139563179 1928981195 585976755
1924328907 1465432983 5169923410827509303 1161595286 1344334329
'''.split())
fields={
 'SaveLoadHandler':'enableDiscordRPC selectedLocaleCode modStates contextLength alarmsEnabled enableMinecraftMessages enableRandomAvatar alarms timers',
 'VRMLoader':'mainModel','SettingsHandlerToggles':'enableDiscordRPCToggle enableMinecraftMessagesToggle enableRandomAvatarToggle',
 'SettingsHandlerDropdowns':'contextLengthDropdown llm',
 'MenuActions':'blockChibiMode radialBlockChibiMode',
 'PetVoiceReactionHandler':'enableHoverObject bindHoverObjectToBone hoverObject despawnAfterSeconds',
 'TutorialMenu':'languageDropdown showLanguageDropdown',
 'AvatarDancePlayer':'modsFolderName',
 'KeyBindHandler':'unloadLLMOnToggleOff'}
references=re.compile(r'\{fileID: (-?\d+)\}')
def prune(rel):
 t=(src/rel).read_text('utf-8-sig')
 sc=Scene(t,scripts)
 o=sc.o; names=sc.names
 tomb=set(names)&roots
 if rel.suffix=='.unity':
  print(rel.name,'root IDs missing:',roots-set(names))
  for g in sorted(tomb):print(g,sc.path(g),file=detail)
  assert not {'638481094','9214606308363457050','1255658986','8514213917360902510'} & tomb
 while True:
  extra={g for g,parent in sc.up.items() if parent in tomb}-tomb
  if not extra:break
  tomb.update(extra)
 dead=tomb|{k for k,g in sc.owner.items() if g in tomb}
 dead|={k for k,v in o.items() if guid(v) in exc}
 dead|={k for k,v in o.items() if typ(v)=='1001' and (match(v,'m_SourcePrefab: .*guid: (\\w+)') in exc or sc.owner.get(fid(v,'  m_TransformParent')) in tomb)}
 dead|={k for k,v in o.items() if fid(v,'m_PrefabInstance') in dead}
 out=[t[:t.index('--- !u!')]]
 for k,v in o.items():
  if k in dead:continue
  g=sc.owner[k];n=sc.types.get(k,'')
  if k=='1096526317':
   # Preserve relative ordering; Unity stores one override per array element.
   pattern=r"(?m)^    - target: [^\n]+\n      propertyPath: 'Buttons.Array.data\[\d+\]'\n      value: [^\n]*\n      objectReference: \{fileID: (\d+)\}\n"
   kept=[]
   def radial(m):
    if m[1] in dead:return ''
    kept.append(m[1])
    return re.sub(r'Buttons.Array.data\[\d+\]',f'Buttons.Array.data[{len(kept)-1}]',m[0])
   v=re.sub(pattern,radial,v)
   assert len(kept)==7,kept
   v=v.replace('propertyPath: Buttons.Array.size\n      value: 10','propertyPath: Buttons.Array.size\n      value: 7')
  if n=='SystemTray':
   v=v.replace('  - label: Take Screenshot\n    type: 1\n    handlerObject: {fileID: 993943097}\n    toggleField: enableWindowSittingToggle\n    methodName: TakeScreenshot','  - label: Import VRM\n    type: 2\n    handlerObject: {fileID: 8199926937260908627}\n    toggleField: \n    methodName: OpenFileDialogAndLoadVRM')
  if k=='6520130828021668297':v=v.replace('m_Name: ChatBot AI','m_Name: Message Canvas')
  if n=='SwingController':
   v=re.sub(r'(?m)^  - label: Chat\n    menuObject: \{fileID: (\d+)\}\n(?:    .*\n)*',
            lambda m:'' if m[1] in dead else m[0],v)
  if n=='AvatarBigScreenToggleHandler':
   v=re.sub(r'(?m)^  - componentTypeName: (?:ChibiToggle|AvatarBigScreenTimer|AvatarMinecraftMessages)\n    disableInBigScreen: .*\n','',v)
  if n in ('Button','AvatarSleepController'):
   v=re.sub(r'(?m)^  - isBigScreenAlarm\n','',v)
  if n=='SystemStartHandler':v=v.replace('runKeyName: MateEngine\n','runKeyName: MateEngineLite\n')
  if n=='SettingsHandlerBigScreen':v=v.split('  alarmsContent:')[0]
  if n in fields:
   v=re.sub(r'^ +(?:'+'|'.join(fields[n].split())+r'):.*\n','',v,flags=re.M)
  if typ(v)=='95' and g=='8514213917360902510':
   v=re.sub(r'^  m_Avatar: .+$','  m_Avatar: {fileID: 0}',v,flags=re.M)
  # Remove whole serialized list elements, rather than leaving null entries.
  if any(i in dead for i in references.findall(v)):
   ls=v.splitlines(True); kept=[];skip=None
   for l in ls:
    indent=len(l)-len(l.lstrip())
    if skip is not None:
     if indent>skip:continue
     skip=None
    if any(i in dead for i in references.findall(l)):
     if l.lstrip().startswith('- '):
      skip=indent
      continue
     print('remaining ref',k,n,sc.path(g)[-55:],l.strip()[:135],file=detail)
     l=references.sub(lambda m:'{fileID: 0}' if m[1] in dead else m[0],l)
    kept.append(l)
   v=''.join(kept)
   v=re.sub(r'(?m)^(  m_Children|    m_Calls|      m_Calls|  blockObjects|  m_Roots):[ \t]*\n(?! +-)','\\1: []\n',v)
  if any(gg in exc for gg in re.findall('guid: ([0-9a-f]{32})',v)):
   print('remaining external',k,n,sc.path(g)[-55:],file=detail)
  out.append(v)
 blob=''.join(out)
 (dst/rel).write_text(blob,encoding='utf8',newline='\n')
 print('objects',len(o),'->',len(out)-1,'removed',len(dead))
with (here/'prune.log').open('w',encoding='utf8') as detail:
 for rel in [main,main.with_name('Mate Engine Update.unity'),Path('Assets/MATE ENGINE - Scripts/CustomVRM.prefab')]:prune(rel)
