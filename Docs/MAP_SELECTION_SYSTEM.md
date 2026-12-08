# 맵 선택 및 완료 기록

- 상태: Active (Quantum 통합, Mirror 전용 UI 폐기)

## 현재 상태

- 출시용 공식 스테이지는 번호 순서로 등록한다. 표시 이름은 탭별로 1번부터 시작한다. 1인맵은 1인 스테이지 1(`official-stage-1`, 최소 1인), 2인맵은 2인 스테이지 1(`official-stage-2`, 최소 2인)이다. 분류 기준은 각 `Stage.asset`의 `MinimumPlayers`이며, 두 맵 모두 최대 4인까지 지원한다. `-test` 공식 콘텐츠는 출시용 맵 선택에서 제외한다.
- 공통 맵 선택 모달에는 1인맵·2인맵·저장 맵 탭이 있다. 최소 1인 공식 맵은 1인맵, 최소 2인 이상 공식 맵은 2인맵에 표시한다. 번호가 있는 공식 스테이지를 각 탭에서 숫자 오름차순으로 정렬하며, 모달을 다시 열면 적용 중인 맵의 탭으로 이동한다.
- MapData 2.2에 최소 클리어 인원 1~4명을 저장한다. 2.0·2.1 로컬 맵은 1명으로 마이그레이션하며 2.1의 MapId를 보존한다. 읽기 전용 로컬 목록은 원본 파일을 덮어쓰지 않는다.
- 저장 맵 최소 인원을 오프라인 준비, 온라인 로비 상태와 시작 직전 콘텐츠 검증에 적용한다. 에디터의 1인 테스트 플레이는 예외다.
- 배포된 2.1 Quantum 사용례 원본은 기존 스키마와 베이크 해시로 계속 검증한다. 새 저장 맵의 최소 인원은 콘텐츠 합의 해시에 포함한다. 온라인 버전은 ff-product-18이다.
- Quantum 확정 프레임에서 전원 완료가 확인되면 시작한 세션의 맵을 기록한다. 공식 맵은 official.<StageId>와 CompletionRevision, 저장 맵은 MapId와 정규 JSON SHA-256 해시로 구분한다. 에디터 테스트와 개발 대기실은 기록하지 않는다.
- 완료 기록 저장소는 Progress/map-completions.json을 사용한다. 원자적 교체, 저장 실패 시 메모리 복원, 손상 파일 격리와 미지원 스키마 보존을 유지한다.
- 온라인 입장 화면에서 맵과 공개 범위(공개 방/코드 전용 방)를 선택한다. 저장 맵은 현재 리비전 미완료·완료 기록 확인 불가이면 공개방 생성 버튼을 끄고 이유를 표시한다. 공식 맵과 코드 전용 방은 완료 여부와 무관하다(`RoomCreationRules.RequiresCompletionForPublicRoom`). 맵 선택 상세에는 현재/이전 리비전 완료 상태를 표시한다.
- 생성 요청은 선택한 맵·공개 범위·스냅샷을 고정한다. 게임 흐름, Steam 서비스, Steam 생성 API와 생성 콜백에서 RoomCreationRules를 재검사한다. 선택 후 저장 파일이 달라지면 재선택해야 한다. 공개방은 로비 하위 API에서도 맵 변경을 거부하며 코드 전용 방은 기존 맵 변경을 유지한다.
- Steam 코드 조회 호환 때문에 양쪽 모두 Steam Public 로비를 사용하며 게임의 공개 범위는 ff.q.visibility(public/code) 메타데이터로 구분한다. 맵 ID·리비전·최소 인원도 게시한다. 공개방 목록 탐색 화면은 이번 작업 범위에 포함하지 않는다.

## 검증

- Unity 6000.6.8f1에서 오프라인 제품 회귀 검사와 오프라인·온라인 입장의 맵 탭 전환을 통과했다. 가상 패드 LB/RB, 확정·취소·재열기, 테스트 맵 제외, 3번이 10번보다 앞서는 숫자 정렬을 확인했다. 네 언어의 탭 문구에 TMP 잘림이 없었고 한국어 화면을 `Temp/OfficialMapTabs.png`에 캡처했다.
- Unity의 Rider 프로젝트 생성기(`RiderScriptEditor.SyncSolution`)로 로컬 `.csproj`를 재생성했다. `FlipFriends.MapSelectionCore` 참조가 복구됐고 지정 SDK의 런타임·에디터 빌드는 오류 0건(경고 29개·43개)으로 통과했다. 공식 스테이지 두 개의 이름을 변경한 뒤 콘텐츠 해시와 `ValidateAndApply`를 확인했다. 오프라인 제품 회귀 검사와 네 언어의 맵 이름·상세 제목 표시 및 잘림 검사를 통과했다.
- Unity 6000.6.8f1에서 공식 콘텐츠 10개 `ValidateAndApply`를 통과했다. 스테이지 1·2의 지형·일방통행 발판·로프 타일과 이동 트랩 시작점·도착 판정 위치를 원본과 대조했다. 1~4명 시작 조건, 스테이지 1의 1인 일방통행 발판, 스테이지 2의 2·4인 착지와 2인 세션의 첫 로프 등반을 확인했다. 스테이지 2의 Main 왕복과 입력 구독 정리도 확인했다. 두 스테이지 완주와 온라인 플레이는 미실행이다.
- 병합 작업 트리에서 Unity 6000.6.8f1 Edit Mode 170/170 통과(실패·건너뜀 0), Unity C# 컴파일 오류 0건. 지정 6000.6.3f1 SDK의 Assembly-CSharp 빌드도 오류 0건이며 패키지 참조·기존 API 경고 35건이 남았다.
- MapSelectionCoreTests는 최소 인원·맵 ID·메타데이터·공개방 자격 규칙을 검증한다.
- MapDataRepositoryTests에 읽기 전용 2.1 변환의 MapId·파일 보존, 읽기 전용 2.0의 임시 MapId 생성 차단을 추가했다.
- Unity 에디터에서 Quantum 맵 에셋 15개의 원본 재변환·베이크 해시 검증을 통과했고 Main·QuantumPlay·MapEditor 씬의 누락 스크립트는 0개였다.
- MapCompletionRepositoryTests는 저장·손상·스키마·현재 리비전 자격과 최초 참가자·이탈 경계를 검증한다. 이 참가자 코어는 과거 Mirror용이며 현재 Quantum 완료 판정은 확정 프레임을 따른다.
- QuantumRoomCreationChecks의 격리된 Play 검사에서 미완료/완료/리비전 변경/확인 불가 상태의 UI·요청 차단, Steam 경계 재검사, 공개방 맵 고정, 저장 맵 최소 인원·해시 변경·선택 뒤 파일 변경 거부를 통과했다. 테스트는 사용자 맵·완료 기록·선택 상태를 보존한다.
- 공개방 UI 연결 후 Unity 6000.6.8f1 Edit Mode 170/170을 다시 통과했다. 지정 SDK Assembly-CSharp 빌드는 오류 0건·패키지 참조 및 기존 API 경고 27건이었다.
- 2026-12-01 공식 맵을 공개방 완료 자격에서 면제했다. 코어 테스트(MapSelectionCore·MapCompletionRepository) 55/55를 별도 .NET 8 프로젝트로 통과했다. QuantumRoomCreationChecks는 미완료 공식 맵 공개방 허용·저장 맵 기준 차단으로 고쳤으나 Unity 컴파일·Play 검사·4개 언어 안내 문구 캡처는 미실행이다.
- 1600×900 영어·한국어·중국어 간체·일본어 공개방 차단 화면을 캡처하고 TMP 잘림 0건을 확인했다. [한국어](Images/public-room-eligibility-ko.png), [영어](Images/public-room-eligibility-en.png).
- 후속 2P 입력 조사에서 에디터 입력 갱신 시점과 배치 키보드 부재를 보완하고 QuantumProductChecks.RunOffline 전체를 통과했다. [원인·입력 회귀 검증](QUANTUM_MIGRATION.md#검증). 실제 Steam 다인 생성·초대·공개 범위 메타데이터와 출시 인증은 미실행이다.

## 다음 작업

- 별도 PC의 Steam 실계정에서 공개방/코드 전용 방 생성·참가와 메타데이터를 검증한다.
