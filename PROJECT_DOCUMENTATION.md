# Flip Friends 문서 진입점

## 목적

이 문서는 저장소 문서의 단일 라우터다. 프로젝트 전체 설명을 복제하지 않고, 작업에 필요한 최소 문서만 찾게 한다.

## 항상 적용하는 기준

1. 저장소 규칙은 Claude는 `CLAUDE.md`, Codex·Antigravity는 `AGENTS.md`를 기준으로 한다. 폴더별 규칙은 `.claude/rules/`에 있다.
2. 작업을 시작할 때 아래 표에서 해당 영역의 문서만 추가로 읽는다.
3. 코드·씬·Inspector가 문서와 다르면 실제 구현을 우선하고 같은 작업에서 문서를 수정한다.
4. 현재 구현은 코드와 `Active` 기능 문서를 기준으로 한다. `Draft`는 미완료 설계, `Historical`은 과거 조사·측정 근거이며 현재 결함이나 새 검증 통과로 해석하지 않는다.
5. 작업 완료 시 해당 영역 문서의 `현재 상태`, `검증`, `다음 작업`만 갱신한다. 날짜별 상세 작업 일지는 Git 기록에 맡긴다.

## 작업별 문서 경로

| 작업 종류 | 필수 문서 | 선택적으로 확인할 항목 |
|---|---|---|
| 저장소 공통 규칙, 코딩 스타일, 빌드 | `CLAUDE.md` | 없음 |
| 네트워크, Quantum 시뮬레이션, 씬 전환 | `.claude/rules/network.md`, `Docs/QUANTUM_MIGRATION.md` | 커스텀 맵 흐름은 `Docs/CUSTOM_MAP_NETWORK.md` |
| Quantum 전환·다음 구현 묶음 | `Docs/QUANTUM_MIGRATION.md`, `Docs/NEXT_SESSION.md` | 실제 수정 영역 문서만 추가하며 Notes는 관련 규칙/측정이 필요할 때만 읽는다 |
| Steam 구매 인증·온라인 접속 보호 | `Docs/QUANTUM_SECURITY.md`, `Docs/QUANTUM_MIGRATION.md` | 보안 문서는 Draft이며 출시 인증 검증은 미완료 |
| 플레이어 이동·들기·던지기·애니메이션 | `.claude/rules/network.md`와 `Docs/QUANTUM_MIGRATION.md` | Mirror 시절 원본 근거는 `Docs/PLAYER_MOVEMENT_SYNC.md`·`Docs/PLAYER_ANIMATION.md`(Historical) |
| 장애물, 스위치, 공식 스테이지 작성, 레이어·태그 | `.claude/rules/gameplay.md`와 `Docs/QUANTUM_MIGRATION.md` | 원본 장치 수치는 `Docs/Notes/2026-11-15-mirror-device-values.md`, 과거 동작은 `Docs/STAGE_COMPONENTS.md`(Historical) |
| UI, 화면 전환, 설정 | `.claude/rules/ui.md`와 `Docs/UI_REBUILD.md` | 색·글꼴·크기·포커스 표시나 이미지 생성 지시는 `Docs/UI_STYLE.md` |
| 맵 에디터, 저장소, 팔레트, 검증 | `.claude/rules/map-editor.md`와 `Docs/MAP_EDITOR.md` | 장치는 `Docs/MAP_EDITOR_DEVICES.md`, 커스텀 맵 전송도 바꾸면 `Docs/CUSTOM_MAP_NETWORK.md` |
| 최소 인원, 맵 완료 기록, 공개방 자격 코어 | `Docs/MAP_SELECTION_SYSTEM.md` | Quantum 경로와 저장 형식은 `Docs/CUSTOM_MAP_NETWORK.md`, `Docs/MAP_EDITOR.md` |
| 로비 맵 선택, 자동 공유, MapId, 세션 캐시, 런타임 맵 생성 | `Docs/CUSTOM_MAP_NETWORK.md` | 에디터 데이터 형식도 바꾸면 `Docs/MAP_EDITOR.md` |
| 체험판 맵·빌드 | `Docs/DEMO_BUILD.md` | 맵 프리팹을 고치면 `.claude/rules/gameplay.md` |
| Main 메뉴, Steam 로비 | `Docs/UI_REBUILD.md` | 로비·맵 공유 흐름을 바꾸면 `Docs/CUSTOM_MAP_NETWORK.md` |
| 오프라인·온라인 준비 UI 재설계, 세션별 구현 재개 | `Docs/UI_PLAY_REDESIGN.md`, `Docs/UI_REBUILD.md` | 스타일은 `Docs/UI_STYLE.md`, 온라인 맵 선택은 `Docs/CUSTOM_MAP_NETWORK.md` |
| 다음에 할 작업 고르기, 세션 인계 | `Docs/NEXT_SESSION.md`(있을 때), 없으면 각 기능 문서의 `다음 작업` | 고른 항목이 속한 기능 문서 |
| 테스트 추가 또는 실패 조사 | `.claude/rules/tests.md`와 대상 기능 문서의 `검증` 절 | `Assets/Tests`와 Unity Console |

두 영역 이상에 걸친 작업은 해당 문서를 모두 읽되, 관련 없는 문서는 읽지 않는다.

## 활성 문서

| 문서 | 상태 | 책임 |
|---|---|---|
| `CLAUDE.md` | Active | Claude가 매 세션 읽는 저장소 공통 규칙 |
| `.claude/rules/*.md` | Active | 해당 폴더의 파일을 열 때만 읽히는 폴더별 규칙 |
| `AGENTS.md` | Active | Codex·Antigravity 공용 진입 문서. 내용은 `CLAUDE.md`와 `.claude/rules/`를 가리킨다 |
| `Docs/MAP_EDITOR.md` | Active | 맵 제작·저장·검증의 현재 상태 |
| `Docs/MAP_EDITOR_DEVICES.md` | Active | 게임 내 맵 에디터 장치의 설정·저장·변환 |
| `Docs/MAP_SELECTION_SYSTEM.md` | Active | Quantum 최소 인원·완료 기록과 공개방 자격 코어 |
| `Docs/DEMO_BUILD.md` | Active | 체험판 맵 5개의 구성과 본편 콘텐츠를 뺀 빌드 |
| `Docs/CUSTOM_MAP_NETWORK.md` | Active | 커스텀 맵 로비 선택·자동 공유·런타임 생성 |
| `Docs/UI_REBUILD.md` | Active | Main 메뉴/UI 교체 진행 상태 |
| `Docs/UI_PLAY_REDESIGN.md` | Draft | 오프라인·온라인 화면 분리 설계, 단계별 이관과 재개 기준 |
| `Docs/UI_STYLE.md` | Active | UI 색·글꼴·글자 크기·여백·포커스 표시와 이미지 생성 기준 |
| `Docs/PLAYER_ANIMATION.md` | Historical | Mirror 플레이어 상태 동기화와 애니메이션 재생(제거됨) |
| `Docs/PLAYER_MOVEMENT_SYNC.md` | Historical | Mirror 이동 예측·운반·던지기 동기화(제거됨). Quantum 이식 기록 일부 포함 |
| `Docs/STAGE_COMPONENTS.md` | Historical | Mirror 기본 스테이지 장치·On/Off 동기화(제거됨). Quantum 이식 기록 일부 포함 |
| `Docs/QUANTUM_SECURITY.md` | Draft | Quantum 전환 시 Steam 인증·소유권·온라인 보호 설계와 미실행 검증 |
| `Docs/QUANTUM_MIGRATION.md` | Active | Quantum SDK·독립 이동 테스트·입력 재생·인증 경계와 외부 차단 항목 |
| `Docs/NEXT_SESSION.md` | Active | 현재 기준선·우선순위·전체 전환 순서와 외부 조건 |
| `Docs/Notes/*.md` | Historical / 개별 표기 | 1회성 조사·실패·측정·분리된 과거 검증. 기능 문서의 링크로 필요할 때만 읽는다 |

## 문서 갱신 형식

기능 문서는 다음 구조를 유지한다.

- `상태`: Active, Draft, Superseded, Historical 중 하나
- `현재 상태`: 지금 코드가 실제로 보장하는 것
- `핵심 흐름`: 파일과 책임의 짧은 연결
- `검증`: 자동 검증, 수동 검증, 환경 제약
- `남은 작업`: 아직 구현되지 않은 항목만 기록
- `다음 작업`: 다음 세션에서 가장 먼저 할 한 가지

새 문서는 기존 활성 문서로 표현할 수 없는 독립 기능 영역에만 만든다. 새 활성 문서를 추가하면 이 파일의 라우팅 표와 활성 문서 표를 동시에 갱신한다.

## 폐기 정책

- 완료된 실행 프롬프트는 결과가 기능 문서에 반영된 뒤 삭제한다.
- 새 문서로 완전히 대체된 계획서와 로드맵은 삭제한다.
- 과거 결정이 현재 코드 이해에 반드시 필요하면 기능 문서에 한두 문장으로 남긴다.
- vendor 및 패키지 README·LICENSE는 이 체계의 관리 대상이 아니며 삭제하지 않는다.

## 기록 분류

새로 기록할 것이 생기면 아래 순서로 위치를 정한다. 지침 파일이 길어지면 규칙이 묻혀 지켜지지 않는다.

1. 모든 폴더에 해당하는 규칙인가 → `CLAUDE.md` (120줄 상한)
2. 특정 폴더에서만 쓰는 규칙인가 → `.claude/rules/<주제>.md`에 `paths` 프런트매터와 함께 (각 60줄 상한)
3. 지금 구현이 보장하는 것인가 → 해당 `Docs/<기능>.md`의 `현재 상태`·`검증` (100줄 상한)
4. 다음에 할 일인가 → `Docs/NEXT_SESSION.md` 또는 기능 문서의 `다음 작업`
5. 위 어디에도 안 맞는 1회성 조사·측정값인가 → `Docs/Notes/<날짜>-<주제>.md`
6. 단지 무엇을 바꿨는지인가 → Git 커밋 메시지. 문서에 적지 않는다
