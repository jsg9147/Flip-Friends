# 게임 내 맵 에디터 장치

- 상태: Active
- 범위: 유저가 MapEditor에서 놓는 장치의 저장 형식, 설정, 검증, Quantum 변환. 개발자용 공식 맵 편집기는 [MAP_EDITOR.md](MAP_EDITOR.md)가 담당한다.

## 장치와 설정

정의와 설정 범위는 `Data/MapDeviceCatalog.cs` 한 곳에 있다. 판정 크기도 프리팹이 아니라 여기서 정한다.

| ID | 설정(범위, 기본값) |
|---|---|
| `device.platform.moving` | 길이 1~8(3), 방향, 거리 1~20(4), 속도 1~10(2) |
| `device.platform.falling` | 길이 1~8(3) |
| `device.toggle.block` | 연결 1~9, 시작 상태(켜짐·꺼짐) |
| `device.toggle.button` | 연결 1~9 |
| `device.conveyor` | 길이 1~12(4), 방향(좌우), 연결 0~9(0은 고정 벨트) |
| `device.door` | 길이 1~8(3), 연결 1~9 |
| `device.pad.player`, `device.pad.crate` | 연결 1~9 |
| `obstacle.cannon` | 간격 1~20(4, 0.5초 단위), 사거리 2~40(20), 속도 2~20(10) |
| `device.spike`, `device.bounce` | 없음 |
| `device.spike.moving` | 방향, 거리 1~20(3), 속도 1~10(2) |
| `device.checkpoint` | 순서 1~32(놓을 때 자동 증가) |

- 긴 장치는 놓은 칸이 왼쪽(문은 아래) 끝이다.
- 저장·검증에는 연결 번호를 유지한다. 플레이 중에는 번호와 무관하게 모든 On/Off 버튼과 연결된 전환 블록·벨트가 함께 반전한다. 감지판은 같은 번호의 문만 바꾼다. 문 연결과 버튼 연결의 번호는 서로 독립이다.
- 스프링은 튕김 공과 그림이 같아 넣지 않았다.

## 편집

- 왼쪽 `장치` 탭에서 고르면 오른쪽 `ToolRail/DeviceSettingsPanel`에 설정이 나온다. 놓인 장치를 우클릭하면 그 장치의 설정을 바꾼다. 장치별 마지막 배치 설정을 기억한다.
- 장치 위 숫자는 연결 번호나 체크포인트 순서이고, 선은 이동 경로나 대포 사거리다. 표시는 `MapDeviceDisplay`가 플레이 화면과 같은 재질로 그린다.
- 팔레트 아이콘은 `MapObjectDisplay.RenderIcon`이 찍는다. 이때 씬의 2D 조명이 닿지 않으므로 기본 조명 재질만 `Sprites/Default`로 바꿔 찍는다.

## 저장과 호환

- `PlacedObjectData.device`(`MapDeviceSettings`)에 정수로 저장한다. 0은 장치 기본값이며 벨트의 연결 0만 "없음"이다.
- MapData 버전은 2.2 그대로다. `MapDataJson.Serialize`가 장치 없는 오브젝트의 `device`를 쓰지 않으므로 기존 맵의 JSON과 완료 기록 해시가 바뀌지 않는다. 저장·전송에서 `JsonUtility.ToJson`을 직접 쓰지 않는다.
- 구버전 게임은 장치 맵을 지원하지 않는 항목으로 거부한다. 온라인은 `ff-product-23`으로 구버전과 분리한다.

## 검증과 변환

- `MapDeviceValidator`가 90도 회전·원본 크기, 설정 범위, 짝 없는 연결, 개수(이동·전환 64, 스위치 64, 체크포인트 32), 겹침, 이동 경로를 막는 지형을 거부한다.
- `QuantumMapDeviceConverter`가 장치를 공식 스테이지 원본(`QuantumOfficialStageData`)으로 바꾸고 공식 변환기를 재사용한다. 시뮬레이션 규칙은 추가하지 않았다. 이어진 같은 전환 블록은 하나로 합친다.
- 장치가 있는 맵은 변환·팔레트 헤더 9이고 복귀 경계를 항상 만든다. 장치 ID는 `prefabID@x,y`라 배치 순서가 해시를 바꾸지 않는다.

## 검증 기록

2026-12-16, Unity 6000.6.8f1. Unity 재컴파일 오류 0, Edit Mode 257/257, 새 Play 첫 Main `RunOffline`, `CheckPublished`(공식 맵 해시 불변) 통과.
- 테스트 플레이에 입력을 넣어 확인: 체크포인트 저장과 그 자리 복귀, 가시·이동 가시·대포알 피해, 버튼으로 블록 전환, 벨트, 감지판 2종과 문(상자 감지판은 플레이어에 반응하지 않음), 낙하 발판의 낙하와 복구, 이동 발판 탑승, 튕김 공, 벨트·문을 지난 완주.
- 배치 순서를 뒤집거나 급경사를 섞어도 같은 맵의 해시가 같고, 파일 저장·불러오기 뒤에도 같다.
- 우클릭 선택은 입력 이벤트로, 설정 변경은 버튼 콜백으로 확인했다.
- 미실행: 실제 마우스·패드 수동 조작, 장치 맵의 온라인 전송과 2인 이상 플레이, 별도 빌드, Steam 실계정.

### 2026-12-16 기믹 그림 교체

- 대포·포탄·튕김 공·가시·레이저·가시덤불·체크포인트·전환 블록·표지판·문·감지판·벨트를 숲 그림으로 바꿨다. 교체 방식은 [MAP_EDITOR.md](MAP_EDITOR.md#현재-상태)의 `ForestVisualTheme` 설명을 따른다.
- 벨트 색은 왼쪽이 파랑, 오른쪽이 빨강이다. `Conveyor.controller`는 `Clockwise` 상태가 `Middle CounterClockwise` 클립을 쓰므로 `Forest *.overrideController`는 이름이 반대인 클립끼리 잇는 것이 맞다.
- 점선 테두리(`OnOffLine`)는 옛 그림이다.
- 검증: Edit Mode 257/257, 새 Play 첫 Main `RunOffline` 통과. 공식 맵 34개 해시 일치, `Thorn Garden`은 프리팹 편집 뒤 변환·등록을 하지 않아 불일치. 공식 맵 에디터 5개 맵·플레이 2개 맵·게임 내 에디터 장치 13종을 캡처로 확인했다. 수동 조작·온라인·별도 빌드는 미실행이다.

## 남은 작업

- 연결 번호를 고르지 않고 장치끼리 선으로 잇는 방식은 없다.
- 실행 취소·사각형 채우기는 [MAP_EDITOR.md](MAP_EDITOR.md#남은-작업)를 따른다.
