# 플레이어 애니메이션 상태 동기화

- 상태: Historical (Mirror 경로 제거됨, Quantum 항목은 QUANTUM_MIGRATION.md 기준)
- 문서 정리: 2026-11-08 (실행 검증 날짜는 검증 절 참조)
- 범위: (제거됨) `PlayerStateController`, `PlayerAnimationController`. 플레이어 클립은 `QuantumGameView.playerClips`가 예측 프레임 상태로 샘플한다.
- 2026-11-15 Mirror 제거: 이 문서가 다루던 Mirror 스크립트는 모두 지웠다. Mirror 절은 Historical이며 원본 수치의 근거로만 읽는다. Quantum 항목의 현재 동작·검증은 [QUANTUM_MIGRATION.md](QUANTUM_MIGRATION.md)가 기준이다.

## 현재 상태

- Quantum 구간 운반 대기는 두 대상을 숨기고 프레임 관계를 유지한다. 복귀 시 운동/접촉/Shrink 타이머를 정리하며 버튼 Sprite/남은 쿨다운도 프레임 상태만 표시한다. [장치 구현·검증](Notes/2026-11-08-quantum-devices.md)을 따른다.

- Quantum 복귀 시 Shrink/운반/등반/접촉을 프레임에서 정리하고 복귀 대기 중 표시를 숨긴다. Animator/Unity 콜라이더는 복귀 판정에 사용하지 않는다. [복귀 구현·검증](Notes/2026-11-08-quantum-respawn.md)을 따른다.

- Quantum 제품의 Shrink는30틱과 크기(0.8,0.5)/오프셋(0,-0.25)을 프레임에 저장하고 눌린 Sprite를 표시한다. 기존 Quantum 기본 판정으로 복원하며 Animator/Unity 콜라이더를 판정에 쓰지 않는다. Mirror 애니메이션 경로는 아래와 같이 보존한다. [실제 차이·검증](Notes/2026-11-07-quantum-interactions.md).
- 2026-12-18 몸체와 자식 Face는 별도 SpriteRenderer이며 SortingGroup으로 함께 정렬한다. 몸체 X 스케일로 즉시 반전하고 SlimeGel은 몸색·음영·광택만 처리한다. ForestVisualTheme의 Expressions에 기존 Gemini 원본을 변환한 Assets/02_Sprites/Generated/Gemini/SlimeExpressions.asset의 5개 표정을 연결했다. 두 맵 편집기의 시작점도 같은 웃는 표정을 쓴다.
- Quantum 제품15는 예측 프레임 상태에서 걷기·점프·낙하·등반·피격·Shrink와 대기 Sprite 클립을 샘플한다. 점프·밟힘·도착 효과음은 확정 틱에서 한 번 처리한다. 아래 서버/SyncVar/Animator 설명은 기존 Mirror 경로다.
- 바라보는 방향은 지상·공중 모두 서버가 받은 좌우 입력으로 정하며, 입력이 없으면 유지한다. 피격 시에는 넉백의 X 방향을 바라보고 조작 제한 중에는 입력으로 바뀌지 않는다. 수직 피격은 기존 방향을 유지한다.
- 지속 상태(Idle, Walk, Jump, Climb, ClimbIdle, Carried)는 서버가 `PlayerController2D.UpdatePlayerState`에서 매 틱 이동 결과로 정하고 `PlayerStateController`의 SyncVar로 보낸다. 값이 바뀔 때만 전송되고 늦게 들어온 클라이언트도 현재 값을 받는다.
- 순간 연출(Damaged, Shrink)은 `RpcPlayOneShot`으로 보낸다. SyncVar에 실으면 같은 틱의 다음 상태에 덮여 클라이언트가 놓칠 수 있다. 피격은 `MovementHandler.OnDamaged`가 실제로 피해를 적용했을 때만 보낸다.
- 소유 클라이언트는 이동 계열 상태(Idle, Walk, Jump)를 예측 이동 결과로 직접 계산해 서버 왕복 지연 없이 보여 준다. 등반·운반은 서버 값을 따른다.
- `PlayerAnimator.controller`는 상태 6개(Idle, Walk, Jump, Climb, Shrink, Damaged)만 있고 전이·파라미터가 없다. `PlayerAnimationController`가 상태가 바뀔 때만 `Animator.Play`로 재생한다. ClimbIdle은 Climb 클립을 `animator.speed = 0`으로 멈춘다.
- 1회성 클립은 끝까지(최소 `minOneShotDuration` 0.25초) 재생한 뒤 지속 상태로 돌아간다.
- 피격 시 `Damaged.png` 한 프레임과 함께 로컬 색상을 `흰색 → 원래색 → 흰색 → 원래색`으로 0.08초 간격 점멸한다. 점멸 중 플레이어 색상이 동기화되면 다음 복원 단계부터 최신 색상을 사용하며, 연속 피격·비활성화 시에도 최신 색상으로 복원한다. 조사와 구현 결과는 [`Notes/2026-10-15-player-damage-flash.md`](Notes/2026-10-15-player-damage-flash.md)에 정리했다.
- `NetworkAnimator`는 쓰지 않는다. Shrink 클립이 BoxCollider2D 크기·오프셋을 바꾸므로 Write Defaults는 켜 둔다.
- 공중 상태는 모두 Jump 클립이다. `Falling.anim`은 남아 있지만 컨트롤러에 연결되어 있지 않다.

## 핵심 흐름

```text
[서버] PlayerController2D.UpdatePlayerState → PlayerStateController.ChangeState (SyncVar)
[서버] HandleDamage / OnSteppedByOtherPlayer → PlayerStateController.RpcPlayOneShot
[클라] PlayerAnimationController.Update → PlayerStateController.GetDisplayState → Animator.Play
```

## 검증
- 2026-12-18 표정 분리 후 Unity 6000.6.8f1 재컴파일 성공. 128×128 미리보기에서 몸 단독 및 표정 5종 모두 좌우 거울상 오차 0픽셀. ApplyPose 호출로 깜빡임·이동·상승·낙하·등반 시 숨김·피격·축소·대기 복귀를 확인했다. SDK 빌드는 아래와 같은 Quantum 편집기 참조 오류 3건으로 실패했다.
- 2026-12-18 Unity 6000.6.8f1 재컴파일 성공. 128×128 미리보기에서 같은 기본 스프라이트와 재질로 좌우를 렌더링해 거울상과 비교한 결과 flipX는 2,028픽셀, X 스케일 반전은 0픽셀이 달랐다. 별도 SDK 빌드는 Quantum.Unity.Editor의 StandardUpgrader·MaterialUpgrader 참조 오류 3건으로 실패했다.

- 2026-12-18 Unity 6000.6.8f1 재컴파일 오류 0건. 덩굴 전망대 오프라인 2인에서 왼쪽·오른쪽을 볼 때 눈 위치가 반전되는 것과 로프 등반 중 뒷모습을 캡처로 확인했다([캡처](Images/slime-facing-climb.png)). 이 캡처는 즉시 반전 적용 전이다.
- Quantum Shrink 판정·운반/복귀 대기 표시와 재생/Photon 결과는 [공통 검증](QUANTUM_MIGRATION.md#검증)을 따른다. 제품15의 4인 Main에서 카메라 범위와 동일 확정 틱 효과음 재처리 차단을 검사했다. [실행 범위](Notes/2026-11-09-quantum-multiplayer.md).
- Mirror: 피격 점멸의 최신 색상 복원·비활성화 정리·1인 이동/등반/피격/밟힘/운반을 확인했다. [측정·재현](Notes/2026-10-15-player-damage-flash.md).
- 실제 다인 애니메이션·피격 색상/방향 동기화는 미검증이다. 이전 세부 측정과 빌드 기록은 [과거 상세 검증](Notes/2026-11-08-documentation-reference-history.md)에 보존한다.

## 남은 작업

- 2인 이상 동기화 수동 검증.

## 다음 작업

- 실제 플레이에서 짧은 좌우 교대 입력과 점프 중 방향 전환의 체감을 확인한다.

- 실제 게임 화면에서 서로 다른 플레이어 색상과 2인 이상 환경의 피격 점멸을 수동 검증한다.
