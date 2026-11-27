using System.Collections.Generic;
using FlipFriends.Network;
using Quantum;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

internal sealed class QuantumWaitingRoomView : MonoBehaviour
{
    private const float FooterHeight = 124;
    private const float WallPadding = 28;
    private const float WallThickness = 20;
    private static readonly Vector2 MapSize = new(372, 252);
    private static readonly Vector2 CharacterLabelSize = new(208, 56);
    private static readonly Color32 ArenaColor = new(21, 31, 43, 255);
    private static readonly Color32 LabelColor = new(247, 247, 226, 255);
    private static readonly Color[] Players = { Color.cyan, Color.yellow, new(1, 0.5f, 0.7f), new(0.65f, 1, 0.4f) };
    private readonly Dictionary<EntityRef, (Image Body, TMP_Text Label)> characters = new();
    private readonly HashSet<EntityRef> visible = new();
    private readonly List<EntityRef> removed = new();
    private RectTransform canvas;
    [SerializeField] private RectTransform background;
    [SerializeField] private RectTransform arena;
    [SerializeField] private RectTransform[] walls = new RectTransform[4];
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
    private RectTransform mapPanel;
    private Vector2 viewportSize;

    private void Awake()
    {
        canvas = (RectTransform)GetComponentInParent<Canvas>().rootCanvas.transform;
        mapPanel = (RectTransform)mapName.transform.parent;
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
        background.sizeDelta = size;
        worldScale = Mathf.Min((size.x - 2 * WallPadding) / QuantumWaitingRoom.Width,
            (size.y - FooterHeight - 2 * WallPadding) / QuantumWaitingRoom.Height);
        arenaSize = new Vector2(QuantumWaitingRoom.Width, QuantumWaitingRoom.Height) * worldScale;
        arena.sizeDelta = arenaSize;
        arena.anchoredPosition = Vector2.up * FooterHeight / 2;
        for (int side = 0; side < 2; side++)
        {
            int direction = 2 * side - 1;
            walls[side].anchoredPosition = Vector2.up * (direction * (arenaSize.y + WallThickness) / 2);
            walls[side].sizeDelta = new Vector2(arenaSize.x + 2 * WallThickness, WallThickness);
            walls[side + 2].anchoredPosition = Vector2.right * (direction * (arenaSize.x + WallThickness) / 2);
            walls[side + 2].sizeDelta = new Vector2(WallThickness, arenaSize.y);
        }
        mapPanel.anchoredPosition = new Vector2(size.x / 2 - MapSize.x / 2 - 56, size.y / 2 - MapSize.y / 2 - 72);
    }

    public void RefreshMap(string name, string encoded)
    {
        mapName.text = name ?? "맵 선택 대기";
        if (previousPreview == encoded && (encoded != null || !mapImage.enabled)) return;
        previousPreview = encoded;
        bool hasPreview = QuantumLobbyPreview.TryPaint(preview, encoded, new Color32(130, 211, 166, 255), ArenaColor);
        mapImage.enabled = hasPreview;
        noPreview.text = hasPreview ? string.Empty : "지형 미리보기 대기 중";
    }

    public void Draw(QuantumGameSession session, QuantumLobby lobby, string message)
    {
        var game = session?.Runner?.Game;
        var frame = game?.Frames.Predicted;
        var previous = game?.Frames.PredictedPrevious;
        connection.text = frame == null ? message ?? "대기실 연결 중…" : string.Empty;
        visible.Clear();
        if (frame != null)
        {
            var players = frame.Filter<Transform2D, FlipFriendsPlayer>();
            while (players.Next(out var entity, out var position, out var player))
            {
                string label = lobby.CharacterLabel(session.WaitingMember(frame, player.Player));
                if (label == null || player.RespawnPending) continue;
                visible.Add(entity);
                if (!characters.TryGetValue(entity, out var view))
                {
                    var body = Create<Image>(arena, "Waiting Slime", Vector2.zero, Vector2.zero);
                    body.sprite = characterSprite;
                    body.preserveAspect = true;
                    body.color = Players[(int)player.Player % Players.Length];
                    view = (body, Label(arena, "Waiting Player Label", Vector2.zero, CharacterLabelSize, 23));
                    view.Label.color = body.color;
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
                view.Label.rectTransform.anchoredPosition = point + Vector2.up * (worldScale / 2 + CharacterLabelSize.y / 2);
                view.Label.text = label;
            }
        }
        removed.Clear();
        foreach (var pair in characters)
        {
            if (visible.Contains(pair.Key)) continue;
            Destroy(pair.Value.Body.gameObject);
            Destroy(pair.Value.Label.gameObject);
            removed.Add(pair.Key);
        }
        foreach (var entity in removed) characters.Remove(entity);
    }

    private TMP_Text Label(Transform parent, string name, Vector2 position, Vector2 size, int fontSize)
    {
        var label = Create<TextMeshProUGUI>(parent, name, position, size);
        label.font = font;
        label.fontSize = fontSize;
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
