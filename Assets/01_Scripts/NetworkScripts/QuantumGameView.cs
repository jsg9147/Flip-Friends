using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Quantum;
using FlipFriends.Maps;
using TMPro;
using UnityEngine;
using UnityEngine.Tilemaps;
using Button = UnityEngine.UI.Button;

namespace FlipFriends.Network
{
    public sealed class QuantumGameView : MonoBehaviour
    {
        private const int TerrainShapeSamples = 16;
        private static readonly Vector2[] SteepSlopeShape =
        {
            new(0.5f, 0.5f), new(-0.5f, -0.5f), new(0.5f, -0.5f)
        };
        private static readonly Vector2[] GentleSlopeFirstShape =
        {
            new(0.5f, -0.25f), new(-0.5f, -0.5f), new(0.5f, -0.5f)
        };
        private static readonly Vector2[] GentleSlopeSecondShape =
        {
            new(0.5f, -0.0625f), new(-0.5f, -0.25f), new(-0.5f, -0.5f), new(0.5f, -0.5f)
        };
        private static readonly Vector2[] TwoCellSlopeShape =
        {
            new(1f, 0.5f), new(-1f, -0.5f), new(1f, -0.5f)
        };
        private static readonly Vector2[] FourCellSlopeShape =
        {
            new(2f, 0.5f), new(-2f, -0.5f), new(2f, -0.5f)
        };

        private enum Hint { None, Carry, EscapeWaiting, Escape, Goal, Spectate }

        private readonly (Hint Kind, int Target, string Primary, string Secondary)[] displayedHints =
            new (Hint, int, string, string)[QuantumGameContent.MaxPlayers];
        private readonly (Hint Kind, int Target, string Primary, string Secondary)[] currentHints =
            new (Hint, int, string, string)[QuantumGameContent.MaxPlayers];
        private readonly StringBuilder hintText = new();
        [SerializeField] private Sprite playerSprite;
        [SerializeField] private AnimationClip[] playerClips;
        [SerializeField] private Material slimeGel;
        [SerializeField] private Material slimeEffectsMaterial;
        [SerializeField] private Material finishFlag;
        [SerializeField] private Material canopyRope;
        [SerializeField] private Material forestCrate;
        [SerializeField] private QuantumMotionViews.Art motionArt;
        [SerializeField] private AudioClip jumpClip;
        [SerializeField] private AudioClip shrinkClip;
        [SerializeField] private AudioClip finishClip;
        [Header("지형·오브젝트 스프라이트 (비우면 색 사각형)")]
        [SerializeField] private Sprite terrainSprite;
        [SerializeField] private Sprite[] legacyFullTiles;
        [SerializeField] private Material cliffMaterial;
        [SerializeField] private Material backdropMaterial;
        [SerializeField] private TileBase[] terrainTileAssets;
        [Header("맵 에셋에 원본 타일맵이 없을 때 윤곽 모양별 타일 번호")]
        [SerializeField, Range(0, 22)] private int fullCellTile = 0;
        [SerializeField, Range(0, 22)] private int topPlateTile = 13;
        [SerializeField, Range(0, 22)] private int middlePlateTile = 18;
        [SerializeField, Range(0, 22)] private int bottomPlateTile = 22;
        [SerializeField, Range(0, 22)] private int leftHalfTile = 1;
        [SerializeField, Range(0, 22)] private int rightHalfTile = 3;
        [SerializeField, Range(0, 22)] private int steepSlopeTile = 12;
        [SerializeField, Range(0, 22)] private int gentleSlopeFirstTile = 7;
        [SerializeField, Range(0, 22)] private int gentleSlopeSecondTile = 8;
        [SerializeField] private TileBase twoCellSlopeUpTile;
        [SerializeField] private TileBase twoCellSlopeDownTile;
        [SerializeField] private Sprite fourCellSlopeUpperSprite;
        private Sprite clippedSlopeUpperSprite;
        [SerializeField] private Sprite ropeSprite;
        [SerializeField] private Sprite goalSprite;
        [SerializeField] private Sprite resetButtonSprite;
        [SerializeField] private Sprite boxSprite;
        [SerializeField] private Sprite conveyorToggleIcon;
        private AudioSource effects;
        private IDisposable verifiedSubscription;
        private readonly Dictionary<EntityRef, FlipFriendsPlayer> verifiedPlayers = new();
        private int lastVerifiedFrame = -1;
        [SerializeField] private TMP_Text status;
        [SerializeField] private Button returnButton;
        [SerializeField] private TMP_Text mapTitleText;
        [SerializeField] private RectTransform statusPanel;
        [SerializeField] private GameObject resultBanner;
        [SerializeField] private TMP_Text resultMessageText;
        private string stageTitle;
        private int displayedSeconds = -1;
        private int finishFrames;
        private int previousBest;
        [SerializeField] private Button retryButton;
        [SerializeField] private Button resultMenuButton;
        [SerializeField] private Button nextButton;
        private QuantumPlayerViews players;
        private QuantumSlimeEffects slimeEffects;
        private Sprite whiteSprite;
        private readonly IsolatedTileSprites tileSprites = new();
        private QuantumBoxViews boxes;
        private QuantumDeviceViews devices;
        private QuantumMotionViews motions;
        private QuantumConveyorToggleIcons conveyorIcons;
        private QuantumCannonViews cannons;
        [SerializeField] private QuantumCameraRig.Settings cameraSettings = new();
        private QuantumCameraRig cameraRig;
        private bool isReturning;
        private bool isResultOpen;
        private const string CompletionMessage = "전원 도착! 스테이지를 완료했습니다.";
        private const float StatusMinimumWidth = 160f;
        private const float StatusMaximumWidth = 820f;
        private const float StatusHorizontalPadding = 36f;
        private const float TitleOnlyHeight = 48f;
        private const float HintLineHeight = 28f;
        private const float ResultButtonWidth = 248f;
        private const float ResultButtonWidthWithNext = 208f;
        private const float ResultButtonGap = 48f;
        private const float ResultBannerWidthWithNext = 840f;
        private InputManager inputManager;

        private void Start()
        {
            var flow = QuantumGameFlow.Instance;
            if (flow?.Content == null) { ReturnToMenu(); return; }
            players = new QuantumPlayerViews(transform, playerSprite, playerClips, slimeGel);
            effects = gameObject.AddComponent<AudioSource>();
            effects.playOnAwake = false;
            effects.volume = PlayerPrefs.GetFloat("SFXVolume", 1f);
            verifiedSubscription = QuantumCallback.SubscribeManual<CallbackSimulateFinished>(callback =>
            {
                if (callback.Game == flow.Session?.Runner?.Game && callback.Frame.IsVerified) PlayEffects(callback.Frame);
            });
            whiteSprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), Vector2.one / 2, 1);
            if (slimeEffectsMaterial != null)
            {
                slimeEffects = new QuantumSlimeEffects(transform, whiteSprite, slimeEffectsMaterial);
                players.Effects = slimeEffects;
            }
            if (backdropMaterial != null)
            {
                var backdrop = new GameObject("Hollow Backdrop").AddComponent<SpriteRenderer>();
                backdrop.transform.SetParent(transform, false);
                backdrop.sprite = whiteSprite;
                backdrop.sharedMaterial = backdropMaterial;
                backdrop.sortingOrder = short.MinValue;
                // 셰이더가 각 분할 카메라의 화면 전체로 펼치는 배경은 시작점에서 멀어져도 컬링하지 않는다.
                backdrop.localBounds = new Bounds(Vector3.zero, new Vector3(100000, 100000, 1));
            }
            boxes = forestCrate != null ? new QuantumBoxViews(transform, whiteSprite, false, forestCrate)
                : new QuantumBoxViews(transform, boxSprite != null ? boxSprite : whiteSprite, boxSprite == null);
            devices = new QuantumDeviceViews(transform, whiteSprite, status.font, flow.Content);
            motions = new QuantumMotionViews(transform, whiteSprite, flow.Content, motionArt);
            conveyorIcons = new QuantumConveyorToggleIcons(transform, conveyorToggleIcon, flow.Content);
            cannons = new QuantumCannonViews(transform, whiteSprite, flow.Content);
            cameraRig = new QuantumCameraRig(transform, cameraSettings);
            bool hasTerrainArt = flow.RunningOfficialStage is { } official && TryAddOfficialTerrain(official) ||
                terrainSprite != null && TryAddTerrainTilemap(flow.Content);
            if (!hasTerrainArt)
                foreach (var box in flow.Content.Boxes) AddBox(box, new Color(0.2f, 0.4f, 0.4f), "정적 지형 표시");
            foreach (var box in flow.Content.Ropes) AddRope(box);
            foreach (var box in flow.Content.Goals) AddGoal(box);
            foreach (var trap in flow.Content.TrapVisuals)
                if (!flow.Content.MotionVisuals.Exists(m => m.id == trap.id)) AddTrap(trap);
            foreach (var button in flow.Content.MotionResets)
            {
                if (flow.Content.MotionResetVisuals.Exists(visual => visual.id == button.Id && visual.idleSprite != null)) continue;
                var box = new QuantumMapBox { Center = button.Center, Size = button.HalfSize * 2 };
                if (resetButtonSprite != null) AddSprite("발판 리셋 버튼", ToVector(box.Center), ToVector(box.Size), resetButtonSprite);
                else AddBox(box, new Color(0.9f, 0.6f, 0.2f), "발판 리셋 버튼");
            }
            foreach (var launcher in flow.Content.LauncherVisuals)
                if (!flow.Content.MotionVisuals.Exists(m => m.id == launcher.id))
                    AddSprite("스프링/바운스 표시 " + launcher.id, launcher.renderCenter, launcher.renderSize, launcher.sprite);
            bool hasOriginalOneWay = flow.RunningOfficialStage is { } officialStage && officialStage.SourceStagePrefab != null;
            if (!hasOriginalOneWay)
                foreach (var platform in flow.Content.OneWayVisuals)
                    ApplyOneWayMaterial(AddTiled("일방통행 표시 " + platform.id, platform.renderCenter, platform.renderSize, platform.sprite));
            if (!hasTerrainArt && flow.Content.TerrainContours != null)
            foreach (var contour in flow.Content.TerrainContours)
            for (int i = 0; i < contour.Vertices.Length; i++)
            {
                var a = contour.Vertices[i]; var b = contour.Vertices[(i + 1) % contour.Vertices.Length];
                var edge = new GameObject("지형 윤곽 " + contour.Id); edge.transform.SetParent(transform, false);
                edge.transform.position = new Vector3((a.X.AsFloat + b.X.AsFloat) / 2, (a.Y.AsFloat + b.Y.AsFloat) / 2);
                var delta = new Vector2(b.X.AsFloat - a.X.AsFloat, b.Y.AsFloat - a.Y.AsFloat);
                edge.transform.rotation = Quaternion.Euler(0, 0, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
                edge.transform.localScale = new Vector3(delta.magnitude, 0.08f, 1);
                var renderer = edge.AddComponent<SpriteRenderer>(); renderer.sprite = whiteSprite; renderer.color = Color.white;
            }
            returnButton.onClick.AddListener(ReturnToMenu);
            retryButton.onClick.AddListener(Retry);
            resultMenuButton.onClick.AddListener(ReturnToMenu);
            nextButton.onClick.AddListener(Advance);
            inputManager = InputManager.instance;
            if (inputManager != null) inputManager.OnMenuEvent += ReturnToMenu;
            if (resultBanner != null) resultBanner.SetActive(false);
            status.text = string.Empty;
            GameLanguage.Changed += RefreshLanguage;
            RefreshLanguage(null);
        }

        private void RefreshLanguage(UnityEngine.Localization.Locale locale)
        {
            var flow = QuantumGameFlow.Instance;
            if (flow == null || mapTitleText == null) return;
            if (flow.IsEditorTest)
            {
                mapTitleText.text = GameLanguage.Source("맵 에디터 테스트");
            }
            else
            {
                string mode = GameLanguage.Source(flow.Lobby != null || flow.Session?.Client != null ? "온라인" : "오프라인");
                string map = flow.LocalizedLobbyMapName ?? (flow.HasSelectedPlayableMap ? flow.LocalizedSelectedMapName : null);
                mapTitleText.text = string.IsNullOrWhiteSpace(map)
                    ? GameLanguage.Source("플레이 중 · {0}", mode)
                    : GameLanguage.Source("{0} · {1}", map, mode);
            }
            stageTitle = mapTitleText.text;
            displayedSeconds = -1;
            if (finishFrames > 0 && flow.Session != null) RefreshTimeResult(flow.Session.PlayerCount);
            Array.Clear(displayedHints, 0, displayedHints.Length);
            ResizeStatusPanel();
        }

        private void PlayEffects(Frame frame)
        {
            if (frame.Number <= lastVerifiedFrame) return;
            lastVerifiedFrame = frame.Number;
            var query = frame.Filter<FlipFriendsPlayer>();
            while (query.Next(out var entity, out var player))
            {
                if (verifiedPlayers.TryGetValue(entity, out var previous))
                {
                    slimeEffects?.OnVerified(frame, ToVector(frame.Get<Transform2D>(entity).Position), player, previous);
                    if (jumpClip != null && (player.StompCount > previous.StompCount ||
                        (!previous.WasJumpHeld && player.WasJumpHeld && player.Velocity.Y > 0 &&
                         (previous.IsGrounded || previous.IsClimbed) && !player.IsGrounded))) effects.PlayOneShot(jumpClip);
                    if (shrinkClip != null && player.ShrinkTicks > previous.ShrinkTicks) effects.PlayOneShot(shrinkClip);
                    if (finishClip != null && player.IsFinished && !previous.IsFinished) effects.PlayOneShot(finishClip);
                }
                verifiedPlayers[entity] = player;
            }
        }

        private void AddTrap(QuantumTrapSource trap)
        {
            var view = AddSprite("트랩 표시 " + trap.id, trap.renderCenter, trap.renderSize, trap.sprite);
            view.transform.rotation = Quaternion.Euler(0, 0, trap.renderAngle);
            view.flipX = trap.flipX;
            view.color = QuantumMotionViews.HazardTint;
        }

        private SpriteRenderer AddSprite(string name, Vector2 center, Vector2 renderSize, Sprite sprite)
        {
            var view = new GameObject(name);
            view.transform.SetParent(transform, false);
            view.transform.position = center;
            var renderer = view.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite != null ? sprite : whiteSprite;
            renderer.sortingOrder = 6;
            if (sprite == null) renderer.color = new Color(0.9f, 0.1f, 0.1f, 0.7f);
            var size = renderer.sprite.bounds.size;
            view.transform.localScale = new Vector3(renderSize.x / size.x, renderSize.y / size.y, 1);
            return renderer;
        }

        private static Vector2 ToVector(Photon.Deterministic.FPVector2 value) => new(value.X.AsFloat, value.Y.AsFloat);

        // 지형은 여러 칸이 한 사각형으로 합쳐져 오므로, 1칸 타일을 늘리지 않고 반복해 깐다.
        private SpriteRenderer AddTiled(string label, Vector2 center, Vector2 size, Sprite sprite)
        {
            var view = new GameObject(label);
            view.transform.SetParent(transform, false);
            view.transform.position = center;
            var renderer = view.AddComponent<SpriteRenderer>();
            renderer.sprite = tileSprites.Get(sprite);
            renderer.drawMode = SpriteDrawMode.Tiled;
            renderer.tileMode = SpriteTileMode.Continuous;
            renderer.size = size;
            return renderer;
        }

        private bool TryAddTerrainTilemap(QuantumMapConversion content)
        {
            if (terrainTileAssets == null || terrainTileAssets.Length == 0 || terrainTileAssets[0] == null) return false;
            var occupied = new HashSet<Vector3Int>();
            var cellShapes = new Dictionary<Vector3Int, bool[]>();
            bool useContours = content.TerrainContours != null && content.TerrainContours.Length > 0;
            if (useContours)
            {
                // 부분 지형은 아래에서 원본 스프라이트로 따로 그리므로 칸 타일에는 그것을 뺀 윤곽만 쓴다.
                var contours = (content.DisplayContours ?? content.TerrainContours)
                    .Where(c => c.Vertices != null && c.Vertices.Length >= 3).ToArray();
                if (contours.Length == 0) return false;
                float minX = contours.SelectMany(c => c.Vertices).Min(v => v.X.AsFloat);
                float maxX = contours.SelectMany(c => c.Vertices).Max(v => v.X.AsFloat);
                float minY = contours.SelectMany(c => c.Vertices).Min(v => v.Y.AsFloat);
                float maxY = contours.SelectMany(c => c.Vertices).Max(v => v.Y.AsFloat);
                for (int x = Mathf.CeilToInt(minX + 0.5f); x < Mathf.CeilToInt(maxX + 0.5f); x++)
                for (int y = Mathf.CeilToInt(minY + 0.5f); y < Mathf.CeilToInt(maxY + 0.5f); y++)
                {
                    var cell = new Vector3Int(x, y, 0);
                    var samples = SampleTerrainCell(contours, cell);
                    if (Array.Exists(samples, value => value))
                    {
                        occupied.Add(cell);
                        cellShapes.Add(cell, samples);
                    }
                }
            }
            else
            {
                foreach (var box in content.Boxes)
                {
                    if (content.PieceBoxes.Contains(box)) continue;
                    var center = ToVector(box.Center);
                    var size = ToVector(box.Size);
                    int minX = Mathf.CeilToInt(center.x - size.x * 0.5f + 0.5f);
                    int maxX = Mathf.CeilToInt(center.x + size.x * 0.5f + 0.5f) - 1;
                    int minY = Mathf.CeilToInt(center.y - size.y * 0.5f + 0.5f);
                    int maxY = Mathf.CeilToInt(center.y + size.y * 0.5f + 0.5f) - 1;
                    for (int x = minX; x <= maxX; x++)
                    for (int y = minY; y <= maxY; y++)
                        if (Mathf.Abs(x - center.x) < size.x * 0.5f + 0.001f &&
                            Mathf.Abs(y - center.y) < size.y * 0.5f + 0.001f)
                            occupied.Add(new Vector3Int(x, y, 0));
                }
            }
            if (occupied.Count == 0 && content.PieceVisuals.Count == 0) return false;
            foreach (var piece in content.PieceVisuals) AddTerrainPiece(piece);

            var gridObject = new GameObject("Static Terrain Grid");
            gridObject.transform.SetParent(transform, false);
            gridObject.transform.localPosition = new Vector3(-0.5f, -0.5f, 0f);
            var grid = gridObject.AddComponent<Grid>();
            grid.cellSize = Vector3.one;
            var mapObject = new GameObject("Static Terrain Tilemap");
            mapObject.transform.SetParent(gridObject.transform, false);
            var tilemap = mapObject.AddComponent<Tilemap>();
            var renderer = mapObject.AddComponent<TilemapRenderer>();
            renderer.sortingOrder = 0;
            var tiles = new Dictionary<int, TileBase>();
            var pairedCells = new HashSet<Vector3Int>();
            if (useContours && fourCellSlopeUpperSprite != null && terrainTileAssets.Length > 8 &&
                terrainTileAssets[7] != null && terrainTileAssets[8] != null)
            {
                foreach (var cell in occupied.OrderBy(c => c.y).ThenBy(c => c.x))
                {
                    var fourCells = Enumerable.Range(0, 4).Select(offset => new Vector3Int(cell.x + offset, cell.y, 0)).ToArray();
                    if (fourCells.Any(pairedCells.Contains) || fourCells.Any(candidate => !cellShapes.ContainsKey(candidate))) continue;
                    var samples = new bool[TerrainShapeSamples * 4 * TerrainShapeSamples];
                    for (int x = 0; x < 4; x++)
                    for (int y = 0; y < TerrainShapeSamples; y++)
                    for (int column = 0; column < TerrainShapeSamples; column++)
                        samples[y * TerrainShapeSamples * 4 + x * TerrainShapeSamples + column] =
                            cellShapes[fourCells[x]][y * TerrainShapeSamples + column];
                    if (!MatchesFourCellSlope(samples, out bool isDown)) continue;

                    if (isDown)
                    {
                        tilemap.SetTile(fourCells[2], terrainTileAssets[8]);
                        tilemap.SetTile(fourCells[3], terrainTileAssets[7]);
                        tilemap.SetTransformMatrix(fourCells[2], Matrix4x4.Scale(new Vector3(-1f, 1f, 1f)));
                        tilemap.SetTransformMatrix(fourCells[3], Matrix4x4.Scale(new Vector3(-1f, 1f, 1f)));
                        AddFourCellUpperSprite(cell, true);
                    }
                    else
                    {
                        tilemap.SetTile(fourCells[0], terrainTileAssets[7]);
                        tilemap.SetTile(fourCells[1], terrainTileAssets[8]);
                        AddFourCellUpperSprite(cell, false);
                    }
                    foreach (var candidate in fourCells) pairedCells.Add(candidate);
                }
            }
            if (useContours && twoCellSlopeUpTile != null && twoCellSlopeDownTile != null)
            {
                foreach (var cell in occupied.OrderBy(c => c.y).ThenBy(c => c.x))
                {
                    var nextCell = new Vector3Int(cell.x + 1, cell.y, 0);
                    if (pairedCells.Contains(cell) || !cellShapes.TryGetValue(cell, out var leftSamples) ||
                        !cellShapes.TryGetValue(nextCell, out var rightSamples)) continue;
                    var pairSamples = new bool[TerrainShapeSamples * 2 * TerrainShapeSamples];
                    for (int y = 0; y < TerrainShapeSamples; y++)
                    for (int x = 0; x < TerrainShapeSamples; x++)
                    {
                        pairSamples[y * TerrainShapeSamples * 2 + x] = leftSamples[y * TerrainShapeSamples + x];
                        pairSamples[y * TerrainShapeSamples * 2 + TerrainShapeSamples + x] = rightSamples[y * TerrainShapeSamples + x];
                    }
                    if (!MatchesTwoCellSlope(pairSamples, out bool isDown)) continue;
                    tilemap.SetTile(cell, isDown ? twoCellSlopeDownTile : twoCellSlopeUpTile);
                    tilemap.SetTransformMatrix(cell, Matrix4x4.TRS(new Vector3(0.5f, 0f, 0f), Quaternion.identity, new Vector3(2f, 1f, 1f)));
                    pairedCells.Add(cell);
                    pairedCells.Add(nextCell);
                }
            }
            foreach (var cell in occupied)
            {
                if (pairedCells.Contains(cell)) continue;
                cellShapes.TryGetValue(cell, out var samples);
                bool flipX = false;
                int index = samples == null ? fullCellTile : SelectTerrainShape(samples, out flipX);
                if (!tiles.TryGetValue(index, out var tile)) tiles[index] = tile = index < terrainTileAssets.Length ? terrainTileAssets[index] : null;
                if (tile != null)
                {
                    tilemap.SetTile(cell, tile);
                    if (flipX) tilemap.SetTransformMatrix(cell, Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(-1f, 1f, 1f)));
                }
            }
            ApplyCliffMaterial(tilemap, renderer);
            return true;
        }

        private void ApplyOneWayMaterial(Renderer renderer)
        {
            if (cliffMaterial == null) return;
            renderer.sharedMaterial = cliffMaterial;
            var properties = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(properties);
            properties.SetFloat("_OneWay", 1);
            renderer.SetPropertyBlock(properties);
        }

        private bool IsFullTile(Sprite sprite) => sprite != null &&
            (sprite == terrainSprite || legacyFullTiles != null && Array.IndexOf(legacyFullTiles, sprite) >= 0);

        private void ApplyCliffMaterial(Tilemap map, TilemapRenderer renderer)
        {
            if (cliffMaterial == null || terrainSprite == null) return;
            renderer.sharedMaterial = cliffMaterial;
            var properties = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(properties);
            properties.SetVector("_GridOrigin", map.CellToWorld(Vector3Int.zero));
            renderer.SetPropertyBlock(properties);

            // 런타임 복제본에서만 정사각형 칸의 노출된 위·아래 면을 R/G로 전달한다.
            // 경사와 부분 타일은 원래 알파와 가장자리를 쓰도록 B를 그대로 남긴다.
            foreach (var cell in map.cellBounds.allPositionsWithin)
            {
                if (!IsFullTile(map.GetSprite(cell))) continue;
                bool hasTop = !IsFullTile(map.GetSprite(cell + Vector3Int.up));
                bool hasBottom = !IsFullTile(map.GetSprite(cell + Vector3Int.down));
                map.RemoveTileFlags(cell, TileFlags.LockColor);
                map.SetColor(cell, new Color(hasTop ? 1 : 0, hasBottom ? 1 : 0, 0, 1));
            }
        }

        private void AddTerrainPiece(QuantumTerrainPieceVisual piece)
        {
            if (piece.Sprite == null) return;
            var part = new GameObject("부분 지형 " + piece.Sprite.name);
            part.transform.SetParent(transform, false);
            part.transform.SetPositionAndRotation(piece.Position, Quaternion.Euler(0f, 0f, piece.Rotation));
            part.transform.localScale = new Vector3(piece.Scale.x, piece.Scale.y, 1f);
            var renderer = part.AddComponent<SpriteRenderer>();
            renderer.sprite = piece.Sprite;
            if (cliffMaterial != null) renderer.sharedMaterial = cliffMaterial;
            renderer.sortingOrder = 0;
        }

        private void AddFourCellUpperSprite(Vector3Int firstCell, bool flipX)
        {
            var part = new GameObject("완만한 경사 상부 타일");
            part.transform.SetParent(transform, false);
            // Center 피벗에 맞춰 상부 조각을 경사 방향의 끝 두 칸에 놓는다.
            part.transform.position = new Vector3(firstCell.x + (flipX ? 0.5f : 2.5f), firstCell.y, 0f);
            var renderer = part.AddComponent<SpriteRenderer>();
            renderer.sprite = GetSlopeUpperSpriteWithoutFootEdge();
            if (cliffMaterial != null) renderer.sharedMaterial = cliffMaterial;
            renderer.flipX = flipX;
            renderer.sortingOrder = 0;
        }

        private Sprite GetSlopeUpperSpriteWithoutFootEdge()
        {
            if (clippedSlopeUpperSprite != null || fourCellSlopeUpperSprite == null)
                return clippedSlopeUpperSprite != null ? clippedSlopeUpperSprite : fourCellSlopeUpperSprite;
            Rect rect = fourCellSlopeUpperSprite.rect;
            if (rect.width <= 1f) return fourCellSlopeUpperSprite;
            Vector2 pivot = new(
                (fourCellSlopeUpperSprite.pivot.x - 1f) / (rect.width - 1f),
                fourCellSlopeUpperSprite.pivot.y / rect.height);
            clippedSlopeUpperSprite = Sprite.Create(
                fourCellSlopeUpperSprite.texture,
                new Rect(rect.x + 1f, rect.y, rect.width - 1f, rect.height),
                pivot,
                fourCellSlopeUpperSprite.pixelsPerUnit);
            clippedSlopeUpperSprite.name = fourCellSlopeUpperSprite.name + "_발치선제거";
            return clippedSlopeUpperSprite;
        }

        private bool TryAddOfficialTerrain(QuantumOfficialStageAsset stage)
        {
            var prefab = stage != null ? stage.SourceStagePrefab : null;
            if (prefab == null) return false;
            var instance = Instantiate(prefab, transform, false);
            instance.name = "원본 공식 지형 - " + stage.StageId;
            foreach (var tilemapRenderer in instance.GetComponentsInChildren<TilemapRenderer>(true))
            {
                var tilemap = tilemapRenderer.GetComponent<Tilemap>();
                var groundCollider = tilemapRenderer.GetComponent<TilemapCollider2D>();
                bool terrain = tilemapRenderer.enabled && tilemapRenderer.GetComponent<QuantumStageTerrainToggle>() == null &&
                    (groundCollider != null &&
                        (groundCollider.CompareTag("Ground") || groundCollider.CompareTag("Through") || groundCollider.CompareTag("OnlyObj")) ||
                     groundCollider == null && (tilemapRenderer.name == "Background" || tilemapRenderer.CompareTag("Reset")));
                tilemapRenderer.enabled = terrain;
                if (terrain && tilemap == null) tilemapRenderer.enabled = false;
                if (!tilemapRenderer.enabled || groundCollider == null) continue;
                if (groundCollider.CompareTag("Ground")) ApplyCliffMaterial(tilemap, tilemapRenderer);
                else if (groundCollider.CompareTag("Through")) ApplyOneWayMaterial(tilemapRenderer);
            }
            foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
                if (renderer is not TilemapRenderer && renderer.GetComponent<TextMeshPro>() == null) renderer.enabled = false;
            foreach (var collider in instance.GetComponentsInChildren<Collider2D>(true)) collider.enabled = false;
            foreach (var behaviour in instance.GetComponentsInChildren<MonoBehaviour>(true))
                if (behaviour is not TextMeshPro) behaviour.enabled = false;
            foreach (var animator in instance.GetComponentsInChildren<Animator>(true)) animator.enabled = false;
            motions?.BindStageVisuals(instance.transform);
            return instance.GetComponentsInChildren<TilemapRenderer>(true).Any(renderer => renderer.enabled);
        }

        private int SelectTerrainShape(bool[] samples, out bool flipX)
        {
            flipX = false;
            int filled = CountSamples(samples);
            if (filled >= samples.Length - 2) return fullCellTile;

            if (MatchesTerrainShape(samples, SteepSlopeShape, out flipX)) return steepSlopeTile;
            if (MatchesTerrainShape(samples, GentleSlopeFirstShape, out flipX)) return gentleSlopeFirstTile;
            if (MatchesTerrainShape(samples, GentleSlopeSecondShape, out flipX)) return gentleSlopeSecondTile;

            int top = 0, middle = 0, bottom = 0, left = 0, right = 0;
            for (int y = 0; y < TerrainShapeSamples; y++)
            for (int x = 0; x < TerrainShapeSamples; x++)
            {
                if (!samples[y * TerrainShapeSamples + x]) continue;
                if (y >= 12) top++;
                if (y >= 6 && y <= 9) middle++;
                if (y <= 3) bottom++;
                if (x <= 3) left++;
                if (x >= 12) right++;
            }
            if (top >= 48 && bottom == 0 && middle == 0) return topPlateTile;
            if (middle >= 48 && top == 0 && bottom == 0) return middlePlateTile;
            if (bottom >= 48 && top == 0 && middle == 0) return bottomPlateTile;
            if (left >= 64 && right == 0) return leftHalfTile;
            if (right >= 64 && left == 0) return rightHalfTile;
            flipX = false;
            return fullCellTile;
        }

        private bool[] SampleTerrainCell(FlipFriendsTerrainContour[] contours, Vector3Int cell)
        {
            var samples = new bool[TerrainShapeSamples * TerrainShapeSamples];
            for (int y = 0; y < TerrainShapeSamples; y++)
            for (int x = 0; x < TerrainShapeSamples; x++)
                samples[y * TerrainShapeSamples + x] = Contains(contours,
                    new Vector2(cell.x - 0.5f + (x + 0.5f) / TerrainShapeSamples,
                        cell.y - 0.5f + (y + 0.5f) / TerrainShapeSamples));
            return samples;
        }

        private static bool MatchesTerrainShape(bool[] samples, Vector2[] shape, out bool flipX)
        {
            int directTargetCount = 0;
            int flippedTargetCount = 0;
            int actualCount = CountSamples(samples);
            int directOverlap = 0;
            int flippedOverlap = 0;
            for (int y = 0; y < TerrainShapeSamples; y++)
            for (int x = 0; x < TerrainShapeSamples; x++)
            {
                var point = new Vector2((x + 0.5f) / TerrainShapeSamples - 0.5f,
                    (y + 0.5f) / TerrainShapeSamples - 0.5f);
                bool direct = ContainsPolygon(shape, point);
                bool flipped = ContainsPolygon(shape, new Vector2(-point.x, point.y));
                bool actual = samples[y * TerrainShapeSamples + x];
                if (direct) directTargetCount++;
                if (flipped) flippedTargetCount++;
                if (direct && actual) directOverlap++;
                if (flipped && actual) flippedOverlap++;
            }
            float directScore = directOverlap / (float)Mathf.Max(1, directTargetCount + actualCount - directOverlap);
            float flippedScore = flippedOverlap / (float)Mathf.Max(1, flippedTargetCount + actualCount - flippedOverlap);
            flipX = flippedScore > directScore;
            return Mathf.Max(directScore, flippedScore) >= 0.88f;
        }

        private static int CountSamples(bool[] samples)
        {
            int count = 0;
            for (int i = 0; i < samples.Length; i++) if (samples[i]) count++;
            return count;
        }

        private static bool MatchesTwoCellSlope(bool[] samples, out bool isDown)
        {
            int directTarget = 0, flippedTarget = 0, directOverlap = 0, flippedOverlap = 0, actual = 0;
            const int width = TerrainShapeSamples * 2;
            for (int y = 0; y < TerrainShapeSamples; y++)
            for (int x = 0; x < width; x++)
            {
                var point = new Vector2((x + 0.5f) / TerrainShapeSamples - 1f,
                    (y + 0.5f) / TerrainShapeSamples - 0.5f);
                bool direct = ContainsPolygon(TwoCellSlopeShape, point);
                bool flipped = ContainsPolygon(TwoCellSlopeShape, new Vector2(-point.x, point.y));
                bool filled = samples[y * width + x];
                if (direct) directTarget++;
                if (flipped) flippedTarget++;
                if (filled) actual++;
                if (direct && filled) directOverlap++;
                if (flipped && filled) flippedOverlap++;
            }
            float directScore = directOverlap / (float)Mathf.Max(1, directTarget + actual - directOverlap);
            float flippedScore = flippedOverlap / (float)Mathf.Max(1, flippedTarget + actual - flippedOverlap);
            isDown = flippedScore > directScore;
            return Mathf.Max(directScore, flippedScore) >= 0.88f;
        }

        private static bool MatchesFourCellSlope(bool[] samples, out bool isDown)
        {
            int directTarget = 0, flippedTarget = 0, directOverlap = 0, flippedOverlap = 0, actual = 0;
            const int width = TerrainShapeSamples * 4;
            for (int y = 0; y < TerrainShapeSamples; y++)
            for (int x = 0; x < width; x++)
            {
                var point = new Vector2((x + 0.5f) / TerrainShapeSamples - 2f,
                    (y + 0.5f) / TerrainShapeSamples - 0.5f);
                bool direct = ContainsPolygon(FourCellSlopeShape, point);
                bool flipped = ContainsPolygon(FourCellSlopeShape, new Vector2(-point.x, point.y));
                bool filled = samples[y * width + x];
                if (direct) directTarget++;
                if (flipped) flippedTarget++;
                if (filled) actual++;
                if (direct && filled) directOverlap++;
                if (flipped && filled) flippedOverlap++;
            }
            float directScore = directOverlap / (float)Mathf.Max(1, directTarget + actual - directOverlap);
            float flippedScore = flippedOverlap / (float)Mathf.Max(1, flippedTarget + actual - flippedOverlap);
            isDown = flippedScore > directScore;
            return Mathf.Max(directScore, flippedScore) >= 0.88f;
        }

        private static bool ContainsPolygon(Vector2[] vertices, Vector2 point)
        {
            bool inside = false;
            for (int i = 0, j = vertices.Length - 1; i < vertices.Length; j = i++)
            {
                var a = vertices[i];
                var b = vertices[j];
                if ((a.y > point.y) != (b.y > point.y) &&
                    point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }

        private static bool Contains(FlipFriendsTerrainContour[] contours, Vector2 point)
        {
            bool inside = false;
            foreach (var contour in contours)
            {
                var vertices = contour.Vertices;
                for (int i = 0, j = vertices.Length - 1; i < vertices.Length; j = i++)
                {
                    var a = new Vector2(vertices[i].X.AsFloat, vertices[i].Y.AsFloat);
                    var b = new Vector2(vertices[j].X.AsFloat, vertices[j].Y.AsFloat);
                    if ((a.y > point.y) != (b.y > point.y) && point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                        inside = !inside;
                }
            }
            return inside;
        }

        // 로프 판정 폭은 스프라이트보다 좁다. 줄 그림은 스프라이트 원래 폭으로 두고 높이만 반복한다.
        private void AddRope(QuantumMapBox box)
        {
            if (canopyRope != null)
            {
                // 나란한 두 줄 사이의 장치 안내와 매달린 슬라임이 잘 보이도록 굵기를 제한한다.
                const float maxWidth = 0.25f;
                var size = ToVector(box.Size);
                size.x = Mathf.Min(size.x, maxWidth);
                var rope = AddSprite("Canopy Rope", ToVector(box.Center), size, whiteSprite);
                rope.sharedMaterial = canopyRope;
                rope.color = new Color32(205, 217, 212, 255);
                rope.sortingOrder = 1;
                return;
            }
            if (ropeSprite == null) { AddBox(box, new Color(0.85f, 0.65f, 0.3f), "로프 표시"); return; }
            AddTiled("로프 표시", ToVector(box.Center), new Vector2(ropeSprite.bounds.size.x, box.Size.Y.AsFloat), ropeSprite);
        }

        private void AddGoal(QuantumMapBox box)
        {
            var center = ToVector(box.Center);
            var size = ToVector(box.Size);
            float side = size.y;
            if (finishFlag != null)
            {
                // 원화의 48도트 중 깃대 중심은 왼쪽에서 38.5도트 위치다.
                const float poleOffset = 14.5f / 48;
                var flag = AddSprite("Star Flag", center - Vector2.right * (side * poleOffset), Vector2.one * side, whiteSprite);
                flag.sharedMaterial = finishFlag;
                return;
            }
            if (goalSprite == null) { AddBox(box, new Color(0.3f, 0.9f, 0.4f, 0.6f), "도착점 표시"); return; }
            AddSprite("도착점 표시", new Vector2(center.x - (side - size.x) / 2, center.y), new Vector2(side, side), goalSprite);
        }

        private void AddBox(QuantumMapBox box, Color color, string label)
        {
            var view = new GameObject(label);
            view.transform.SetParent(transform, false);
            view.transform.position = new Vector3(box.Center.X.AsFloat, box.Center.Y.AsFloat, 0);
            view.transform.localScale = new Vector3(box.Size.X.AsFloat, box.Size.Y.AsFloat, 1);
            var renderer = view.AddComponent<SpriteRenderer>();
            renderer.sprite = whiteSprite;
            renderer.color = color;
        }

        private void Update()
        {
            var flow = QuantumGameFlow.Instance;
            var session = flow?.Session;
            if (isReturning || session?.Runner == null) return;
            if (!session.Runner.IsRunning)
            {
                Finish("Quantum 세션이 중단되었습니다. 준비 화면에서 다시 시작할 수 있습니다.");
                return;
            }
            var frame = session.Runner.Game.Frames;
            if (frame.Predicted != null)
            {
                var localPlayers = session.Runner.Game.GetLocalPlayers();
                players?.Draw(frame.Predicted, localPlayers.Count > 0 ? localPlayers[0] : null);
                slimeEffects?.Draw(lastVerifiedFrame, frame.Predicted.Number);
            }
            if (frame.Predicted != null) boxes?.Draw(frame.Predicted);
            if (frame.Predicted != null) devices?.Draw(frame.Predicted);
            if (frame.Predicted != null) motions?.Draw(frame.Predicted);
            if (frame.Predicted != null) conveyorIcons?.Draw(frame.Predicted);
            if (frame.Predicted != null) cannons?.Draw(frame.Predicted);
            if (frame.Predicted != null)
            {
                bool canReadLocalCameraInput = !isResultOpen && !isReturning;
                var viewRequest = canReadLocalCameraInput
                    ? session.ReadCameraViewRequest()
                    : CameraViewRequest.None;
                var spectatorStep = canReadLocalCameraInput
                    ? session.ReadSpectatorStep()
                    : SpectatorStep.None;
                cameraRig?.Draw(frame.Predicted, session.Runner.Game, session.Client != null, viewRequest, spectatorStep);
            }
            // 관전 대상은 cameraRig.Draw에서 갱신되므로 HUD 안내를 그 뒤에 맞춘다.
            if (frame.Predicted != null && !isResultOpen) RefreshPlayHints(session, frame.Predicted);
            if (session.Client != null && (!session.Client.IsConnectedAndReady ||
                ((!isResultOpen || flow.Lobby == null) && session.Client.CurrentRoom?.PlayerCount != session.PlayerCount)))
            {
                Finish("참가자 연결이 종료되어 준비 화면으로 돌아왔습니다. 다시 시작할 수 있습니다.");
                return;
            }
            if (isResultOpen || frame.Verified == null) return;
            if (frame.Verified.FlipFriendsCompletedFrame > 0)
                ShowCompletion(flow, session, frame.Verified);
            else if (QuantumGameFlow.IsPlayerStage(flow.RunningOfficialStage))
                RefreshClock(frame.Verified);
        }

        private void RefreshClock(Frame frame)
        {
            int start = frame.FlipFriendsMotionStartedFrame;
            if (start <= 0) return;
            int seconds = StageChallenge.ElapsedFrames(start, frame.Number) / StageChallenge.FramesPerSecond;
            if (seconds == displayedSeconds) return;
            displayedSeconds = seconds;
            mapTitleText.text = $"{stageTitle}   {seconds / 60:00}:{seconds % 60:00}";
            ResizeStatusPanel();
        }

        private void RefreshPlayHints(QuantumGameSession session, Frame frame)
        {
            var game = session.Runner.Game;
            var localPlayers = game.GetLocalPlayers();
            var localSlots = game.GetLocalPlayerSlots();
            Array.Clear(currentHints, 0, currentHints.Length);
            var query = frame.Filter<Transform2D, FlipFriendsPlayer>();
            while (query.Next(out _, out var transform, out var player))
            {
                if (player.IsFinished || FlipFriendsRespawnSystem.IsBlocked(frame, player)) continue;
                for (int index = 0; index < localPlayers.Count && index < localSlots.Count; index++)
                {
                    if (localPlayers[index] != player.Player) continue;
                    int slot = localSlots[index];
                    if (slot < 0 || slot >= currentHints.Length) break;
                    var keys = session.GetPlayHints(slot);
                    if (player.Carrier.IsValid)
                        currentHints[slot] = frame.Number >= player.EscapeFrame
                            ? (Hint.Escape, 0, keys.Jump, null)
                            : (Hint.EscapeWaiting, 0, null, null);
                    else if (FlipFriendsMovementSystem.CanReachGoal(frame, transform, player))
                        currentHints[slot] = (Hint.Goal, 0, keys.Up, null);
                    else if (player.Held.IsValid)
                        currentHints[slot] = (Hint.Carry,
                            frame.TryGet<FlipFriendsPlayer>(player.Held, out var target) ? (int)target.Player + 1 : 0,
                            keys.Interact, keys.Down);
                    break;
                }
            }
            if (session.Client != null && cameraRig != null && cameraRig.SpectatedPlayer.HasValue)
            {
                int slot = localSlots.Count > 0 ? localSlots[0] : 0;
                if (slot >= 0 && slot < currentHints.Length)
                {
                    var keys = session.GetPlayHints(slot);
                    currentHints[slot] = (Hint.Spectate, (int)cameraRig.SpectatedPlayer.Value + 1, keys.Previous, keys.Next);
                }
            }

            bool changed = false;
            for (int slot = 0; slot < currentHints.Length; slot++)
            {
                changed |= currentHints[slot] != displayedHints[slot];
                displayedHints[slot] = currentHints[slot];
            }
            if (!changed) return;

            hintText.Clear();
            int count = 0;
            for (int slot = 0; slot < currentHints.Length; slot++)
            {
                var hint = currentHints[slot];
                if (hint.Kind == Hint.None) continue;
                if (count > 0) hintText.Append(count % 2 == 0 ? "\n" : "  ·  ");
                if (session.Client == null && session.PlayerCount > 1) hintText.Append(slot + 1).Append("P ");
                switch (hint.Kind)
                {
                    case Hint.Carry:
                        if (hint.Target > 0) hintText.Append(GameLanguage.Source("{0}P 들고 있음 · ", hint.Target));
                        hintText.Append(GameLanguage.Source("{0} 던지기 / {1}+{0} 놓기", hint.Primary, hint.Secondary));
                        break;
                    case Hint.EscapeWaiting:
                        hintText.Append(GameLanguage.Source("들려 있음 · 잠시 후 탈출 가능"));
                        break;
                    case Hint.Escape:
                        hintText.Append(GameLanguage.Source("이동 / {0} 탈출", hint.Primary));
                        break;
                    case Hint.Goal:
                        hintText.Append(GameLanguage.Source("{0} 도착", hint.Primary));
                        break;
                    case Hint.Spectate:
                        hintText.Append(GameLanguage.Source("관전 중 · {0}P · {1}/{2} 전환", hint.Target, hint.Primary, hint.Secondary));
                        break;
                }
                count++;
            }
            status.text = hintText.ToString();
            ResizeStatusPanel();
        }

        private void ResizeStatusPanel()
        {
            bool hasHints = !string.IsNullOrEmpty(status.text);
            float width = Mathf.Max(mapTitleText.preferredWidth, hasHints ? status.preferredWidth : 0f);
            statusPanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal,
                Mathf.Clamp(width + StatusHorizontalPadding, StatusMinimumWidth, StatusMaximumWidth));
            float hintHeight = hasHints ? HintLineHeight * (status.text.Contains('\n') ? 2 : 1) : 0f;
            statusPanel.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, TitleOnlyHeight + hintHeight);
            status.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, hintHeight);
        }

        public void ReturnToMenu() => Finish(isResultOpen ? CompletionMessage : "Quantum 플레이를 종료했습니다. 다시 시작할 수 있습니다.");

        private void Retry() => Continue(flow => flow.RetryStageAsync());

        private void Advance() => Continue(flow => flow.AdvanceStageAsync());

        private async void Continue(Func<QuantumGameFlow, System.Threading.Tasks.Task> start)
        {
            var flow = QuantumGameFlow.Instance;
            if (isReturning || !isResultOpen || flow?.CanRetryStage != true) return;
            isReturning = true;
            try { await start(flow); }
            catch (Exception error) { Debug.LogException(error, this); }
            finally { isReturning = false; }
        }

        private void RefreshTimeResult(int players)
        {
            string time = StageChallenge.FormatTime(finishFrames);
            if (previousBest <= 0)
                resultMessageText.text = GameLanguage.Source("{0}인 첫 기록  {1}", players, time);
            else if (StageChallenge.IsImprovement(finishFrames, previousBest))
                resultMessageText.text = GameLanguage.Source("{0}인 신기록!  {1}  (-{2})", players, time,
                    StageChallenge.FormatTime(previousBest - finishFrames));
            else
                resultMessageText.text = GameLanguage.Source("{0}인 기록  {1}   최고  {2}", players, time,
                    StageChallenge.FormatTime(previousBest));
        }

        private void ShowCompletion(QuantumGameFlow flow, QuantumGameSession session, Frame verified)
        {
            isResultOpen = true;
            if (session.CompletionTarget.IsValid) MapCompletionProgress.TryRecord(session.CompletionTarget);
            session.IsInputEnabled = false;
            if (QuantumGameFlow.IsPlayerStage(flow.RunningOfficialStage) && session.CompletionTarget.IsValid)
            {
                // 장치가 전원 생성을 기다린 뒤 시작하는 틱을 써서 로딩과 예측 프레임을 제외한다.
                finishFrames = StageChallenge.ElapsedFrames(verified.FlipFriendsMotionStartedFrame, verified.FlipFriendsCompletedFrame);
                if (finishFrames > 0)
                {
                    previousBest = StageRecords.Best(session.CompletionTarget, session.PlayerCount);
                    StageRecords.Record(session.CompletionTarget, session.PlayerCount, finishFrames);
                    mapTitleText.text = stageTitle;
                    resultMessageText.GetComponent<LocalizedLabel>()?.SetKey(null);
                    RefreshTimeResult(session.PlayerCount);
                }
            }
            status.text = string.Empty;
            ResizeStatusPanel();
            returnButton.gameObject.SetActive(false);
            bool canRetry = flow.CanRetryStage;
            bool hasNext = flow.NextStage != null;
            retryButton.gameObject.SetActive(canRetry);
            nextButton.gameObject.SetActive(hasNext);
            ArrangeResultButtons(hasNext, canRetry);
            resultBanner.SetActive(true);
            StartCoroutine(StageClearCelebration.Play((RectTransform)resultBanner.transform));
            UIInputModeController.RequestSelection((hasNext ? nextButton : canRetry ? retryButton : resultMenuButton).gameObject);
        }

        private void ArrangeResultButtons(bool hasNext, bool canRetry)
        {
            var buttons = new List<Button>();
            if (hasNext) buttons.Add(nextButton);
            if (canRetry) buttons.Add(retryButton);
            buttons.Add(resultMenuButton);

            if (hasNext)
            {
                ((RectTransform)resultBanner.transform).SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, ResultBannerWidthWithNext);
                // 강조색은 기본 동작 하나에만 남긴다.
                retryButton.image.sprite = resultMenuButton.image.sprite;
                retryButton.GetComponentInChildren<TMP_Text>(true).color = resultMenuButton.GetComponentInChildren<TMP_Text>(true).color;
            }
            float width = hasNext ? ResultButtonWidthWithNext : ResultButtonWidth;
            for (int i = 0; i < buttons.Count; i++)
            {
                var rect = (RectTransform)buttons[i].transform;
                rect.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, width);
                rect.anchoredPosition = new Vector2((i - (buttons.Count - 1) * 0.5f) * (width + ResultButtonGap), rect.anchoredPosition.y);
                buttons[i].navigation = new UnityEngine.UI.Navigation
                {
                    mode = UnityEngine.UI.Navigation.Mode.Explicit,
                    selectOnLeft = buttons[(i + buttons.Count - 1) % buttons.Count],
                    selectOnRight = buttons[(i + 1) % buttons.Count]
                };
            }
        }

        private async void Finish(string message)
        {
            if (isReturning) return;
            isReturning = true;
            try
            {
                if (QuantumGameFlow.Instance != null) await QuantumGameFlow.Instance.ReturnAsync(message);
                else await UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Main");
            }
            catch (Exception error) { Debug.LogException(error); }
        }

        private void OnDestroy()
        {
            if (clippedSlopeUpperSprite != null) Destroy(clippedSlopeUpperSprite);
            GameLanguage.Changed -= RefreshLanguage;
            if (inputManager != null) inputManager.OnMenuEvent -= ReturnToMenu;
            if (returnButton != null) returnButton.onClick.RemoveListener(ReturnToMenu);
            if (retryButton != null) retryButton.onClick.RemoveListener(Retry);
            if (resultMenuButton != null) resultMenuButton.onClick.RemoveListener(ReturnToMenu);
            if (nextButton != null) nextButton.onClick.RemoveListener(Advance);
            verifiedSubscription?.Dispose();
            players?.Dispose();
            slimeEffects?.Dispose();
            boxes?.Dispose();
            devices?.Dispose();
            motions?.Dispose();
            conveyorIcons?.Dispose();
            cannons?.Dispose();
            cameraRig?.Dispose();
            tileSprites.Dispose();
            if (whiteSprite != null) Destroy(whiteSprite);
        }
    }
}
