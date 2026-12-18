using System;
using System.Globalization;
using System.Linq;
using FlipFriends.Maps;
using Quantum;

namespace FlipFriends.Network
{
    public static class QuantumGameContent
    {
        public const string NetworkVersion = "ff-product-25";
        // 체험판과 본편은 맵 구성이 달라 같은 Photon 앱을 쓰더라도 서로 만나지 않게 나눈다.
        internal static string ClientVersion => DemoBuild.IsActive ? NetworkVersion + "-demo" : NetworkVersion;
        public const string MotionRules = "이동장치2;속도상한30;FP60Hz;원본50Hz지속시간;이징표256;Player승객원자이동;점프분리;느슨한상자운반없음;장애시위상대기;감지12틱;복귀운반없음;리셋세대;접촉엣지;FP랜덤1회;경로회전표;이동뒤피격;이동스위치;머리재접촉10틱;연속접촉쿨다운;맵전체버튼동시한번;최단자동주기공유;자동수동홀짝;다중문접촉OR;전환타일맵;활성화원자점유대기;승객연쇄밀기";
        public const string LauncherRules = "발사2;진입엣지;원/Box/볼록Poly;이동회전추종;위치방향정규화;바운스20;스프링50;속도덮어쓰기;운반로프스무딩타이머유지;ID순마지막;피격뒤;복귀초기화;상자제외";
        public const string MovementRules = "이동2;60Hz;걷기4;달리기5.5;SmoothDamp0.4;반전0.7;중력44;점프13.2;최소sqrt105.6;달리기추가2;해제컷;로프18틱;Unity씬수동";
        public const string ConveyorRules = "벨트1;고체발판판정;고정=속도0발판;외부속도±1/초가속;지면감쇠5;공중감쇠1;50Hz틱가산;위아래접촉;오른쪽벨트우선;플레이어전용;상자고체외부속도없음;운반·던지기·복귀초기화;피격·발사유지;발판운반뒤속도;지형그룹적용상태추종;벨트전용그룹홀짝";
        public const string CannonRules = "대포1;FP틱발사지연+k간격;누적오차없음;틱당최대1발;초당속도×DeltaTime;중력없음;지형플레이어상자통과;맞혀도유지;발사점거리초과;6틱검사;이전틱위치제거;생성틱판정제외;탄→플레이어정규화;정적트랩뒤발사틱·대포ID순첫탄;몸체정적트랩;동시128상한;도착뒤정지;복귀무관";
        public const string OneWayRules = "일방2;윗변선분;아래방향만차단;이동전발≥윗변;위·옆통과;플레이어·상자·운반물;이동발판윗변추종;내려가기없음";
        public const string HazardRules = "피격1;정적트랩Box/볼록Poly;이동뒤판정;넉백20x20;지정방향비정규화;위치방향정규화;무적60;조작60;로프차단60;들림제외틱시작;운반자넉백방향내려놓기;ID순첫트랩;복귀초기화;상자피격없음";
        public const int MaxPlayers = RuntimeConfig.FlipFriendsMaxPlayers;

        public static QuantumMapConversion Prepare(IQuantumMapContent map, RuntimeConfig config)
        {
            if (map == null) throw new InvalidOperationException("지원 맵을 선택하세요.");
            if (map.MinimumPlayers < 1 || map.MinimumPlayers > MaxPlayers ||
                config.FlipFriendsPlayerCount < map.MinimumPlayers || config.FlipFriendsPlayerCount > MaxPlayers)
                throw new InvalidOperationException($"이 맵은 {map.MinimumPlayers}~{MaxPlayers}명이 필요합니다 (현재 {config.FlipFriendsPlayerCount}명).");
            ApplySimulationConfig(config);
            var conversion = map.ValidateAndApply(config);
            if (conversion.Goals.Count == 0) throw new InvalidOperationException("도착점이 없습니다.");
            map.ApplyRespawn(config, conversion);
            ApplyGoals(config, conversion);
            AppendProductAgreement(config, conversion, map.MinimumPlayers);
            return conversion;
        }

        internal static void AppendProductAgreement(RuntimeConfig config, QuantumMapConversion conversion, int minimumPlayers)
        {
            var goals = string.Join(";", conversion.Goals.Select(box => string.Join(",", new[]
            {
                box.Center.X.RawValue, box.Center.Y.RawValue, box.Size.X.RawValue, box.Size.Y.RawValue
            }.Select(value => value.ToString(CultureInfo.InvariantCulture)))));
            config.CustomMapAgreement += ":제품16:" + QuantumMapConverter.Hash(FormattableString.Invariant($"지형6;FP윤곽;미세단차8raw;벽미세기울기수직;플레이어경사30접선FP;급경사법선점프미끄럼;상자경사45;공식1;Reset조각합집합;장치5;CP단조증가;구간운반원자대기;소환진입성공쿨다운;안전점유;복귀4;리셋상승엣지;들림무시;FP경계={config.FallMinX.RawValue},{config.FallMaxX.RawValue},{config.FallMinY.RawValue};여백10;위쪽제외;점유대기;복귀틱입력차단;") + MovementRules + ";상호작용3;밟기13.2x1.2;밀림0.5;차단18/9;축소30;운반0.95;탈출90/15;해제9;던지기7/12/24;상자6/6/9.8/1.5;놓기앞/위/몸/실패유지;PlayerRef순;최대4인;시작점옆칸;위입력도착;" + HazardRules + ";" + LauncherRules + ";" + MotionRules + ";" + ConveyorRules + ";" + CannonRules + ";" + OneWayRules + FormattableString.Invariant($";최소={minimumPlayers};참가={config.FlipFriendsPlayerCount};") + goals);
        }

        internal static void ApplySimulationConfig(RuntimeConfig config)
        {
            var simulation = UnityEngine.Resources.Load<SimulationConfig>("FlipFriendsProductSimulationConfig");
            if (simulation == null || simulation.AutoLoadSceneFromMap != SimulationConfig.AutoLoadSceneFromMapMode.Disabled)
                throw new InvalidOperationException("제품 Quantum 씬 수명 설정이 없거나 자동 씬 로딩이 활성화되어 있습니다.");
            config.SimulationConfig = simulation;
        }

        internal static void ApplyGoals(RuntimeConfig config, QuantumMapConversion conversion)
        {
            config.EnableGoals = true;
            config.GoalCenters = conversion.Goals.Select(box => box.Center).ToArray();
            config.GoalSizes = conversion.Goals.Select(box => box.Size).ToArray();
        }
    }
}
