using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.UI;
using VRM;
using UniGLTF;
using SFB;
using System.Reflection;
using UniVRM10;
using System;

public class VRMLoader : MonoBehaviour
{
    public Button loadVRMButton;
    public GameObject customModelOutput;
    public RuntimeAnimatorController animatorController;
    public GameObject componentTemplatePrefab;

    private GameObject currentModel;
    private bool isLoading = false;

    void Start()
    {
        var saved = SaveLoadHandler.Instance?.data?.selectedModelPath;
        if (IsVrm(saved))
        {
            LoadVRM(saved);
            return;
        }
        // The optional companion model is licensed separately and remains an external VRM.
        var bundled = Path.Combine(Application.dataPath, "..", "Models", "LuoTianyi-V4-VRM.vrm");
        if (IsVrm(bundled)) LoadVRM(Path.GetFullPath(bundled));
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

    private void EnableSkinnedMeshRenderers(GameObject model)
    {
        foreach (var skinnedMesh in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            skinnedMesh.enabled = true;
    }

    private void InjectComponentsFromPrefab(GameObject prefabTemplate, GameObject targetModel)
    {
        if (prefabTemplate == null || targetModel == null) return;

        var templateObj = Instantiate(prefabTemplate);
        var animator = targetModel.GetComponentInChildren<Animator>(true);

        try
        {
            foreach (var templateComp in templateObj.GetComponents<MonoBehaviour>())
            {
                if (!templateComp) continue;
                var type = templateComp.GetType();
                if (targetModel.GetComponent(type) != null) continue;
                var newComp = targetModel.AddComponent(type);
                CopyComponentValues(templateComp, newComp);

                if (animator != null)
                {
                    var setAnimMethod = type.GetMethod("SetAnimator", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (setAnimMethod != null) setAnimMethod.Invoke(newComp, new object[] { animator });

                    var animatorField = type.GetField("animator", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                    if (animatorField != null && animatorField.FieldType == typeof(Animator)) animatorField.SetValue(newComp, animator);
                }
            }
        }
        finally { Destroy(templateObj); }
    }

    private void CopyComponentValues(Component source, Component destination)
    {
        var type = source.GetType();
        var fields = type.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance);
        foreach (var field in fields)
        {
            if (!field.IsInitOnly && !field.IsNotSerialized && (field.IsDefined(typeof(SerializeField), true) || field.IsPublic))
                field.SetValue(destination, field.GetValue(source));
        }
    }

    private System.Collections.IEnumerator DelayedRefreshStats()
    {
        yield return null;
        var stats = FindFirstObjectByType<RuntimeModelStats>();
        if (stats != null)
            stats.RefreshNow();
    }

    private System.Collections.IEnumerator ReleaseRamAndUnloadAssetsCo()
    {
        yield return Resources.UnloadUnusedAssets();
        yield return null;
        System.GC.Collect();
        System.GC.WaitForPendingFinalizers();
        System.GC.Collect();
    }

    public GameObject GetCurrentModel()
    {
        return currentModel;
    }
}
public sealed class GltfInstanceDisposer : MonoBehaviour
{
    private UniGLTF.RuntimeGltfInstance inst;

    public void Bind(UniGLTF.RuntimeGltfInstance i)
    {
        inst = i;
    }

    private void OnDestroy()
    {
        try { inst?.Dispose(); } catch { }
    }
}
