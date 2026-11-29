using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Graphics and Audio Window의 APPLY/RESET 버튼과 적용 상태 문구를 담당한다
[DisallowMultipleComponent]
public class GraphicsAudioActionPanel : MonoBehaviour
{
    [SerializeField] private SettingManager settingManager;
    [SerializeField] private Button applyButton;
    [SerializeField] private Button resetButton;
    [SerializeField] private TMP_Text statusText;

    private const string PendingMessage = "UNSAVED CHANGES";
    private const string AppliedMessage = "APPLIED";
    private const string NoChangesMessage = "NO CHANGES";
    private const string DefaultsRestoredMessage = "DEFAULTS RESTORED";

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
        if (settingManager != null)
        {
            settingManager.DisplayStateChanged += HandleDisplayStateChanged;
        }

        RefreshPendingStatus();
    }

    private void OnDisable()
    {
        if (settingManager != null)
        {
            settingManager.DisplayStateChanged -= HandleDisplayStateChanged;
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
        SetStatusMessage(applied ? AppliedMessage : NoChangesMessage);
    }

    private void HandleResetClicked()
    {
        if (settingManager == null)
        {
            Debug.LogWarning($"'{name}'의 GraphicsAudioActionPanel이 SettingManager를 찾지 못했습니다.", this);
            return;
        }

        settingManager.ResetGraphicsAndAudioSettings();
        SetStatusMessage(DefaultsRestoredMessage);
    }

    private void HandleDisplayStateChanged()
    {
        if (settingManager == null)
        {
            return;
        }

        if (settingManager.HasPendingDisplayChanges)
        {
            SetStatusMessage(PendingMessage);
        }
        else if (statusText != null && statusText.text == PendingMessage)
        {
            SetStatusMessage(string.Empty);
        }
    }

    private void RefreshPendingStatus()
    {
        bool hasPending = settingManager != null && settingManager.HasPendingDisplayChanges;
        SetStatusMessage(hasPending ? PendingMessage : string.Empty);
    }

    private void SetStatusMessage(string message)
    {
        if (statusText == null)
        {
            return;
        }

        statusText.text = message;
    }
}
