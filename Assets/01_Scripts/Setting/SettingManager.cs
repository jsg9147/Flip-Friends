using System;
using UnityEngine;
using UnityEngine.UI;

// 설정 값의 저장은 각 Adjuster가 직접 맡는다. 이 클래스는 저장된 값을 실제 게임에 적용하는 책임만 갖는다
public class SettingManager : MonoBehaviour
{
    [Header("Adjusters")]
    [SerializeField] private ResolutionAdjuster resolutionAdjuster;
    [SerializeField] private ScreenModeAdjuster screenModeAdjuster;
    [SerializeField] private ValueAdjuster bgmAdjuster;
    [SerializeField] private ValueAdjuster sfxAdjuster;

    [Header("Player Color")]
    [SerializeField] private Image playerImage;
    [SerializeField] private ValueAdjuster redAdjuster;
    [SerializeField] private ValueAdjuster greenAdjuster;
    [SerializeField] private ValueAdjuster blueAdjuster;

    public event Action DisplayStateChanged;

    public bool HasPendingDisplayChanges =>
        (resolutionAdjuster != null && resolutionAdjuster.HasPendingChange)
        || (screenModeAdjuster != null && screenModeAdjuster.HasPendingChange);

    // 설정 창의 ValueAdjuster는 화면을 처음 열 때 깨어나므로 ValueChanged 구독으로 적용한다
    private void OnEnable()
    {
        Subscribe(bgmAdjuster, HandleBgmChanged);
        Subscribe(sfxAdjuster, HandleSfxChanged);
        Subscribe(redAdjuster, HandleColorChanged);
        Subscribe(greenAdjuster, HandleColorChanged);
        Subscribe(blueAdjuster, HandleColorChanged);

        if (resolutionAdjuster != null)
        {
            resolutionAdjuster.SelectionChanged += HandleDisplaySelectionChanged;
        }

        if (screenModeAdjuster != null)
        {
            screenModeAdjuster.SelectionChanged += HandleDisplaySelectionChanged;
        }
    }

    private void OnDisable()
    {
        Unsubscribe(bgmAdjuster, HandleBgmChanged);
        Unsubscribe(sfxAdjuster, HandleSfxChanged);
        Unsubscribe(redAdjuster, HandleColorChanged);
        Unsubscribe(greenAdjuster, HandleColorChanged);
        Unsubscribe(blueAdjuster, HandleColorChanged);

        if (resolutionAdjuster != null)
        {
            resolutionAdjuster.SelectionChanged -= HandleDisplaySelectionChanged;
        }

        if (screenModeAdjuster != null)
        {
            screenModeAdjuster.SelectionChanged -= HandleDisplaySelectionChanged;
        }
    }

    // Awake에서 로드된 해상도와 화면 모드를 시작 시 한 번에 적용한다. 저장값이 전혀 없으면 프로젝트 기본 창 설정을 유지한다
    private void Start()
    {
        bool hasSavedDisplaySetting =
            (resolutionAdjuster != null && resolutionAdjuster.HasSavedResolution)
            || (screenModeAdjuster != null && screenModeAdjuster.HasSavedMode);

        if (hasSavedDisplaySetting)
        {
            ApplyDisplaySettings(saveToPrefs: false);
        }
    }

    // APPLY 버튼이나 설정 화면 복귀 시 변경된 해상도·화면 모드만 확정한다
    public void ApplySettings()
    {
        ApplyPendingSettings();
    }

    public bool ApplyPendingSettings()
    {
        if (!HasPendingDisplayChanges)
        {
            return false;
        }

        ApplyDisplaySettings(saveToPrefs: true);
        return true;
    }

    // 그래픽·오디오 4개 항목을 기본값으로 되돌리고 즉시 적용·저장한다
    public void ResetGraphicsAndAudioSettings()
    {
        if (resolutionAdjuster != null)
        {
            resolutionAdjuster.ResetToDefault();
        }

        if (screenModeAdjuster != null)
        {
            screenModeAdjuster.ResetToDefault();
        }

        if (bgmAdjuster != null)
        {
            bgmAdjuster.ResetToDefault();
        }

        if (sfxAdjuster != null)
        {
            sfxAdjuster.ResetToDefault();
        }

        ApplyDisplaySettings(saveToPrefs: true);
    }

    private void ApplyDisplaySettings(bool saveToPrefs)
    {
        if (resolutionAdjuster == null)
        {
            Debug.LogWarning("ResolutionAdjuster가 연결되지 않아 해상도를 적용하지 못했습니다.", this);
            return;
        }

        if (screenModeAdjuster == null)
        {
            Debug.LogWarning("ScreenModeAdjuster가 연결되지 않아 현재 화면 모드를 유지합니다.", this);
            resolutionAdjuster.ApplyResolution(Screen.fullScreenMode, saveToPrefs);
            return;
        }

        resolutionAdjuster.ApplyResolution(screenModeAdjuster.SelectedMode, saveToPrefs);

        if (saveToPrefs)
        {
            screenModeAdjuster.SaveScreenMode();
        }
        else
        {
            screenModeAdjuster.MarkApplied();
        }
    }

    private void HandleDisplaySelectionChanged()
    {
        DisplayStateChanged?.Invoke();
    }

    private void HandleBgmChanged(int value)
    {
        ApplyBgmVolume();
    }

    private void HandleSfxChanged(int value)
    {
        ApplySfxVolume();
    }

    private void HandleColorChanged(int value)
    {
        ApplyPlayerColor();
    }

    private void ApplyBgmVolume()
    {
        if (bgmAdjuster == null || SoundManager.Instance == null)
        {
            return;
        }

        SoundManager.Instance.ApplyBGMVolume(bgmAdjuster.NormalizedValue);
    }

    private void ApplySfxVolume()
    {
        if (sfxAdjuster == null || SoundManager.Instance == null)
        {
            return;
        }

        SoundManager.Instance.ApplySFXVolume(sfxAdjuster.NormalizedValue);
    }

    private void ApplyPlayerColor()
    {
        if (playerImage == null || redAdjuster == null || greenAdjuster == null || blueAdjuster == null)
        {
            return;
        }

        playerImage.color = new Color(redAdjuster.NormalizedValue, greenAdjuster.NormalizedValue, blueAdjuster.NormalizedValue);
    }

    private static void Subscribe(ValueAdjuster adjuster, Action<int> handler)
    {
        if (adjuster == null)
        {
            return;
        }

        adjuster.ValueChanged += handler;
    }

    private static void Unsubscribe(ValueAdjuster adjuster, Action<int> handler)
    {
        if (adjuster == null)
        {
            return;
        }

        adjuster.ValueChanged -= handler;
    }
}
