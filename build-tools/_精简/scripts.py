from base import *
assets=Path('Assets')
scripts=assets/'MATE ENGINE - Scripts'
files={p.stem:p.relative_to(src) for p in (src/scripts).rglob('*.cs')}
def write(path,txt):
 p=dst/path
 assert p.is_relative_to(dst)
 p.write_text(txt,encoding='utf8',newline='\n')
def read(path):return (src/path).read_text('utf-8-sig')
def edit(name,remove='',sub=None):
 path=files[name]
 lines=read(path).splitlines()
 gone=set()
 for r in remove.split():
  parts=r.split('-')
  gone.update(range(int(parts[0]),int(parts[-1])+1))
 content='\n'.join(l for i,l in enumerate(lines,1) if i not in gone)+'\n'
 for a,b in (sub or {}).items():
  assert a in content,(name,a)
  content=content.replace(a,b)
 write(path,content)
edit('SettingsHandlerBigScreen','4-5 12-41 50-53 55-331')
edit('SettingsHandlerDropdowns','9 22-25 35-43 92-98 106-111 122-128 145-149')
edit('SettingsHandlerToggles','15 23 25 50 58 60 75 93-98 105 120 128 130 185-189 204 212 214 227 236')
edit('SaveLoadHandler','13-20 34-44 144 148 160 168 173-174 178 182-214 216 219-220 222',{
 'Path.Combine(BaseDir, fileName)':'Path.Combine(Application.persistentDataPath, "settings.json")',
 'if (data.settingsVersion < 1)':'if (string.IsNullOrEmpty(data.selectedParticleTheme)) data.selectedParticleTheme = "Standard";\n        if (data.settingsVersion < 1)'})
edit('MenuActions','12 28 264-278')
edit('UISetOnOff','64-69')
edit('TutorialMenu','18-20 48-50 112-116')
edit('KeyBindHandler','4 20 54-58 83')
edit('PetVoiceReactionHandler','25-26 28-29 62-64 82 141-157 225-246 258-271')
edit('AvatarWindowHandler','243-248')
edit('AvatarBigScreenScreenSaver','95',{'clickDisablesBoth && !isBigScreenAlarm':'clickDisablesBoth'})
edit('AvatarFoodController',sub={'loader.GetCurrentModel() != null ? loader.GetCurrentModel() : loader.mainModel':'loader.GetCurrentModel()'})
edit('AvatarDanceShapeConverter','125')
# Retain E4 dance-only archives and E6 timing. No installed mod directory.
edit('AvatarDancePlayer','51 447-450 469 491 989-995 1285-1305',{'TryAddME(':'TryAddDanceArchive('})
for name in ['AvatarRandomMessages','UiTooltip']:
 edit(name,sub={'LLMUnitySamples.':'MateUI.'})
bubble=read(assets/'LLMUnity/Samples/ChatBot/Bubble.cs').split('    class InputBubble')[0].replace('using LLMUnity;','').replace('namespace LLMUnitySamples','namespace MateUI').replace('EmptyCallback','Action').rstrip()+'\n}\n'
write(scripts/'Tools/RectTransformResizeHandler.cs',bubble)
write(scripts/'Tools/RectTransformResizeHandler.cs.meta','fileFormatVersion: 2\nguid: 384a9b801f014b718137234d7d8494b0\n')
# Project identity prevents an old settings save or autostart key being overwritten.
project=Path('ProjectSettings/ProjectSettings.asset')
write(project,read(project).replace('productName: MateEngineX','productName: MateEngineLite').replace('Standalone: com.Shinymoon.MateEngineX','Standalone: com.Shinymoon.MateEngineLite').replace('forceSingleInstance: 0','forceSingleInstance: 1'))
edit('SystemStartHandler',sub={'runKeyName = "MateEngine"':'runKeyName = "MateEngineLite"'})
vrm=read(files['VRMLoader']).splitlines()
def lines(a,b):return '\n'.join(vrm[a-1:b])+'\n'
body=lines(1,7)+lines(10,12)+'\n'+lines(19,21)+lines(23,28)+'''
    void Start()
    {
        var saved = SaveLoadHandler.Instance?.data?.selectedModelPath;
        if (IsVrm(saved)) LoadVRM(saved);
    }

    private static bool IsVrm(string path) =>
        !string.IsNullOrWhiteSpace(path) &&
        path.EndsWith(".vrm", StringComparison.OrdinalIgnoreCase) && File.Exists(path);

    // Both the existing settings button and the system tray use this entry point.
    public void OpenFileDialogAndLoadVRM()
    {
        if (isLoading) return;
        var paths = StandaloneFileBrowser.OpenFilePanel("Import VRM", "",
            new[] { new ExtensionFilter("VRM", "vrm") }, false);
        if (paths != null && paths.Length > 0) LoadVRM(paths[0]);
    }

    public async void LoadVRM(string path)
    {
        if (isLoading || !IsVrm(path)) return;
        isLoading = true;
        GameObject candidate = null;
        try
        {
            var bytes = await Task.Run(() => File.ReadAllBytes(path));
            if (!this) return;
            using var data = new GlbBinaryParser(bytes, path).Parse();
            var vrm10 = Vrm10Data.Parse(data);
            RuntimeGltfInstance instance;
            if (vrm10 != null)
            {
                using var importer = new Vrm10Importer(vrm10);
                instance = await importer.LoadAsync(new ImmediateCaller());
            }
            else
            {
                using var importer = new VRMImporterContext(new VRMData(data));
                instance = await importer.LoadAsync(new ImmediateCaller());
            }
            candidate = instance.Root;
            candidate.AddComponent<GltfInstanceDisposer>().Bind(instance);
            if (!this || !customModelOutput || !componentTemplatePrefab) return;

            // Configure the object before enabling handlers such as mouse tracking.
            var animator = candidate.GetComponentInChildren<Animator>(true);
            if (animator == null || !animator.isHuman)
                throw new InvalidDataException("VRM requires a humanoid Animator.");
            candidate.SetActive(false);
            // RuntimeModelStats identifies imported roots by this name.
            candidate.name = "CustomVRM(Clone)";
            candidate.transform.SetParent(customModelOutput.transform, false);
            candidate.transform.localPosition = Vector3.zero;
            candidate.transform.localRotation = Quaternion.identity;
            var settings = SaveLoadHandler.Instance;
            candidate.transform.localScale = Vector3.one * (settings?.data?.avatarSize ?? 1f);
            animator.runtimeAnimatorController = animatorController;
            EnableSkinnedMeshRenderers(candidate);
            InjectComponentsFromPrefab(componentTemplatePrefab, candidate);

            var previous = currentModel;
            if (previous) previous.SetActive(false);
            currentModel = candidate;
            candidate = null;
            currentModel.SetActive(true);
            if (previous) Destroy(previous);
            if (settings != null)
            {
                settings.data.selectedModelPath = path;
                settings.SaveToDisk();
                SaveLoadHandler.ApplyAllSettingsToAllAvatars();
            }
            var changer = FindFirstObjectByType<MEValueChanger>();
            if (changer != null)
                changer.SendMessage("TryAttachCustomVRM", SendMessageOptions.DontRequireReceiver);
            StartCoroutine(DelayedRefreshStats());
            SettingsHandlerUtility.ReloadAllSettingsHandlers();
            StartCoroutine(ReleaseRamAndUnloadAssetsCo());
        }
        catch (Exception ex)
        {
            Debug.LogError("[VRMLoader] " + ex.Message);
        }
        finally
        {
            if (candidate) Destroy(candidate);
            isLoading = false;
        }
    }

    public void ResetModel()
    {
        if (isLoading) return;
        if (currentModel) Destroy(currentModel);
        currentModel = null;
        var settings = SaveLoadHandler.Instance;
        if (settings != null)
        {
            settings.data.selectedModelPath = "";
            settings.SaveToDisk();
        }
        StartCoroutine(DelayedRefreshStats());
        StartCoroutine(ReleaseRamAndUnloadAssetsCo());
    }

'''+lines(384,389)+lines(397,403).replace('GetComponentInChildren<Animator>()','GetComponentInChildren<Animator>(true)')+'''        try
        {
'''+ '\n'.join('    '+l for l in lines(404,419).splitlines()).replace('                var type = templateComp.GetType();','                if (!templateComp) continue;\n                var type = templateComp.GetType();')+'''
        }
        finally { Destroy(templateObj); }
    }

'''+lines(423,431).replace('if (field.IsDefined','if (!field.IsInitOnly && !field.IsNotSerialized && (field.IsDefined').replace('|| field.IsPublic)','|| field.IsPublic))')+lines(439,448)+lines(485,493)+lines(535,553)
write(files['VRMLoader'],'\n'.join(s.rstrip() for s in body.splitlines())+'\n')
print('Scripts generated')
