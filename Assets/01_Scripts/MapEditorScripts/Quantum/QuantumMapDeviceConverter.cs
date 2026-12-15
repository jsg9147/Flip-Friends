using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace FlipFriends.Maps
{
    // 게임 내 맵 에디터의 장치를 공식 스테이지와 같은 원본 값으로 바꾼다.
    // 판정·FP 변환·상한은 공식 변환기를 그대로 쓰므로 두 경로의 장치가 같은 규칙으로 움직인다.
    internal static class QuantumMapDeviceConverter
    {
        // 공식 변환기의 오류 문구에 들어가는 자리표시. 사용자에게 보일 때는 지운다.
        private const string StageLabel = "사용자 맵";
        private const float CannonBodyHeight = 0.8104f;
        private const float CannonBodyOffset = -0.0948f;
        private const float ProjectileRadius = 0.25f;
        private const float CannonIntervalUnit = 0.5f;
        private const float MovingSpikeRadius = 0.5f;
        private const float ButtonCooldown = 0.5f;
        // 공식 스테이지의 이동·낙하 발판과 같은 값이다.
        private const float PlatformWait = 0.2f;
        private const float MotionEase = 0.2f;
        private const float FallDistance = 5f;
        private const float FallWarning = 0.5f;
        private const float FallSpeed = 1f;
        private const float FallWait = 0.3f;
        private const float FallReturnDelay = 0.5f;

        public static bool HasDevices(MapData data) => data.objects.Any(item => MapDeviceCatalog.IsDevice(item?.prefabID));

        // 같은 자리·종류라도 설정이 다르면 다른 맵이다. 기본값(0)과 같은 값을 직접 적은 경우는 같은 맵으로 본다.
        public static string SettingsKey(MapDeviceDefinition definition, MapDeviceSettings settings) =>
            string.Join(",", definition.Ranges.Select(range => range.Parameter + "=" +
                definition.Value(settings, range.Parameter).ToString(CultureInfo.InvariantCulture)));

        public static void Add(QuantumMapConversion result, List<string> lines, MapData data, MapEditorPalette palette)
        {
            var motions = new List<QuantumMotionSource>();
            var switches = new List<QuantumStageSwitchSource>();
            var conveyors = new List<QuantumConveyorSource>();
            var traps = new List<QuantumTrapSource>();
            var cannons = new List<QuantumCannonSource>();
            var launchers = new List<QuantumLauncherSource>();

            foreach (PlacedObjectData item in data.objects)
            {
                if (!MapDeviceCatalog.TryGet(item.prefabID, out MapDeviceDefinition definition)) continue;
                palette.TryGetEntry(item.prefabID, out PaletteEntry entry);
                if (entry == null) throw new InvalidOperationException($"장치 팔레트 항목이 없습니다: {item.prefabID}");
                int Value(MapDeviceParameter parameter) => definition.Value(item.device, parameter);
                string id = IdOf(item.prefabID, item.position.x, item.position.y);
                Vector2 position = item.position.ToVector3();
                Rect area = MapDeviceCatalog.WorldArea(definition, item);
                Vector2 travel = definition.GetTravel(item.device);

                switch (definition.Kind)
                {
                    case MapDeviceKind.MovingPlatform:
                    {
                        QuantumMotionSource motion = SolidMotion(id, area, entry.thumbnail);
                        motion.waypoints = new[] { Vector2.zero, travel };
                        // 발판의 속도는 구간 비율/초라서 칸/초 설정을 거리로 나눈다.
                        motion.speed = Value(MapDeviceParameter.Speed) / travel.magnitude;
                        motion.waitTime = PlatformWait;
                        motion.easeAmount = MotionEase;
                        motion.cyclic = true;
                        motions.Add(motion);
                        break;
                    }
                    case MapDeviceKind.FallingPlatform:
                    {
                        QuantumMotionSource motion = SolidMotion(id, area, entry.thumbnail);
                        motion.waypoints = new[] { Vector2.zero, Vector2.down * FallDistance };
                        motion.speed = FallSpeed;
                        motion.waitTime = FallWait;
                        motion.returnDelay = FallReturnDelay;
                        motion.easeAmount = MotionEase;
                        motion.initialWaitTime = FallWarning;
                        motion.detectPlayer = motion.isOneWay = motion.disableColliderWhenFalling = true;
                        // 판정은 얇은 윗면뿐이지만 그림은 한 칸 높이의 블록이다.
                        motion.renderSize = new Vector2(area.width, 1f);
                        motion.renderCenter = new Vector2(area.center.x, position.y);
                        motions.Add(motion);
                        break;
                    }
                    case MapDeviceKind.ToggleButton:
                        switches.Add(new QuantumStageSwitchSource
                        {
                            id = id, targetGroup = ToggleGroup(Value(MapDeviceParameter.Link)), center = area.center, size = area.size,
                            cooldown = ButtonCooldown, detectPlayers = true, renderCenter = area.center, renderSize = area.size,
                            idleSprite = entry.thumbnail, activeSprite = entry.ActiveSprite
                        });
                        break;
                    case MapDeviceKind.Conveyor:
                    {
                        motions.Add(SolidMotion(id, area, entry.thumbnail));
                        int link = Value(MapDeviceParameter.Link);
                        conveyors.Add(new QuantumConveyorSource
                        {
                            id = id, group = link == 0 ? "" : ToggleGroup(link),
                            initialClockwise = Value(MapDeviceParameter.Direction) == MapDeviceCatalog.DirectionLeft
                        });
                        break;
                    }
                    case MapDeviceKind.Door:
                        motions.Add(ToggleMotion(id, area, entry.thumbnail, DoorGroup(Value(MapDeviceParameter.Link)), true));
                        break;
                    case MapDeviceKind.PlayerPad:
                    case MapDeviceKind.CratePad:
                        switches.Add(new QuantumStageSwitchSource
                        {
                            id = id, targetGroup = DoorGroup(Value(MapDeviceParameter.Link)), center = area.center, size = area.size,
                            isDoor = true, detectPlayers = definition.Kind == MapDeviceKind.PlayerPad,
                            detectBoxes = definition.Kind == MapDeviceKind.CratePad, renderCenter = position, renderSize = Vector2.one,
                            idleSprite = entry.thumbnail, activeSprite = entry.ActiveSprite
                        });
                        break;
                    case MapDeviceKind.Cannon:
                        AddCannon(traps, cannons, id, position, item.rotation, entry, Value);
                        break;
                    case MapDeviceKind.Spike:
                        traps.Add(new QuantumTrapSource
                        {
                            id = id, origin = position, renderCenter = position, renderSize = Vector2.one, sprite = entry.thumbnail,
                            renderAngle = QuarterTurns(item.rotation) * 90f,
                            vertices = new[] { new Vector2(0f, 0.5f), new Vector2(-0.5f, -0.5f), new Vector2(0.5f, -0.5f) }
                                .Select(vertex => position + Turn(vertex, QuarterTurns(item.rotation))).ToArray()
                        });
                        break;
                    case MapDeviceKind.MovingSpike:
                        traps.Add(new QuantumTrapSource
                        {
                            id = id, origin = position, center = position, radius = MovingSpikeRadius, vertices = Array.Empty<Vector2>(),
                            renderCenter = position, renderSize = Vector2.one, sprite = entry.thumbnail
                        });
                        motions.Add(new QuantumMotionSource
                        {
                            id = id, kind = (int)QuantumMotionKind.MovingTrap, origin = position, waypoints = new[] { Vector2.zero, travel },
                            speed = Value(MapDeviceParameter.Speed), cyclic = true,
                            renderCenter = position, renderSize = Vector2.one, sprite = entry.thumbnail
                        });
                        break;
                    case MapDeviceKind.Bounce:
                        launchers.Add(new QuantumLauncherSource
                        {
                            id = id, kind = 0, origin = area.center, center = area.center, radius = MapDeviceCatalog.BounceRadius,
                            vertices = Array.Empty<Vector2>(), renderCenter = area.center, renderSize = area.size, sprite = entry.thumbnail
                        });
                        break;
                }
            }

            AddToggleBlocks(motions, data, palette);
            var stage = new QuantumOfficialStageData
            {
                stageId = StageLabel, motions = motions.ToArray(), switches = switches.ToArray(), conveyors = conveyors.ToArray(),
                traps = traps.ToArray(), cannons = cannons.ToArray(), launchers = launchers.ToArray()
            };
            WithoutStageLabel(() =>
            {
                QuantumOfficialStageConverter.AddTraps(result, lines, stage.traps, stage.stageId, stage.motions);
                QuantumOfficialStageConverter.AddLaunchers(result, lines, stage.launchers, stage.stageId, stage.motions);
                QuantumMotionConverter.Add(result, lines, stage);
                QuantumCannonConverter.Add(result, lines, stage);
            });
        }

        // 체크포인트는 추락 경계와 캐노니컬 본문이 정해진 뒤에 붙여야 한다.
        public static void ApplyCheckpoints(QuantumMapConversion result, MapData data, MapEditorPalette palette)
        {
            var sources = new List<QuantumDeviceSource>();
            foreach (PlacedObjectData item in data.objects)
            {
                if (!MapDeviceCatalog.TryGet(item.prefabID, out MapDeviceDefinition definition) ||
                    definition.Kind != MapDeviceKind.Checkpoint) continue;
                palette.TryGetEntry(item.prefabID, out PaletteEntry entry);
                Vector2 position = item.position.ToVector3();
                sources.Add(new QuantumDeviceSource
                {
                    id = IdOf(item.prefabID, position.x, position.y), kind = 0,
                    checkpointId = definition.Value(item.device, MapDeviceParameter.Order),
                    center = position, size = Vector2.one, destination = position, detectPlayers = true,
                    renderCenter = position, renderSize = Vector2.one, defaultSprite = entry?.thumbnail
                });
            }

            if (sources.Count == 0) return;
            var devices = ScriptableObject.CreateInstance<QuantumMapDevices>();
            try
            {
                devices.Configure(sources.ToArray());
                devices.Apply(result);
            }
            finally
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(devices);
                else UnityEngine.Object.DestroyImmediate(devices);
            }
        }

        public static void ValidatePlacement(QuantumMapConversion result, MapData data)
        {
            WithoutStageLabel(() => QuantumMotionConverter.ValidatePlacement(result, StageLabel));
            if (result.TerrainContours == null) return;
            foreach (PlacedObjectData item in data.objects)
            {
                if (!MapDeviceCatalog.TryGet(item.prefabID, out MapDeviceDefinition definition) || !definition.IsSolid) continue;
                Rect path = MapDeviceCatalog.SweptArea(definition, item);
                var center = new Photon.Deterministic.FPVector2(QuantumMapConverter.Q(path.center.x), QuantumMapConverter.Q(path.center.y));
                var half = new Photon.Deterministic.FPVector2(QuantumMapConverter.Q(path.width * 0.5f), QuantumMapConverter.Q(path.height * 0.5f));
                if (Quantum.FlipFriendsTerrain.Overlaps(result.TerrainContours, center, half))
                    throw new InvalidOperationException($"장치 {item.prefabID} 위치=({item.position.x}, {item.position.y}): 장치나 이동 경로가 지형과 겹칩니다.");
            }
        }

        private static void AddToggleBlocks(List<QuantumMotionSource> motions, MapData data, MapEditorPalette palette)
        {
            MapDeviceDefinition definition = MapDeviceCatalog.Definitions.First(candidate => candidate.Kind == MapDeviceKind.ToggleBlock);
            foreach (MapDeviceCatalog.ToggleRun run in MapDeviceCatalog.MergeToggleBlocks(data.objects))
            {
                palette.TryGetEntry(definition.Id, out PaletteEntry entry);
                bool isOn = run.State == MapDeviceCatalog.StateOn;
                var area = new Rect(run.Start.x - 0.5f, run.Start.y - 0.5f, run.Length, 1f);
                QuantumMotionSource motion = ToggleMotion(IdOf(definition.Id, run.Start.x, run.Start.y), area,
                    isOn ? entry.thumbnail : entry.ActiveSprite, ToggleGroup(run.Link), isOn);
                motion.isTiledSprite = true;
                motions.Add(motion);
            }
        }

        private static void AddCannon(List<QuantumTrapSource> traps, List<QuantumCannonSource> cannons, string id, Vector2 position,
            float rotation, PaletteEntry entry, Func<MapDeviceParameter, int> value)
        {
            int turns = QuarterTurns(rotation);
            // 왼쪽을 향한 대포는 거꾸로 뒤집히지 않도록 180도 회전 대신 좌우로 뒤집는다.
            bool isMirrored = turns == 2;
            int bodyTurns = isMirrored ? 0 : turns;
            var corners = new[]
            {
                new Vector2(-0.5f, CannonBodyOffset - CannonBodyHeight * 0.5f), new Vector2(0.5f, CannonBodyOffset - CannonBodyHeight * 0.5f),
                new Vector2(0.5f, CannonBodyOffset + CannonBodyHeight * 0.5f), new Vector2(-0.5f, CannonBodyOffset + CannonBodyHeight * 0.5f)
            };
            traps.Add(new QuantumTrapSource
            {
                id = id, origin = position, vertices = corners.Select(corner => position + Turn(corner, bodyTurns)).ToArray(),
                renderCenter = position, renderSize = Vector2.one, renderAngle = bodyTurns * 90f, flipX = isMirrored, sprite = entry.thumbnail
            });
            cannons.Add(new QuantumCannonSource
            {
                id = id, origin = position, direction = Turn(Vector2.right, turns), radius = ProjectileRadius,
                interval = value(MapDeviceParameter.Interval) * CannonIntervalUnit, speed = value(MapDeviceParameter.Speed),
                distance = value(MapDeviceParameter.Distance), projectileSprite = entry.ActiveSprite
            });
        }

        private static QuantumMotionSource SolidMotion(string id, Rect area, Sprite sprite) => new()
        {
            id = id, kind = (int)QuantumMotionKind.Platform, origin = area.center, size = area.size,
            waypoints = new[] { Vector2.zero, Vector2.zero }, renderCenter = area.center, renderSize = area.size, sprite = sprite
        };

        private static QuantumMotionSource ToggleMotion(string id, Rect area, Sprite sprite, string group, bool isOn)
        {
            QuantumMotionSource motion = SolidMotion(id, area, sprite);
            motion.kind = ToggleKind;
            motion.toggleGroup = group;
            motion.initialActive = isOn;
            return motion;
        }

        private const int ToggleKind = 4;

        // 문 감지판과 전환 버튼은 같은 그룹을 쓸 수 없으므로 같은 번호라도 이름을 나눈다.
        private static string ToggleGroup(int link) => "switch-" + link.ToString(CultureInfo.InvariantCulture);
        private static string DoorGroup(int link) => "door-" + link.ToString(CultureInfo.InvariantCulture);

        // 배치 순서가 달라도 같은 맵이면 같은 ID와 해시가 나오도록 자리로 이름을 정한다.
        private static string IdOf(string prefabId, float x, float y) =>
            FormattableString.Invariant($"{prefabId}@{Mathf.RoundToInt(x)},{Mathf.RoundToInt(y)}");

        private static int QuarterTurns(float rotation) => (Mathf.RoundToInt(rotation / 90f) % 4 + 4) % 4;

        private static Vector2 Turn(Vector2 value, int quarterTurns)
        {
            for (int i = 0; i < quarterTurns; i++) value = new Vector2(-value.y, value.x);
            return value;
        }

        private static void WithoutStageLabel(Action action)
        {
            try
            {
                action();
            }
            catch (InvalidOperationException error)
            {
                throw new InvalidOperationException(error.Message.Replace($"공식 스테이지 {StageLabel}: ", "").Replace(StageLabel + "/", "")
                    .Replace(StageLabel + ": ", ""), error);
            }
        }
    }
}
