from scene import *
import shutil,json,hashlib
here=Path(__file__).resolve().parent
cut=set('DiscordPresence SteamWorkshopAutoLoader SteamWorkshopHandler AISystemPromptBinder AvatarBigScreenTimer AvatarMinecraftMessages ChibiToggle MEVoicePack LanguageDropdownHandler MEModHandler MEModLoader UploadButtonHoldHandler DeleteAIHistory MateScreenshotHandler MEDanceModCreator ModRemoveButton ModUploadButton ModUploadHoldHandler AvatarLibraryMenu LaunchMateEngineInstance MEModelExporter MEModInitializer MESDK ModExporterWindow DeleteButtonHoldHandler AvatarSettingsMenu MEReceiver MERemover MEManipulator MateScreenshot'.split())
skip_dirs=['LLMUnity','DiscordRPC','MATE ENGINE - Avatar','MATE ENGINE - VOICE PACKS','StreamingAssets/Mods','MATE ENGINE - Mod SDK/DanceModExample']
skip_names={'AvatarItemPrefab.prefab','AvatarItemPrefabDLC.prefab','ModEntry.prefab','ModItemPrefab.prefab','Mate Engine Screenshots.unity'}
def omit(p):
 path=p.as_posix().removesuffix('.meta')
 q=Path(path)
 if path.startswith(('ExportedMods/','AssetBundles/')): return True
 if not path.startswith('Assets/'): return False
 if any(path=='Assets/'+d or path.startswith('Assets/'+d+'/' ) for d in skip_dirs): return True
 if q.name in skip_names:return True
 if q.suffix=='.cs' and q.stem in cut and q.parts[1] in ['MATE ENGINE - Scripts','MATE ENGINE - Mod SDK','Editor','MATE ENGINE - Tools']:return True
 return False
def copy_base():
 if dst.exists():raise RuntimeError('Output directory already exists. Use a fresh destination.')
 dst.mkdir()
 omitted=[]
 for p in src.rglob('*'):
  rel=p.relative_to(src)
  if omit(rel):
   if p.is_file():omitted.append(rel.as_posix())
   continue
  if p.is_dir():(dst/rel).mkdir(exist_ok=True)
  else:shutil.copyfile(p,dst/rel)
 (here/'omitted.json').write_text(json.dumps(omitted,ensure_ascii=False,indent=1),encoding='utf8')
 print(len(omitted),'omitted files (including meta)')
if __name__=='__main__':copy_base()
