using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using Photon.Deterministic;
using UnityEngine;

namespace FlipFriends.Maps
{
    public sealed class QuantumMapConversion
    {
        public readonly List<QuantumMapBox> Boxes = new();
        public readonly List<QuantumMapBox> Ropes = new();
        public readonly List<QuantumMapBox> Goals = new();
        public readonly List<QuantumMapBox> MovableBoxes = new();
        // 한 칸보다 작은 부분 지형. 판정은 Boxes(또는 윤곽)에 들어가고, 표시는 칸 타일 대신 원본 스프라이트로 그린다.
        public readonly List<QuantumMapBox> PieceBoxes = new();
        public readonly List<QuantumTerrainPieceVisual> PieceVisuals = new();
        // 부분 지형을 뺀 표시용 윤곽. 부분 지형이 섞이면 칸 모양 추정이 틀어지므로 타일 표시에는 이쪽을 쓴다.
        public Quantum.FlipFriendsTerrainContour[] DisplayContours;
        public int MinimumPlayers = 1;
        public string MapId;
        public bool HasRespawn;
        public bool HasDevices;
        // 게임 내 맵 에디터 장치가 있는 맵. HasDevices는 공식·사용례 맵의 구간 장치만 뜻한다.
        public bool HasMapDevices;
        public bool HasTerrain;
        public bool HasSlopes;
        internal bool HasSlopePieces;
        public Quantum.FlipFriendsTerrainContour[] TerrainContours;
        public Quantum.FlipFriendsTerrainContour[] BoxOnlyTerrain;
        public readonly List<Quantum.FlipFriendsDeviceConfig> Devices = new();
        public readonly List<QuantumDeviceSource> DeviceVisuals = new();
        public readonly List<Quantum.FlipFriendsTrapConfig> Traps = new();
        public readonly List<QuantumTrapSource> TrapVisuals = new();
        public readonly List<Quantum.FlipFriendsLauncherConfig> Launchers = new();
        public readonly List<QuantumLauncherSource> LauncherVisuals = new();
        public readonly List<Quantum.FlipFriendsMotionConfig> Motions = new();
        public readonly List<Quantum.FlipFriendsMotionResetConfig> MotionResets = new();
        public readonly List<Quantum.FlipFriendsStageSwitchConfig> StageSwitches = new();
        public readonly List<QuantumStageSwitchSource> StageSwitchVisuals = new();
        public readonly List<Quantum.FlipFriendsConveyorConfig> Conveyors = new();
        public readonly List<QuantumMotionSource> MotionVisuals = new();
        public readonly List<QuantumMotionResetSource> MotionResetVisuals = new();
        public readonly List<Quantum.FlipFriendsCannonConfig> Cannons = new();
        public readonly List<QuantumCannonSource> CannonVisuals = new();
        public readonly List<Quantum.FlipFriendsOneWayConfig> OneWays = new();
        public readonly List<QuantumOneWaySource> OneWayVisuals = new();
        public FP MinX, MaxX, MinY;
        public int Version => HasMapDevices ? QuantumMapConverter.DeviceVersion : HasSlopePieces || OneWays.Count > 0 ? 8 :
            HasSlopes ? 7 : HasTerrain ? 6 : HasDevices ? 5 : HasRespawn ? 4 : MovableBoxes.Count > 0 ? 3 : 2;
        public readonly List<FPVector2> Spawns = new();
        public string CanonicalContent;
        public string ContentHash => QuantumMapConverter.Hash(CanonicalContent);

        public void ApplyTo(Quantum.RuntimeConfig config, Quantum.Map map, string agreement)
        {
            config.Map = map;
            config.CustomMapAgreement = agreement;
            config.CustomMapSpawns = Spawns.ToArray();
            config.CustomMapRopeCenters = Ropes.Select(rope => rope.Center).ToArray();
            config.CustomMapRopeSizes = Ropes.Select(rope => rope.Size).ToArray();
            config.BoxCenters = MovableBoxes.Select(box => box.Center).ToArray();
            config.BoxSizes = MovableBoxes.Select(box => box.Size).ToArray();
            config.Devices = Devices.ToArray();
            config.TerrainContours = TerrainContours;
            config.BoxOnlyTerrain = BoxOnlyTerrain;
            config.Traps = Traps.ToArray();
            config.Launchers = Launchers.ToArray();
            config.Motions = Motions.ToArray();
            config.MotionResets = MotionResets.ToArray();
            config.StageSwitches = StageSwitches.ToArray();
            config.Conveyors = Conveyors.ToArray();
            LinkStageSwitches(config);
            config.Cannons = Cannons.ToArray();
            config.OneWays = OneWays.ToArray();
        }

        // 저장된 연결과 해시는 보존하고, 플레이용 복사본에서만 On/Off 장치를 한 그룹으로 묶는다.
        private static void LinkStageSwitches(Quantum.RuntimeConfig config)
        {
            var groups = new HashSet<string>(StringComparer.Ordinal);
            foreach (var button in config.StageSwitches)
            {
                if (button.IsDoor) continue;
                groups.Add(button.Target >= 0 ? config.Motions[button.Target].ToggleGroup
                    : config.Conveyors[button.ConveyorAnchor].Group);
            }
            if (groups.Count < 2) return;

            int terrain = Array.FindIndex(config.Motions, m => m.Kind == 4 && groups.Contains(m.ToggleGroup));
            int belt = Array.FindIndex(config.Conveyors, b => groups.Contains(b.Group));
            string group = terrain >= 0 ? config.Motions[terrain].ToggleGroup : config.Conveyors[belt].Group;
            // 혼합 장치가 여러 개면 가장 짧은 자동 주기를 공유한다.
            int period = 0;
            void IncludePeriod(int ticks)
            {
                if (ticks > 0 && (period == 0 || ticks < period)) period = ticks;
            }
            foreach (var part in config.Motions)
                if (part.Kind == 4 && groups.Contains(part.ToggleGroup)) IncludePeriod(part.ToggleTicks);
            foreach (var conveyor in config.Conveyors)
                if (groups.Contains(conveyor.Group)) IncludePeriod(conveyor.GroupTicks);

            for (int i = 0; i < config.Motions.Length; i++)
            {
                ref var part = ref config.Motions[i];
                if (part.Kind != 4 || !groups.Contains(part.ToggleGroup)) continue;
                part.ToggleGroup = group;
                part.ToggleTicks = period;
            }
            for (int i = 0; i < config.Conveyors.Length; i++)
            {
                ref var conveyor = ref config.Conveyors[i];
                if (!groups.Contains(conveyor.Group)) continue;
                conveyor.Group = group;
                conveyor.GroupTicks = period;
                conveyor.TerrainAnchor = terrain;
                conveyor.BeltAnchor = terrain < 0 ? belt : -1;
            }
            for (int i = 0; i < config.StageSwitches.Length; i++)
            {
                ref var button = ref config.StageSwitches[i];
                if (button.IsDoor) continue;
                button.Target = terrain;
                button.ConveyorAnchor = terrain < 0 ? belt : -1;
            }
        }

        public void ApplyFallBoundary(Quantum.RuntimeConfig config)
        {
            config.EnableRespawn = true;
            config.FallMinX = MinX; config.FallMaxX = MaxX; config.FallMinY = MinY;
        }
    }

    [Serializable]
    public struct QuantumMapBox
    {
        public FPVector2 Center;
        public FPVector2 Size;
    }

    public struct QuantumTerrainPieceVisual
    {
        public Sprite Sprite;
        public Vector2 Position;
        public float Rotation;
        public Vector2 Scale;
    }

    public static class QuantumMapConverter
    {
        public const int ConversionVersion = 5;
        public const int PaletteVersion = 5;
        internal const int DeviceVersion = 9;
        // 표시·판정 형상만 가진 Quantum·MapEditor 팔레트. 런타임 동작은 Quantum 시뮬레이션이 맡는다.
        public const string PaletteAssetPath = "Assets/07_ScriptableObject/QuantumMapEditorPalette.asset";
        public const string Ground = "terrain.ground.basic";
        public const string SlopeWide = "terrain.slope.gentle";
        // 플레이어 등반 한계(30도)보다 가팔라 걸어 오를 수 없고 미끄러져 내려오는 벽 용도다.
        public const string SlopeSteep = "terrain.slope.45";
        public const string SlopeGentleLower = "terrain.slope.gentle.lower";
        public const string SlopeGentleUpper = "terrain.slope.gentle.upper";
        private const string OneWayPrefix = "terrain.oneway.";
        private const int MaxOneWays = 256;
        public const string PiecePrefix = "terrain.piece.";
        public const string Spawn = "essential.player_spawn";
        public const string Finish = "essential.finish";
        public const string Rope = "terrain.rope";
        public const string Box = "interactive.box";

        public static bool IsSlope(string id) => id == SlopeWide || id == SlopeSteep || IsSlopePiece(id);
        internal static bool IsSlopePiece(string id) => id == SlopeGentleLower || id == SlopeGentleUpper;
        private static bool IsOneWay(string id) => id != null && id.StartsWith(OneWayPrefix, StringComparison.Ordinal);
        public static bool IsPiece(string id) => id != null && id.StartsWith(PiecePrefix, StringComparison.Ordinal);

        public static QuantumMapConversion Convert(MapData data, MapEditorPalette palette, bool enableRespawn = false)
        {
            if (data?.objects?.Count > 2048)
                throw new InvalidOperationException("변환 개수 제한(2048)을 초과했습니다.");
            var report = new MapDataValidator(palette).Validate(data);
            if (report.HasErrors)
                throw new InvalidOperationException(string.Join("\n", report.Issues.Select(issue =>
                    issue.ObjectIndex >= 0 && issue.ObjectIndex < data.objects.Count
                        ? Describe(data.objects[issue.ObjectIndex], issue.ObjectIndex) + issue.Message : issue.Message)));
            if ((data.version != MapData.CurrentVersion && data.version != MapData.PreviousVersion) || data.objects.Count > 2048)
                throw new InvalidOperationException("맵 스키마 또는 변환 개수 제한(2048)을 확인하세요.");
            bool hasMapDevices = QuantumMapDeviceConverter.HasDevices(data);
            var result = new QuantumMapConversion
            {
                // 장치는 추락 복귀와 함께만 동작하므로 장치가 있으면 항상 경계를 계산한다.
                HasRespawn = enableRespawn || hasMapDevices,
                HasMapDevices = hasMapDevices,
                MapId = data.mapId,
                MinimumPlayers = data.version == MapData.PreviousVersion ? 1 : data.minimumPlayersToClear
            };
            var ordered = new SortedDictionary<string, List<PlacedObjectData>>(StringComparer.Ordinal);
            var slopePolygons = new List<Vector2[]>();
            var displaySlopePolygons = new List<Vector2[]>();
            for (int index = 0; index < data.objects.Count; index++)
            {
                var item = data.objects[index];
                try
                {
                    bool isDevice = MapDeviceCatalog.TryGet(item.prefabID, out MapDeviceDefinition device);
                    if (!isDevice && item.prefabID != Ground && !IsSlope(item.prefabID) && !IsPiece(item.prefabID) && !IsOneWay(item.prefabID) &&
                        item.prefabID != Spawn && item.prefabID != Finish && item.prefabID != Rope && item.prefabID != Box)
                        throw new InvalidOperationException("지원하지 않는 장치/팔레트입니다.");
                    if (!isDevice) ValidatePrefab(palette.GetPrefab(item.prefabID), item.prefabID);
                    if (item.position == null || item.scale == null) throw new InvalidOperationException("변환 값이 없습니다.");
                    var p = item.position.ToVector3();
                    var s = item.scale.ToVector3();
                    if (item.prefabID == Box && (s != Vector3.one || item.rotation != 0))
                        throw new InvalidOperationException("상자는 원본 크기·회전 0만 지원합니다.");
                    if (p.z != 0 || s.z != 1 || Math.Abs(s.x) < 0.01f || Math.Abs(s.y) < 0.01f ||
                        Math.Abs(s.x) > 128 || Math.Abs(s.y) > 128)
                        throw new InvalidOperationException("XY 평면·0이 아닌 크기(0.01~128)·Z 스케일 1만 지원합니다.");
                    if (!float.IsFinite(item.rotation) || item.rotation % 90 != 0 || Math.Abs(item.rotation) > 3600)
                        throw new InvalidOperationException("회전은 90도 단위(-3600~3600)만 지원합니다.");
                    // 수직 등반만 검증한 단계이므로 가로 로프를 지원하는 것으로 오해하지 않게 거부한다.
                    if (item.prefabID == Rope && item.rotation % 180 != 0)
                        throw new InvalidOperationException("로프는 수직 배치(180도 단위)만 지원합니다.");
                    if (item.prefabID == SlopeWide)
                    {
                        float expectedScaleX = 1f;
                        float expectedX = (float)(Math.Round(p.x - 0.5f) + 0.5f);
                        if (Math.Abs(item.rotation) > 0.001f || Math.Abs(p.x - expectedX) > 0.001f ||
                            Math.Abs(p.y - Math.Round(p.y)) > 0.001f || Math.Abs(Math.Abs(s.x) - expectedScaleX) > 0.001f ||
                            Math.Abs(s.y - 1f) > 0.001f)
                            throw new InvalidOperationException("완만한 경사는 중심 x=n+0.5, y=n, 회전 0, 크기 1×1만 지원합니다. 방향은 좌우 반전으로 바꾸세요.");
                    }
                    if ((IsSlope(item.prefabID) && item.prefabID != SlopeWide || IsOneWay(item.prefabID)) &&
                        (Math.Abs(item.rotation) > 0.001f || Math.Abs(p.x - Math.Round(p.x)) > 0.001f ||
                         Math.Abs(p.y - Math.Round(p.y)) > 0.001f || Math.Abs(Math.Abs(s.x) - 1f) > 0.001f ||
                         Math.Abs(s.y - 1f) > 0.001f))
                        throw new InvalidOperationException("경사 조각과 일방통행은 칸 중심, 회전 0, 크기 1×1만 지원합니다.");
                    if (IsPiece(item.prefabID) &&
                        (Math.Abs(Math.Abs(s.x) - 1f) > 0.001f || Math.Abs(Math.Abs(s.y) - 1f) > 0.001f))
                        throw new InvalidOperationException("부분 지형은 원본 크기만 지원합니다.");
                    string key = item.prefabID + ":" + string.Join(",", new[] { Q(p.x), Q(p.y), Q(s.x), Q(s.y), Q(item.rotation) }.Select(Raw));
                    if (isDevice) key += ";" + QuantumMapDeviceConverter.SettingsKey(device, item.device);
                    if (!ordered.TryGetValue(key, out var group)) ordered[key] = group = new();
                    group.Add(item);
                }
                catch (Exception error)
                {
                    throw new InvalidOperationException(Describe(item, index) + error.Message, error);
                }
            }
            bool hasSlopes = data.objects.Any(item => IsSlope(item?.prefabID));
            result.HasSlopePieces = data.objects.Any(item => IsSlopePiece(item.prefabID));
            bool hasOneWays = data.objects.Any(item => IsOneWay(item.prefabID));
            int version = hasMapDevices ? DeviceVersion : result.HasSlopePieces || hasOneWays ? 8 :
                enableRespawn ? 4 : data.objects.Any(item => item.prefabID == Box) ? 3 : 2;
            var lines = new List<string> { $"변환={version};팔레트={version};스키마={data.version};맵={data.mapId}" };
            if (data.version == MapData.CurrentVersion) lines.Add($"최소인원={result.MinimumPlayers}");
            foreach (var pair in ordered)
            foreach (var item in pair.Value)
            {
                try
                {
                    lines.Add(pair.Key);
                    var center = new FPVector2(Q(item.position.x), Q(item.position.y));
                    if (item.prefabID == Spawn) result.Spawns.Add(center);
                    if (IsSlopePiece(item.prefabID))
                    {
                        slopePolygons.Add(AddSlopePiece(result, palette, item));
                        continue;
                    }
                    if (IsSlope(item.prefabID))
                    {
                        float halfWidth = item.prefabID == SlopeWide ? 2f : 0.5f;
                        float left = item.position.x - halfWidth;
                        float right = item.position.x + halfWidth;
                        float bottom = item.position.y - 0.5f;
                        float top = item.position.y + 0.5f;
                        bool down = item.scale.x < 0f;
                        var polygon = down
                            ? new[] { new Vector2(left, top), new Vector2(left, bottom), new Vector2(right, bottom) }
                            : new[] { new Vector2(left, bottom), new Vector2(right, bottom), new Vector2(right, top) };
                        slopePolygons.Add(polygon);
                        displaySlopePolygons.Add(polygon);
                        continue;
                    }
                    bool isPiece = IsPiece(item.prefabID);
                    bool isOneWay = IsOneWay(item.prefabID);
                    if (item.prefabID != Ground && !isPiece && !isOneWay && item.prefabID != Rope && item.prefabID != Finish && item.prefabID != Box) continue;
                    var box = palette.GetPrefab(item.prefabID).GetComponent<BoxCollider2D>();
                    var scale = new FPVector2(Q(item.scale.x), Q(item.scale.y));
                    var offset = new FPVector2(Q(box.offset.x) * scale.X, Q(box.offset.y) * scale.Y);
                    var size = new FPVector2(Q(box.size.x) * FPMath.Abs(scale.X), Q(box.size.y) * FPMath.Abs(scale.Y));
                    int turn = ((int)(item.rotation / 90) % 4 + 4) % 4;
                    for (int i = 0; i < turn; i++) offset = new FPVector2(-offset.Y, offset.X);
                    if (turn % 2 == 1) size = new FPVector2(size.Y, size.X);
                    // SDK는 반너비를 저장하므로 전체 크기를 2 원시 단위 격자에 맞춘다.
                    size.X = FP.FromRaw((size.X.RawValue + 1) / 2 * 2);
                    size.Y = FP.FromRaw((size.Y.RawValue + 1) / 2 * 2);
                    if (size.X <= 0 || size.Y <= 0)
                        throw new InvalidOperationException($"{pair.Key}: 고정소수점 변환 후 콜라이더 크기가 0입니다.");
                    center += offset;
                    if (Q(center.X.AsFloat) != center.X || Q(center.Y.AsFloat) != center.Y ||
                        Q(size.X.AsFloat) != size.X || Q(size.Y.AsFloat) != size.Y)
                        throw new InvalidOperationException($"{pair.Key}: 위치·크기를 Unity 베이크에 정확하게 표현할 수 없습니다.");
                    var converted = new QuantumMapBox { Center = center, Size = size };
                    if (isOneWay)
                    {
                        AddOneWay(result, palette, item, converted, pair.Key, lines);
                        continue;
                    }
                    // v2 지형 해시를 유지하고 제품 규칙 합의에서 도착 판정 값을 별도로 포함한다.
                    if (item.prefabID == Finish) { result.Goals.Add(converted); continue; }
                    if (item.prefabID == Box)
                    {
                        result.MovableBoxes.Add(converted);
                        lines.Add($"상자={Raw(center.X)},{Raw(center.Y)},{Raw(size.X)},{Raw(size.Y)};중력9.8;감속1.5;낙하12");
                        continue;
                    }
                    if (item.prefabID == Rope) result.Ropes.Add(converted);
                    else result.Boxes.Add(converted);
                    if (isPiece)
                    {
                        palette.TryGetEntry(item.prefabID, out PaletteEntry pieceEntry);
                        result.PieceBoxes.Add(converted);
                        result.PieceVisuals.Add(new QuantumTerrainPieceVisual
                        {
                            Sprite = pieceEntry?.thumbnail,
                            Position = new Vector2(item.position.x, item.position.y),
                            Rotation = item.rotation,
                            Scale = new Vector2(item.scale.x, item.scale.y)
                        });
                    }
                    lines.Add($"{(item.prefabID == Rope ? "로프" : "박스")}={Raw(center.X)},{Raw(center.Y)},{Raw(size.X)},{Raw(size.Y)}");
                }
                catch (Exception error)
                {
                    throw new InvalidOperationException(Describe(item, data.objects.IndexOf(item)) + error.Message, error);
                }
            }
            if (result.Spawns.Count < 1 || result.Spawns.Count > Quantum.RuntimeConfig.FlipFriendsMaxPlayers ||
                result.Boxes.Count == 0 && slopePolygons.Count == 0 && result.OneWays.Count == 0)
                throw new InvalidOperationException("현재 Quantum 경로는 시작점 1~4개와 정적 지형이 필요합니다.");
            if (!hasSlopes)
            {
            foreach (var spawn in result.Spawns)
            foreach (var box in result.Boxes)
                if (FPMath.Abs(spawn.X - box.Center.X) < box.Size.X / 2 + Q(0.4f) &&
                    FPMath.Abs(spawn.Y - box.Center.Y) < box.Size.Y / 2 + Q(0.5f))
                    throw new InvalidOperationException("시작점의 플레이어 크기가 정적 지형과 겹칩니다.");
            foreach (var box in result.MovableBoxes)
            {
                foreach (var ground in result.Boxes)
                    if (FPMath.Abs(box.Center.X - ground.Center.X) < (box.Size.X + ground.Size.X) / 2 &&
                        FPMath.Abs(box.Center.Y - ground.Center.Y) < (box.Size.Y + ground.Size.Y) / 2)
                        throw new InvalidOperationException("상자 초기 판정이 지형과 겹칩니다.");
            }
            }
            ValidateBoxesAgainstSpawns(result);
            if (hasMapDevices) QuantumMapDeviceConverter.Add(result, lines, data, palette);
            if (result.HasRespawn)
            {
                ApplyRespawn(data, palette, result);
                lines.Add($"복귀={Raw(result.MinX)},{Raw(result.MaxX)},{Raw(result.MinY)};여백10;위쪽제외");
            }
            result.CanonicalContent = string.Join("\n", lines);
            if (hasMapDevices) QuantumMapDeviceConverter.ApplyCheckpoints(result, data, palette);
            if (hasSlopes) ApplySlopeTerrain(result, slopePolygons, displaySlopePolygons);
            if (hasMapDevices) QuantumMapDeviceConverter.ValidatePlacement(result, data);
            return result;
        }

        private static void AddOneWay(QuantumMapConversion result, MapEditorPalette palette, PlacedObjectData item,
            QuantumMapBox box, string id, List<string> lines)
        {
            if (result.OneWays.Count >= MaxOneWays)
                throw new InvalidOperationException($"일방통행 발판 {MaxOneWays}개 상한을 초과했습니다.");
            palette.TryGetEntry(item.prefabID, out var entry);
            var config = new Quantum.FlipFriendsOneWayConfig
            {
                Id = id,
                Left = box.Center.X - box.Size.X / 2,
                Right = box.Center.X + box.Size.X / 2,
                Top = box.Center.Y + box.Size.Y / 2
            };
            result.OneWays.Add(config);
            result.OneWayVisuals.Add(new QuantumOneWaySource
            {
                id = id,
                renderCenter = new Vector2(item.position.x, item.position.y),
                renderSize = Vector2.one,
                sprite = entry.thumbnail
            });
            lines.Add($"일방={Raw(config.Left)},{Raw(config.Right)},{Raw(config.Top)}");
        }

        private static Vector2[] AddSlopePiece(QuantumMapConversion result, MapEditorPalette palette, PlacedObjectData item)
        {
            palette.TryGetEntry(item.prefabID, out var entry);
            var position = new Vector2(item.position.x, item.position.y);
            float direction = Mathf.Sign(item.scale.x);
            bool isLower = item.prefabID == SlopeGentleLower;
            // 두 조각의 이음새는 -4픽셀에서 맞고, 두 조각의 기울기는 모두 1:4다.
            const float bottom = -0.5f;
            Vector2[] polygon = isLower
                ? new[] { new Vector2(-0.5f, bottom), new Vector2(0.5f, bottom), new Vector2(0.5f, -0.25f) }
                : new[] { new Vector2(-0.5f, bottom), new Vector2(0.5f, bottom), new Vector2(0.5f, 0f), new Vector2(-0.5f, -0.25f) };
            for (int i = 0; i < polygon.Length; i++)
                polygon[i] = position + new Vector2(polygon[i].x * direction, polygon[i].y);
            if (direction < 0f) Array.Reverse(polygon);
            result.PieceVisuals.Add(new QuantumTerrainPieceVisual
            {
                Sprite = entry.thumbnail, Position = position, Scale = new Vector2(direction, 1f)
            });
            return polygon;
        }

        private static void ApplySlopeTerrain(QuantumMapConversion conversion, List<Vector2[]> slopes, List<Vector2[]> displaySlopes)
        {
            var pieces = new List<Vector2[]>();
            var fullCells = new List<Vector2[]>();
            foreach (var box in conversion.Boxes)
            {
                float left = box.Center.X.AsFloat - box.Size.X.AsFloat * 0.5f;
                float right = box.Center.X.AsFloat + box.Size.X.AsFloat * 0.5f;
                float bottom = box.Center.Y.AsFloat - box.Size.Y.AsFloat * 0.5f;
                float top = box.Center.Y.AsFloat + box.Size.Y.AsFloat * 0.5f;
                var rectangle = new[] { new Vector2(left, bottom), new Vector2(right, bottom), new Vector2(right, top), new Vector2(left, top) };
                pieces.Add(rectangle);
                if (!conversion.PieceBoxes.Contains(box)) fullCells.Add(rectangle);
            }
            pieces.AddRange(slopes);
            fullCells.AddRange(displaySlopes);
            Vector2[][] contours = QuantumSlopeTerrainUnion.Build(pieces);
            if (conversion.PieceBoxes.Count > 0 || conversion.HasSlopePieces)
                conversion.DisplayContours = fullCells.Count == 0 ? Array.Empty<Quantum.FlipFriendsTerrainContour>() :
                    QuantumSlopeTerrainUnion.Build(fullCells).Select((contour, index) =>
                    new Quantum.FlipFriendsTerrainContour
                    {
                        Id = $"display-{index:D3}",
                        Vertices = contour.Select(vertex => new FPVector2(Q(vertex.x), Q(vertex.y))).ToArray()
                    }).ToArray();
            QuantumSlopeTerrainUnion.ValidateLimits(contours, 64, 512);
            ValidateSlopeTerrainOccupants(conversion, contours);

            Vector2[] points = contours.SelectMany(contour => contour).ToArray();
            Vector2 minimum = points.Aggregate(new Vector2(float.PositiveInfinity, float.PositiveInfinity), Vector2.Min);
            Vector2 maximum = points.Aggregate(new Vector2(float.NegativeInfinity, float.NegativeInfinity), Vector2.Max);
            var sources = contours.Select((contour, index) => new QuantumTerrainSource
            {
                id = $"slope-union-{index:D3}",
                vertices = contour
            }).ToArray();
            string signature = string.Join("|", sources.Select(source => source.id + ":" +
                string.Join(";", source.vertices.Select(vertex => $"{Q(vertex.x).RawValue},{Q(vertex.y).RawValue}"))));
            var terrain = ScriptableObject.CreateInstance<QuantumMapTerrain>();
            try
            {
                terrain.Configure(sources, new Bounds((minimum + maximum) * 0.5f, maximum - minimum), signature);
                conversion.HasSlopes = true;
                terrain.Apply(conversion);
                conversion.Boxes.Clear();
            }
            finally
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(terrain);
                else UnityEngine.Object.DestroyImmediate(terrain);
            }
        }

        private static void ValidateSlopeTerrainOccupants(QuantumMapConversion conversion, Vector2[][] contours)
        {
            foreach (FPVector2 spawn in conversion.Spawns)
            {
                var center = new Vector2(spawn.X.AsFloat, spawn.Y.AsFloat);
                if (contours.Any(contour => PolygonOverlapsRect(contour, center, new Vector2(0.4f, 0.5f))))
                    throw new InvalidOperationException($"시작점 ({center.x}, {center.y})이 경사 지형과 겹칩니다.");
            }
            foreach (QuantumMapBox box in conversion.MovableBoxes)
            {
                var center = new Vector2(box.Center.X.AsFloat, box.Center.Y.AsFloat);
                var halfSize = new Vector2(box.Size.X.AsFloat, box.Size.Y.AsFloat) * 0.5f;
                if (contours.Any(contour => PolygonOverlapsRect(contour, center, halfSize)))
                    throw new InvalidOperationException($"상자 초기 위치 ({center.x}, {center.y})가 경사 지형과 겹칩니다.");
            }
        }

        private static bool PolygonOverlapsRect(Vector2[] polygon, Vector2 center, Vector2 halfSize)
        {
            Vector2 inset = new(0.0001f, 0.0001f);
            Vector2 minimum = center - halfSize + inset;
            Vector2 maximum = center + halfSize - inset;
            bool InsideRect(Vector2 point) => point.x >= minimum.x && point.x <= maximum.x &&
                                                point.y >= minimum.y && point.y <= maximum.y;
            if (polygon.Any(InsideRect)) return true;
            Vector2[] corners = { minimum, new(maximum.x, minimum.y), maximum, new(minimum.x, maximum.y) };
            if (corners.Any(corner => PointInPolygon(polygon, corner))) return true;
            for (int i = 0; i < polygon.Length; i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[(i + 1) % polygon.Length];
                for (int j = 0; j < corners.Length; j++)
                {
                    Vector2 c = corners[j];
                    Vector2 d = corners[(j + 1) % corners.Length];
                    if (SegmentsIntersect(a, b, c, d)) return true;
                }
            }
            return false;
        }

        private static bool PointInPolygon(Vector2[] polygon, Vector2 point)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[j];
                if ((a.y > point.y) != (b.y > point.y) &&
                    point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        private static bool SegmentsIntersect(Vector2 a, Vector2 b, Vector2 c, Vector2 d)
        {
            float first = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x);
            float second = (b.x - a.x) * (d.y - a.y) - (b.y - a.y) * (d.x - a.x);
            float third = (d.x - c.x) * (a.y - c.y) - (d.y - c.y) * (a.x - c.x);
            float fourth = (d.x - c.x) * (b.y - c.y) - (d.y - c.y) * (b.x - c.x);
            if (((first > 0f && second < 0f) || (first < 0f && second > 0f)) &&
                ((third > 0f && fourth < 0f) || (third < 0f && fourth > 0f))) return true;
            return Mathf.Abs(first) <= 0.000001f && OnSegment(a, c, b) ||
                   Mathf.Abs(second) <= 0.000001f && OnSegment(a, d, b) ||
                   Mathf.Abs(third) <= 0.000001f && OnSegment(c, a, d) ||
                   Mathf.Abs(fourth) <= 0.000001f && OnSegment(c, b, d);
        }

        private static bool OnSegment(Vector2 start, Vector2 point, Vector2 end) =>
            point.x >= Mathf.Min(start.x, end.x) - 0.000001f && point.x <= Mathf.Max(start.x, end.x) + 0.000001f &&
            point.y >= Mathf.Min(start.y, end.y) - 0.000001f && point.y <= Mathf.Max(start.y, end.y) + 0.000001f;

        public static void ApplyRespawn(MapData data, MapEditorPalette palette, QuantumMapConversion result)
        {
            if (!MapRenderBounds.TryCalculate(data.objects, palette, out var bounds))
                throw new InvalidOperationException("복귀 경계를 계산할 렌더러 범위가 없습니다.");
            var boundary = new FallBoundary(bounds);
            result.MinX = Q(boundary.MinX); result.MaxX = Q(boundary.MaxX); result.MinY = Q(boundary.MinY);
            ValidateRespawnPlacement(result);
        }

        public static void ValidateBoxesAgainstSpawns(QuantumMapConversion result)
        {
            foreach (var box in result.MovableBoxes)
            foreach (var spawn in result.Spawns)
                if (FPMath.Abs(spawn.X - box.Center.X) < box.Size.X / 2 + Q(0.4f) &&
                    FPMath.Abs(spawn.Y - box.Center.Y) < box.Size.Y / 2 + Q(0.5f))
                    throw new InvalidOperationException("상자 초기 판정이 시작점과 겹칩니다.");
        }

        public static void ValidateRespawnPlacement(QuantumMapConversion result)
        {
            bool Outside(FPVector2 p) => p.X < result.MinX || p.X > result.MaxX || p.Y < result.MinY;
            if (result.Spawns.Any(Outside) || result.MovableBoxes.Any(box => Outside(box.Center)))
                throw new InvalidOperationException("복귀 초기 위치가 추락 경계 밖입니다.");
            for (int i = 0; i < result.MovableBoxes.Count; i++)
            for (int j = i + 1; j < result.MovableBoxes.Count; j++)
            {
                var a = result.MovableBoxes[i]; var b = result.MovableBoxes[j];
                if (FPMath.Abs(a.Center.X - b.Center.X) < (a.Size.X + b.Size.X) / 2 &&
                    FPMath.Abs(a.Center.Y - b.Center.Y) < (a.Size.Y + b.Size.Y) / 2)
                    throw new InvalidOperationException("상자 복귀 초기 위치가 서로 겹칩니다.");
            }
            for (int i = 0; i < result.Spawns.Count; i++)
            for (int j = i + 1; j < result.Spawns.Count; j++)
                if (FPMath.Abs(result.Spawns[i].X - result.Spawns[j].X) < Q(0.8f) &&
                    FPMath.Abs(result.Spawns[i].Y - result.Spawns[j].Y) < 1)
                    throw new InvalidOperationException($"플레이어 복귀 위치={result.Spawns[i]}, {result.Spawns[j]}: 초기 위치가 서로 겹칩니다.");
        }

        private static void ValidatePrefab(GameObject prefab, string id)
        {
            if (prefab == null || !prefab.activeSelf) throw new InvalidOperationException("활성 프리팹이 없습니다.");
            // 런타임 동작은 Quantum 시뮬레이션이 맡으므로 표시와 판정 형상 외의 컴포넌트는 받지 않는다.
            var allowed = new HashSet<Type> { typeof(Transform), typeof(SpriteRenderer) };
            if (id != Spawn) allowed.Add(typeof(BoxCollider2D));
            foreach (var component in prefab.GetComponentsInChildren<Component>(true))
                if (component == null || !allowed.Contains(component.GetType()))
                    throw new InvalidOperationException($"미지원 컴포넌트: {component?.name}/{component?.GetType().Name}");
            var colliders = prefab.GetComponentsInChildren<Collider2D>(true);
            if (id == Spawn && colliders.Length != 0) throw new InvalidOperationException("시작점의 콜라이더는 지원하지 않습니다.");
            if (id == Spawn) return;
            if (id == Box && (prefab.layer != LayerMask.NameToLayer("Pickable") || prefab.transform.childCount != 0 ||
                prefab.transform.localScale != Vector3.one ||
                prefab.GetComponent<BoxCollider2D>().offset != Vector2.zero || prefab.GetComponent<BoxCollider2D>().size != new Vector2(0.9f, 0.9f)))
                throw new InvalidOperationException("상자는 Pickable 루트·0.9 박스만 지원합니다(중력9.8은 Quantum 규칙에 고정).");
            if (id == Finish && (!prefab.CompareTag("Finish") || prefab.transform.childCount != 0))
                throw new InvalidOperationException("도착점은 Finish 태그의 자식 없는 루트 박스 트리거만 지원합니다.");
            if (colliders.Length != 1 || colliders[0] is not BoxCollider2D box || box.transform != prefab.transform ||
                !box.enabled || box.isTrigger != (id == Finish || id == Rope) || box.edgeRadius != 0 ||
                box.compositeOperation != Collider2D.CompositeOperation.None || box.size.x <= 0 || box.size.y <= 0)
                throw new InvalidOperationException("루트의 단일 활성 박스만 지원합니다. 지형 트리거·둥근 모서리·합성은 거부합니다.");
            if (id == Rope && (!prefab.CompareTag("Rope") || prefab.transform.localRotation != Quaternion.identity ||
                prefab.transform.childCount != 0 || box.usedByEffector || prefab.GetComponent<Rigidbody2D>() != null))
                throw new InvalidOperationException("로프는 Rope 태그의 자식 없는 정적 루트 박스 트리거만 지원합니다.");
        }

        // 작성 단계의 float를 16비트 소수로 반올림한 뒤 프레임에는 정수 원시 값만 넘긴다.
        public static FP Q(float value)
        {
            if (!float.IsFinite(value) || Math.Abs(value) > 4096) throw new InvalidOperationException("유한 범위(-4096~4096)를 벗어났습니다.");
            return FP.FromRaw(checked((long)Math.Round((double)value * 65536, MidpointRounding.AwayFromZero)));
        }

        private static string Raw(FP value) => value.RawValue.ToString(CultureInfo.InvariantCulture);
        private static string Describe(PlacedObjectData item, int index) =>
            $"오브젝트 #{index + 1} {item?.prefabID} 위치=({item?.position?.x}, {item?.position?.y}): ";
        public static string Hash(string text)
        {
            using var sha = SHA256.Create();
            return BitConverter.ToString(sha.ComputeHash(Encoding.UTF8.GetBytes(text))).Replace("-", "").ToLowerInvariant();
        }
    }
}
