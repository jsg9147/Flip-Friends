# UI·패드 검증 방법과 함정 (2026-11-27~28)

- 상태: Reference
- 용도: 에디터를 열어 둔 채 UI 화면 캡처, 패드 전용 조작, 인게임 표시를 검증할 때 참고한다. 현재 동작 설명은 [UI_REBUILD](../UI_REBUILD.md), [UI_STYLE](../UI_STYLE.md)이 기준이다.

## 캡처

- Unity CLI(`unity command capture game_view --save_path`)는 프로젝트 안 경로만 받는다. `Temp/...`로 주면 `Assets/Temp/`에 저장되고 `Assets/Temp.meta` GUID가 바뀐다. 끝나면 `Assets/Temp`를 지우고 `git checkout -- Assets/Temp.meta`로 되돌린다.
- 프리팹 모양만 볼 때는 `EditorSceneManager.NewPreviewScene`에 인스턴스와 카메라를 만들고 RenderTexture로 찍으면 씬이 더러워지지 않는다.
- 마우스(포인터) 모드에서는 포커스 링이 일부러 숨는다. 포커스를 평가하려면 방향 입력으로 탐색 모드를 켠 뒤 찍는다.

## 패드 입력 재현

- 이 PC에는 실물 DualShock4가 연결돼 있고, 정지 상태에서도 스틱 원시값이 약 -0.04~-0.05로 흔들린다. 기본 UI Navigate(PassThrough)가 이 노이즈로 이동값을 0으로 덮어 D-pad·방향키가 먹지 않던 원인이었다. `Assets/UIInputActions`(Navigate=Value)로 고쳤다. `Gamepad.current`도 이 패드로 계속 바뀌므로 UI 단축 버튼은 `AnyGamepad`로 모든 패드를 본다.
- 가상 패드는 `InputSystem.AddDevice<Gamepad>("ClaudeTestPad")`로 이름을 붙여 만들고 `GetDevice("ClaudeTestPad")`로 찾는다. `GetDevice<Gamepad>()`는 실물 패드를 돌려준다. `GamepadButton` 이름은 `South`/`East`/`Start`/`DpadDown`처럼 쓴다(`ButtonSouth` 아님).
- 에디터 창이 포커스가 없으면 입력이 게임으로 가지 않는다. 테스트 동안만 `InputSystem.settings.editorInputBehaviorInPlayMode = AllDeviceInputAlwaysGoesToGameView`로 바꾸고, 끝나면 `PointersAndKeyboardsRespectGameViewFocus` / `ResetAndDisableNonBackgroundDevices`로 되돌린다(`Assets/InputSystem.inputsettings.asset`이 바뀌지 않았는지 `git status`로 확인).
- CLI 호출 하나가 약 0.6초라 누름·뗌 사이에 UI 반복 이동(0.5초)이 끼어 두 칸씩 움직인다. Play 중에만 `InputSystemUIInputModule.moveRepeatDelay`를 크게 잡고 측정한다(씬에 저장하지 않는다).
- `script eval`은 에디터 업데이트에서 실행돼 Input System 상태를 에디터 버퍼로 읽는다. 게임 쪽 값은 `InputSystem.onAfterUpdate`에서 `InputState.currentUpdateType == Dynamic`일 때 기록해 확인한다.
- 화면마다 닿지 않는 버튼은 현재 선택에서 `FindSelectableOnUp/Down/Left/Right`를 따라 BFS하고, 화면(또는 모달) 안 상호작용 가능한 Selectable과 비교해 찾는다.

## 설정값 보존

- 테스트로 바꾼 PlayerPrefs(`BGMVolume`, `SavedResolution`, `bindings` 등)는 끝나기 전에 되돌린다. 키 재지정 테스트는 `KeyRebindingManager.ResetBindings()`로 원복했다(테스트 전 `bindings` 키 없음).

## 미해결

- Edit Mode 테스트는 스크립트 재컴파일 직후 첫 실행에서 102개 중 1개가 실패하고, 재실행에서는 재현되지 않는 일이 두 번 있었다. 실패한 테스트 이름은 기록하지 못했다. 다음에 재현되면 이름·메시지를 남긴다.
