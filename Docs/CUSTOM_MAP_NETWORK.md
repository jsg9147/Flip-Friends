# 커스텀 맵 네트워크 현재 상태

- 상태: Active
- 문서 정리: 2026-11-15 Mirror 제거 반영 (실행 검증 날짜는 검증 절 참조)
- 범위: Quantum 준비 화면의 저장 맵 선택, Steam Quantum 로비·Photon 친구 방의 맵 합의와 전송

## 현재 상태

- 새 저장 맵은 정규 MapData 2.2와 최소 인원을 전송·합의한다. 준비 로비와 실제 세션 시작에서 최소 인원을 검사하고, 전원 완료 확정 시 세션의 MapId·콘텐츠 해시로 로컬 기록을 남긴다. 장치가 든 맵도 같은 경로로 전송하며 변환 헤더는 9다([장치 형식](MAP_EDITOR_DEVICES.md)). 네트워크 버전은 `ff-product-25`이며 구버전과 분리한다. [공개방 생성 자격·UI와 검증](MAP_SELECTION_SYSTEM.md).

- 대기실 맵 패널은 방장이 검증한 공식·저장 맵의 정적 지형과 윤곽을 32×20 비트맵으로 표시한다. 준비 상태 게시에 80바이트를 Base64로 담고, 수신 측은 인코딩 길이·디코딩 성공 여부·바이트 수를 확인한다. 게스트도 같은 이름과 지형을 보며, 원본 파일이나 프리팹은 미리보기에 포함되지 않는다. 플레이용 콘텐츠는 확정한 맵 해시와 기존 보유 확인·청크 전송·합의 경로를 사용한다.

- 개발 빌드의 Main `온라인`에서는 Photon 준비 방의 `DEV-ASIA-` 코드를 사용한다. 방장이 선택한 저장 맵은 Steam 로비 때와 같은 검증·보유 확인·필요 전송을 거친다.

- 오프라인과 온라인 방장은 맵 선택 창에서 저장 파일을 직접 고른다. MapData 2.1과 변환기 지원 범위를 검증하고 지형과 실패 사유를 표시한다. 탐색·취소는 기존 선택을 유지한다. 확정 전 변경·삭제를 확인하고, 오프라인 시작 직전에는 확정 해시를 대조한다. 저장 맵의 오프라인 인원은 1~4명이다.

- 온라인 입장에서 공식·저장 맵과 공개/코드 전용 범위를 선택한다. 저장 맵 공개방은 현재 완료 자격을 생성 요청과 Steam 콜백까지 재검사한다. 공개방은 생성한 맵을 고정한다. 공식 맵 공개방과 코드 전용 방은 미완료 맵도 가능하고, 코드 전용 방은 대기실의 맵 변경을 유지한다. 지역 포함 코드는 숨김 Photon 친구 방에 입장하는 호환 경로도 제공한다. 출시 앱 미설정 또는 개발 앱 지정 시 접속을 거부한다.


- Steam Quantum 로비의 방장이 저장 맵을 고르면 검증한 스냅샷과 해시를 선택에 묶는다. 기존 Photon 보유 확인과 필요 전송을 재사용하며 수신 결과를 시작에 확정한 해시와 대조한다.
- Quantum 방장은 MapId·스키마 버전·SHA-256·크기를 전달한다. 일치하는 로컬 맵을 가진 참가자는 전송을 생략하고, 나머지 참가자만 8 KiB 청크를 받는다. 전송은 최대 512 KiB와 30초로 제한한다. 참가자 이탈이나 취소 시 시작을 중단한다.
- 참가자 전원이 정규 UTF-8 MapData와 FP 변환 결과·변환/팔레트/제품 규칙을 확인한다. 맵 합의가 끝나면 입장을 닫고 러너를 시작한다. 수신 버퍼와 동적 맵은 세션에만 유지한다. 받은 맵은 자동 저장하지 않는다.
- 일방통행 발판 또는 개별 완만한 경사 조각을 포함한 저장 맵은 변환/팔레트 8로 합의한다. MapData 2.2의 기존 팔레트 ID 필드를 사용한다.
- 맵 에디터 HUD의 테스트 플레이는 편집본을 QuantumPlay 오프라인 세션으로 시작한다. [맵 에디터 상태](MAP_EDITOR.md#현재-상태).
- 2026-11-15 Mirror GameRoom 경로(서버 세션 저장소·클라이언트 캐시·`MapDataNetworkSync`·GamePlay 런타임 생성)를 제거했다. 진행 중 입장 제한은 Quantum 로비가 시작 시 Steam 입장과 Photon 방을 닫는 방식으로 맡는다.

## 핵심 흐름

```text
QuantumPrepareScreen(저장 맵 선택)
  → QuantumGameFlow → SavedMapCatalog(검증·크기 한계 MapSessionSnapshot.MaximumContentBytes)
  → QuantumLobby / QuantumSavedMapTransfer(보유 확인·청크 전송·MapSessionContentValidator)
  → QuantumGameSession(콘텐츠 합의 → 러너 시작)
```

주요 위치:

- `Assets/01_Scripts/NetworkScripts/QuantumGameFlow.cs`, `QuantumLobby.cs`, `QuantumSavedMapTransfer.cs`, `SteamLobbyService.cs`
- `Assets/01_Scripts/MapEditorScripts/SavedMapCatalog.cs`, `MapEditorScripts/Network/MapSessionContent.cs`
- `Assets/01_Scripts/MapEditorScripts/Network/Core/` (`MapTransferCore`, `MapAvailabilityCheck`, Unity·네트워크 비의존)
- `Assets/Tests/EditMode/MapTransferCoreTests.cs`, `MapAvailabilityCheckTests.cs`

## 검증

- 2026-11-24 공통 맵 선택으로 저장 파일을 직접 확정해 오프라인 게임을 시작했다. 변경·삭제된 파일의 확정을 막고 기존 맵을 보존했다. 개발 Photon에서 방장 취소 시 준비를 유지했고, 확정 시 준비 초기화와 미보유 게스트의 전송·플레이·복귀를 확인했다.
- 2026-11-18 실제 개발 Photon 코드 참가에서 공식·미보유 저장 맵의 미리보기와 맵 이름이 일치하고 맵 변경 시 양쪽 준비가 풀리는 것을 확인했다. 기존 청크 전송으로 저장 맵을 받아 플레이한 뒤 같은 로비로 복귀했다. 미리보기는 고정 80바이트 디코딩만 허용하고, 본 게임 콘텐츠는 기존 해시 합의를 통과해야 한다.
- 2026-11-17 실제 개발 Photon 방 코드 경로에서 미보유 게스트가 저장 맵을 받고 양쪽 확정 프레임까지 진행했다. 메뉴 종료 후 준비 방 복귀와 러너·플레이 연결·입력 구독·맵 정리를 확인했다.

- `QuantumLobbyChecks.Run`은 Steam을 모의하고 동일 PC의 실제 개발 Photon 두 연결을 사용했다. 저장 맵 미보유 게스트가 맵을 받아 양쪽 확정 프레임에 도달했고, 메뉴 종료 후 같은 로비 복귀·동일 맵 재시작 및 세션 자원 정리를 확인했다. 같은 Play에서 기존 `RunSavedMapSharing`도 재실행해 보유 맵 전송 생략·필요 청크 전송·이탈·해시 불일치·시간 초과 후 재시도와 자동 저장 없음이 통과했다.

- 2026-11-10 Unity 6000.6.8f1 재컴파일 오류 0건. 새 Play 세션에서 첫 Main 검사인 `QuantumProductChecks.RunOffline`을 통과한 뒤 `RunSavedMapSharing`을 실행했다.
- 저장 맵 선택·오프라인 시작·중복 클릭, 미지원 및 잘못된 버전 거부, 2.0 파일의 내용 보존, 실패 뒤 재선택을 확인했다. 같은 PC의 개발 Photon 두 연결에서 보유 맵 청크 0개, 미보유 맵 다중 청크, 합의 뒤 방 닫기와 양쪽 확정 프레임을 확인했다.
- 대기 및 전송 중 취소, 참가자 이탈, 수신 해시 불일치, 시간 초과 뒤 재시도를 확인했다. 러너·Photon 연결·입력 구독·동적 맵 정리, 저장 파일 바이트 유지와 자동 수신 파일 0개를 확인했다. 출시 경로는 개발 앱을 거부했다.
- Steam 실계정·오버레이 초대·출시 Photon 인증, 다른 PC, 실제 다인 조작, 배포 빌드은 미실행이다.
- 제품5 콘텐츠 합의·불일치 거부·개발 Photon 두 연결·종료 정리는 [공통 검증](QUANTUM_MIGRATION.md#검증)을 따른다. Steam/친구 전송 전체 이식이나 출시 인증 통과를 의미하지 않는다.
- 청크/제한시간/세대·취소/ID 테스트와 카탈로그·UI 참조 상세는 [과거 상세 검증](Notes/2026-11-08-documentation-reference-history.md)에 보존한다.
- 2026-11-15 Mirror 제거 후 새 Play 첫 Main `RunOffline`과 `QuantumLobbyChecks`(저장 맵 미보유 게스트 전송·두 연결·복귀·재시작 포함) PASS, EditMode 102개 통과.
- Mirror 경로의 과거 검증(2026-10 Steam2인 전송, KCP 스테이지 왕복)은 Mirror와 함께 폐기했다. 기록은 [Notes](Notes/2026-10-26-stage-live-validation.md)에 남아 있다.

## 남은 작업

- 최대 4인 실제 조작에서 저장 맵 전송 검증
- 상세 전송 진행률 UI는 안정성 검증 이후 진행

## 다음 작업

출시 Steam 앱과 Photon 소유권 설정을 준비하고 Steam 실계정 및 별도 PC에서 방 입장·맵 전송·재시도를 검증한다. [전환 순서](NEXT_SESSION.md#다음-작업).
