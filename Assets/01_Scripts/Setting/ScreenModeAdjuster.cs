using System;
using FlipFriends.Setting;
using TMPro;
using UnityEngine;
using UnityEngine.Localization;

public class ScreenModeAdjuster : MonoBehaviour
{
    [SerializeField] private TMP_Text screenModeText;
    [SerializeField] private GameObject targetUI; // 이 버튼이 선택돼 있을 때만 좌우 입력을 받는다

    private static readonly FullScreenMode[] SupportedModes =
    {
        FullScreenMode.FullScreenWindow,
        FullScreenMode.Windowed
    };

    private const string ScreenModeKey = "ScreenMode";
    private const FullScreenMode DefaultScreenMode = FullScreenMode.Windowed;

    private int currentIndex;
    private int appliedIndex;
    private bool hasSavedMode;

    // 값이 둘뿐이라 누르고 있는 동안 반복하면 깜빡이다가 임의의 값에서 멈춘다
    private readonly HorizontalStepInput stepInput = HorizontalStepInput.PressOnly();

    public event Action SelectionChanged;

    public FullScreenMode SelectedMode => SupportedModes[currentIndex];
    public bool HasSavedMode => hasSavedMode;
    internal int AppliedIndex => appliedIndex;

    internal void RestoreIndex(int index)
    {
        currentIndex = appliedIndex = index;
        UpdateScreenModeText();
        SelectionChanged?.Invoke();
    }

    public bool HasPendingChange => currentIndex != appliedIndex;

    private void Awake()
    {
        LoadScreenMode();
    }

    private void OnEnable()
    {
        GameLanguage.Changed += OnLanguageChanged;
        UpdateScreenModeText();
    }

    private void OnDisable()
    {
        GameLanguage.Changed -= OnLanguageChanged;
    }

    private void OnLanguageChanged(Locale locale)
    {
        UpdateScreenModeText();
    }

    private void Update()
    {
        int direction = stepInput.Read(targetUI);

        if (direction != 0)
        {
            ChangeScreenMode(direction);
        }
    }

    // 마우스 클릭도 키보드·게임패드 입력과 같은 전환 경로를 쓰도록 공개
    public void NextScreenMode()
    {
        ChangeScreenMode(1);
    }

    public void PreviousScreenMode()
    {
        ChangeScreenMode(-1);
    }

    public void ResetToDefault()
    {
        currentIndex = IndexOf(DefaultScreenMode);
        UpdateScreenModeText();
        SelectionChanged?.Invoke();
    }

    // 표시만 바꾼다. 실제 적용은 해상도와 함께 APPLY 클릭 또는 설정 루트 복귀 시 SettingManager가 맡는다
    private void ChangeScreenMode(int direction)
    {
        currentIndex = (currentIndex + direction + SupportedModes.Length) % SupportedModes.Length;
        UpdateScreenModeText();
        SelectionChanged?.Invoke();
    }

    private void UpdateScreenModeText()
    {
        if (screenModeText == null)
        {
            return;
        }

        screenModeText.text = SelectedMode == FullScreenMode.Windowed
            ? GameLanguage.Lookup("settings.windowed", "창 모드")
            : GameLanguage.Lookup("settings.fullscreen", "전체 화면");
    }

    private void LoadScreenMode()
    {
        // 저장값이 없으면 지금 창의 모드를 따른다. Player Settings 기본값이나 실행 인자로 정해진 모드를 덮어쓰지 않기 위함이다
        currentIndex = IndexOf(Screen.fullScreenMode);
        hasSavedMode = false;

        if (PlayerPrefs.HasKey(ScreenModeKey))
        {
            string savedMode = PlayerPrefs.GetString(ScreenModeKey);

            if (DisplaySettingCore.TryParseSupportedScreenModeIndex(savedMode, out int savedIndex))
            {
                currentIndex = savedIndex;
                hasSavedMode = true;
            }
            else
            {
                Debug.LogWarning($"저장된 화면 모드 '{savedMode}'를 읽을 수 없어 현재 화면 모드를 씁니다.", this);
            }
        }

        appliedIndex = currentIndex;
    }

    // 설정 화면을 드나들 때마다 호출되므로 저장값과 같으면 디스크에 쓰지 않는다
    public void SaveScreenMode()
    {
        appliedIndex = currentIndex;
        hasSavedMode = true;

        string selectedMode = SelectedMode.ToString();

        if (!PlayerPrefs.HasKey(ScreenModeKey) || PlayerPrefs.GetString(ScreenModeKey) != selectedMode)
        {
            PlayerPrefs.SetString(ScreenModeKey, selectedMode);
            PlayerPrefs.Save();
        }

        SelectionChanged?.Invoke();
    }

    public void MarkApplied()
    {
        appliedIndex = currentIndex;
        SelectionChanged?.Invoke();
    }

    // 목록에 없는 모드(ExclusiveFullScreen, MaximizedWindow)는 가장 가까운 쪽으로 묶는다
    private static int IndexOf(FullScreenMode mode)
    {
        if (DisplaySettingCore.TryParseSupportedScreenModeIndex(mode.ToString(), out int index))
        {
            return index;
        }

        return DisplaySettingCore.FullScreenWindowIndex;
    }
}
