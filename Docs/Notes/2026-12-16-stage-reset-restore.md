# 공식 맵 추락 구간 판정 복구

- 원인: 원본(Mirror) 맵의 `Reset` 태그 타일맵에는 활성 트리거가 있었지만 공식 맵으로 이식할 때 빠져 그림만 남았다. `Conveyor Fortress`는 먼저 고쳤고 나머지 5개를 같은 방식으로 복구했다.
- 원본 규칙: 닿은 플레이어만 자기 저장 지점(없으면 시작점)으로 돌아가고, 바닥에 놓인 상자는 반응하지 않는다. `QuantumStageReset`은 목적지가 고정이라 타일맵을 구간별로 나눴다. 저장 지점을 지난 뒤 앞 구간으로 되돌아가 떨어지면 원본과 달리 그 구간의 목적지로 간다.

| 맵 | 구간(칸) → 목적지 |
|---|---|
| Belt Control Room | y10 → `Point (0)`, y-1 → `Point (1)` |
| Giant Machine | 양쪽 벽 → `1P Spawn` (맵 안에 저장 지점 없음) |
| Rewind Tower | x13~33 → `1P Spawn`, x41~128 → `Point (0)` |
| Ropes Under Fire | `ResetTile` → `Point (0)`, `New ResetTile` → `Point (1)` |
| Shifting Maze | x13~42 → `1P Spawn`, x53~85 → `Point (0)`, 오른쪽 위 → `Point (1)`, 오른쪽 아래 → `Point (2)` |

- Belt Control Room의 (87,6)은 대포 받침인데 `ResetTile`에 들어가 있어 `Ground`로 옮겼다.
- 작업 당시 작업 폴더의 본편 목록(22~27 재편, 별도 작업)에는 이 5개 맵이 없다. `QuantumOfficialStageWriter.Write`는 목록에 없는 맵을 자동으로 추가하므로 재등록 뒤 목록을 원래대로 되돌렸다.
- 검증: 오프라인 실제 실행에서 구간을 8칸 간격으로 84회 접촉해 83회 목적지로 복귀했다. 나머지 1회(Rewind Tower (57,-2))는 위를 막은 켜진 전환 벽에 시험 위치가 걸렸다. 공식 맵 34개 해시 일치(`Thorn Garden`은 미등록 편집). 수동 조작과 다인 플레이는 미실행이다.
- 미해결: `Rewind Tower`의 도착 지점 (19.61, 44.48)은 맵 천장(y 24)보다 위에 있다.
