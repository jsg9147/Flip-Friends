using System.Collections.Generic;
using FlipFriends.Network;
using Quantum;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class QuantumWaitingRoomView : MonoBehaviour
{
    private const float FooterHeight = 128;
    private const float HorizontalPadding = 112;
    private const float VerticalPadding = 28;
    private const float FloorThickness = 20;
    private static readonly Vector2 NameplateSize = new(216, 64);
    private static readonly Color32 PreviewColor = new(5, 38, 52, 255);
    private static readonly Color32 PreviewTerrainColor = new(130, 211, 166, 255);
    private static readonly Color32 NameplateColor = new(5, 38, 52, 244);
    private static readonly Color32 BadgeColor = new(8, 85, 101, 255);
    private static readonly Color32 LabelColor = new(246, 241, 220, 255);
    private static readonly Color32 ReadyColor = new(183, 239, 53, 255);
    private static readonly Color[] Players = { Color.cyan, Color.yellow, new(1, 0.5f, 0.7f), new(0.65f, 1, 0.4f) };
    private readonly Dictionary<EntityRef, (Image Body, RectTransform Plate, TMP_Text Name, TMP_Text Ready)> characters = new();
    private readonly HashSet<EntityRef> visible = new();
    private readonly List<EntityRef> removed = new();
    private readonly Dictionary<EntityRef, bool> wasReadyByEntity = new();
    private readonly Dictionary<EntityRef, float> readyPopAt = new();
    private RectTransform canvas;
    [SerializeField] private Image leftBackdrop;
    [SerializeField] private Image rightBackdrop;
    [SerializeField] private RectTransform arena;
    [SerializeField] private RectTransform floor;
    private Vector2 arenaSize;
    private float worldScale;
    [SerializeField] private TMP_Text connection;
    [SerializeField] private TMP_Text mapName;
    [SerializeField] private TMP_Text noPreview;
    [SerializeField] private RawImage mapImage;
    private Texture2D preview;
    private string previousPreview;
    [SerializeField] private TMP_FontAsset font;
    [SerializeField] private Sprite characterSprite;
    private Vector2 viewportSize;
    private Color localColor;

    public void SetLocalColor(Color color) => localColor = color;

    private void Awake()
    {
        canvas = (RectTransform)GetComponentInParent<Canvas>().rootCanvas.transform;
        preview = new Texture2D(QuantumLobbyPreview.Width, QuantumLobbyPreview.Height, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Point,
            wrapMode = TextureWrapMode.Clamp
        };
        mapImage.texture = preview;
    }

    public void UpdateLayout()
    {
        var size = canvas.rect.size;
        if (viewportSize == size || size.x <= 0 || size.y <= 0) return;
        viewportSize = size;
        SetBackdropSize(leftBackdrop, size.y);
        SetBackdropSize(rightBackdrop, size.y);
        worldScale = Mathf.Min((size.x - 2 * HorizontalPadding) / QuantumWaitingRoom.Width,
            (size.y - FooterHeight - 2 * VerticalPadding) / QuantumWaitingRoom.Height);
        arenaSize = new Vector2(QuantumWaitingRoom.Width, QuantumWaitingRoom.Height) * worldScale;
        arena.sizeDelta = arenaSize;
        arena.anchoredPosition = Vector2.up * FooterHeight / 2;
        floor.anchoredPosition = Vector2.down * (arenaSize.y + FloorThickness) / 2;
        floor.sizeDelta = new Vector2(arenaSize.x, FloorThickness);
    }

    private static void SetBackdropSize(Image backdrop, float height)
    {
        var source = backdrop.sprite.rect;
        backdrop.rectTransform.sizeDelta = new Vector2(height * source.width / source.height, height);
    }

    public void RefreshMap(string name, string encoded, Texture2D shot)
    {
        mapName.text = name ?? GameLanguage.Source("맵 선택 대기");
        if (shot != null)
        {
            mapImage.texture = shot;
            mapImage.enabled = true;
            previousPreview = null;
        }
        else if (previousPreview != encoded || (encoded == null && mapImage.enabled))
        {
            mapImage.texture = preview;
            previousPreview = encoded;
            mapImage.enabled = QuantumLobbyPreview.TryPaint(preview, encoded, PreviewTerrainColor, PreviewColor);
        }
        noPreview.text = mapImage.enabled ? string.Empty : GameLanguage.Source("지형 미리보기 대기 중");
    }

    public void Draw(QuantumGameSession session, QuantumLobby lobby, string message)
    {
        var game = session?.Runner?.Game;
        var frame = game?.Frames.Predicted;
        var previous = game?.Frames.PredictedPrevious;
        connection.text = frame == null ? message ?? GameLanguage.Source("대기실 연결 중…") : string.Empty;
        visible.Clear();
        if (frame != null)
        {
            var players = frame.Filter<Transform2D, FlipFriendsPlayer>();
            while (players.Next(out var entity, out var position, out var player))
            {
                string memberId = session.WaitingMember(frame, player.Player);
                var member = lobby.CharacterLabel(memberId);
                if (member is not { } label || player.RespawnPending) continue;
                visible.Add(entity);
                if (!characters.TryGetValue(entity, out var view))
                {
                    var body = Create<Image>(arena, "Waiting Slime", Vector2.zero, Vector2.zero);
                    body.sprite = characterSprite;
                    body.preserveAspect = true;
                    body.color = memberId == lobby.LocalId ? localColor : Players[(int)player.Player % Players.Length];
                    var plate = Create<Image>(arena, "Waiting Player Nameplate", Vector2.zero, NameplateSize);
                    plate.color = NameplateColor;
                    var stripe = Create<Image>(plate.transform, "Player Color", new Vector2(0, 30), new Vector2(216, 4));
                    stripe.color = body.color;
                    var badge = Create<Image>(plate.transform, "Ready Badge", new Vector2(0, -14), new Vector2(128, 24));
                    badge.color = BadgeColor;
                    view = (body, plate.rectTransform,
                        Label(plate.transform, "Waiting Player Label", new Vector2(0, 13), new Vector2(196, 26), 22),
                        Label(badge.transform, "Waiting Player Ready", Vector2.zero, new Vector2(128, 24), 18));
                    characters.Add(entity, view);
                }
                var worldPosition = new Vector2(position.Position.X.AsFloat, position.Position.Y.AsFloat);
                // 렌더 주기와 시뮬레이션 틱의 차이를 SDK의 시간 계수로 보간한다.
                if (previous != null && previous.TryGet<Transform2D>(entity, out var previousPosition))
                    worldPosition = Vector2.Lerp(new Vector2(previousPosition.Position.X.AsFloat,
                        previousPosition.Position.Y.AsFloat), worldPosition, game.InterpolationFactor);
                var point = new Vector2(worldPosition.x * worldScale,
                    (worldPosition.y - QuantumWaitingRoom.Bottom) * worldScale - arenaSize.y / 2);
                view.Body.rectTransform.anchoredPosition = point;
                view.Body.rectTransform.sizeDelta = new Vector2(0.8f, 1) * worldScale;
                view.Body.rectTransform.localScale = new Vector3(player.Facing < 0 ? -1 : 1, player.ShrinkTicks > 0 ? 0.55f : 1, 1);
                view.Plate.anchoredPosition = point + Vector2.up * (worldScale / 2 + NameplateSize.y / 2 + 8);
                view.Name.text = label.Name;
                view.Ready.text = label.IsReady ? GameLanguage.Source("준비 완료") : GameLanguage.Source("준비 전");
                view.Ready.color = label.IsReady ? ReadyColor : LabelColor;
                if (wasReadyByEntity.TryGetValue(entity, out bool prevReady) && !prevReady && label.IsReady)
                    readyPopAt[entity] = Time.unscaledTime;
                wasReadyByEntity[entity] = label.IsReady;
                float badgeScale = 1f;
                if (readyPopAt.TryGetValue(entity, out float popStart))
                {
                    float u = (Time.unscaledTime - popStart) / 0.28f;
                    if (u >= 1f) readyPopAt.Remove(entity);
                    else badgeScale = 1f + 0.16f * Mathf.Sin(u * Mathf.PI);
                }
                view.Ready.transform.parent.localScale = Vector3.one * badgeScale;
            }
        }
        removed.Clear();
        foreach (var pair in characters)
        {
            if (visible.Contains(pair.Key)) continue;
            Destroy(pair.Value.Body.gameObject);
            Destroy(pair.Value.Plate.gameObject);
            wasReadyByEntity.Remove(pair.Key);
            readyPopAt.Remove(pair.Key);
            removed.Add(pair.Key);
        }
        foreach (var entity in removed) characters.Remove(entity);
    }

    private TMP_Text Label(Transform parent, string name, Vector2 position, Vector2 size, int fontSize)
    {
        var label = Create<TextMeshProUGUI>(parent, name, position, size);
        label.font = font;
        label.enableAutoSizing = true;
        label.fontSizeMin = 14;
        label.fontSizeMax = fontSize;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.alignment = TextAlignmentOptions.Center;
        label.overflowMode = TextOverflowModes.Ellipsis;
        label.richText = false;
        label.color = LabelColor;
        return label;
    }

    private static T Create<T>(Transform parent, string name, Vector2 position, Vector2 size) where T : Graphic
    {
        var child = new GameObject(name, typeof(RectTransform), typeof(T));
        var graphic = child.GetComponent<T>();
        graphic.raycastTarget = false;
        var rect = graphic.rectTransform;
        rect.SetParent(parent, false);
        rect.anchoredPosition = position;
        rect.sizeDelta = size;
        return graphic;
    }

    private void OnDestroy()
    {
        if (preview != null) Destroy(preview);
    }

    private void OnDisable()
    {
        if (arena != null) Draw(null, null, null);
    }
}
