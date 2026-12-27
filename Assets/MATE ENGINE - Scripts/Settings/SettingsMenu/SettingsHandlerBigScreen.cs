using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class SettingsHandlerBigScreen : MonoBehaviour
{
    public Toggle bigScreenSaverEnableToggle;
    public Slider bigScreenSaverTimeoutSlider;
    public TMP_Text bigScreenSaverTimeoutLabel;
    private static readonly string[] TimeoutLabels = {
        "30s", "1 min", "5 min", "15 min", "30 min", "45 min", "1 h", "1.5 h", "2 h", "2.5 h", "3 h"
    };

    private void Start()
    {
        SetupListeners();
        LoadSettings();
    }
    private void SetupListeners()
    {
        bigScreenSaverEnableToggle?.onValueChanged.AddListener(OnScreenSaverEnableChanged);
        bigScreenSaverTimeoutSlider?.onValueChanged.AddListener(OnTimeoutSliderChanged);
    }

    public void LoadSettings()
    {
        var data = SaveLoadHandler.Instance.data;
        bigScreenSaverEnableToggle?.SetIsOnWithoutNotify(data.bigScreenScreenSaverEnabled);
        bigScreenSaverTimeoutSlider?.SetValueWithoutNotify(data.bigScreenScreenSaverTimeoutIndex);
        if (bigScreenSaverTimeoutLabel != null && data.bigScreenScreenSaverTimeoutIndex >= 0 && data.bigScreenScreenSaverTimeoutIndex < TimeoutLabels.Length)
            bigScreenSaverTimeoutLabel.text = TimeoutLabels[data.bigScreenScreenSaverTimeoutIndex];
    }


    void OnScreenSaverEnableChanged(bool v)
    {
        SaveLoadHandler.Instance.data.bigScreenScreenSaverEnabled = v;
        Save();
    }

    void OnTimeoutSliderChanged(float v)
    {
        int idx = Mathf.Clamp(Mathf.RoundToInt(v), 0, TimeoutLabels.Length - 1);
        SaveLoadHandler.Instance.data.bigScreenScreenSaverTimeoutIndex = idx;
        if (bigScreenSaverTimeoutLabel != null)
            bigScreenSaverTimeoutLabel.text = TimeoutLabels[idx];
        Save();
    }

    public void ApplySettings()
    {
        var data = SaveLoadHandler.Instance.data;
        data.bigScreenScreenSaverEnabled = bigScreenSaverEnableToggle?.isOn ?? data.bigScreenScreenSaverEnabled;
        data.bigScreenScreenSaverTimeoutIndex = Mathf.RoundToInt(bigScreenSaverTimeoutSlider?.value ?? data.bigScreenScreenSaverTimeoutIndex);
    }

    public void ResetToDefaults()
    {
        bigScreenSaverEnableToggle?.SetIsOnWithoutNotify(false);
        bigScreenSaverTimeoutSlider?.SetValueWithoutNotify(0);
        var data = SaveLoadHandler.Instance.data;
        data.bigScreenScreenSaverEnabled = false;
        data.bigScreenScreenSaverTimeoutIndex = 0;
        SaveLoadHandler.Instance.SaveToDisk();
    }



    private void Save()
    {
        SaveLoadHandler.Instance.SaveToDisk();
    }
}
