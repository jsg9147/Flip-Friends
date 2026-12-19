using System;
using System.Collections.Generic;
using FlipFriends.Setting;
using TMPro;
using UnityEngine;

public class ResolutionAdjuster : MonoBehaviour
{
    [SerializeField] private TMP_Text resolutionText; // 해상도를 표시할 Text
    [SerializeField] private GameObject targetUI; // 조정 후 돌아갈 첫 버튼

    private int currentIndex = 0; // 현재 선택된 해상도 인덱스
    private int appliedIndex = 0; // 마지막으로 적용·로드된 해상도 인덱스
    private bool hasSavedResolution;
    private ResolutionOption[] filteredResolutions; // 중복 제거된 해상도 목록

    // 목록이 짧고 순환해서, 누르고 있는 동안 반복하면 원하는 해상도를 지나치기 쉽다
    private readonly HorizontalStepInput stepInput = HorizontalStepInput.PressOnly();

    private const string ResolutionKey = "SavedResolution"; // PlayerPrefs 키
    private const int DefaultWidth = 1600; // 기본 해상도 너비
    private const int DefaultHeight = 900; // 기본 해상도 높이

    public event Action SelectionChanged;

    public bool HasSavedResolution => hasSavedResolution;
    internal int AppliedIndex => appliedIndex;

    internal void RestoreIndex(int index)
    {
        currentIndex = appliedIndex = index;
        UpdateResolutionText();
        SelectionChanged?.Invoke();
    }

    public bool HasPendingChange => HasResolutions() && currentIndex != appliedIndex;

    // Start가 아니라 Awake에서 목록을 만든다. SettingManager.Start가 시작 적용을 부를 때 이미 로드돼 있어야 한다
    private void Awake()
    {
        filteredResolutions = GetFilteredResolutions();

        LoadResolution();
        UpdateResolutionText();
    }

    private void Update()
    {
        int direction = stepInput.Read(targetUI);

        if (direction != 0)
        {
            ChangeResolution(direction);
        }
    }

    private void ChangeResolution(int direction)
    {
        if (!HasResolutions())
        {
            return;
        }

        currentIndex += direction;

        // 인덱스 범위를 초과하지 않도록 순환
        if (currentIndex < 0)
            currentIndex = filteredResolutions.Length - 1;
        else if (currentIndex >= filteredResolutions.Length)
            currentIndex = 0;

        // 화면 텍스트만 갱신한다. 실제 적용은 APPLY 클릭 또는 설정 루트 복귀 시 SettingManager가 맡는다
        UpdateResolutionText();
        SelectionChanged?.Invoke();
    }

    // 마우스 클릭도 키보드·게임패드 입력과 같은 해상도 전환 경로를 쓰도록 공개
    public void NextResolution()
    {
        ChangeResolution(1);
    }

    public void PreviousResolution()
    {
        ChangeResolution(-1);
    }

    public void ResetToDefault()
    {
        if (filteredResolutions == null || filteredResolutions.Length == 0)
        {
            return;
        }

        int defaultIndex = DisplaySettingCore.FindFallbackResolutionIndex(
            filteredResolutions,
            DefaultWidth,
            DefaultHeight,
            Screen.width,
            Screen.height);

        if (defaultIndex < 0)
        {
            return;
        }

        currentIndex = defaultIndex;
        UpdateResolutionText();
        SelectionChanged?.Invoke();
    }

    private void UpdateResolutionText()
    {
        if (resolutionText == null || !HasResolutions())
        {
            return;
        }

        ResolutionOption res = filteredResolutions[currentIndex];
        resolutionText.text = $"{res.Width} x {res.Height}";
    }

    private ResolutionOption[] GetFilteredResolutions()
    {
        Resolution[] screenResolutions = Screen.resolutions;
        List<ResolutionOption> rawList = new List<ResolutionOption>(screenResolutions.Length);

        for (int i = 0; i < screenResolutions.Length; i++)
        {
            rawList.Add(new ResolutionOption(screenResolutions[i].width, screenResolutions[i].height));
        }

        return DisplaySettingCore.DeduplicateResolutions(rawList).ToArray();
    }

    // 저장값을 읽어 선택 상태만 초기화한다. 화면 모드와 함께 적용하는 책임은 SettingManager에 둔다
    public void LoadResolution()
    {
        if (filteredResolutions == null)
        {
            filteredResolutions = GetFilteredResolutions();
        }

        hasSavedResolution = false;

        if (TryGetSavedResolution(out int savedWidth, out int savedHeight))
        {
            int savedIndex = DisplaySettingCore.FindResolutionIndex(filteredResolutions, savedWidth, savedHeight);

            // 저장된 해상도가 현재 모니터 목록에 남아 있을 때만 그대로 쓴다
            if (savedIndex >= 0)
            {
                currentIndex = savedIndex;
                appliedIndex = savedIndex;
                hasSavedResolution = true;
                return;
            }
        }

        // 저장값이 없거나 지원 목록에서 사라진 경우 기본값 -> 현재 창 -> 가장 가까운 해상도 순으로 고른다
        int fallbackIndex = DisplaySettingCore.FindFallbackResolutionIndex(
            filteredResolutions,
            DefaultWidth,
            DefaultHeight,
            Screen.width,
            Screen.height);

        currentIndex = fallbackIndex >= 0 ? fallbackIndex : 0;
        appliedIndex = currentIndex;
    }

    // 화면 모드도 여기서 같이 적용한다. 같은 프레임에 Screen.fullScreenMode를 따로 바꾸면 이전 해상도로 다시 요청되어 한쪽이 덮이기 때문이다
    public void ApplyResolution(FullScreenMode screenMode, bool saveToPrefs = true)
    {
        if (!HasResolutions())
        {
            Debug.LogWarning("사용할 수 있는 해상도 목록이 비어 있어 해상도를 적용하지 못했습니다.", this);
            return;
        }

        ResolutionOption selectedResolution = filteredResolutions[currentIndex];
        appliedIndex = currentIndex;

        if (selectedResolution.Width != Screen.width
            || selectedResolution.Height != Screen.height
            || screenMode != Screen.fullScreenMode)
        {
            Screen.SetResolution(selectedResolution.Width, selectedResolution.Height, screenMode);
        }

        if (saveToPrefs)
        {
            SaveResolution(selectedResolution);
        }

        SelectionChanged?.Invoke();
    }

    private void SaveResolution(ResolutionOption resolution)
    {
        string formatted = $"{resolution.Width}x{resolution.Height}";
        hasSavedResolution = true;

        if (PlayerPrefs.HasKey(ResolutionKey) && PlayerPrefs.GetString(ResolutionKey) == formatted)
        {
            return;
        }

        PlayerPrefs.SetString(ResolutionKey, formatted);
        PlayerPrefs.Save();
    }

    private bool HasResolutions()
    {
        return filteredResolutions != null && filteredResolutions.Length > 0
            && currentIndex >= 0 && currentIndex < filteredResolutions.Length;
    }

    private bool TryGetSavedResolution(out int width, out int height)
    {
        width = 0;
        height = 0;

        if (!PlayerPrefs.HasKey(ResolutionKey))
        {
            return false;
        }

        string savedValue = PlayerPrefs.GetString(ResolutionKey);

        if (!DisplaySettingCore.TryParseResolution(savedValue, out width, out height))
        {
            Debug.LogWarning($"저장된 해상도 '{savedValue}'를 읽을 수 없어 기본 해상도를 씁니다.", this);
            return false;
        }

        return true;
    }
}
