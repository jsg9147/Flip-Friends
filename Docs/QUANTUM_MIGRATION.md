# Quantum 전환 실행 기반

- 상태: Active (첫 제품 통합 경로 완료, 전체 게임 전환·출시 인증 미완료)

## 현재 상태

- 공식 스테이지의 정적 지형은 `QuantumOfficialStageAsset`의 에디터 전용 원본 프리팹 참조에서 Ground/Through Tilemap을 렌더 전용으로 복제한다. 이 참조는 Quantum 시뮬레이션 데이터와 콘텐츠 체크섬에 포함하지 않는다. 원본 Tilemap이 없는 맵은 윤곽의 셀 내 점유 모양으로 설정된 타일 번호(완전 셀 0, 얇은 판 13/18/22, 반쪽 1/3)를 선택하며 이웃 기반 오토타일은 사용하지 않는다. 타일 지형이 표시되면 흰 TerrainContours 선을 숨기고, 아트 참조가 없으면 기존 색 사각형과 윤곽 폴백을 유지한다.

- 2026-12-03 지형 복원 검증: Stage 1 원본 프리팹 Ground의 타일 0 236칸, Through의 타일 13 46칸, Grid 셀 1×1·원점 (0,0)을 확인했다. UI와 플레이어를 제외한 같은 orthographic 카메라 렌더 비교에서 Stage 1 및 Official Slope Test 모두 다른 픽셀 0개였고, 이미지 쌍은 `Temp/terrain-compare/QuantumPlay-Stage1.png`, `Temp/terrain-compare/OriginalStagePrefab-Stage1.png`, `Temp/terrain-compare/QuantumPlay-OfficialSlopeTest.png`, `Temp/terrain-compare/OriginalStagePrefab-OfficialSlopeTest.png`에 저장했다. Unity Console 컴파일 오류 0건; 프로젝트 파일 재생성 후에도 `dotnet build Assembly-CSharp.csproj -m:1`은 오래된 `FlipFriends.MapEditorCore.csproj`의 `MapPlayRequirements` 미정의 4건으로 실패했다.

- Official Slope Test의 원본/런타임 Tilemap은 총 156셀, SlopeUp 4셀, SlopeDown 4셀로 타일 참조·변환 행렬이 모두 일치했다. 경사 타일은 `SlopeUp.asset`과 `SlopeDown.asset`이 각자 방향이 다른 스프라이트를 사용하며 행렬은 두 방향 모두 X scale 2, X translation 0.5, Y scale 1로 원본에 명시돼 있다.

- 사용자 맵 데이터 조사: `MapSessionSnapshot`은 UTF-8 JSON 바이트를 유지하고 JSON의 `PlacedObjectData.prefabID`를 포함한다. 클라이언트는 이 바이트를 검증·파싱해 Quantum 변환을 수행하지만, `QuantumGameView`에는 변환된 `Boxes`/`TerrainContours`만 전달된다. 원래 블록 복원에는 snapshot/MapData를 뷰까지 전달하는 추가 연결이 필요하므로 이번 범위에서 구현하지 않았다.

- 온라인 대기실은 최대 4명용 Quantum 세션에서 기존 이동·점프·운반·던지기 규칙을 실행한다. 준비용 Photon/Steam 로비가 다른 참가자에게 대기 세션 주소를 알린다. 시뮬레이션에서 연결 해제된 캐릭터를 제거할 때 양쪽 운반 관계를 정리한다. 본 게임 시작 전에 대기 세션을 종료하고, 준비 로비가 유지되면 복귀 시 새 대기 세션을 연다. 현재 온라인 버전은 저장 맵 2.2·최소 인원 합의를 포함한 `ff-product-18`이다.

- 에디터와 Windows Development Build의 Main `시작`에서 개발 Photon 방을 만들거나 `DEV-ASIA-` 코드를 붙여넣어 참가한다. 숨김 준비 방과 Quantum 플레이 방은 개발 앱을 사용한다. 공식·저장 맵 선택, 전원 준비, 맵 합의·전송 및 복귀는 기존 로비 흐름을 공유한다.

- 본 게임은 맵별 최소 인원(기본 2명)부터 공통 최대 4명까지 지원한다. 시작점이 부족한 슬롯은 기존 시작점의 빈 옆 칸을 결정론적으로 고른다. 오프라인 준비 화면에서 참가 인원과 키보드 최대 두 슬롯·게임패드 배정을 확인한다. [규칙·기준 해시](Notes/2026-11-09-quantum-multiplayer.md).

- 제품16/ff-product-17은 **일방통행 발판**(원본 Through)을 지원한다. `QuantumStageOneWay`를 붙인 Tilemap의 칸을 행마다 같은 스프라이트끼리 묶어 윗변 선분으로 변환하고, 이동 전 발이 윗변 이상인 플레이어·상자·운반물의 아래 방향 이동만 막는다. 위·옆은 통과하며 아래로 내려가기 입력은 없다. 원본은 겹친 채 떨어지면 그 자리에 섰지만 Quantum은 그대로 통과시킨다(의도적 차이). 이동 발판 자신의 경로는 막지 않는다. 일방통행이 있는 공식 맵은 `공식5:<해시>`이고 기존 공식1~4 해시 8종은 유지한다. 첫 출시용 공식 맵 `official-stage-1`(원본 Stage 1 재구성, 최소 1인)을 등록했다.
- 제품14/ff-product-14는 **대포/투사체**를 지원한다. `QuantumStageCannon`(+몸체 `QuantumStageTrap`)의 지연·간격을 초×60 FP 틱으로 두고 k번째 발사를 `지연+k×간격` 이상인 첫 틱에 해 누적 오차가 없다. 탄은 원본처럼 지형·플레이어·상자를 통과하고 발사점 거리 초과를 6틱(0.1초) 간격으로 검사해 사라지며, 맞혀도 남는다. 피격은 제품9 경로(정적 트랩 뒤 (발사 틱, 대포 ID) 첫 탄, 탄→플레이어 단위 벡터)다. 생성 틱은 판정하지 않고, 동시 탄 상한128·틱당 변위≤지름(터널링 방지)을 변환기가 검사한다. 상자는 대포·탄 비대상(사용자 결정). `official-cannon-test`는 `공식4:<해시>`이며 기존 공식1~3 해시7종은 유지한다. [원본 근거·검증](Notes/2026-11-09-quantum-cannon.md).
- 제품13은 **컨베이어 벨트**(고정·이동, OnOff 그룹 연결)를 지원한다. `QuantumStageConveyor`는 같은 ID의 고체 Platform 발판(고정 벨트는 속도0 발판)을 판정으로 쓰고, 이동 뒤 위·아래 접촉한 플레이어의 외부 속도를 초당1 가속·±1 상한·지면/공중 감쇠5/1로 갱신해 원본 50Hz 틱 가산을 `×50×DeltaTime`으로 더한다. 발판 변위가 먼저, 외부 속도는 이동 시스템 속도로 한 번만 적용된다. 상자는 고체로 서되 외부 속도가 없다(원본 통과와 의도적 차이). 지형 그룹 벨트는 지형의 적용 상태를, 벨트 전용 그룹은 첫 벨트의 홀짝+자동 위상을 따른다. `official-conveyor-test`는 `공식3:<해시>`이며 기존 공식1/2 해시는 유지한다. [원본 근거·검증](Notes/2026-11-09-quantum-conveyor.md).
- 제품12는 **OnOff 버튼, 수동·자동 혼합 전환 지형, 문**을 지원한다. `official-switch-test`는 새 `공식2:<해시>`를 쓰고 기존 공식1 해시는 유지한다. OnOff 버튼은 아래에서 머리가 닿은 동안 쿨다운(기본30틱)마다 그룹을 반전한다. 한 버튼의 동시 접촉은 한 요청이며, 다른 버튼과 자동 위상의 반전을 합산한 뒤 그룹을 한 번 적용한다. 문은 작성한 플레이어/상자 감지 조건의 마지막 접촉이 끝나면 닫힌다. 새로 활성화되는 부품에 플레이어·상자(운반 포함)·발판이 겹치면 그룹을 보류하고 최신 목표 상태를 다시 계산한다. 리셋 틱의 이전 접촉을 소비하거나 요청을 큐에 쌓지 않는다.
- 제품11/ff-product-11은 **이동·감지 발판, 자동 전환 지형, 이동·회전·경로 트랩**을 지원한다. 두 플레이어 등록 뒤 시작하고 FP·60Hz 프레임에 위치·위상·회전속도·리셋 세대를 저장한다. 다중 승객과 운반물을 함께 이동시키며 벽·천장·상자에 막히면 이동을 보류한다. 점프·순간 복귀에는 이전 승객 이동을 적용하지 않는다. 느슨한 상자는 별도 탑승 운반하지 않는다. `official-motion-test`에서 사용한다. [원본 동작과 검증](Notes/2026-11-09-quantum-motion.md).

- 제품10/ff-product-10에 **스프링/바운스**를 추가했다. 원본 Player.prefab의 바운스20·스프링50과 위치 기반 방향 속도 덮어쓰기를 이동 뒤 진입에서 적용한다. 접촉 이력은 프레임에 저장하며 로프·운반 관계·스무딩·타이머를 유지한다. 공식 작성 컴포넌트 `QuantumStageLauncher`는 정적 원형·Box·볼록 Polygon 트리거를 지원하고 별도 `official-launcher-test`를 등록했다. [구현·검증](Notes/2026-11-09-quantum-launchers.md).

- **피격·넉백**은 이동 뒤 접촉으로 판정하고 방향×(20,20)·무적60·조작 제한60·로프 차단60틱·운반자 넉백 쪽 내려놓기를 적용한다. 지정 방향(정규화 없음) 또는 트랩→플레이어 단위 벡터, 동일 틱 ID 순 첫 접촉, 들린 플레이어·상자 제외를 유지한다. `QuantumStageTrap`의 트리거 Box·볼록 Polygon과 이동 장치의 원형을 지원한다. 정적 트랩은 `official-hazard-test`에서 검증한다. [피격 기준](Notes/2026-11-08-quantum-hazards.md).
- 이전 묶음: 제품8 경사(실제 Player.prefab30도·Box.prefab45도, 작성기45도 이하 허용, `official-slope-test`)([기록](Notes/2026-11-08-quantum-slopes.md)), 제품7 공식 스테이지 변환·목록·Main 선택과 Composite 8raw 미세 단차 수정([기록](Notes/2026-11-08-quantum-official-stage.md)), 제품6 Tilemap 윤곽 지형·사각 조각 Reset([기록](Notes/2026-11-08-quantum-tilemap.md)), 제품5 복귀·체크포인트·구간 Reset·상자 소환([복귀](Notes/2026-11-08-quantum-respawn.md)·[장치](Notes/2026-11-08-quantum-devices.md)).
- Stage7 Ground/ResetTile은 작성기를 통과하지만 MapData 배치 범위(x−50~50) 밖이라 사용례를 만들지 않았고 규칙도 완화하지 않았다([Stage7 검사](Notes/2026-11-08-quantum-stage7-tilemap.md)).
- Main `오프라인` → `QuantumPrepareScreen`에서 저장 맵 또는 등록된 출시용 공식 맵 선택 → 최대 4인 → QuantumPlay → 전원 도착/메뉴 종료 → 오프라인 준비로 복귀한다. 사용례 6종과 `-test` ID의 공식 시험 맵 8종은 에디터 검사에서 맵 번호로 지정한다.
- 이동·로프·밟기·운반·던지기·상자·복귀·장치·경사·피격·스프링/바운스·벨트·대포는 Quantum FP/DeltaTime과 프레임 상태로만 처리하며 Unity는 입력 수집·표시를 맡는다. 스프라이트와 카메라는 예측 프레임에서, 효과음은 중복을 막는 확정 틱에서 계산한다.
- 카메라(`QuantumCameraRig`, 값은 `QuantumGameView` Inspector): 오프라인 로컬 2인은 기본 좌우 분할(1P 왼쪽, 세로 구분선, `pixelHeight`·PPU 16·목표 세로 시야 18.75칸 → 1600×900 크기 9.375), 3~4인은 기본 2x2 분할(로컬 슬롯 순 1P 왼쪽 위·2P 오른쪽 위·3P 왼쪽 아래·4P 오른쪽 아래, 가로·세로 구분선, 목표 세로 시야 14칸 → 1600×900 800×450 칸 기준 배율 2·크기 약 7.03)이며 각 플레이어 칸은 세션 동안 고정한다. 3인의 빈 오른쪽 아래 칸과 `IsFinished` 플레이어의 칸은 해당 칸 종횡비 기준 남은 전원 개요 화면으로 바뀐다. `SharedView`(`3`/LB)·`SplitView`(`4`/RB)로 공유/분할을 즉시 컷 전환하며, 공유 상태에서 전체 화면 기준 줌 상한(9.375)을 넘으면 자동으로 분할로 돌아간다(역방향 자동 전환 없음, `RespawnPending` 중 상한 판정 보류). 오프라인 1인이거나 미도착 플레이어가 1명 이하가 되면 키 상태와 무관하게 남은 사람을 따라가는 전체 화면 공유(최소 크기 6, 상한 없음)로 바뀐다. 공유 화면은 중심을 SmoothDamp로 따라가고, 줌아웃 0.2초·줌인 0.8초로 보간하며 필요 크기가 1.5 이상 작아질 때만 줌인을 시작한다. 공중 플레이어는 마지막 착지 높이로 세로 범위를 잡고(3칸 초과 상승분과 착지 높이 아래 낙하만 반영) 상한 판정도 같은 높이를 쓴다(`SharedCameraFraming`). 각 분할 추적은 SmoothDamp(복귀 대기 중 정지, 10 이상 멀어지면 즉시 이동)다. 온라인은 로컬 플레이어를 전체 화면(목표 세로 시야 14칸 → 1600×900 배율 4, 크기 약 7.03)으로 따라가고, 내 캐릭터가 `IsFinished`가 되면 미도착 타 플레이어를 관전한다(내 다음 `PlayerRef`부터 순환, `Previous`/`Next` 전환, 대상 도착 시 자동 이동, 대상 없으면 마지막 위치 유지, HUD 안내 4개 언어). 다음 단계: 로컬 2인 온라인(로비 인원을 연결 수가 아닌 플레이어 수로).
- `QuantumGameView`는 정적 지형을 1×1 Stage 셀 격자로 래스터화해 런타임 Tilemap으로 그린다. 외곽 다각형이 있으면 다각형 점유를, 없으면 Quantum 지형 상자를 사용하고, 이웃 상태별 `TilemapSprite_*` 선택 번호는 컴포넌트 Inspector에서 조정한다. 지형 타일 스프라이트가 없으면 기존 색 사각형 및 윤곽 표시로 돌아간다. 로프는 `RopeTile_2`를 Tiled 반복하며 도착점은 `FinishFlag`, 발판 리셋 버튼은 `ResetTiles_0`, 상자는 `Box`다.
- 60Hz 이동의 걷기4·달리기5.5·SmoothDamp0.4/반전0.7·공중 제어·가변 점프·조건부 달리기 점프 보너스·로프18틱과 충돌 순서를 보존했다. 벽 미끄럼/벽 점프·일반 BlockJump 차단은 원본에 활성 경로가 없어 켜지 않았다.
- 밟기13.2(점프 유지×1.2)+X차×0.5, 반복 차단18틱·밟힌 쪽9틱·Shrink30틱. 기본 판정은 Quantum (0.8,1)/오프셋0(Mirror (0.9,0.8)/(0,-0.1)과 차이)이며 피격 판정도 이 몸체를 쓴다.
- 운반: 플레이어 우선 탐색·0.2 레이10개·머리 위 점유 검사·양방향 관계, 같은 틱 전역 PlayerRef 순서, 운반 위치(0,0.95)·해제9틱·탈출90/15틱·플레이어 던지기(7,12)/24틱·상자 던지기(6,6)·중력9.8/감속1.5초/낙하12. 놓기는 앞→머리 위→운반자 자리, 모두 막히면 운반 유지(기존 무검사 fallback과 의도적 차이).
- 키보드 1P와 게임패드는 `bindings`, 분할 2P는 별도 `bindings_p2` 저장값을 적용한다. 2P 기본값은 방향키·오른쪽 Ctrl·오른쪽 Shift·Enter·Backspace이며 조작 설정에서 바꿀 수 있다. 명시적 오프라인 배정은 준비 화면의 패드를 그대로 사용하며, 분리된 슬롯만 중립 입력을 유지한다. 같은 장치가 재연결되면 원래 슬롯에서 입력을 재개한다.
- MapData2.1 유지. 정적/로프2:2·상호작용3:3·복귀4:4·장치5:5·Tilemap6:6의 원본/베이크/해시를 보존한다. 공식 스테이지 해시는 동작1/전환1/리셋1/스위치1 작성 값을 포함한다. 벨트는 벨트1/벨트규칙1, 대포는 대포1 작성 값을 더한다. 본 게임 콘텐츠 합의의 규칙 서명은 `제품16`이다.
- 제품 전용 FlipFriendsProductSimulationConfig의 자동 씬 로딩 Disabled를 유지하며 QuantumGameFlow가 씬 수명을 소유한다.
- 실제 Unity6000.6.8f1·Quantum3.0.14 Stable2241·Steamworks.NET2024.8.0이다. 버전은 변경하지 않았다. [공식 지원 표](https://doc.photonengine.com/quantum/v3/getting-started/initial-setup)의6000.6 미명시와 프로젝트 실행 성공은 별개다.
- Steam 로비 생성·참가·코드 검색·초대·`+connect_lobby`와 Quantum 로비 연결은 `SteamLobbyService`(DDOL)가 소유한다. Main 씬의 `SteamLobbyService` 오브젝트가 일찍 만들고, Main을 다시 불러오면 새 오브젝트는 스스로 사라진다. `quantum-v1` 표시가 없는 로비는 나가고 안내한다. `SteamAPI.Init`/`Shutdown`은 Steamworks.NET `SteamManager`가 맡는다.
- Main의 Steam Quantum 로비는 기존 Steam 생성·참가·초대를 재사용한다. Steam은 방장·멤버·선택 맵·준비 세대·시작 시도를 소유한다. 방장 시작 시 Steam 신규 입장을 닫고 참가자와 맵을 확정하며, 시도별 숨김 Photon 방에서 전원 콘텐츠 합의 후 입장을 닫고 QuantumPlay를 연다. 완료·메뉴 종료·시작 실패·이탈 시 정리 후 같은 Steam 로비 준비 화면으로 돌아온다. 로비가 사라지면 Main 준비 화면에 사유를 표시한다.
- 2026-11-15 Mirror·NGO를 제거했다(GameRoom·GamePlay, Mirror 플레이어·장치·방 UI, 기존 팔레트). 원본 Stage·Obstacle 프리팹은 참고용으로 남겼다. MapEditor HUD 테스트는 Quantum 오프라인이다. 별도 저장 맵 친구 방도 출시 Photon 인증과 세션 한정 전송을 계속 사용한다. 개발 익명 연결은 UNITY_EDITOR 검사에만 있다. [커스텀 맵 검증](CUSTOM_MAP_NETWORK.md#검증).

## 핵심 흐름

- Main Start → `QuantumPrepareScreen` → `QuantumGameFlow` → `QuantumGameSession` → 입력 → 복귀/상호작용/이동/상자/운반/장치/대포/피격/스프링·바운스/완료 시스템 → 확정 프레임 → `QuantumGameView` → Main.
- 공식 스테이지: 프리팹 루트 `QuantumOfficialStage`+작성 컴포넌트 → `Tools/Flip Friends/Quantum/선택한 공식 스테이지 변환`(`QuantumOfficialStageWriter`) → `QuantumOfficialStageConverter`(FP 변환·해시) → 공식 목록.
- 온라인: `SteamPhotonTicket` → Photon Steam 인증 → 선택한 세션 인원과 맵 합의 대기 → 방 닫기 → Quantum 시작.
- `QuantumCloudCheck`·각 `*Checks.RunCloud`는 특정 개발 앱만 쓰는 에디터 전용 익명 2연결 시험이다. 출시 구매 인증의 증거가 아니다.

## 검증

- 2026-12-03 타일 경계·카메라 픽셀 격자: 기존 `IsolatedTileSprites`의 Clamp 텍스처 복제와 `CameraPixelSnap` 정렬은 유지했다. 카메라 픽셀 스냅은 기존 검사에서 통과한 상태이며, 공식 Tilemap은 타일 아트·변환을 원본에서 직접 복제한다.
- 2026-12-03 공유 화면 점프 줌 완화: Unity 콘솔 컴파일 오류 0건, Edit Mode `SharedCameraFramingTests` 8/8(전체 198/198) 통과로 줌아웃 즉시 목표·데드존 내 유지·시작한 줌인 완료·공중 착지 높이 유지·초과 상승분 추종·낙하 추종을 보장한다. 2인 공유 화면 Play 체감 확인은 미실행이다.
- 2026-12-02 오프라인 3~4인 2x2 분할 카메라: Unity 6000.6.8f1 콘솔 컴파일 오류 0건(지정 SDK `dotnet build Assembly-CSharp.csproj -m:1`은 기존 `FlipFriends.MapEditorCore.csproj`의 `MapPlayRequirements` 오류 4건으로 선행 중단). Edit Mode `OfflineCameraLayoutTests` 7/7·`OfflineCameraModeResolverTests` 6/6(`FlipFriends.NetworkCore.Tests` 21/21, 전체 191/191) 통과로 1·2·4칸 rect·구분선·고정 슬롯 매핑·3인 빈 칸/도착 칸 개요 전환·공유 상한 복귀·`RespawnPending` 보류·미도착 1명 이하 전체 화면 공유 전환을 보장한다. Play 확인(가상 패드 2개, `Map[0]`)으로 3인·4인 2x2 시작/공유 전환/1명 도착 개요 칸/미도착 1명 전체 화면 전환 및 2인 좌우 분할(9.375, 세로선만)과 Main 복귀 정리를 확인했다(`Temp/QuadCamera/` 캡처 6장). `RunOffline`·로비 검사는 미실행이다.
- 2026-12-02 온라인 자기 추적·관전: Unity 6000.6.8f1 콘솔 컴파일 오류 0건, Edit Mode `SpectatorTargetSelectorTests` 8/8(전체 178/178) 통과로 첫 진입(내 다음 `PlayerRef` 순환)·`Next`/`Previous` 순환·도착자 건너뛰기·대상 도착 시 자동 전환·대상 없음(`null`)을 보장한다(지정 SDK `dotnet build Assembly-CSharp.csproj -m:1`은 기존 `FlipFriends.MapEditorCore.csproj`의 `MapPlayRequirements` 오류 4건으로 선행 중단). `RunOffline`·로비 검사·개발 Photon 두 연결 및 Play 캡처는 미실행이다.
- 2026-12-02 키 설정 개편 이후 `QuantumMovementChecks.CheckKeyboardAsync`와 `QuantumProductChecks.CheckExplicitLocalInput`을 `QuantumInputCheckHelper` 공통 스코프로 통합해 2인 공유(`ReadSlot(0/1)`)·1인(`ReadSlot(0)`) 제품 입력 경로를 검증하도록 복구하고 정적 `QuantumPlayerInput.Read(int)`를 제거했다. Unity 6000.6.8f1 콘솔 컴파일 오류 0건(지정 SDK `dotnet build Assembly-CSharp.csproj -m:1`은 기존 `FlipFriends.MapEditorCore.csproj`의 `MapPlayRequirements` 오류 4건으로 선행 중단). 새 Main Play(포커스 없음 `is_focused=false`)에서 `RunOffline` 전체 통과(`Logs/QuantumProductOffline.txt` `"통과:"`, Unity 오류 0) 및 실행 전후 사용자 `PlayerPrefs`(`bindings`·`bindings_shared_p1`·`bindings_p2`) 일치를 확인했다. OS 창 포커스 있음(`is_focused=true`) 조건은 비대화형 세션에서 창 핸들을 얻지 못해 미실행이며, 실물 키보드 두 사람 조작도 미실행이다.
- 2P 입력으로 보고됐던 CheckExplicitLocalInput 실패는 포커스 없는 에디터에서 InputSystem.Update()가 Editor 버퍼를 갱신해 1P 액션을 판정하지 못한 검사 문제였다. 2P 원시 키와 경로 조회는 정상임을 재현했다. 검사는 onAfterUpdate의 Dynamic 시점에서 1P·2P·패드를 함께 판정하고, 검사 동안의 포커스 정책·갱신 모드·키 설정을 finally에서 복원한다. 키보드 없는 배치는 검사 전용 키보드를 제공하고 제거한다.
- 2026-12-01 Unity 6000.6.8f1의 새 Main Play에서 QuantumProductChecks.RunOffline 전체를 통과했다. 1P/2P 키 분리, 2P 재설정 저장·복원/이전 키 무효화, 키보드·패드 분리/재연결과 기존 이동·상호작용·복귀·장치·기록/재생·Main 왕복을 검증했다. Unity 오류 0, 종료 후 입력·장치 구독 각각 0이며 입력 옵션 복원을 확인했다. 지정 SDK 런타임·에디터 빌드 오류 0(경고 각각 35·41건). 실물 다인 조작·Steam은 이번 수정에서 미실행이다.

- 2026-11-29 제품16 일방통행·`official-stage-1`: 지정 SDK 런타임 빌드와 Unity 컴파일 오류0, Edit Mode 103개 통과. 기존 공식 해시8종 유지. `Tools/Flip Friends/Quantum/Check One-Way Stage 1`(`QuantumOneWayChecks`)이 실제 입력 1인으로 바닥 높이 일방통행 칸 옆 통과·아래 관통·윗변 착지와 새 러너 재생 확정 체크섬5개 일치·Unity 오류0을 확인했다. `RunOffline`은 이동·상호작용·복귀·장치 시뮬레이션 검사와 제품 재생 2종까지 통과했으나, 뒤의 Main UI 단계가 세 번 실행에서 매번 다른 곳(장치 맵 러너 소실·복귀 맵 제한 시간·Start 버튼)에서 실패했다. 같은 시각 다른 클라이언트가 같은 에디터를 조작한 기록이 있어 원인을 확정하지 못했고, 미통과로 둔다. Stage 1 수동 완주·Main에서 선택·온라인은 미실행이다.
- 2026-11-28 인게임 스프라이트 연결: 지정 SDK 런타임·에디터 빌드 오류 0, Edit Mode 102개 통과(컴파일 직후 첫 실행 1개 실패는 재실행 3회에서 재현 안 됨). MapEditor 테스트 플레이에서 지형·상자·로프·도착 깃발이 스프라이트로 나오고, 6×2 합친 지형·4칸 로프 미리보기 렌더에서 칸이 어긋나지 않음을 확인했다. Stage 프리팹 타일맵 표시는 Mesh Type 변경 전과 같다. 공식 맵·장치가 많은 맵의 플레이 캡처는 미실행이다.
- 2026-11-18 전체 화면 대기실에서 새 Main Play의 `RunOffline`과 실제 개발 Photon 코드 로비 검사가 통과했다. 실제 Input System의 Escape 누름/뗌, 늦은 입장·4인 표시·점프/운반/던지기·운반 양쪽 이탈·미보유 저장 맵 전송·맵 변경 준비 초기화·복귀와 러너/입력 각 1개를 검사한다. 별도 Windows 개발 실행 파일 두 개에서 기본 코드 참가·전원 준비·공식 맵 시작·동일 대기실 복귀를 확인했다. 비레거시 클립 샘플링 오류와 Main 초기 화면이 복귀 화면을 덮는 문제를 수정했다.
- 동일 수정본의 Windows 개발·일반 빌드 성공(오류 0), 지정 dotnet 빌드 성공(오류 0). 일반 빌드에 대기실 화면이 포함되고 개발 Photon 로비 타입은 제외됐다. 실행은 `Temp/WaitingRoomDevelopment/SlimeClimb.exe`에서 Main `시작` → 방 만들기/코드 참가 → 대기실 메뉴 → 준비 → 방장 시작 순서다. 일반 빌드는 기존 Steam 경로를 사용하며 실계정 왕복 검증은 남아 있다.
- 2026-11-17 대기실 개편 후 새 Main Play에서 `RunOffline`을 통과했다. 같은 PC의 실제 개발 Photon 연결로 방장 단독 진행 뒤 늦은 참가, 네 명 표시, 양쪽 확정 프레임에서 점프·이동·들기·던지기, 운반자와 들린 참가자의 연결 이탈 및 관계 정리, 공식·미보유 저장 맵 시작·복귀를 확인했다. Steam 모의 로비에서 전원 준비 차단, 시작 취소·제한 시간·해시 불일치 후 복귀 및 저장 맵 재시작을 확인했다.
- 2026-11-17 에디터에서 개발 Photon을 기본으로 적용한 뒤 `RunOffline`과 `Check Development Code Lobby`를 통과했다. Main `시작` → `방 만들기` 버튼으로 실제 코드를 발급하고 두 연결에서 공식·미보유 저장 맵 플레이와 복귀를 확인했다.

- 2026-11-17 메인 기본 진입 변경 후 새 Play에서 `RunOffline`이 `시작` → 방 코드 입력 → Main 복귀와 별도 `오프라인` 진입을 확인했다. 이어 실제 개발 Photon 두 연결의 공식·미보유 저장 맵 검사도 통과했다. 새 Windows 개발·일반 빌드가 성공했고 개발 빌드는 모드 옵션 없이 Main까지 실행했다. 개발 로비 타입은 개발 빌드에만 포함됐다.

- 2026-11-17 새 Play에서 `QuantumProductChecks.RunOffline` 통과 후 `Check Development Code Lobby`를 실행했다. 같은 PC에서 실제 개발 Photon 준비 방 두 연결로 방 코드 참가, 공식 맵 시작·양쪽 확정 프레임·로비 복귀, 미보유 저장 맵 전송·플레이·정리를 확인했다.
- 같은 Play에서 기존 Steam 모의 로비 회귀 검사 통과. Windows 개발·일반 빌드 성공 및 개발 로비 타입이 개발 빌드에만 포함됨을 확인했다.

- 2026-11-15 Mirror 제거: 지정 SDK 런타임·에디터 빌드와 Unity 재컴파일 오류 0, Win64 플레이어 스크립트 컴파일 통과(빌드 실행은 미실행). 공식 8종·매니페스트 6종 해시와 `ValidateAndApply`가 착수 기준값과 같다. 새 Play 첫 Main `RunOffline` 통과 후 `QuantumLobbyChecks` PASS, MapEditor 진입·HUD 테스트 플레이·복귀·Main 복귀와 `SteamLobbyService` 1개 유지, EditMode 102개 통과. Steam 실계정 로비·초대는 미실행이다. [기준값](Notes/2026-11-15-mirror-removal-baseline.md).
- 2026-11-14 Steam 로비 분리: 지정 SDK 빌드·Unity 재컴파일 오류 0. Main Play에서 서비스 1개 생성, Steam 이름 조회, Mirror 외부 세션·진입/실패 구독 각 1개, 콘솔 오류 0을 확인했다. 실제 Steam 로비 생성·참가·초대(Mirror·Quantum 모두)와 `QuantumLobbyChecks` 재실행은 미실행이다.
- 2026-11-10 Unity 재컴파일과 지정 SDK 런타임 빌드 오류 0건. 새 Play의 첫 Main `QuantumProductChecks.RunOffline` 통과 후 `QuantumLobbyChecks.Run`을 통과했다. Steam 모의는 준비 미완료·해제 시 시작 거부, 입장 잠금·중복 시작·취소, 제한 시간, 참가자·방장 이탈과 로비 소멸 후 Main 안내를 확인했다.
- 같은 PC의 실제 개발 Photon 두 연결은 공식 맵 불일치 후 복구, 공식 맵과 미보유 저장 맵의 양쪽 확정 프레임, 메뉴 종료·같은 로비 복귀·저장 맵 재시작을 확인했다. Photon 방 닫기와 러너·연결·입력 구독·맵 정리를 검사했다. 전원 도착 자동 복귀는 오프라인에서 검사했다.

- 제품15 지정 SDK 런타임·에디터 빌드와 Unity 컴파일 오류 0. 새 Play 첫 Main 검사 `RunOffline`, 기존 2인 콘텐츠 9종 재생·Main 왕복, 공식 해시 8종 재검증을 통과했다. 3·4인 오프라인은 각각 확정 721프레임·체크섬 25개와 운반·밟기·피격·완료 틱이 일치했다. 가상 입력 장치·4인 Main·카메라·효과음 중복 방지, 동일 PC 개발 Photon 2·3·4연결을 확인했다. [실행 범위와 미실행 항목](Notes/2026-11-09-quantum-multiplayer.md).

- 제품14 지정 dotnet 런타임·에디터 빌드와 Unity 컴파일 오류0. 기존 공식 해시7종 유지, 변환 거부13종·작성기 거부7종. 별도 러너 재생 확정20개·2281프레임 대포/탄/피격 상태·상대 틱 사건148개 일치, 직접33종. 새 Play에서 `RunOffline` 먼저 통과 후 Tilemap·공식·경사·피격·스프링/바운스·이동 발판·스위치·벨트 재생과 Main 왕복 회귀, 새 맵 Main 선택/완료/복귀/재진입/종료·러너/입력/탄 표시0. 개발 Photon 동일 PC asia RTT104/114ms 확정19개·대포/탄/피격 상태·완료 프레임 일치, 정리 True.
- 제품13 지정 dotnet 런타임·에디터 빌드와 Unity 컴파일 오류0. 새 맵 재변환·순서 독립·방향 해시, 변환 거부9종·작성기 거부7종, 기존 공식 해시6종 유지. 별도 러너 재생 확정20개 체크섬·확정 2281프레임의 벨트 접촉/적용 외부속도·방향 전이 일치, 직접28종. 새 Play에서 `RunOffline` 먼저 통과 후 Tilemap·공식·경사·피격·스프링/바운스·이동 발판·스위치 재생과 Main 왕복 회귀, 새 맵 Main 선택/완료/복귀/재진입/종료·러너/입력0. 개발 Photon 동일 PC asia RTT116/120ms 확정19개·벨트/스위치/지형 상태·완료 프레임 일치, 정리 True.
- 완료 프레임 절대값은 세션 시작 틱에 따라 실행마다 달라진다(같은 실행의 기록·재생/두 연결 일치로 판단).
- 제품12 지정 dotnet 런타임·에디터 빌드와 Unity 컴파일 오류0. 새 맵 재변환 해시·작성 배열 순서 독립·쿨다운 해시·잘못된 작성 데이터 거부6종을 확인했다. Main 공식 선택·플레이·완료 복귀·재진입·메뉴 종료와 러너/입력0을 확인했다.
- 제품12 오프라인 입력 기록을 별도 러너에서 재생해 확정20개 체크섬과 스위치·문·전환 지형 상태 전이, 전원 완료474프레임이 일치했다. 직접19종은 동시 접촉·쿨다운·리셋·자동/수동 경합·상쇄된 대기·플레이어/상자/운반 점유·발판과 문 상호 차단을 포함한다. `Logs/QuantumSwitchTrace.txt`와 `Logs/QuantumSwitchReplayTrace.txt`에 상태 전이가 남는다.
- 새 Play에서 제품 전체 오프라인을 다른 Main 검사보다 먼저 실행했다. Tilemap/공식 시험 재생10/10개·경사16개·피격25개·스프링/바운스20개·이동 발판/전환 지형/트랩20개와 각 Main 왕복, 기존 공식 작성기 검사도 통과했다.
- 제품12 개발 Photon 동일 PC 두 연결은 asia RTT110/115ms에서 확정19개 체크섬과 스위치 접촉·문/전환 지형 상태, 전원 완료511프레임이 일치했다. 러너·연결·입력 구독 정리를 확인했다.
- 제품11 지정 dotnet 런타임·에디터 및 Unity 컴파일 오류0. 새 맵 작성/재로드 해시와 미지원 거부13종, 입력 기록/별도 러너 확정20개 일치, 다중 승객/상자 운반/점프/피격/완료858, 직접23종, Main 선택/완료/복귀/재진입/종료·러너와 입력 구독0을 확인했다. 제품 전체 오프라인과 Tilemap·공식 시험·경사·피격·스프링/바운스 회귀는 [검증 기록](Notes/2026-11-09-quantum-motion.md)을 따른다.
- 제품11 개발 Photon 동일 PC 두 연결: asia RTT111/116ms, 확정19개 체크섬과 위치·각도·랜덤 회전속도·위상·세대, 완료1755 일치. 러너·연결·입력 정리 확인. 지연/손실 주입과 출시 인증은 미실행이다.

- 제품10 스프링/바운스(2026-11-09): 작성기/변환 거부14종·원본/해시, 실제 입력 기록/별도 러너 재생20개 일치·상자 운반·전원 완료594·직접8종·Unity 오류0, Main 선택/완료/재진입/종료·잔존0 통과. 개발 Photon 동일PC 두 연결 asia·RTT103/115ms·확정19개·발사 상태/완료650 일치·정리 True. 제품 전체 오프라인·Tilemap/공식/경사/피격 재생 및 Main 회귀·공식 콘텐츠4종 통과. [상세 범위](Notes/2026-11-09-quantum-launchers.md).
- 제품10 지정 dotnet 런타임/에디터 빌드 오류0(기존 코드/SDK 경고는 남음). 종료 뒤 Main 미저장 상태를 유지하고 러너0·입력0·자동 씬 로딩 Disabled를 확인했다.
- 제품 규칙이 바뀌면 확정 체크섬 값은 이전 기록과 달라질 수 있다. 같은 실행의 기록·재생과 두 연결 사이 일치로 판단한다.
- `QuantumProductChecks.RunOffline`은 새 플레이 세션에서 다른 Main 검사보다 먼저 실행한다. 각 시험 맵은 검사에서 지정한다.
- 이전 Photon 기록은 각 Notes에 있다. 기존 2:2~6:6·official-test·경사·피격 Photon은 제품10에서 다시 실행하지 않았다.
- 다른 PC·실제 두 사람/3~4인·실물 게임패드·Steam 다계정/출시 인증·지연/손실 주입은 미실행이다. 출시 Steam App ID와 Photon 인증 설정이 비어 있어 실계정 Steam 대기실 왕복은 검증하지 못했다.

## 남은 작업

- Steam 앱 발급 후 별도 출시 Photon 앱에서 Publisher Web API 키를 등록하고 공급자 `version=2`, `identity=photon`, `verifyOwnership=true`, 익명 거부를 설정·검증한다. [보안 기준](QUANTUM_SECURITY.md)을 따른다.
- 45도 초과 경사와 미지원 동적 판정은 별도 이식 범위다. 이동 대포는 원본에 없어 지원하지 않는다.
- 공식 맵은 Unity 프리팹(Tilemap)+Quantum 작성 전용 컴포넌트로 만들고 변환한다. 21개 스테이지는 사용자가 새로 구성해 등록한다. MapEditor는 유저·친구 맵용이며 MapData 규칙을 유지한다. 원본 프리팹은 보존한다.

## 다음 작업

사용자 맵 JSON의 prefabID를 렌더 계층에 전달해 원본 블록 모양을 재현하는 변경은 맵/네트워크 데이터 흐름을 바꾸므로 별도 승인 범위로 검토한다. 원본 Tilemap이 없는 맵의 윤곽 기반 선택은 45도 경사(12), 완만한 경사(7/8), 하강 방향 X 반전 및 폭 2 경사 타일을 지원한다.

두 Windows PC에서 개발 빌드의 방 코드 참가부터 플레이·복귀까지 검증한다. Steam App ID와 테스트 이용 권한을 확보하면 Photon 공급자를 설정하고 출시 전 실계정 로비 왕복을 확인한다. [착수 순서](NEXT_SESSION.md#다음-작업).
### 지형 윤곽 기반 타일 선택

- 사용자 맵은 원본 타일맵이 없을 때 지형 윤곽을 16×16 표본으로 나누고 TilemapSprite Physics Shape와 대조한다. 45도 경사는 12번, 완만한 경사 두 종류는 7번과 8번을 선택하며 하강 방향은 X 반전한다. 완전히 찬 셀과 판형 셀은 기존 0/13/18/22번 매핑을 유지하고 미분류 윤곽은 0번으로 처리한다.
- 공식 테스트 스테이지와 같은 폭 2, 높이 1의 삼각 윤곽은 Inspector에 연결된 SlopeUp/Down 타일로 한 쌍의 셀에 한 번만 그린다. 해당 타일 에셋의 변환 행렬은 원본 프리팹 설정과 같이 X 배율 2, X 이동 0.5로 둔다. 아래쪽 셀은 별도 점유 셀로 유지한다.
- Quantum Map Editor Terrain 팔레트에는 `terrain.ground.basic`과 `terrain.rope`만 있고 경사 프리팹은 없다. 변환기는 회전 각도를 90도 단위로 제한하므로 현재 편집기에서 경사 지형을 직접 제작할 수 없으며, 윤곽 기반 경사 선택은 이후 맵 입력에서 경사 윤곽이 제공되는 경우를 대비한다.
- 선택 로직은 12/7/8 및 폭 2 경사 조합을 합성 표본으로 확인한다. 실제 사용자 경사 맵의 렌더 비교는 경사 프리팹을 편집기에서 만들 수 있을 때 추가한다.
