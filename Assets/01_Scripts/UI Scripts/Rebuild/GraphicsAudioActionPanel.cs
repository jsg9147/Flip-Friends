using TMPro;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UI;

// GraphicsAndAudioScreen의 적용/기본값 초기화 버튼과 4개 언어 상태 안내를 담당한다
[DisallowMultipleComponent]
public sealed class GraphicsAudioActionPanel : MonoBehaviour
{
    [SerializeField] private SettingManager settingManager;
    [SerializeField] private Button applyButton;
    [SerializeField] private Button resetButton;
    [SerializeField] private TMP_Text statusText;

    private const string PendingKey = "settings.status.pending";
    private const string AppliedKey = "settings.status.applied";
    private const string NoChangesKey = "settings.status.no-changes";
    private const string ResetDoneKey = "settings.status.reset-done";

    private string currentStatusKey = string.Empty;

    private void Awake()
    {
        if (settingManager == null)
        {
            settingManager = FindAnyObjectByType<SettingManager>(FindObjectsInactive.Include);
        }

        if (applyButton != null)
        {
            applyButton.onClick.AddListener(HandleApplyClicked);
        }

        if (resetButton != null)
        {
            resetButton.onClick.AddListener(HandleResetClicked);
        }
    }

    private void OnEnable()
    {
        GameLanguage.Changed += HandleLanguageChanged;

        if (settingManager != null)
        {
            settingManager.DisplayStateChanged += HandleDisplayStateChanged;
            settingManager.DisplayConfirmed += HandleConfirmation;
        }

        RefreshPendingStatus();
    }

    private void OnDisable()
    {
        GameLanguage.Changed -= HandleLanguageChanged;

        if (settingManager != null)
        {
            settingManager.DisplayStateChanged -= HandleDisplayStateChanged;
            settingManager.DisplayConfirmed -= HandleConfirmation;
        }
    }

    private void OnDestroy()
    {
        if (applyButton != null)
        {
            applyButton.onClick.RemoveListener(HandleApplyClicked);
        }

        if (resetButton != null)
        {
            resetButton.onClick.RemoveListener(HandleResetClicked);
        }
    }

    private void HandleApplyClicked()
    {
        if (settingManager == null)
        {
            Debug.LogWarning($"'{name}'의 GraphicsAudioActionPanel이 SettingManager를 찾지 못했습니다.", this);
            return;
        }

        bool applied = settingManager.ApplyPendingSettings();
        SetStatusKey(applied ? string.Empty : NoChangesKey);
    }

    private void HandleResetClicked()
    {
        if (settingManager == null)
        {
            Debug.LogWarning($"'{name}'의 GraphicsAudioActionPanel이 SettingManager를 찾지 못했습니다.", this);
            return;
        }

        settingManager.ResetGraphicsAndAudioSettings();
        SetStatusKey(ResetDoneKey);
    }

    private void HandleConfirmation(bool kept) => SetStatusKey(kept ? AppliedKey : string.Empty);

    private void HandleDisplayStateChanged()
    {
        if (settingManager == null)
        {
            return;
        }

        if (settingManager.HasPendingDisplayChanges)
        {
            SetStatusKey(PendingKey);
        }
        else if (currentStatusKey == PendingKey)
        {
            SetStatusKey(string.Empty);
        }
    }

    private void HandleLanguageChanged(Locale locale)
    {
        ApplyStatusText();
    }

    private void RefreshPendingStatus()
    {
        bool hasPending = settingManager != null && settingManager.HasPendingDisplayChanges;
        SetStatusKey(hasPending ? PendingKey : string.Empty);
    }

    private void SetStatusKey(string key)
    {
        currentStatusKey = key ?? string.Empty;
        ApplyStatusText();
    }

    private void ApplyStatusText()
    {
        if (statusText == null)
        {
            return;
        }

        if (string.IsNullOrEmpty(currentStatusKey))
        {
            statusText.text = string.Empty;
            return;
        }

        string fallback = currentStatusKey switch
        {
            PendingKey => "변경된 표시 설정이 있습니다. 적용 또는 뒤로 이동 시 반영됩니다.",
            AppliedKey => "표시 설정을 적용했습니다.",
            NoChangesKey => "변경된 표시 설정이 없습니다.",
            ResetDoneKey => "그래픽/사운드 설정을 기본값으로 되돌렸습니다.",
            _ => string.Empty
        };

        statusText.text = GameLanguage.Lookup(currentStatusKey, fallback);
    }
}
