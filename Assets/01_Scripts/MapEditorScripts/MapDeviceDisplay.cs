using FlipFriends.Maps;
using FlipFriends.Network;
using Quantum;
using TMPro;
using UnityEngine;

// 맵 에디터의 장치 그림. 플레이 화면과 같은 재질을 쓰고, 편집에 필요한 연결 번호와 이동 경로를 덧그린다.
public sealed class MapDeviceDisplay
{
    private const int DeviceOrder = 3;
    private const int GuideOrder = 9;
    private const int BadgeOrder = 12;
    private const float GuideThickness = 0.08f;
    private const float GuideAlpha = 0.45f;
    private const float BadgeFontSize = 6f;
    private static readonly int DropAspect = Shader.PropertyToID("_DropAspect");
    private static readonly Color PathTint = new(0.6f, 1f, 0.85f, GuideAlpha);
    private static readonly Color RangeTint = new(1f, 0.45f, 0.35f, GuideAlpha);
    private static readonly Color BadgeInk = new Color32(7, 53, 56, 255);

    private readonly MapVisualTheme theme;
    private readonly Sprite whiteSprite;

    public MapDeviceDisplay(MapVisualTheme theme, Sprite whiteSprite)
    {
        this.theme = theme;
        this.whiteSprite = whiteSprite;
    }

    private QuantumMotionViews.Art Art => theme != null ? theme.MotionArt : null;

    public void Build(Transform parent, MapDeviceDefinition device, PaletteEntry entry, MapDeviceSettings settings, float rotation, bool hasGuides)
    {
        Rect area = device.GetArea(settings);
        DrawBody(parent, device, entry, settings, area, rotation, Vector2.zero, 1f);
        if (!hasGuides) return;

        Vector2 travel = device.GetTravel(settings);
        if (travel != Vector2.zero)
        {
            AddGuideLine(parent, area.center, travel, PathTint);
            DrawBody(parent, device, entry, settings, area, rotation, travel, GuideAlpha);
        }

        if (device.Kind == MapDeviceKind.Cannon)
            AddGuideLine(parent, Vector2.right * 0.5f, Vector2.right * device.Value(settings, MapDeviceParameter.Distance), RangeTint);

        int link = device.Value(settings, MapDeviceParameter.Link);
        if (link > 0) AddBadge(parent, area, link);
        int order = device.Value(settings, MapDeviceParameter.Order);
        if (order > 0) AddBadge(parent, area, order);
    }

    private void DrawBody(Transform parent, MapDeviceDefinition device, PaletteEntry entry, MapDeviceSettings settings, Rect area,
        float rotation, Vector2 offset, float alpha)
    {
        Vector2 center = area.center + offset;
        switch (device.Kind)
        {
            case MapDeviceKind.MovingPlatform:
                AddMaterialPart(parent, center, area.size, MotionMaterial(QuantumMotionKind.Platform, entry.thumbnail, false), entry.thumbnail, alpha);
                break;
            case MapDeviceKind.FallingPlatform:
            {
                // 그림은 한 칸 높이의 블록이고 판정만 얇은 윗면이다.
                var size = new Vector2(area.width, 1f);
                SpriteRenderer block = AddMaterialPart(parent, new Vector2(center.x, offset.y), size,
                    MotionMaterial(QuantumMotionKind.Platform, entry.thumbnail, true), entry.thumbnail, alpha);
                var properties = new MaterialPropertyBlock();
                block.GetPropertyBlock(properties);
                properties.SetFloat(DropAspect, size.x / size.y);
                block.SetPropertyBlock(properties);
                break;
            }
            case MapDeviceKind.ToggleBlock:
            {
                // 처음에 꺼진 블록은 통과할 수 있으므로 플레이 화면처럼 흐리게 보인다.
                bool isOn = device.Value(settings, MapDeviceParameter.State) == MapDeviceCatalog.StateOn;
                AddSprite(parent, center, area.size, isOn ? entry.thumbnail : entry.ActiveSprite, isOn ? alpha : GuideAlpha);
                break;
            }
            case MapDeviceKind.ToggleButton:
            case MapDeviceKind.PlayerPad:
            case MapDeviceKind.CratePad:
            {
                Material material = SwitchMaterial(device.Kind, entry.thumbnail);
                if (material != null) AddMaterialPart(parent, center, area.size, material, entry.thumbnail, alpha);
                else AddSprite(parent, offset, Vector2.one, entry.thumbnail, alpha);
                break;
            }
            case MapDeviceKind.Conveyor:
                DrawConveyor(parent, center, Mathf.RoundToInt(area.width),
                    device.Value(settings, MapDeviceParameter.Direction) == MapDeviceCatalog.DirectionLeft, entry.thumbnail);
                break;
            case MapDeviceKind.MovingSpike:
                AddMaterialPart(parent, center, area.size, MotionMaterial(QuantumMotionKind.MovingTrap, entry.thumbnail, false), entry.thumbnail, alpha);
                break;
            case MapDeviceKind.Cannon:
            {
                SpriteRenderer body = AddHazard(parent, center, area.size, entry.thumbnail, alpha);
                // 왼쪽을 향하면 플레이 화면처럼 거꾸로 서지 않게 한다.
                body.flipY = Mathf.RoundToInt(Mathf.Repeat(rotation, 360f) / 90f) == 2;
                break;
            }
            case MapDeviceKind.Spike:
                AddHazard(parent, center, area.size, entry.thumbnail, alpha);
                break;
            default:
                AddSprite(parent, center, area.size, entry.thumbnail, alpha);
                break;
        }
    }

    private Material MotionMaterial(QuantumMotionKind kind, Sprite sprite, bool isFalling) =>
        Art?.Select(new QuantumMotionSource { kind = (int)kind, sprite = sprite, disableColliderWhenFalling = isFalling });

    private Material SwitchMaterial(MapDeviceKind kind, Sprite sprite) => Art?.SelectSwitch(new FlipFriendsStageSwitchConfig
    {
        IsDoor = kind != MapDeviceKind.ToggleButton,
        DetectPlayers = kind != MapDeviceKind.CratePad,
        DetectBoxes = kind == MapDeviceKind.CratePad
    }, sprite).idle;

    private void DrawConveyor(Transform parent, Vector2 center, int length, bool isLeft, Sprite fallback)
    {
        if (Art == null || !Art.HasConveyor)
        {
            AddSprite(parent, center, new Vector2(length, 1f), fallback, 1f);
            return;
        }

        Transform belt = Art.CreateConveyor(parent, length, DeviceOrder, isLeft);
        belt.localPosition = center;
        foreach (Animator animator in belt.GetComponentsInChildren<Animator>())
            QuantumMotionViews.Art.ShowConveyorDirection(animator, isLeft);
    }

    private SpriteRenderer AddMaterialPart(Transform parent, Vector2 position, Vector2 size, Material material, Sprite fallback, float alpha)
    {
        SpriteRenderer part = AddSprite(parent, position, size, material != null ? whiteSprite : fallback, alpha);
        if (material != null) part.sharedMaterial = material;
        return part;
    }

    // 새 위험물 그림에는 경고색이 이미 들어 있다.
    private SpriteRenderer AddHazard(Transform parent, Vector2 position, Vector2 size, Sprite sprite, float alpha)
    {
        SpriteRenderer part = AddSprite(parent, position, size, sprite, alpha);
        if (theme == null || !theme.GimmickSprites.Has(sprite)) part.color = WithAlpha(QuantumMotionViews.HazardTint, alpha);
        return part;
    }

    private SpriteRenderer AddSprite(Transform parent, Vector2 position, Vector2 size, Sprite sprite, float alpha)
    {
        var part = new GameObject("Device Part");
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        Vector2 original = sprite != null ? sprite.bounds.size : Vector2.one;
        part.transform.localScale = new Vector3(size.x / original.x, size.y / original.y, 1f);
        var renderer = part.AddComponent<SpriteRenderer>();
        if (theme != null && sprite != null) theme.GimmickSprites.Fit(renderer, sprite, size);
        else renderer.sprite = sprite;
        renderer.sortingOrder = DeviceOrder;
        renderer.color = new Color(1f, 1f, 1f, alpha);
        return renderer;
    }

    private void AddGuideLine(Transform parent, Vector2 start, Vector2 travel, Color color)
    {
        var size = new Vector2(Mathf.Max(Mathf.Abs(travel.x), GuideThickness), Mathf.Max(Mathf.Abs(travel.y), GuideThickness));
        SpriteRenderer line = AddSprite(parent, start + travel * 0.5f, size, whiteSprite, 1f);
        line.name = "Device Guide";
        line.color = color;
        line.sortingOrder = GuideOrder;
    }

    // 같은 번호끼리 이어진다는 것을 놓인 자리에서 바로 알 수 있게 숫자를 장치 위에 띄운다.
    private void AddBadge(Transform parent, Rect area, int number)
    {
        const float badgeSize = 0.5f;
        var position = new Vector2(area.xMin + badgeSize * 0.5f, Mathf.Max(area.yMax, 0f) + badgeSize * 0.5f);
        SpriteRenderer plate = AddSprite(parent, position, Vector2.one * badgeSize, whiteSprite, 1f);
        plate.name = "Device Badge";
        plate.color = LinkColor(number);
        plate.sortingOrder = BadgeOrder;

        var labelObject = new GameObject("Device Badge Label");
        labelObject.transform.SetParent(parent, false);
        labelObject.transform.localPosition = position;
        var label = labelObject.AddComponent<TextMeshPro>();
        label.text = number.ToString();
        label.fontSize = BadgeFontSize * badgeSize;
        label.color = BadgeInk;
        label.alignment = TextAlignmentOptions.Center;
        label.rectTransform.sizeDelta = Vector2.one;
        label.sortingOrder = BadgeOrder + 1;
    }

    private static Color LinkColor(int number) => Color.HSVToRGB(Mathf.Repeat(number * 0.23f, 1f), 0.35f, 1f);

    private static Color WithAlpha(Color color, float alpha)
    {
        color.a = alpha;
        return color;
    }
}
