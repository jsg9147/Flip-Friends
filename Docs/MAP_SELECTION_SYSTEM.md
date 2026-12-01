# 맵 선택 및 완료 기록

- 상태: Active (Quantum 통합, Mirror 전용 UI 폐기)

## 현재 상태

- 맵 선택은 기존 Quantum 공식·저장 맵 선택 화면을 사용한다. 제거된 GameRoom·Mirror 매니저와 21개 원본 프리팹 카탈로그를 런타임에 복원하지 않는다.
- MapData 2.2에 최소 클리어 인원 1~4명을 저장한다. 2.0·2.1 로컬 맵은 1명으로 마이그레이션하며 2.1의 MapId를 보존한다. 읽기 전용 로컬 목록은 원본 파일을 덮어쓰지 않는다.
- 저장 맵 최소 인원을 오프라인 준비, 온라인 로비 상태와 시작 직전 콘텐츠 검증에 적용한다. 에디터의 1인 테스트 플레이는 예외다.
- 배포된 2.1 Quantum 사용례 원본은 기존 스키마와 베이크 해시로 계속 검증한다. 새 저장 맵의 최소 인원은 콘텐츠 합의 해시에 포함한다. 온라인 버전은 ff-product-18이다.
- Quantum 확정 프레임에서 전원 완료가 확인되면 시작한 세션의 맵을 기록한다. 공식 맵은 official.<StageId>와 CompletionRevision, 저장 맵은 MapId와 정규 JSON SHA-256 해시로 구분한다. 에디터 테스트와 개발 대기실은 기록하지 않는다.
- 완료 기록 저장소는 Progress/map-completions.json을 사용한다. 원자적 교체, 저장 실패 시 메모리 복원, 손상 파일 격리와 미지원 스키마 보존을 유지한다.
- RoomCreationRules·필터·완료 자격 판단 코어와 테스트를 보존했다. 현재 Quantum 친구/코드 로비에는 공개방 선택 UI가 없어 공개방 자격 제한을 연결하지 않았다. 과거 Mirror 공개방 UI와 씬 빌더는 통합 대상에서 제외했다.

## 검증

- 병합 작업 트리에서 Unity 6000.6.8f1 Edit Mode 170/170 통과(실패·건너뜀 0), Unity C# 컴파일 오류 0건. 지정 6000.6.3f1 SDK의 Assembly-CSharp 빌드도 오류 0건이며 패키지 참조·기존 API 경고 35건이 남았다.
- MapSelectionCoreTests는 최소 인원·맵 ID·메타데이터·공개방 자격 규칙을 검증한다.
- MapDataRepositoryTests에 읽기 전용 2.1 변환의 MapId·파일 보존, 읽기 전용 2.0의 임시 MapId 생성 차단을 추가했다.
- Unity 에디터에서 Quantum 맵 에셋 15개의 원본 재변환·베이크 해시 검증을 통과했고 Main·QuantumPlay·MapEditor 씬의 누락 스크립트는 0개였다.
- MapCompletionRepositoryTests는 저장·손상·스키마·현재 리비전 자격과 최초 참가자·이탈 경계를 검증한다. 이 참가자 코어는 과거 Mirror용이며 현재 Quantum 완료 판정은 확정 프레임을 따른다.
- 실제 Steam 다인 플레이·UI 캡처·재시작 후 완료 표시와 출시 인증은 이번 병합에서 검증하지 않았다.

## 다음 작업

- Quantum 맵 목록의 완료 표시와 공개방 생성 UI가 필요하면 보존한 자격 판단 코어를 연결하고 Steam 실계정 흐름을 검증한다.
