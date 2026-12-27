using UnityEngine;
using TMPro;
using UnityEngine.UI;
using System.Collections.Generic;

public class SettingsHandlerDropdowns : MonoBehaviour
{
    public TMP_Dropdown graphicsDropdown;

    [System.Serializable]
    public class ParticleThemeEntry
    {
        public string id = "Standard";
        public string display = "Standard";
    }

    [Header("Particle Theme")]
    public TMP_Dropdown particleDropdown;
    public List<ParticleThemeEntry> particleThemes = new List<ParticleThemeEntry>();

    void Start()
    {
        if (graphicsDropdown != null)
        {
            graphicsDropdown.ClearOptions();
            graphicsDropdown.AddOptions(new List<string> { "ULTRA", "VERY HIGH", "HIGH", "NORMAL", "LOW" });
            graphicsDropdown.onValueChanged.AddListener(OnGraphicsChanged);
        }

        if (particleDropdown != null)
        {
            BuildParticleDropdown();
            particleDropdown.onValueChanged.AddListener(OnParticleChanged);
        }

        LoadSettings();
        ApplySettings();
    }

    void BuildParticleDropdown()
    {
        if (particleDropdown == null) return;

        if (particleThemes == null) particleThemes = new List<ParticleThemeEntry>();
        if (particleThemes.Count == 0)
            particleThemes.Add(new ParticleThemeEntry { id = "Standard", display = "Standard" });

        var options = new List<string>();
        for (int i = 0; i < particleThemes.Count; i++)
        {
            var d = string.IsNullOrWhiteSpace(particleThemes[i].display) ? particleThemes[i].id : particleThemes[i].display;
            options.Add(d);
        }

        particleDropdown.ClearOptions();
        particleDropdown.AddOptions(options);

        string sel = SaveLoadHandler.Instance.data.selectedParticleTheme;
        int idx = Mathf.Max(0, particleThemes.FindIndex(e => e.id == sel));
        particleDropdown.SetValueWithoutNotify(idx);
    }

    void OnParticleChanged(int index)
    {
        if (particleThemes == null || index < 0 || index >= particleThemes.Count) return;
        SaveLoadHandler.Instance.data.selectedParticleTheme = particleThemes[index].id;
        SaveLoadHandler.ApplyAllSettingsToAllAvatars();
        SaveLoadHandler.Instance.SaveToDisk();
    }

    void OnGraphicsChanged(int index)
    {
        SaveLoadHandler.Instance.data.graphicsQualityLevel = index;
        QualitySettings.SetQualityLevel(index, true);
        SaveLoadHandler.Instance.SaveToDisk();
    }

    public void LoadSettings()
    {
        var data = SaveLoadHandler.Instance.data;

        graphicsDropdown?.SetValueWithoutNotify(data.graphicsQualityLevel);
        QualitySettings.SetQualityLevel(data.graphicsQualityLevel, true);

        if (particleDropdown != null) BuildParticleDropdown();
    }

    public void ApplySettings()
    {
        var data = SaveLoadHandler.Instance.data;

        data.graphicsQualityLevel = graphicsDropdown?.value ?? data.graphicsQualityLevel;
        QualitySettings.SetQualityLevel(data.graphicsQualityLevel, true);

        if (particleDropdown != null)
        {
            int idx = Mathf.Clamp(particleDropdown.value, 0, particleThemes.Count - 1);
            if (particleThemes.Count > 0) data.selectedParticleTheme = particleThemes[idx].id;
        }

        SaveLoadHandler.ApplyAllSettingsToAllAvatars();
        SaveLoadHandler.Instance.SaveToDisk();
    }

    public void ResetToDefaults()
    {
        graphicsDropdown?.SetValueWithoutNotify(1);
        QualitySettings.SetQualityLevel(1, true);
        SaveLoadHandler.Instance.data.graphicsQualityLevel = 1;

        SaveLoadHandler.Instance.data.selectedParticleTheme = "Standard";
        if (particleDropdown != null) BuildParticleDropdown();

        SaveLoadHandler.ApplyAllSettingsToAllAvatars();
        SaveLoadHandler.Instance.SaveToDisk();
    }
}
