# 대기실 이름 추종과 이동 표시 확인

- 상태: Historical (2026-11-18 실행 기록)
- 범위: Quantum 대기실 표시와 동일 PC 개발 Photon 검증. 게임 규칙·콘텐츠 합의는 바꾸지 않았다.

## 확인한 원인과 현재 표시

- 이름은 대기실 경계 안으로 제한하고 다른 이름을 피하던 보정 때문에 벽에서 캐릭터와 분리되거나 플레이어별 높이가 달라졌다. 해당 보정을 제거했다. 이름은 겹침을 허용하며 캐릭터 중심에서 같은 높이 간격으로 이동한다.
- 대기실은 Update에서 현재 예측 위치를 그대로 그려 QuantumRunnerBehaviour.Update보다 먼저 표시될 수 있었다. LateUpdate에서 이전·현재 예측 위치를 SDK InterpolationFactor로 보간한다. 이름과 몸체는 같은 표시 좌표를 사용한다.
- 가상 키보드 검사 후 UI PlayerInput에 원래 키보드가 연결되지 않는 검사 정리 문제도 수정했다. 벽 이름 검사는 운반 검사와 분리해 서로의 캐릭터 위치에 영향을 주지 않게 했다.

## 실제 통과한 검증

- 지정 dotnet SDK 빌드와 Unity 재컴파일 오류 0. 런타임 수정이 반영된 Windows 개발·일반 빌드 모두 Succeeded, 오류 0.
- 새 Main Play의 첫 검사 QuantumProductChecks.RunOffline 통과, 해당 실행 중 Unity 오류 0 (`Logs/QuantumProductOffline.txt`, 08:20:33).
- 이어서 QuantumLobbyChecks.RunDevelopment 통과 (`Logs/QuantumDevelopmentLobbyChecks.txt`, 08:21:16). 실제 Photon 코드 참가·늦은 입장·4인 표시·이동/점프/운반/던지기·양쪽 운반 이탈 정리·준비·권한·미리보기·공식/미보유 저장 맵 시작과 복귀를 포함한다. 별도 마지막 단계에서 두 캐릭터를 양쪽 벽으로 이동시켜 이름의 가로 추종과 동일 높이 간격을 확인했다.
- 에디터 단독 Photon 대기실에서 InputSource로 방향을 120틱마다 바꾸며 Canvas.willRenderCanvases에서 렌더 프레임을 수집했다. 시작 10프레임은 제외했다. SDK 보간 좌표와 실제 Image 좌표의 최대 차이는 두 설정 모두 출력 정밀도 기준 0px였다.
- 60fps: 1,500프레임, 이동 표본 843개, 이동 중 정지/10px 초과 튐 0개. 중앙값 16.664ms, 95백분위 17.147ms, 최대 23.256ms (`Logs/WaitingRoomStutterAfter.csv`, `.txt`).
- 120fps, VSync 0: 1,500프레임, 이동 표본 714개, 이동 중 정지/10px 초과 튐 0개. 중앙값 8.329ms, 95백분위 8.889ms, 최대 17.023ms (`Logs/WaitingRoomStutterAfter120Hz.csv`, `.txt`). 입력 소스·프레임 제한·VSync는 측정 후 복원했다.
- Windows 개발 실행 파일은 실제 Main 버튼으로 방을 만들고 대기실·메뉴를 표시했다. 별도 WindowsPlayer에 연결한 CPU Profiler의 대기 중 정지 상태 표본 501개는 중앙값 10.000ms, 95백분위 10.115ms, 최대 12.384ms였으며 100ms 초과는 0개였다 (`Logs/WaitingRoomWindowsProfile.txt`). CPU 프레임 수치이며 이동 중 화면 지연의 검증으로 확대하지 않는다. 검사 후 Windows 창과 Profiler를 닫았다.

## 해석과 남은 확인

- 최초 에디터 이동 측정에서는 약 2초마다 254~267ms의 지연을 관측했다. 그러나 런타임 수정 적용 전 재측정에서도 큰 지연은 재현되지 않았다(최대 60.921ms). 따라서 최초의 큰 지연이 위치 보간 수정으로 해결됐다는 인과 관계는 입증하지 못했다.
- CPU 프로파일에서 PlayerLoop는 약 1ms였고 상대적으로 긴 구간은 EditorLoop였으나, 최초 250ms 지연의 원인을 확정할 증거는 확보하지 못했다. 동일 조건에서 재발하면 렌더 지연과 EditorLoop·GPU 대기 시간을 함께 수집한다.
- 실제 두 사람의 연속 키 입력, 다른 PC, Steam 실계정은 이번 표시 수정에서 검증하지 않았다. Photon 자동 검사는 동일 PC 여러 실제 연결과 스크립트 입력이며 Windows CPU 측정은 단독 정지 상태다.
