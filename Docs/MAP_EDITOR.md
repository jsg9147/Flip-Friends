# 맵 에디터 현재 상태
- 상태: Active
- 문서 정리: 2026-11-08 (실행 검증 날짜는 검증 절 참조)
- 범위: 맵 데이터, 편집, 저장소, 팔레트, 플레이 가능성 검증

## 현재 상태
- **본편 공식 맵 제작**은 Unity 정지 상태에서 `Tools/Flip Friends/공식 맵 에디터`를 연다. 아래의 게임 내 MapEditor와 저장 경로가 다르다. 본편·시험 프리팹만 다루며 체험판은 분리한다.
- 목록에서 열거나 ‘새 맵 만들기’에서 번호와 표시 이름을 정한다. 기본 맵에는 바닥·시작점 4개·도착점 1개가 있다. 복사 옵션은 선택한 프리팹의 저장본을 새 ID로 복제한다. 원본은 `Assets/03_Prefabs/OfficialStages`에 저장한다.
- Prefab Mode의 2D Scene 뷰에서 드래그로 사각 지형을 채운다. Shift는 해당 지형 지우기, Ctrl+클릭은 격자 제한 없이 장치 배치, Esc는 선택 복귀다. ‘장치 찾기’로 이동한 뒤 W로 위치, Inspector로 크기·속도 등을 조정한다. 왕복 발판은 노란 경로점을 움직이고 스위치는 점선으로 연결된 발판을 따로 옮긴다.
- **기믹 추가**는 Hierarchy에서 장치와 연결 대상을 함께 선택하고 ‘선택한 장치를 기믹으로 저장’에서 영문 파일명과 버튼 이름을 입력한다. 마지막으로 선택한 장치가 기준점이다. `Assets/03_Prefabs/OfficialGimmicks` 아래에 직접 넣은 프리팹도 자동으로 표시한다. 버튼 이름은 Unity 에셋 라벨 `Gimmick-표시명` 또는 파일명이다.
- 배치는 독립 복사본으로 만들어 원본 프리팹 수정이 기존 맵에 전파되지 않는다. 저장 지점 번호와 전환 그룹 충돌은 자동으로 피한다. 새 판정 규칙은 먼저 [게임플레이 규칙](../.claude/rules/gameplay.md)에 따라 Quantum 시뮬레이션·작성기·변환기에 구현한다.
- ‘현재 배치 검사’는 미저장 편집본의 사본을 Quantum으로 변환한다. Ctrl+S로 프리팹 저장 후 최소 인원을 지정하고 ‘변환 및 등록’을 눌러야 판정과 목록이 갱신된다. 기존 번역이 있으면 `stage.<StageId>`가 표시 이름에 우선한다. 등록한 ID는 변경하지 않는다.
- 2026-12-07 지형 확장: Terrain 팔레트에 `TilemapSprite` 시트의 급경사(`terrain.slope.45`, 12번)와 부분 지형(`terrain.piece.*`)을 추가했다. 부분 지형은 세로 반 블록(1·2번), 얇은 판(4·5·6번), 작은 블록 9자리(9~11·14~16·19~21번)이며 위치는 칸 중심, 판정은 팔레트 프리팹의 BoxCollider2D 오프셋·크기다. 팔레트에는 묶음(`PaletteEntry.PlacementGroup`)의 첫 항목만 보이고, 배치할 때 칸을 3등분한 마우스 위치로 항목과 좌우 반전을 고른다. 같은 칸의 다른 자리 부분 지형은 함께 둘 수 있고(겹침 검증 제외), 같은 자리에 다시 놓으면 바꾼다. 묶음 항목은 회전·반전 미리보기를 따르지 않는다.
- 급경사는 칸 중심·회전0·scale.x=±1만 받는다. 플레이어 등반 한계(30도)보다 가팔라 걸어 오를 수 없고 미끄러진다. 경사(완만·급)가 하나라도 있으면 고체 지형을 윤곽으로 합치므로 `QuantumMapTerrain` 상한(64윤곽·512변)과 한 점 접촉 거부가 부분 지형에도 적용된다. 가시는 지형이 아니라 장치 탭에 있다.
- 지형 팔레트의 일방통행 발판은 칸 안 마우스 위치에 따라 위·가운데·아래에 13·18·22번을 놓는다. Quantum은 보이는 발판의 윗변에서 위에서 내려오는 이동만 막는다. 4·5·6번은 고체 발판이다.
- 완만한 경사 하단(7번)·상단(8번)은 각각 한 칸에 놓고 좌우 반전할 수 있다. 오르막은 하단 오른쪽 칸에 상단을 놓으면 1:4 경사로 이어진다. 기존 4칸 경사도 팔레트에서 선택할 수 있다.
- 완만한 경사 `terrain.slope.gentle`은 폭4·높이1·약14도, 중심 x=n+0.5/y=n, scale.x=±1, 회전0만 지원하며 TilemapSprite_7/8과 Gemini 상부 스프라이트를 합성한다. 상부 PNG 왼쪽 테두리 1픽셀은 표시 사본에서 잘라낸다.
- 인게임 표시: 부분 지형은 `QuantumMapConversion.PieceVisuals`의 원본 스프라이트로 그리고, 칸 타일 추정에는 부분 지형을 뺀 상자·`DisplayContours`만 쓴다.
- 팔레트 UI: `PalettePanel/TabRow`의 분류 탭(필수·지형·장치) 아래 `PaletteScroll`에 목록(`ButtonContainer`)과 3열 아이콘 격자(`GridContainer`, `MapEditorPaletteTile.prefab`)를 둔다. 지형 탭만 격자이고 처음 열리는 탭이다. 탭·항목 탐색은 `PaletteUI.LinkNavigation`이 탭을 바꿀 때마다 다시 잇는다.
- 검증(2026-12-07): Unity 컴파일 오류 0, EditMode 216/216, 공식 스테이지 9개·사용자 매니페스트 6개 ValidateAndApply 통과. 플레이 모드에서 새 지형 전 종류를 넣은 맵의 에디터 화면과 Main 경유 테스트 플레이 화면이 같은 모양임을 캡처(`Temp/TerrainPieces/`)로 확인했고, 스냅 판정 9자리·같은 자리 교체·탭 전환을 API 호출로 확인했다. 실제 마우스 드래그 배치, 패드 탐색, 새 지형 위 플레이어 조작, 온라인 전송은 실행하지 않았다.
- MapData 2.2는 최소 인원 1~4명을 보관한다. 로컬 2.0·2.1 맵은 최소 1명으로 변환하며 2.1의 MapId와 읽기 전용 파일을 보존한다. 기존 2.1 Quantum 사용례의 베이크 해시는 유지한다. [최소 인원·완료 기록](MAP_SELECTION_SYSTEM.md).
- 제품15의 Quantum 변환기는 공식 스테이지와 MapData 맵에서 시작점 1~4개를 받는다. 최소 인원은 Quantum 맵 에셋에서 설정하며, 부족한 시작점은 실행 중 기존 시작점 옆에서 해결한다. 공식 시험 맵 8종과 기존 MapData 2.1 데이터는 보존했다. [규칙·검증](Notes/2026-11-09-quantum-multiplayer.md).
- Quantum 공식2 작성은 `QuantumStageSwitch`에 같은 프리팹의 `QuantumStageTerrainToggle` 참조를 연결한다. OnOff는 고체 Box, 문 스위치는 감지용 Box 트리거를 쓴다. 전환 간격0은 수동 전용이며 양수는 자동 위상에 수동 반전을 합산한다. 문 그룹은 처음 활성인 Box 하나와 전용 스위치 하나를 요구한다. 중복 ID·참조 누락·지원하지 않는 조합은 변환을 거부한다. [최신 범위·검증](QUANTUM_MIGRATION.md).
- Quantum 제품11 공식 프리팹은 `QuantumStageMotion`(Box 발판 또는 `QuantumStageTrap`과 함께 이동/회전 트랩), `QuantumStageMotionReset`(감지 발판 연결), `QuantumStageTerrainToggle`(자동 전환 그룹)을 쓴다. 변환기는 지원하지 않는 형상·회전/배율·잘못된 참조·초기 겹침을 거부한다. 경유점과 이동/회전 표시 범위는 추락 경계에 포함한다. 기존 MapData2.1·팔레트·친구 맵 전송은 그대로다. [작성 예](Notes/2026-11-09-quantum-motion.md).
- Quantum 제품10 공식 작성기는 `QuantumStageLauncher`의 스프링/바운스 종류·정적 원/Box/볼록 Polygon 트리거를 변환한다. 공식 `official-launcher-test`를 등록했다. [작성·검증](Notes/2026-11-09-quantum-launchers.md).
- Quantum 공식 스테이지 작성기는 45도 이하 경사를 허용한다(플레이어 등반30도·상자45도). 사용자 맵 에디터 팔레트는 4칸 폭·1칸 상승 완만한 경사와 1칸 45도 급경사를 지원한다. 공식 `official-slope-test`의 원본 Tilemap 표시는 유지한다. [경사 검증](Notes/2026-11-08-quantum-slopes.md).
- 새 Tilemap 사용례는 MapData2.1+별도 윤곽/장치 콘텐츠6:6·제품6이다. 실제 생성 형상을 FP로 변환하고 안정 조각 ID·작성 Transform/마스크/목적지 참조·추락 경계를 해시로 검증한다. 기존2:2~5:5를 보존하며 일반 MapEditor의 Tilemap 작성/테스트/전송은 미연결이다. [지원·거부 범위](Notes/2026-11-08-quantum-tilemap.md).
- **게임 내 MapEditor의 장치**(발판·스위치·문·벨트·대포·가시·체크포인트 등)는 [MAP_EDITOR_DEVICES.md](MAP_EDITOR_DEVICES.md)가 담당한다. 예전 장치 사용례(MapData2.1+별도 QuantumMapDevices, 변환/팔레트5:5)의 해시는 보존한다. [사용례 검증](Notes/2026-11-08-quantum-devices.md).
- 경계는 MapRenderBounds+여백10을 FP로 변환하며 제품 시작 때 초기 위치/경계를 재검증한다. 기존2:2 정적/로프·3:3 상호작용·4:4 복귀와 새5:5 장치의 원본/베이크/해시를 보존한다.
- 팔레트는 `QuantumMapEditorPalette.asset` 하나다(`Assets/03_Prefabs/MapEditor/Quantum/Quantum*.prefab`, Transform·SpriteRenderer·BoxCollider2D만). MapEditor 씬·Quantum 매니페스트6종·저장 맵 검증·Quantum 검사가 모두 쓰며 경로는 `QuantumMapConverter.PaletteAssetPath`다. 기존 Mirror 팔레트(`MapEditorPalette.asset`과 원본 팔레트 프리팹)는 2026-11-15 Mirror와 함께 지웠다. Quantum 콘텐츠 해시는 콜라이더만 쓴다.
- 맵 에디터 UI용 도트 이미지 9종을 `Assets/02_Sprites/Generated/Codex/`에 추가했다. 타이틀 화면의 청록·연두·종이색 팔레트와 4px 픽셀 그리드를 따르며, 패널·도구·동작·입력 프레임은 가장자리 중앙을 단순하게 유지한다. MapEditor 씬의 HUD·팔레트·불러오기 패널과 입력란·버튼, 팔레트 버튼 프리팹에 연결했다. 패널의 Sprite Border는 48px, 나머지 프레임은 16px이며 UI Image는 Sliced를 사용한다.
- 초안 복원 대상이 없을 때만 새 맵에 기본 발판·시작점·도착점·로프·상자 예시를 미저장 상태로 채운다. `새 맵`은 빈 맵을 만들며, 저장된 맵과 복원 초안은 바꾸지 않는다.
- 2026-11-24 MapEditor HUD 슬림화·통일: 상단 `HUDPanel`(76px, `pixelsPerUnitMultiplier=2`, 중복 `ManagementTitle` 숨김)·좌우 `PalettePanel`/`ToolRail`(208px)·하단 `StatusBar`(76px)로 편집 화면을 넓혔다. `ToolRail/Title`의 역전 폰트 범위(36–26→18–26)를 수정하고, `MapEditorHUD` 상태/검증 색을 `UI_STYLE` 기준((7,53,56)/(166,43,51))으로 맞추며 빈 불러오기 목록 문구(`"저장된 맵이 없습니다."`)를 추가했다. `LoadPopup`·`OverwritePopup`에 딤·구분선·취소(좌)↔확인(우) 정렬을 적용했고, `LoadListItem`→`MapEditorLoadRow.prefab`·`PaletteButton`→`MapEditorPaletteButton.prefab`로 GUID를 보존해 개명했다.
- MapEditor HUD 배치는 씬에 있다(1600×900 기준·Expand): 상단 맵 관리 막대(테스트 플레이는 오른쪽 위 앵커), 왼쪽 팔레트, 오른쪽 `ToolRail`, 하단 `StatusBar`, 불러오기 바깥 클릭 판정, `OverwritePopup`. 모두 도트 공통 프리팹 인스턴스이고 `MapEditorHUD`는 `[SerializeField]`로 참조한다. 실행 중 만드는 UI는 불러오기 목록 항목과 삭제 버튼뿐이다. 현재 도구는 `PixelButton.SetHighlighted`, 선택 팔레트는 `PaletteUI` 연두 프레임으로 표시한다. 키보드·패드 탐색은 상단·팔레트·도구 세 구역을 명시적으로 잇고 첫 선택은 배치, Esc·B는 열린 팝업만 닫는다. 하단 문구는 상태 막대의 모서리 장식 안쪽에 두고, 도구 안내는 첫 줄에 선택 상태, 둘째 줄에 오브젝트 이름을 표시한다. 불러오기 목록은 맨 위에서 열리고 마우스 휠과 탐색 포커스를 따라 스크롤된다. 배치·삭제는 마우스 전용이다.
- Quantum 변환기는 Transform·SpriteRenderer·BoxCollider2D 외 컴포넌트를 거부한다. 상자는 Pickable 루트 0.9·배율 1/회전 0만 지원하며 중력 9.8은 Quantum 규칙에 고정한다.
- 로프는 수직 루트 박스 트리거이며 오프셋/스케일/180도 회전을 FP로 변환한다. 가로/경사/다중/합성/동적 판정 등 미지원 구성은 위치·원인과 함께 전체 거부한다. [로프 변환 근거](Notes/2026-11-06-quantum-wall-rope.md).
- `RopeTile.png`의 `RopeTile_2` 피벗을 위쪽에서 중앙으로 옮겨 맵 에디터 배치 원점 기준으로 보이던 반 칸 아래 오프셋을 맞췄다. 스프라이트 원본과 콜라이더는 변경하지 않았다.
- `MapData` 스키마는 2.2이며 정규 GUID `N` 형식의 `mapId`를 사용한다.
- 2.0 로컬 데이터는 최초 로드 시 2.1로 안전하게 마이그레이션한다. 잘못된 2.1 ID는 자동 교체하지 않고 거부한다.
- 저장 API는 생성, 수정, 가져오기를 구분하며 같은 MapId나 파일명의 무단 덮어쓰기를 차단한다.
- 맵 목록은 MapId, 파일명, 표시 이름을 분리하고 중복 ID 항목의 선택을 막는다.
- 팔레트 문자열 ID와 검증 규칙을 사용한다. 플레이어 시작점과 도착점 등 필수 조건을 검사한다.
- 배치, 드래그 연속 배치·삭제, 회전, 반전, 저장·불러오기 UI가 구현되어 있다.
- `Data`·`Validation` 폴더는 `FlipFriends.MapEditorCore` 어셈블리다(`Validation`은 asmref). 네트워크 코드에 의존하지 않으며, 검증기는 `MapEditorPalette` 대신 `IMapPaletteLookup`을 받는다. Quantum 전송 한계(`MapSessionSnapshot.MaximumContentBytes`)를 쓰는 `SavedMapCatalog`는 Assembly-CSharp에 남는다.
- Main에서 MapEditor로 들어가 HUD의 `테스트 플레이`를 누르면 편집본 스냅샷을 검증하고 QuantumPlay에서 오프라인 1인 세션을 실행한다. 지원 팔레트는 기본 지형, 경사, 부분 지형, 일방통행 발판, 시작점, 도착점, 수직 로프, 상자, [장치](MAP_EDITOR_DEVICES.md)다. 변환기가 거부한 항목은 HUD에 위치와 원인을 표시한다.
- 변환된 FP 지형은 세션 전용 동적 맵의 정적 콜라이더와 QuantumPlay 표시에 함께 쓰인다. 도착 또는 메뉴 종료 시 러너를 정리하고 MapEditor로 복귀한다. 테스트 플레이는 저장 파일을 쓰지 않는다.
- 편집 상태(MapData 복사본, 저장 파일명)는 `MapEditorDraftStore`가 씬 전환 동안 맡고, `MapEditorManager.Awake`가 한 번 꺼내 복원한다.
- Quantum 테스트 플레이는 `MapRenderBounds`로 추락 경계를 계산한다. 경계를 벗어난 플레이어는 시작점으로, 상자는 배치 위치로 돌아간다.
- `MapBoundsPreview`(MapEditor 씬)가 배치 가능 범위를 흰 사각형으로, 추락 경계를 위가 열린 빨간 ㄷ자로 그린다. 추락 경계는 런타임과 같은 `MapRenderBounds` 계산이며, 이동·회전·크기 변경도 데이터 서명 비교로 바로 반영한다. 경계는 새 그림이 아니라 팔레트 프리팹의 렌더러 크기로 계산한다.
- Main의 Quantum 준비 화면에서 저장한 맵을 선택할 수 있다. HUD 테스트 플레이에서 사용하는 Quantum 팔레트 지원 범위가 적용된다. 수신한 친구 맵은 세션 동안만 유지된다.
- 로비 선택과 자동 공유는 `Docs/CUSTOM_MAP_NETWORK.md`가 담당한다.
- 새 맵 에디터 레이아웃에 사용할 팔레트 썸네일 5종과 회전·반전·테스트 아이콘 3종을 같은 Codex 폴더에 추가했다. 회전·반전·테스트 아이콘은 기존 HUD 버튼에 연결했다. 썸네일은 아래 공용 그림으로 그릴 수 없는 항목에만 쓴다.
- **맵 그림은 `ForestVisualTheme.asset`(`MapVisualTheme`) 한 곳에서 바꾼다.** 플레이 화면, 게임 내 MapEditor(`MapObjectDisplay`: 배치물·고스트·팔레트 아이콘·배경), 공식 맵 에디터(`OfficialMapPreview`)가 함께 쓴다. 공식 맵 에디터는 저장되지 않는 복제본만 그리므로 프리팹은 바뀌지 않으며, 창의 ‘플레이 화면 그림으로 보기’로 끌 수 있다. 기믹 프리팹과 맵 데이터는 옛 그림을 계속 참조하고, `GimmickSprites`가 테마의 교체표(옛 그림→새 그림)로 표시할 때만 바꾼다. 새 그림은 `Assets/02_Sprites/Generated/Gemini/Gimmicks/`에 있다. 로프 끝 장식도 `MapVisualTheme.AddRopeEnds` 한 규칙을 쓴다. 위가 지형이면 천장 고리, 허공이면 나뭇가지를 달고, 아래가 허공이면 술을 단다. 다른 로프와 이어진 끝은 비운다. 판정과 추락 경계는 바꾸지 않는다(`gemini_rope_*`, `Rope*Anchor.mat`·`RopeEndTassel.mat`).

## 핵심 흐름
```text
MapEditorManager
  → MapData / PlacedObjectData
  → MapDataValidator + MapEditorPalette
  → MapDataRepository
  → Application.persistentDataPath/Maps
```
주요 위치:
- `Assets/01_Scripts/MapEditorScripts/Data`
- `Assets/01_Scripts/MapEditorScripts/Validation`
- `Assets/01_Scripts/MapEditorScripts/UI`
- `Assets/07_ScriptableObject/QuantumMapEditorPalette.asset`

## 검증
- 2026-12-18 Unity 6000.6.8f1 재컴파일 오류 0건. 플레이 화면의 덩굴 전망대에서 나뭇가지 장식과 바닥에 닿은 끝의 술 생략을, 같은 화면의 시험 로프에서 천장 고리·술을, 게임 내 MapEditor 기본 예시에서 나뭇가지·술을 확인했다([캡처](Images/rope-anchors.png)). 공식 맵 에디터 미리보기와 MapEditor에서 배치를 바꿀 때의 갱신은 화면으로 확인하지 않았다.
- 2026-12-16 그림 통일: Unity 재컴파일 오류 0, Edit Mode 236/236, `RunOffline`, `CheckPublished` 통과. 두 에디터와 테스트 플레이를 캡처로 비교했고([예시](Images/map-editor-forest.png)) 공식 맵 에디터의 클릭 선택·배치·실행 취소 반영을 API로 확인했다. 실제 마우스 조작은 미실행이다. Prefab Mode의 Auto Save가 켜져 있으면 시험 배치도 바로 저장된다.
- Unity Edit Mode 236/236 통과. 공식 편집기 검사에서 기믹 9종 배치·저장·재변환, 연결 누락 거부, 새 묶음 등록과 삭제, 내부 참조·상대 위치 보존, 반복 배치 시 그룹과 저장 지점 번호 분리, Prefab Mode 실행 취소·다시 실행을 확인했다.
- 배치 검사에서 Main 씬을 열고 Prefab Mode 타일 편집·실행 취소·다시 실행·저장본 읽기를 확인했다. 제목 없는 미저장 씬이 있으면 Unity가 베이크용 씬 추가를 거부하므로 먼저 저장한다.
- Unity 6000.6.8f1에서 `OfficialMapEditorChecks.CheckPublished`로 본편 21개·시험 8개 해시 일치, 임시 맵 생성·중복 번호 거부·복사·타일 편집·장치 연결·저장 후 재변환·원본 보존을 확인했다. 편집기 검사만 실행하려면 `Tools/Flip Friends/Quantum/공식 맵 편집기 검사`를 쓴다.
- 2026-12-08 Unity에서 일방통행 3종과 완만한 경사 조각 2종의 프리팹 연결 및 저장 맵 스냅샷 왕복을 검증했다. 일방통행은 고체 박스 없이 윗변 3개로 변환됐고, 나란히 놓은 7·8번은 하나의 윤곽으로 합쳐졌다. 새 지형의 정규 콘텐츠 헤더는 8이며 배치 순서를 바꿔도 해시가 일치한다. 기존 4칸 경사는 헤더 7을 유지한다. Edit Mode 216/216과 커스텀 매니페스트 6개·공식 스테이지 9개의 콘텐츠 검증이 통과했다. 수동 플레이는 미실행이다.
- 2026-12-08 Unity에서 중앙으로 옮긴 `RopeTile_2` 피벗을 확인했다. 복귀·장치 시험 맵의 추락 하한이 -12에서 -11로 바뀌어 두 매니페스트의 해시를 다시 계산했다. 커스텀 맵 6개와 공식 스테이지 9개가 `ValidateAndApply`를 통과했다. 맵 에디터 배치 모습은 확인하지 않았다.
- 2026-11-28 HUD·불러오기 배치를 1600×900 포인터·가상 패드로 확인했다. HUD 탐색 요소 16개와 저장 맵 8개의 불러오기·삭제 버튼 16개에 방향 탐색으로 닿았다. 불러오기 목록은 맵이 하나일 때도 맨 위에 붙고, 맵 8개에서 가상 패드로 마지막 행까지 스크롤한 뒤 팝업을 다시 열면 맨 위로 돌아온다. uGUI 휠 이벤트도 확인했다. 캡처는 `Temp/UILayoutFinal/`에 뒀다. 실물 패드는 미실행이다.
- 2026-11-24 HUD 슬림화·팝업 통일·프리팹 개명: 지정 SDK 빌드·Unity 재컴파일 오류 0, 새 Main Play `RunOffline` 통과. 5개 해상도(`1280×720`·`1600×900`·`1920×1080`·`1680×1050`·`2560×1080`) MapEditor HUD와 `LoadPopup`(`MapEditorLoadRow` 생성 확인), `TestPlayButton`→`QuantumPlay`(맵 에디터 테스트 HUD)→`Exit Play Button`→`MapEditor`→`ReturnButton` 왕복을 `Temp/UiPolishCaptures/` 캡처와 TMP overflow 0으로 확인했다.
- 2026-11-15 HUD 씬 이전: 지정 SDK 빌드·Unity 재컴파일 오류 0건, 새 Play 첫 Main `RunOffline` 통과. 실행 중 배치하던 값 그대로 씬에 옮긴 뒤 1920×1080 캡처가 이전과 같고, 1280×720·1680×1050·2560×1080에서 잘림이 없음을 확인했다. `맵 관리`(x 184)·상태 문구(x 470)를 패널 장식에서 띄우고 테스트 안내를 오른쪽 아래 앵커로 바꿨다. 불러오기 팝업·테스트 플레이(QuantumPlay) 진입도 캡처로 확인했다.
- 2026-11-15 HUD 키보드 탐색: 지정 SDK 빌드·Unity 재컴파일·Console 오류 0건, 새 Play 첫 Main `RunOffline` 통과. Main `맵 에디터` 진입 후 Input System 키 이벤트만으로 ↓(배치→지우개)·←(팔레트)·↓·Enter(도착 지점 선택)·↑↑(입력란, 편집 꺼짐)·→→(불러오기)·Enter(목록 첫 항목)·→(삭제)·Enter(확인 팝업, 취소 선택)·Esc(삭제 버튼 복귀)·Esc(팝업 닫힘, 불러오기 복귀)·입력란 Enter(편집 시작)를 확인하고 `Temp/FocusCaptures/M*.png`로 캡처했다. 실제 패드는 미실행이다.
- 2026-11-15 HUD 공통 프리팹: 지정 SDK 빌드·Unity 재컴파일·Console 오류 0건. 새 Play 첫 Main `RunOffline` 통과 뒤 Main `맵 에디터` 버튼 → HUD `테스트 플레이`(QuantumPlay) → `메뉴로 종료` → MapEditor(러너 0) → `나가기` → Main을 버튼 콜백으로 확인했다. HUD·불러오기·삭제 확인 팝업을 1600×900으로 캡처했고 지우개/배치 선택 프레임 전환과 확인 팝업 취소를 확인했다. 직접 마우스 배치·실제 삭제·다른 해상도는 실행하지 않았다.
- 2026-11-15 Mirror 제거 후 Main→MapEditor 진입, 7개 오브젝트 편집본의 HUD 테스트 플레이(QuantumPlay 러너1)→메뉴 종료→MapEditor 복귀(러너0·편집본 7개 복원)→Main 복귀를 Play 모드 API로 확인했다. 수동 조작은 미실행이다. Codex 커밋 `4355286`이 추가한 HUD의 `rotate_icon`·`flip_icon`·`test_icon`에 없는 스크립트 GUID 참조(Missing Script 3개)가 있다.
- 2026-11-14 팔레트 분리: Unity 재컴파일 오류0. Quantum 매니페스트6종이 새 팔레트로 변환·`ValidateAndApply`를 통과하고 저장 해시와 일치했다. 기존 Mirror 팔레트는 변환기가 `NetworkIdentity`로 거부한다. 준비 화면 전환 중 클릭이 버려지므로 `QuantumProductChecks.Click`은 버튼이 실제로 누를 수 있을 때까지 기다린다. 이 수정 뒤 새 Play 첫 Main 검사 `RunOffline`이 전체 통과했다(장치·복귀·상호작용·이동·정적/로프 재생, Main 왕복, 잔존·Unity 오류0). MapEditor HUD 테스트 플레이 수동 확인은 미실행이다.
- Quantum 준비 화면의 저장 맵 선택과 오프라인 시작, 미지원 및 잘못된 버전 거부, 준비 화면에서 2.0 파일 내용 보존, 수신 후 Maps에 파일을 쓰지 않는 동작을 확인했다. [개발 Photon과 미실행 조건](CUSTOM_MAP_NETWORK.md#검증).
- 2026-11-10 Unity 6000.6.8f1 재컴파일 오류 0건. 새 Play 세션의 첫 Main 검사로 `QuantumProductChecks.RunOffline`을 실행해 통과했다.
- 같은 Play 세션에서 Main 버튼과 MapEditor HUD 버튼 이벤트로 진입했다. 격리한 파일을 기준으로 미저장 배치·삭제·회전·이름 변경을 만든 뒤 지형 SpriteRenderer와 Quantum 확정 프레임의 착지를 각각 확인했다. 1인 도착 입력과 플레이 종료 버튼으로 복귀했을 때 편집 JSON과 현재 파일명이 일치했고 저장 파일 바이트가 유지됐다.
- 미지원 항목(당시 대포)의 위치·사유 표시, 입력 장치가 없는 시작 실패와 편집본 보존, 장치 복구 후 중복 클릭과 정상 재시도, 복귀 후 러너·입력 구독·콘텐츠·초안 정리를 확인했다. 맵 배치와 플레이 입력은 자동화했다. 수동 조작, 별도 빌드, 친구 맵 전송 및 Steam은 이번에 실행하지 않았다.
- 완료와 메뉴 종료 뒤 임시 Quantum 맵 객체가 파괴됐고, 공식·샘플 맵의 매니페스트·베이크와 제품 시뮬레이션 설정의 직렬화 값이 세션 전후에 일치했다.
- `official-conveyor-test` 재변환과 공식3 해시가 일치하고 배열 순서와 무관하며 방향 변경은 해시를 바꾼다. 벨트 변환 거부9종·작성기 거부7종을 위치와 원인으로 확인했고 기존 공식1/2 해시6종은 유지된다.
- `official-switch-test` 프리팹 재변환과 저장된 공식2 해시가 일치했다. 배열 재정렬로 해시가 바뀌지 않고 쿨다운 변경은 해시를 바꾼다. 누락·중복 ID, 참조, 판정 크기, 문 그룹, 지원하지 않는 감지 대상 6종을 거부했다.
- Quantum 공식·샘플 맵의 변환/해시/잘못된 참조 거부·Main/재생/Photon 결과는 [공통 검증](QUANTUM_MIGRATION.md#검증)을 따른다.
- Mirror 테스트 플레이 경로(2026-10-26 KCP)는 Mirror와 함께 폐기했다. [기록](Notes/2026-10-26-stage-live-validation.md).
- 2026-10-10 EditMode 전체102개 통과 기록이 있으며 MapEditorCore의 저장/마이그레이션·ID·경로·초안 복원·데이터 검증을 포함한다. 세부 테스트별 범위와 과거 UI 실조작/렌더러 경계 결과는 [과거 상세 검증](Notes/2026-11-08-documentation-reference-history.md)에 보존한다.

## 남은 작업
- Undo/Redo, 복사·붙여넣기, 다중 선택은 후순위

## 다음 작업
- 공식 맵 편집기는 2D Scene 뷰 마우스 조작과 등록 후 Main에서 실제 플레이를 확인한다.
[최신 착수 순서](NEXT_SESSION.md#다음-작업)에 따라 다른 PC의 Steam 실계정에서 저장 맵 선택·친구 전송을 검증한다.
