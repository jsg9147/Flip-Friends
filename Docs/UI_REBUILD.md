# Main 메뉴 UI 재구축 현재 상태

- 상태: Active
- 문서 정리: 2026-11-08 (실행 검증 날짜는 검증 절 참조)
- 범위: `Main.unity` 화면 전환, 로비 진입 UI, 설정과 키 바인딩

## 현재 상태

- Main 설정의 언어 버튼은 조작 설정과 뒤로 사이에 있다. 클릭 또는 좌우 입력으로 영어·한국어·중국어 간체·일본어를 전환한다. 기본값은 영어이며 마지막 선택을 `PlayerPrefs`에서 복원한다. Main·설정, Quantum 준비·맵 선택·온라인 입장·대기실, 플레이 HUD·장치 안내·결과 화면, 맵 에디터 HUD·팔레트·팝업·검증/오류 메시지에 적용한다. 공식 맵·팔레트 오브젝트는 ID로 번역하고 저장 맵 이름·플레이어 이름·방 코드는 원문을 표시한다. Unity의 `Window > Asset Management > Localization Tables`에서 `Menu` 컬렉션을 열어 언어별 문구를 편집한다.

- QuantumPlay 상단 HUD는 맵 제목과 조작 안내 길이에 맞춰 줄어든다. 전원 도착 뒤에는 조작 입력을 끄고 결과 배너를 유지한다. `다시 하기`는 오프라인에서 같은 맵과 장치 배정으로, 온라인에서는 방장이 기존 참가자와 새 플레이 세션으로 시작한다. `메뉴`는 기존 준비 화면 또는 대기실로 돌아간다.
- 온라인에서 맵을 다시 확정하면 준비 초기화 이유를 방장과 게스트에게 표시한다. 대기실 하단은 현재 조작 모드와 메뉴 키를 안내한다. QuantumPlay HUD는 로컬 참가자에게 운반·탈출·도착 상황에 맞는 조작만 표시하며, 장치별 바인딩과 오프라인 참가 슬롯을 반영한다. 대기실 메뉴 키와 인게임 조작 안내에 키보드 입력은 글자, 게임패드 입력은 같은 TMP 스프라이트를 표시한다.
- 설정의 다섯 버튼은 1040×640 패널에 배치한다. 그래픽/사운드와 플레이어 색은 1280×780 패널에서 같은 열 위치를 쓰며, 키 설정(`KeyBindingScreen`)은 1400×960 단일 통합 화면에서 상단 3탭(`키보드 1P` · `키보드 2P` · `게임패드`)을 전환한다. 오프라인 준비는 장치 배정 안내와 변경 칩의 글자를 키웠으며, 맵 선택 팝업을 닫으면 준비 패널을 다시 표시한다.
- Main의 `오프라인`과 게임 복귀는 전용 `offline-setup`을 연다. Main의 `온라인`은 `online-entry`를 열고, 방 생성·참가 성공이나 Steam 로비 초대 수락 시 `online-lobby`로 이동한다. [이관 기준](UI_PLAY_REDESIGN.md).
- `OnlineLobbyScreen`은 양쪽 가장자리에 Gemini 동굴 배경을 고정하고 오른쪽 위 크림색 카드에 선택한 맵의 지형을 표시한다. 좌상단 방 코드 카드 아래에 `코드 복사`·`친구 초대`(`180×64`)를 묶고, 하단 바(`128px`) 세로 중앙에 좌측 `나가기`(메뉴 모드 시 `캐릭터 조작` 표시)·중앙 상태 안내·우측 `맵 선택`→`준비`→`시작`(높이 72 통일) 순으로 배치한다. 맵 미선택 시 `맵 선택`을 선택 프레임으로 강조하고, 준비 완료는 `준비 완료` 라벨·선택 프레임으로, `시작`은 조건 충족 시에만 연두 활성 톤으로 표시한다. 메뉴 조작 진입 시 이탈 버튼 대신 현재 단계 핵심 진행 버튼에 기본 포커스를 둔다. 평상시 나가기는 확인 창을 열고 시작 중에는 시작 취소를 제공한다.
- 온라인 입장의 `방 코드로 참가`는 붙여넣기·참가·취소를 지원하는 `JoinCodeDialog`를 연다. 연결 중에는 배경과 중복 제출을 막는다. 실패하면 입력한 코드를 보존해 다시 시도할 수 있다. 개발 빌드는 실행 옵션 없이 온라인 화면에 `개발 온라인 플레이`를 표시한다. 방을 만들고 준비 로비의 `코드 복사`로 공유하거나, 친구가 준 `DEV-ASIA-` 코드를 입력해 참가한다.
- 도트 프레임 공통 프리팹은 `Assets/03_Prefabs/UI/Common`에 있다. `PixelButton`(`gemini_button_secondary`, 크림색 라벨)과 그 Variant `PixelButton Primary`(`gemini_button_primary`, 짙은 청록 라벨)·`PixelButton Back`(뒤로 아이콘), `PixelCodeField`(코드 입력란)다. 버튼 3종(`Primary`·`Secondary`·`Selected`)은 모두 4px 격자·바깥 여백 0px·4방향 대칭·16px 9-slice로 통일했고, `PixelButton`은 대칭 인셋(`20, 12`)·아이콘 대칭 정렬·다국어 1줄 자동 축소(`AutoSize`·`NoWrap`·`Ellipsis`)를 기본 적용한다(`ApplyStandardLabelLayout`). `PixelPanel`과 모달·결과 배너는 32px 9-slice `gemini_popup_panel`을, `MapEditor` 상하단·좌우 HUD 바와 `OnlineLobbyScreen` 우상단 미니 지형 카드는 16px 9-slice `gemini_hud_bar_frame`을 쓴다. `SetHighlighted`는 `gemini_selected_frame`으로 열린 맵 탭·후보 맵 목록 행·맵 에디터의 현재 도구를 표시한다.
- 2026-11-24 전체 플레이어 UI 시각 통일·에셋 정리: Main 씬 Hierarchy를 영문 역할명(`Title Logo`, `MainMenuScreen`, `SettingsScreen`, `GraphicsAndAudioScreen`, `PlayerColorScreen`, `KeyBindingScreen`, `KeyboardBindingScreen`, `GamepadBindingScreen`)으로 정리하고, 설정 6개 패널을 Center 고정 `1400×960` + 4px 헤더 구분선으로 통일했다(`GraphicsAndAudioScreen` 행 여백·`Back Button` 중앙 앵커 수정 포함). `MainMenuScreen` 좌우 배경 발판은 비율 앵커로 전환하고 정적 `Offline Button`·`Map Editor Button`을 배치했다.
- `OnlineEntryScreen`(기본 `960×476`), `JoinCodeDialog`(`940×520`), `LeaveRoomDialog`(`780×396`), `OnlineLobbyScreen`(상단 `Room Header Plate`·우상단 4px 청록 테두리·하단 `Lobby Footer Bar`), `QuantumPlay`(`HudStatusPanel`·`HudMapTitle`·`·` 구분자·`Exit Play Button`·`ResultBanner`), `MapEditor`(상단·하단 76px·좌우 208px 슬림화, 팝업 통일)를 일관된 팔레트·여백·오류 색으로 정리했다. `PixelButton Primary` 비활성 색 대비를 보강했고 GUID를 보존해 4개 에셋(`KeyBindingRow.prefab`, `MapEditorLoadRow.prefab`, `MapEditorPaletteButton.prefab`, `ButtonSelectController.cs`)을 이동·개명했다.
- 2026-11-15~11-24 해상도·포커스·입력 공통 기준: 세 씬 CanvasScaler는 Scale With Screen Size·Expand(Main 1920×1080, QuantumPlay·MapEditor 1600×900)다. `SelectionFocusIndicator` + `PixelFocusIndicator`로 탐색 모드 바깥 링·화살표를 표시하고, `InputManager`는 `Cancel`/`Submit` 프레임당 1회 처리와 `UIInputModeController`(포인터/탐색 전환)를 담당한다. 단조 SDF의 `·` 폴백으로 `LiberationSans SDF`를 등록했다. [스타일 기준](UI_STYLE.md).
- 에디터와 개발 빌드의 방 만들기·참가는 개발 Photon 로비와 `DEV-ASIA-` 코드를 사용한다. 일반 빌드는 Steam Quantum 로비와 숫자 8자리 코드·이전 친구 방 코드를 지원한다. 대기실 메뉴에 코드 복사와 Steam 친구 초대가 있다. 시작 조건이 부족하면 하단에 이유를 표시한다. 방이 유지되면 대기실로 복귀하며, 방이 사라지면 온라인 진입 화면에 사유를 표시한다.
- 온라인 입장은 타이틀 로고와 메뉴를 숨기고 도트 패널을 표시한다. 방 만들기·방 코드로 참가·받은 초대로 참가 버튼의 크기와 간격을 맞췄다. 초대와 상태 문구가 있을 때만 패널 높이가 늘어난다. 첫 포커스는 방 만들기다. 코드 창을 열면 입장 패널을 숨기고 입력란에 포커스를 둔다. 취소하면 입장 패널을 복원하고 코드 창을 연 버튼으로 포커스를 돌려준다.
- 오프라인 준비와 온라인 방장은 `맵 선택`에서 공통 모달을 열고 공식·저장 맵을 직접 고른다. 지형 미리보기와 검증 사유를 표시하고, 취소 시 확정 맵·로비 준비를 유지하며 호출 버튼으로 포커스를 복원한다. 사용례 6종과 공식 시험 맵 8종은 에디터 회귀 검사에서 선택한다. [콘텐츠·검증](QUANTUM_MIGRATION.md).
- 오프라인 준비에서 참가 슬롯을 1~4명까지 추가·제거하고, 키보드 최대 두 개 키맵과 게임패드를 슬롯별로 배정한다. 맵이나 인원·장치 조건이 부족하면 시작을 차단하고 이유를 표시한다. 연결 순서가 바뀌어도 배정된 패드는 같은 슬롯을 유지한다.
- `InputManager`가 공통 `UIInputModeController`를 생성한다. 마우스 이동(3px 누적)·클릭·휠은 포인터 모드, 기존 Move/Navigate·Submit·Cancel·Menu 액션은 탐색 모드로 전환한다(방향 입력 임계값 0.5). 포인터 모드는 버튼 포커스를 해제하고 텍스트 입력 포커스는 유지하며, 탐색 모드는 커서와 uGUI 포인터 판정을 쉬고 마지막 유효 선택을 복원한다. 화면 기본 선택과 `ButtonSelectController` 자동 복원도 모드를 따른다. 탐색 모드로 바꾼 첫 입력은 선택만 복원하고 이동하지 않는다(복원을 LateUpdate로 미룸). 뒤로 가면 `ScreenNavigator` 기록에 남긴, 그 화면을 연 버튼이 다시 선택된다. 확정 맵·열린 탭의 표시는 변경하지 않는다.
- 키 설정(`KeyBindingScreen`, 1400×960)은 상단 3탭(`키보드 1P` · `키보드 2P` · `게임패드`, 패드 LB/RB 순환) + 카테고리 섹션(`이동` · `행동` · `카메라 · 시스템`) + 높이 84의 2열 목록 + 하단 상태 바 및 2단계 확인 `기본값 초기화`·`뒤로` 버튼으로 구성한다. 1P 키보드 기본 이동은 `WASD`로 인게임과 일치시켰고, 로컬 2인 공유 키보드(2P) 바인딩은 `Player2KeyboardBindings`(`PlayerPrefs` `"bindings_p2"`)에 저장해 `QuantumPlayerInput`·오프라인 준비 안내에 직접 반영한다. UI 소프트락을 막기 위해 `Submit`/`Cancel`은 목록에서 제외하고 `이전/다음 카메라`는 유지한다. 리바인딩 시 장치 필터링·`Esc`/Start 취소·같은 탭 내 자동 맞바꾸기(Swap)·1P↔2P 교차 충돌 차단을 수행하며, 대기 중에는 `gemini_button_primary`와 단조 폰트로 전환한다. 게임패드 목록은 PlayStation 연결 시 `L1/R1/L2/R2` 텍스트와 아이콘+보조 라벨을 병기한다. `ScrollRect.scrollSensitivity`는 40이다. 제목은 `Menu`의 `settings.controls`로 표시한다.
- 타이틀 메뉴는 온라인 → 오프라인 → 설정 → 맵 에디터 → 종료 순서로 배치와 `ButtonSelectController` 선택 목록을 맞춘다.
- Main의 `오프라인`은 맵 선택 → 최대 4인 → QuantumPlay → 완료/메뉴 종료 → 오프라인 준비로 복귀한다. 맵을 선택하기 전에는 시작 버튼을 비활성화한다. 복귀한 준비 화면 또는 `온라인`으로 열린 입장에서 뒤로 가면 Main 메뉴로 돌아간다. 준비 화면은 기존 취소 입력을 사용하며 미지원 콘텐츠 위치·원인과 출시 설정 실패를 표시한다.
- 2026-11-15 Mirror 제거로 모드 선택·호스트·공개 로비·비공개 참가 화면, Quantum 준비 화면의 `기존 Steam 게임 (Mirror)` 버튼, GameRoom 스테이지 선택 UI(`StageMapTabs`·`MapChoiceFeedback`·`StageCustomMapItem`·`StageLoadFailureNotice`)를 지웠다.
- `Assets/01_Scripts/UI Scripts/Rebuild`에 공통 화면·내비게이션과 Main, Settings, KeyBinding, Quantum 준비 전용 화면이 있다.
- `Main.unity`의 `MainUIManager`에 연결된 `ScreenNavigator`가 `UIScreen` 10개를 전환한다. 온라인 입장·대기실은 화면 프리팹, 코드 참가·대기실 나가기는 모달 프리팹이다. `QuantumWaitingRoomView`는 배경·맵 패널과 Quantum 예측 프레임으로 갱신하는 슬라임 표시를 담당한다.
- 설정 트리의 창 4개(`SettingsScreen`, `GraphicsAndAudioScreen`, `PlayerColorScreen`, `KeyBindingScreen`)는 모두 같은 내비게이터의 화면이다. 구형 하위 창(`KeyboardBindingScreen`, `GamepadBindingScreen`)은 2026-11-29 통합 탭 개편으로 제거했다.
- `NavigableScreen`은 `InputManager.OnCancelEvent`를 받아 보이는 화면에서만 `OnCancel()`을 호출하고, 기본 구현은 `ScreenNavigator.Back()`이다.
- 코드에서 `AddListener`로 연결하는 버튼(Host의 Room Type·Create·Cancel, 공개 로비의 Refresh·Back, 비공개 참가의 Join·Back)은 Inspector `onClick`을 비워 둔다. 둘 다 있으면 한 번 클릭에 두 번 실행된다.
- 설정 값의 ± 버튼은 `ValueAdjuster.Increase`/`Decrease`와 `ResolutionAdjuster.NextResolution`/`PreviousResolution`, `ScreenModeAdjuster.NextScreenMode`/`PreviousScreenMode`에 연결되어, 마우스 클릭과 키보드·게임패드 입력이 같은 증감 경로를 쓴다.
- 설정 값의 저장은 `ValueAdjuster`·`ResolutionAdjuster`·`ScreenModeAdjuster`·`PlayerColorPalette`가 각자 맡고, `SettingManager`는 저장된 값을 게임에 적용하는 책임만 갖는다. 화면 전환용 `GameObject` 필드 6개와 `WindowReset`, `Open*Window` 6개, `SettingActive`, `CancelBtnEvent`는 제거됐다.
- 음량은 ± 조작마다, 색은 10색 팔레트에서 확정할 때 즉시 저장된다. 해상도와 화면 모드는 각 Adjuster(`DisplaySettingCore` 공유)가 로드·저장만 맡고, 시작 시 저장값이 있으면 `SettingManager.Start()`가 `Screen.SetResolution` 한 번으로 동시 적용한다. `1600x900`이 모니터 목록에 없어도 최소 해상도로 떨어지지 않고 현재 창·최근접 해상도를 고르며, `ScreenModeAdjuster`는 4개 언어 키(`settings.fullscreen`/`settings.windowed`)로 표시한다. `GraphicsAndAudioScreen`(1280×780)은 `디스플레이`/`오디오` 섹션 구분, `gemini_selected_frame` 상시 스테퍼(`Left/Right` `42×42` 안쪽 배치로 `Focus Indicator` 화살표 비겹침), `Navigation` 통일, 하단 `Status Text`와 `적용`(`PixelButton Primary`)·`기본값 초기화`·`뒤로` 버튼을 둔다. 변경분은 `적용` 클릭 또는 `SettingsScreen` 복귀 시 `SettingManager.ApplyPendingSettings`로 확정하고, `기본값 초기화`는 그래픽·오디오 4개 항목을 즉시 복원한다.
- 화면 모드는 `FullScreenWindow`(Fullscreen)와 `Windowed` 두 가지다. 삭제된 `SettingsMenu`와 같은 구성이다. 저장값이 없으면 현재 창의 모드를 따르고, `ScreenMode` 키에 enum 이름 문자열로 저장한다.
- Adjuster의 키보드·게임패드 좌우 입력은 `HorizontalStepInput`이 해석한다. 해상도·화면 모드는 누른 순간에만 한 칸 바뀌고(`PressOnly`), 음량은 누른 순간 한 칸, 계속 누르고 있으면 `repeatDelay`(0.4초) 뒤 `repeatInterval`(0.1초)마다 한 칸씩 바뀐다(`Repeating`, `ValueAdjuster` Inspector 필드). 시간은 `Time.unscaledTime` 기준이다. 좌우 값은 게임플레이 `Move`(1P 키 설정을 따르고 방향키 없음)가 아니라 EventSystem UI 모듈의 `Navigate`(WASD·방향키·게임패드)에서 읽어, 키 설정을 바꿔도 메뉴 조작이 바뀌지 않는다.
- 수치 설정의 `PlayerPrefs` 저장 형식은 0~1 float으로 통일했다. 키는 `BGMVolume`, `SFXVolume`, `Red`, `Green`, `Blue`이고(`SavedResolution`·`ScreenMode`는 문자열), 이전 정수 값은 처음 불러올 때 변환한다. 사용자 지정 색은 프리셋을 확정할 때까지 유지되고, 선택한 색은 설정 미리보기와 자신의 화면에 표시되는 첫 로컬 슬라임에 반영된다.
- `SoundManager`는 `ApplyBGMVolume`과 `ApplySFXVolume`로 적용만 하고 저장은 하지 않는다. `ValueAdjuster.ValueChanged`를 `SettingManager`가 받아 호출하며, UI 클릭음도 효과음 설정을 따른다.
- `MainUIManager`는 화면 전환을 하지 않는다. Main 씬 진입 시 BGM 재생, 커서 잠금, 목표 프레임만 적용한다. `instance`, 화면별 `GameObject` 필드, `UIReset`, `*UIOpen`, `GameQuit`은 제거됐다.
- 레거시 `ButtonNavigation`·`ButtonNav`도 씬과 스크립트에서 제거됐고 `UI Scripts/Delete` 폴더는 없다. 방향키·게임패드 이동은 세 씬 EventSystem의 `Assets/UIInputActions`(Unity 기본 UI 맵 복사본, Navigate만 Value 타입)가 맡는다. 기본 PassThrough는 정지한 패드의 스틱 노이즈가 매 프레임 이동값을 0으로 덮어 D-pad·방향키가 먹지 않았다. `ButtonSelectController`는 목록 순서대로 위아래를 순환 Explicit로 잇기만 하고, 패드 단축 버튼(LB/RB 등)은 `Gamepad.current` 대신 `AnyGamepad`로 모든 패드를 본다. 입력란은 `GamepadInputFieldExit`가 패드 방향 입력으로 편집을 끝내고 옆 항목으로 옮긴다. 키 재지정 중에는 `KeyRebindingManager`가 UI 탐색 이벤트를 막는다. Cancel 처리는 `NavigableScreen`만 구독한다.
- `ScrollViewController`는 키 바인딩 창 2개가 쓴다. 선택이 바뀐 순간에만, 선택 항목(Content 바로 아래 자식)이 보이는 영역을 벗어났을 때 필요한 만큼만 스크롤한다. 매 프레임 가운데로 맞추던 이전 방식은 마우스 휠 스크롤을 되돌려서 바꿨다.

## 핵심 흐름

```text
ScreenNavigationButton 또는 NavigableScreen의 Cancel 처리
  → ScreenNavigator
  → UIScreen 파생 화면(MainMenu, Settings, KeyBinding, QuantumPrepare, NavigableScreen)
  → QuantumGameFlow·SteamLobbyService 및 설정 서비스(SettingManager, KeyRebindingManager)
ValueAdjuster, ResolutionAdjuster, ScreenModeAdjuster(값 증감과 저장)
  → ValueAdjuster.ValueChanged
  → SettingManager(적용)
  → SoundManager 음량, PlayerColorPalette의 ColorChanged → 슬라임 색 미리보기
SettingsScreen.OnShow 또는 OnHide
  → SettingManager.ApplySettings
  → ResolutionAdjuster.ApplyResolution(ScreenModeAdjuster.SelectedMode)(해상도·화면 모드를 한 번에 적용)
  → ScreenModeAdjuster.SaveScreenMode
```

## 검증

- 2026-11-29 `GraphicsAndAudioScreen` 디자인·레이아웃·표시 설정 버그 수정(`GraphicsAudioUiUnifier.Run`): Unity 6000.6.8f1 에디터 컴파일 오류·경고 0건(수정 파일 기준), `Main.unity`·`Menu` 4개 언어 테이블(`ko`/`en`/`zh-Hans`/`ja`) 갱신, 1920×1080 `RenderTexture` 캡처 2종(일반 상태·포커스/미적용 안내 상태) 시각 검수 및 `Focus Indicator`↔`Left Button` 비겹침 확인, Edit Mode `DisplaySettingCoreTests` 6/6 통과. Play 모드 4개 언어 런타임 전환·실물 패드 조작은 미실행이다.
- 2026-11-29 키 설정 3탭 통합 UI·2P 공유 키보드 커스터마이징 개편(`KeyBindingUiRebuildBuilder.Run`): Unity 6000.6.8f1 `script_recompile` 컴파일 오류 0건, `Main.unity`·`KeyBindingRow.prefab`·`Menu` 4개 언어 테이블(`ko`/`en`/`zh-Hans`/`ja`) 갱신 완료. 다만 작업 후반 Unity Editor 무응답(MCP 504 / `UnityLockfile` 점유)으로 통합 화면 Play Mode 시각 캡처·Edit Mode 테스트 재실행·`.csproj` 동기화 후 `dotnet build`는 미실행이다. 제목 번역 수정 후 Play Mode의 한국어 제목 `조작 설정`과 같은 키에 연결된 네 언어 번역을 확인했다.
- 2026-11-29 4단계 전 화면 4개 언어(`en`/`ko`/`zh-Hans`/`ja`) 최장 문자열 최종 피팅: `Step4AllScreensFitter.Run`으로 설정창 외 나머지 9개 화면(`MainMenuScreen`, `OfflineSetupScreen`, `OnlineEntryScreen`, `OnlineLobbyScreen`, `MapSelectionDialog`·`JoinCodeDialog`·`LeaveRoomDialog`, `MapEditor.unity`, `QuantumPlay.unity`)의 CJK 행 높이(`Noto Sans SC`) 및 폭·줄바꿈·잘림 문제를 일괄 보정했다. `MapEditor` 하단 상태 바 3종(`28/32px`, `13–17pt`)·상단 `MapNameLabel`/`PaletteTitle` 1줄 깨짐·`OfflineSetup` 2줄 안내문(`52px`, `14–18pt`)·`JoinCodeDialog` 취소 버튼(`260px`)·`QuantumPlay` 종료 버튼(`280×64`, `16–22pt`)을 수정했고, 9개 화면 × 4개 언어 = 36개 조합 정량 계측 이슈 0건, 1600×900 캡처 6종 육안 검수, Unity 6000.6.8f1 Edit Mode 테스트 103/103 통과를 확인했다. Play 모드 4개 언어 전 흐름 회귀·다해상도 캡처·실물 패드·출시 Steam은 미실행이다.
- 2026-11-29 설정창 6개 화면 글자 크기 통일 및 4개 언어(`en`/`ko`/`zh-Hans`/`ja`) 통합: `SettingsTypographyUnifier.Run`으로 설정 6화면 제목(`36–52` → 전원 `52pt`), 메뉴·뒤로 버튼(`20–28`, 세로 인셋 `10px`, `"Language < {0} >"` Title Case 통일 → 전원 `28pt`), 그래픽/사운드 항목명·설정 값(`20–36` → 전원 `36pt`), 플레이어 색 스와치 10종(`16–22`, 라벨 폭 `108px` → 전원 `22pt`), `KeyBindingRow`(`20–32` / `18–30`)를 통일하고 4개 언어 1600×900 캡처 및 정량 계측(비균일 0건)을 확인했다. `MapEditor` 다국어 키 74건을 4개 언어 테이블에 병합했고 Edit Mode 테스트 103/103을 통과했다.
- 중국어 간체·일본어 Play 검증에서 기본값 영어, 언어 순환과 재시작 시 선택 복원, 오프라인 준비·맵 선택·방 코드·모의 대기실, 실제 오프라인 QuantumPlay HUD와 완료 문구를 확인했다. 일본어는 `CSV(Merge)`로 추가했고 `Menu`의 키가 네 언어(`en`/`ko`/`zh-Hans`/`ja`)에 모두 있다.
- 2026-11-29 3단계 QuantumPlay HUD·결과 배너 및 MapEditor 인터페이스 다국어 연결: `Menu` String Table(`ko`/`en`/`zh-Hans`/`ja`)에 맵 에디터 키 추가, `MapEditor.unity` 정적 `LocalizedLabel` 연결, `PaletteUI`·`MapEditorHUD` 런타임 현지화 및 언어 변경 구독, 설정 화면 `LANGUAGE` 버튼 신규 프레임 통일 완료. Unity 6000.6.8f1 배치 모드 컴파일 오류 0, Edit Mode 테스트 103/103 통과.
- 2026-11-29 신규 Gemini 공통 UI 프레임 4종(`gemini_button_primary`·`gemini_button_secondary`·`gemini_popup_panel`·`gemini_hud_bar_frame`) 적용 및 `PixelButton` 정렬·다국어 규칙 단일화: Unity 6000.6.8f1 배치 모드 Sprite 임포트·9-slice 설정(16/16/32/16px) 및 `UiFrameFamilyApplier.Run` 실행(컴파일 오류 0, 구형 `codex_online_panel/primary/secondary` 잔존 참조 0건), 11개 핵심 화면(메인·설정·플레이어 색·오프라인 준비·온라인 입장·온라인 대기실·모달 3종·맵 에디터 HUD·QuantumPlay 완료 배너) 1600×900 캡처 육안 검수 및 버튼 텍스트 정량 감사(오버플로우·잘림 0건, 아이콘 버튼 대칭 중앙 정렬 확인), Edit Mode 테스트 102/102 통과. Play 모드 다국어 최장 문자열 피팅·다해상도 캡처·실물 패드는 다국어(Language) 연동 후 4단계에서 진행 예정이다.
- Unity 6000.6.8f1 Play에서 Language 버튼 표시·클릭·저장, 양쪽 언어의 오프라인 준비·맵 모달, 잘못된 방 코드 안내와 입력 유지, 모의 로비의 공식 맵 이름·준비 상태·복사 코드·미리보기 대기 문구를 확인했다. 설정과 모의 대기실은 1600×900 게임 뷰 캡처로 확인했다. SDK 런타임·에디터 빌드와 Unity 재컴파일 오류 0건, 오프라인 제품 검사와 모의 Steam·실제 개발 Photon 두 연결 회귀 검사를 통과했다. 출시 Steam은 미실행이다.
- 2026-11-29 온라인 대기실 UI 재배치 및 버튼 텍스트 피팅: Unity 6000.6.8f1 배치 모드 컴파일 오류 0, `OnlineAndModalUiUnifier.Run` 프리팹 저장(`OnlineEntryScreen.prefab`·`OnlineLobbyScreen.prefab`), Edit Mode 테스트 102/102 통과, 1600×900 `RenderTexture` 캡처 3종(온라인 입장·대기실 맵 미선택·전원 준비 완료) 시각 검수를 완료했다. Play 모드 `QuantumLobbyChecks` 실행·다해상도 캡처·실물 패드·출시 Steam은 미실행이다.

- 2026-11-28 온라인 입장 배치를 줄인 뒤 지정 SDK 빌드와 Unity 재컴파일의 오류 0개, Edit Mode 102개 통과를 확인했다. 1280×720·1600×900·2560×1080을 캡처했고, 가상 패드로 평상시 3개와 초대 상태 4개의 활성 버튼에 닿았다. 모의 초대 표시, 방 코드 입력란 포커스와 취소 시 복귀, 개발 Photon 방 만들기·나가기, 포인터 클릭 영역을 확인했다. 출시 Steam 초대는 미실행이다. 캡처는 `Temp/OnlineEntryCompact/`에 뒀다.
- 2026-11-28 UI 배치 정리에서 지정 SDK 빌드와 Unity 스크립트 컴파일 상태에 오류 0개, Edit Mode 102개 통과를 확인했다. 1600×900 포인터·가상 패드에서 설정 4개, 키 설정 4개, 그래픽/사운드 5개, 플레이어 색 11개, 맵 선택 전 오프라인 준비 7개, 저장 맵 8개인 맵 선택 모달 12개의 활성 탐색 요소에 닿았다. 팝업을 닫으면 준비 패널이 돌아오고, 1280×720에서도 장치 안내와 변경 칩을 읽을 수 있다. 캡처는 `Temp/UILayoutFinal/`에 뒀다.
- 2026-11-28 온라인 대기실: 지정 SDK 빌드·Unity 재컴파일 오류 0, Edit Mode 102개와 오프라인 제품 검사 통과. 모의 Steam·개발 Photon 검사에서 4인 이름표, 준비 초기화, 공식·저장 맵 플레이와 복귀를 확인했다. 1280×720·1600×900·1920×1080·1680×1050·2560×1080에서 배경 비율, 버튼·라벨 화면 밖 0건, 개발 로비의 활성 버튼 6개 방향 탐색을 확인했다(`Temp/OnlineLobbyUi/`). 메인 메뉴는 Gemini 배경 적용 후 1600×900 포인터·패드와 1680×1050·2560×1080에서 확인했고 메뉴 버튼 5개에 방향 입력으로 닿았다(`Temp/MainMenuBackdropUi/`). 색 팔레트는 1600×900 포인터·패드에서 11개 버튼의 방향 탐색, uGUI 제출, 기존 정수·실수 저장값 유지와 로컬 슬라임 색 적용을 확인했다(`Temp/PlayerColorUi/`). 실물 패드 손 조작·출시 Steam은 미실행이다.
- 2026-11-28 게임패드 아이콘: 지정 SDK 빌드·Unity 재컴파일 오류 0, Edit Mode 102개 통과. 오프라인 제품 검사에서 재지정된 게임패드 점프 아이콘과 키보드 안내를 확인했다. 키 설정·개발 Photon 대기실·QuantumPlay를 포인터/패드 모드 1600×900으로 캡처했다(`Temp/GamepadIconUi/`). 키 설정 12개와 대기실에서 활성화된 4개 버튼에 방향 탐색으로 닿았다. 모의 Steam과 실제 개발 Photon 두 연결의 플레이·복귀 검사도 통과했다. 선택 프레임 적용 후 같은 빌드·Edit Mode 검사를 다시 통과했고, 1600×900 포인터·가상 패드로 맵 선택 6개와 맵 에디터 활성 버튼 15개에 닿았다(`Temp/SelectedFrameUi/`). 실물 패드 손 조작·출시 Steam은 미실행이다.
- 2026-11-28 QuantumPlay HUD·결과 배너: 지정 SDK 런타임·에디터 빌드와 Unity 재컴파일 오류 0, Edit Mode 102개 통과. 새 Main Play의 오프라인 제품 검사에서 완료 버튼·같은 맵 재시작·이전 세션 정리를 확인했다. 1600×900 HUD·결과 배너를 포인터/탐색 모드로 캡처했고, 가상 패드의 D-pad로 결과 버튼 2개를 모두 탐색하고 A로 재시작·메뉴 복귀, 플레이 중 Start로 종료했다. 모의 Steam과 실제 개발 Photon 두 연결에서 게스트 재시작 거부, 방장 재시작과 양쪽 세션 교체, 메뉴 복귀를 확인했다. 실물 패드 손 조작·출시 Steam은 미실행이다.
- 2026-11-26 UX 개선: 지정 SDK 런타임·에디터 빌드 오류 0, Unity Edit Mode 102개 통과. 새 Main Play에서 오프라인 제품 검사와 슬롯별 고정·재설정 키 안내 검사를 통과했다. 개발 Photon 로비에서 메뉴 키로 조작 모드 전환, 준비 초기화 안내의 게스트 전파와 방장 UI 표시, 저장 맵 플레이·복귀를 확인했다. 실제 패드·출시 Steam·해상도별 가독성은 미실행이다.
- 2026-11-27 패드 전용 조작: 지정 SDK 런타임·에디터 빌드 오류 0, Edit Mode 102개 통과(2회). 실물 DualShock4가 연결된 에디터에서 가상 게임패드의 D-pad·A·B·Start·LB/RB 입력만으로 메인(순환)→설정 6창(스테퍼 좌우 값 변경, 뒤로 시 연 버튼 복원, 재지정 중 탐색 차단)→오프라인 준비→맵 선택 모달→오프라인 플레이→Start 복귀, 온라인 입장→코드 창(입력란 탈출·붙여넣기)→개발 Photon 대기실(메뉴 모드·맵 선택·준비·시작·플레이·복귀·나가기 확인)→MapEditor HUD(불러오기·저장 확인·테스트 플레이·나가기)를 돌았다. 화면마다 상호작용 가능한 버튼은 모두 방향 탐색으로 닿았다. 실물 패드 손 조작·맵 편집 영역의 패드 조작은 미실행이다.
- 2026-11-24 전체 플레이어 UI 개선: 지정 SDK(`6000.6.3f1`) `Assembly-CSharp.csproj`·`Assembly-CSharp-Editor.csproj` 빌드 오류 0, Unity 재컴파일 오류 0. 새 Main Play에서 `QuantumProductChecks.RunOffline`(Unity 오류 0), `QuantumLobbyChecks.Run`(10/10 PASS), `QuantumLobbyChecks.RunDevelopment`(PASS)을 모두 통과했다. 5개 해상도(`1280×720`·`1600×900`·`1920×1080`·`1680×1050`·`2560×1080`)에서 실제 버튼 순회·TMP overflow 0·모달 닫힘 후 호출 버튼 포커스 복원을 확인하고 `Temp/UiPolishCaptures/`에 캡처했다. 실계정 Steam·별도 PC·실물 패드·배포 빌드는 미실행이며 S6 통합 검증은 별도 대기다.
- 2026-11-20 에디터에서 개발 Photon 방을 만들고 방장 단독 이동·점프 중 화면 갱신 1,893프레임을 기록했다(중앙값 16.6ms, 최대 49.5ms). CPU에서 26ms 이상 걸린 표본 65개 모두에서 Profiler 창 갱신이 가장 오래 걸린 작업이었다. 측정 중 Profiler를 켰으므로 사용자 최초 증상의 원인은 미확정이다. 새 Main Play 오프라인 제품 검사를 통과했다.
- 2026-11-18 새 Main Play에서 `RunOffline` 통과 후 실제 개발 Photon 4연결로 전체 화면 대기실의 캐릭터·이름·준비 문구와 오른쪽 위 지형 패널을 확인했다. Windows 두 실행 파일의 기본 코드 참가·준비·공식 맵·복귀, 별도 실행의 맵 에디터 진입·Main 복귀를 확인했다. `QuantumLobbyChecks.RunDevelopment`는 실제 Input System Escape 누름/뗌으로 메뉴 진입/복귀와 캐릭터 입력·UI 확인 분리를 검사한다. [온라인 검증](QUANTUM_MIGRATION.md#검증).
- 2026-11-15 해상도 일관성: 지정 SDK 빌드·Unity 재컴파일 오류 0건, 새 Play 첫 Main `RunOffline` 통과(2회). 게임 뷰를 1280×720·1680×1050(16:10)·2560×1080(21:9)·1920×1080으로 바꿔 메인·설정·키 설정(목록)·준비·온라인·MapEditor(불러오기 포함)·QuantumPlay HUD를 `Temp/ResCaptures`에 캡처했다. 잘림은 없었다. MapEditor에서 `맵 관리`·하단 상태 문구가 패널 장식에 닿고 테스트 안내가 21:9에서 가운데로 몰리던 것은 고쳤다. 남은 점: 1280×720에서 MapEditor 17~18 단위 글자가 11~12px로 작다. 준비 화면 4줄 안내의 끝줄이 가운데 버튼 포커스 링에 닿는다. 16:10에서 QuantumPlay 월드 카메라가 맵 오른쪽을 자른다(UI 아님). 실제 창 크기 변경·전체 화면 빌드는 미실행이다.
- 2026-11-15 포커스 표시·키 설정 한국어·`·` 폴백: 지정 SDK 빌드·Unity 재컴파일·Console 오류 0건. 수정마다 새 Play 첫 Main `RunOffline` 통과(Unity 오류 0). Input System 키 이벤트(방향키·Enter·Esc)만으로 메인→설정→그래픽/사운드·플레이어 색·키 설정(키보드·게임패드 목록)→뒤로→메인, 준비(격자·공식 스테이지)→온라인 진입(방 만들기·코드 입력란)→뒤로→Main `맵 에디터`를 돌며 1920×1080을 `Temp/FocusCaptures`에 캡처했다. 모든 선택 항목에서 링이 켜지고 포인터 모드 0, Esc 한 번에 한 단계 복귀, `이동 발판·트랩 시험`의 `·`가 LiberationSans 글리프로 보임을 확인했다. MapEditor HUD 탐색은 같은 날 추가했다([MAP_EDITOR.md](MAP_EDITOR.md) 검증). 실제 패드·다른 해상도는 미실행이다.
- 2026-11-15 준비 화면 가독성: 지정 SDK 빌드와 Unity 재컴파일 오류 0건. 1600×900 게임 뷰에서 오프라인 준비·온라인 진입을 캡처했고, 온라인→오프라인 왕복 후 TMP overflow 0건, 공식 스테이지 8종 라벨 모두 overflow 없음(자동 크기 21~28)을 확인했다. 포커스 상태 표시, 로비 화면, 다른 해상도는 확인하지 않았다.
- 2026-11-14 지정 SDK 빌드와 Unity 재컴파일 오류 0건. Main 제품 검사에서 잘못된 코드 안내·입력 유지·오프라인 복귀를 확인했다. 모의 Steam 로비와 개발 Photon 두 연결에서 시작 차단·공식 맵·커스텀 맵 공유·로비 복귀를 통과했다. 출시 Steam 앱의 코드 검색·초대, 실제 패드 조작과 해상도별 시각 검증은 미실행이다.
- 2026-11-14 Main 온라인 UI 빌드 오류 0건, Unity Console 오류 0건. 온라인 진입의 1920×1080 게임 뷰와 로비 레이아웃 미리보기를 캡처했다. 잘못된 코드 `1234` 제출 시 입력값 유지와 8자리 안내를 확인했다. 탐색 모드에서 온라인 첫 포커스가 방 만들기, 뒤로 후 오프라인 포커스가 온라인 시작으로 복귀하는 것을 EventSystem에서 확인했다. 로비 캡처는 Steam 세션 없이 예시 방 코드·참가자 문구를 적용한 UI 미리보기이며, 실제 방 생성·Steam 초대·코드 참가·시작 및 실제 패드 입력은 실행하지 않았다.
- 새 Play에서 `RunOffline`을 먼저 통과했다. 모의 Steam 로비와 실제 개발 Photon 두 연결에서 QuantumPlay 메뉴 복귀, 같은 로비 준비 초기화, 로비 소멸 시 Main 안내를 확인했다. Steam 오버레이 초대와 실제 마우스·패드 조작은 미실행이다.
- `RunOffline`의 Main 왕복과 저장 맵 선택·실패·재선택을 확인했다. Steam 오버레이에서의 초대 조작은 미실행이다. [저장 맵 검증](CUSTOM_MAP_NETWORK.md#검증).
- 제품15에서 가상 입력 장치로 키 설정 호환·패드 재배정을 확인하고, 실제 버튼 콜백으로 4인 참가·최소 인원 차단·완료·복귀·재진입·종료와 구독 정리를 확인했다. [실행 범위](Notes/2026-11-09-quantum-multiplayer.md).

## 남은 작업

- 플레이어 색 화면의 기본값 복귀 수단이 없다. 그래픽/사운드(`기본값 초기화`)와 키 설정(`기본값 초기화`)은 구현됐다.
- 공개 로비 목록에는 스크롤바가 없다. 마우스 휠과 방향키·게임패드로만 스크롤된다.

## 다음 작업

- [S6 통합·정리](UI_PLAY_REDESIGN.md#세션별-구현-순서)(대기)에서 이번 전체 UI·4개 언어 변경분의 Play 모드 진입·복귀, Inspector 참조, 단일 클릭 콜백, 입력과 다해상도 가독성을 최종 점검한다.
- 맵 에디터 편집 영역(오브젝트 배치·삭제·카메라 이동)은 `ObjectTransformEditor`·`MapEditorCamera`가 `Mouse.current`만 읽어 패드로 할 수 없다. 패드 커서와 버튼 배치를 정해 추가한다. 실물 패드 손 조작으로 전체 흐름을 한 번 더 확인한다.
- 별도 PC와 출시 Steam 앱에서 Steam 초대·코드 참가, 커스텀 맵 수신·실패 뒤 복귀와 창 크기 변경 가독성을 검증한다.
