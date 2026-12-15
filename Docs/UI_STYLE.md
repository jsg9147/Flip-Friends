# UI 스타일 기준

- 상태: Active
- 기준일: 2026-11-29(4개 언어 전 화면 글자 크기·여백 피팅), 그 밖은 2026-11-24~27. 값은 `Assets/03_Prefabs/UI/Common` 프리팹과 화면 코드에서 확인했다. 프리팹·코드가 바뀌면 이 문서를 같은 작업에서 고친다.
- 용도: 새 화면·버튼 배치, 그리고 이미지 생성 지시문의 기준. 진행 상태는 [UI_REBUILD.md](UI_REBUILD.md)에 쓴다.

## 색

| 이름 | RGB | 쓰는 곳 |
|---|---|---|
| 남색 배경 | (5, 38, 52) | Main `Pixel Menu Backdrop`, MapEditor 편집 배경 |
| 어두운 HUD 플레이트 | (5, 38, 52, α224) + 4px 청록 테두리 (24, 196, 180) | `OnlineLobbyScreen` 헤더, `QuantumPlay` `HudStatusPanel` |
| 크림 | (246, 241, 220) | 패널 바탕(`gemini_popup_panel`·`gemini_hud_bar_frame`), 보조 버튼 라벨, 포커스 링·화살표 안쪽 |
| 짙은 청록 글자 | (7, 53, 56) | 패널 제목·본문, 주 버튼 라벨, 입력란 글자, 키 설정 행, 맵 에디터 상태/검증 통과, 포커스 바깥 |
| 보조 잉크 | (44, 89, 93) | 부제, 대기/안내 문구, 모달 설명, 맵 에디터 선택 대상 |
| 청록 보조 프레임 | 스프라이트 `gemini_button_secondary` | 일반 버튼(`PixelButton`) |
| 연두 주 프레임 | 스프라이트 `gemini_button_primary` | 주 동작(`PixelButton Primary`) |
| 선택 프레임 | 스프라이트 `gemini_selected_frame` | 맵 탭·목록 행·맵 에디터 현재 도구(`SetHighlighted`) |
| 연두 강조 | (183, 239, 53) | 배경 발판 윗면, 로고 오른쪽, `QuantumPlay` 맵 제목 |
| 청록 발판 | (8, 85, 101) | 배경 발판 몸통, 헤더/푸터 4px 구분선(α90) |
| 경고 빨강 | (166, 43, 51) | 맵 에디터 검증 실패, 온라인 입장·코드 참가 오류 문구 |

- 게임패드 입력값은 `Generated/Gemini/gemini_gamepad_buttons.png`의 48×48 셀을 TMP 스프라이트로 표시한다. Point 필터와 100 PPU를 사용한다.
- 버튼 색 변화는 `ColorTint`다: 평소 (168, 194, 180), 호버·선택 (255, 255, 255), 누름 (135, 190, 160), 0.1초. `PixelButton Primary` 비활성은 어두운 하단 바 대비 확보를 위해 (163, 173, 161, α235)를 쓴다.
- 입력란 placeholder는 짙은 청록 65% 불투명. 기존 예외(키 설정 행·맵 에디터 상태 문구·QuantumPlay 안내)는 2026-11-24에 위 기준으로 정리했다.

## 글꼴

- 기본: 단조 `Assets/Font/Danjo-bold-Regular SDF`(정적 4096 아틀라스). 단조 원본 OTF의 `·`·`•`는 빈 글리프라 폴백 `LiberationSans SDF`(TMP 기본, Resources)가 채우고, 중국어 간체·일본어 글자는 폴백 `Assets/Font/Noto Sans SC/Noto Sans SC SDF`가 채운다.
- 영어·기호 전용: Kenney Mini `Assets/Font/Kenney Mini UI SDF`. 키 설정 목록의 **입력값**(Space, Left Stick 같은 키 이름)만 쓴다.
- 문구는 `Menu` Localization String Table로 영어(`en`)·한국어(`ko`)·중국어 간체(`zh-Hans`)·일본어(`ja`) 4개 언어를 지원한다. 키보드와 아이콘이 없는 입력의 이름은 Input System 표기(영어)를 그대로 둔다.
- 버튼 라벨의 항목 나열은 `/`(예: `스프링/바운스 시험`), 데이터의 표시 이름은 `·`를 써도 된다.

## 글자 크기 (각 Canvas 기준 단위, 모두 TMP 자동 크기)

| 단계 | 범위 | 예 |
|---|---|---|
| 제목 | 28–52 | 설정 6화면 제목 36–52(전원 52), 오프라인 준비 36–48, 온라인 입장 34–46, 모달 3종·QuantumPlay 완료 배너 32–42, 온라인 대기실 방 제목 28–38 |
| 큰 버튼·설정 값 | 20–38 | Main 메뉴 버튼 24–38(세로 인셋 16), 그래픽/사운드 항목·값 20–36, 키 설정 행 20–28/16–26, 설정·키 설정 탭/푸터·온라인 입장 버튼 20–28, 오프라인 준비·QuantumPlay 완료 버튼 20–26 |
| 일반 버튼·본문 | 13–24 | 모달 하단·온라인 대기실 진행 버튼 18–24, 플레이어 색 스와치·QuantumPlay 종료 버튼 16–22, 온라인 대기실 보조 버튼 16–20, 맵 에디터 상단·도구 버튼 14–19, 오프라인 2줄 안내 14–18, 맵 에디터 하단 상태 바 13–17 |

- `Noto Sans SC` 폴백의 행 높이가 단조보다 약 1.45배 크므로, 제목·하단 상태 바·2줄 안내 문구 박스 높이는 CJK 기준으로 여유를 둔다(제목 64~74px, 상태 바 28~32px, 2줄 안내 52px). 13 미만은 쓰지 않는다.

## 크기와 여백

- 버튼 높이: 64(격자·도구: 준비 맵 버튼 290×64, 맵 에디터 도구 196×64·상단 막대), 72(기본·뒤로: 300×72, 키 설정 닫기 220×72), 96(Main 메뉴 480×96). 설정·키 설정의 네 버튼은 480×64, 오프라인 준비의 장치 변경 버튼은 높이 80을 쓴다.
- 버튼 라벨 안쪽 여백: 가로 20·세로 12(`PixelButton.frameInset`, 4방향 대칭 프레임 기준). 아이콘이 있으면 왼쪽에 아이콘 크기+8을 띄우고(`iconGap`), 버튼 폭이 충분하면 좌우 대칭 인셋으로 텍스트를 버튼 정중앙에 둔다. 버튼 라벨은 다국어 대응을 위해 `AutoSize` + `NoWrap` + `Ellipsis`를 기본으로 한다.
- 격자 간격 12(준비 맵 버튼), 세로 목록 간격 12(맵 에디터 도구 64+12=76).
- 입력란 `PixelCodeField` 590×88, 글자 영역은 가로 28·세로 8 안쪽.
- 패널 기준 크기(Center 고정, 16:10·21:9 왜곡 방지): 설정 `1040×640`, 그래픽/사운드·플레이어 색 `1280×780`, 통합 3탭 키 설정(`KeyBindingScreen`)과 오프라인 준비 `1400×960`, 온라인 입장 기본 `960×476`, 모달(`MapSelectionDialog` `1320×880`, `JoinCodeDialog` `940×520`, `LeaveRoomDialog` `780×396`). 상단 헤더 아래 4px 구분선(`HeaderDivider`)을 둔다. 그래픽/사운드와 플레이어 색은 1120px 너비의 열 배치를 공유한다. 키 설정은 상단 3탭(`390×64` × 3) 아래 `gemini_hud_bar_frame` 스크롤 영역(`1220×526`, 행 높이 `84`, 키 버튼 `360×58`, `gemini_selected_frame` 기본 / 대기 중 `gemini_button_primary`)과 하단 상태 바·`기본값 초기화`(`340×72`)·`뒤로`(`280×72`)를 배치한다. 오프라인 준비의 두 줄 안내와 변경 칩은 18–20pt를 쓴다. 온라인 입장 버튼은 640×76으로 통일하고 16 간격을 둔다. 초대 버튼과 상태 문구는 있을 때만 패널 높이에 반영한다.
- Canvas는 Scale With Screen Size·Expand. 기준 해상도는 Main 1920×1080, QuantumPlay·MapEditor 1600×900이라 같은 숫자라도 Main이 1.2배 작게 보인다. 넓은 화면에서 가장자리 요소는 해당 모서리에 앵커하고, 메인 배경 `gemini_main_menu_background.png`의 좌우 절반은 화면 가장자리에서 하단 84% 높이에 종횡비를 유지한다.
- 프레임 스프라이트는 Sliced. 큰 팝업 패널(`gemini_popup_panel`) Sprite Border 32px, 얇은 HUD 바·사이드 패널·미니 카드(`gemini_hud_bar_frame`) 16px, 버튼 3종(`gemini_button_primary`·`gemini_button_secondary`·`gemini_selected_frame`)·입력 프레임 16px. 바깥 투명 여백은 0px, 도트 단위는 4px.

- 온라인 대기실은 `Assets/02_Sprites/Generated/Gemini/gemini_online_lobby_background.png`의 좌우 절반을 높이에 맞춰 비율대로 스케일링하고 해당 화면 가장자리에 고정한다. 좌상단 방 코드 카드 아래에 `코드 복사`·`친구 초대`(`180×64`)를 두고, 오른쪽 위 지형 카드는 `gemini_hud_bar_frame` 크림색 카드, 하단 바(`128px`)는 짙은 청록색이다. 하단 바 세로 중앙에 좌측 `나가기`(`176×68`, 메뉴 모드 시 `캐릭터 조작` `208×68` 추가), 중앙 상태 안내, 우측 `맵 선택`(`184×72`)→`준비`(`200×72`)→`시작`(`204×72`) 순으로 배치하며 모든 버튼은 4방향 대칭 프레임 기준 정중앙(`20/12`)에 정렬한다.
- QuantumPlay 상단 HUD는 제목만 표시할 때 높이 48이며, 조작 안내는 줄마다 28을 더한다. 폭은 텍스트에 가로 여백 36을 더하고 160~820으로 제한한다. 우측 하단 종료 버튼은 280×64(16–22pt)이며, 완료 배너는 크림 패널 740×288 위에 결과 버튼(248×72, 20–26pt)을 놓는다.

## 선택·포커스 표시

| 상태 | 표시 | 담당 |
|---|---|---|
| 키보드·패드 포커스 | 버튼 바깥 링(버튼에서 2px 띄운 12px, 가운데 6px 띠) + 왼쪽 도트 화살표(30×54, 6px 단위, 끝이 테두리에 6px 걸침). 바탕별 색은 아래 참고 | `SelectionFocusIndicator` + `PixelFocusIndicator` 프리팹(`PixelFocusIndicatorPalette`) |
| 고른 항목(현재 도구·확정 맵) | 버튼 안쪽 프레임을 크림색 중앙 면과 짙은 청록 테두리의 선택 프레임으로 교체, 라벨 짙은 청록 | `PixelButton.SetHighlighted` |
| 마우스 호버 | ColorTint 밝아짐 | `Button` |

- 포커스 링은 탐색 모드에서만 보인다. 포인터 모드는 `UIInputModeController`가 선택을 비워 링이 사라진다.
- 링과 화살표는 두 겹(겉 짙은 청록, 안 크림)이고, 바탕과 같은 색 겹은 묻힌다. 그래서 `SelectionFocusIndicator.isOnDarkSurface`로 바탕을 정한다. 꺼짐(기본, 크림 패널)이면 `PixelFocusIndicatorPalette`가 두 색을 맞바꿔 링 가운데·화살표 면이 짙은 청록이 된다. 켜짐은 남색·어두운 HUD 위 버튼만: Main 메뉴 5개, `OnlineLobbyScreen` 하단 7개, `QuantumPlay` `Exit Play Button`.
- QuantumPlay 완료 배너에서는 크림 패널용 포커스 링을 쓴다. 탐색 모드의 기본 포커스는 `다음 맵`, 다음 맵이 없으면 `다시 하기`이며, 온라인 게스트는 가운데의 `메뉴`가 기본이다.
- 새 Selectable에는 `SelectionFocusIndicator`와 `PixelFocusIndicator` 자식을 붙이고 바탕에 맞게 `isOnDarkSurface`를 정한다. 링을 못 붙이는 Selectable(스크롤바, 스테퍼 ◀▶ 같은 보조 버튼)은 Navigation을 None으로 둔다.
- 값 스테퍼(◀값▶)는 포커스 대상 하나가 화살표까지 감싼다. 화살표 버튼은 그 안쪽 양끝(60×60)에 둔다. 그래픽/사운드에 사용한다. 플레이어 색은 2×5 팔레트에서 고르며, 확정 색은 선택 프레임과 미리보기에 표시한다.
- 화면을 열면 첫 내용 항목이 포커스를 받는다. 키 설정 목록처럼 행을 런타임에 만들 때는 뒤로 버튼 앞에 끼워 넣는다(`ButtonSelectController.InsertSelectable`).

## 이미지 생성 지시문 기준

- 4px 도트 격자, 안티앨리어싱 없음, 투명 배경 PNG.
- 위 색표의 남색·크림·짙은 청록·연두(183, 239, 53)·청록 발판색만 쓴다. 강조는 연두, 외곽선은 짙은 청록.
- 9-slice가 필요한 프레임은 가장자리 중앙을 단순하게 두고 모서리 16px(패널은 48px) 안에 장식을 모은다.
- 이미지는 Gemini에 요청해 만든다. 지시문에 용도, 픽셀 크기(4px 단위), 위 팔레트 RGB, 9-slice 테두리 폭, 투명 배경, 파일명을 적는다. 저장 위치·이름은 `CLAUDE.md` 구조 규칙(`Generated/Gemini/`, `gemini_` 접두사)을 따른다.
