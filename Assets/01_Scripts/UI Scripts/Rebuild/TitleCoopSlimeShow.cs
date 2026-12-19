using UnityEngine;
using UnityEngine.UI;

// 타이틀 화면 좌우 여백에서 두 슬라임 짝이 들기·던지기와 밟고 오르기 협동 동작을 반복해 보여 준다.
[DisallowMultipleComponent]
public sealed class TitleCoopSlimeShow : MonoBehaviour
{
    private const float CycleSeconds = 5.6f;
    private const float SlimeSize = 52f;
    private const float UpperLedgeY = 124f;
    private const float UpperLedgeOffsetX = 48f;

    private static readonly Color32 LedgeBodyColor = new(8, 85, 101, 255);
    private static readonly Color32 LedgeTopColor = new(183, 239, 53, 255);
    private static readonly Color32 BlueSlime = new(82, 202, 242, 255);
    private static readonly Color32 YellowSlime = new(255, 212, 74, 255);
    private static readonly Color32 GreenSlime = new(116, 232, 122, 255);
    private static readonly Color32 CoralSlime = new(255, 126, 138, 255);

    private RectTransform leftCarrier;
    private RectTransform leftRider;
    private RectTransform rightBooster;
    private RectTransform rightJumper;

    internal static TitleCoopSlimeShow Attach(Transform parent, Sprite slimeSprite)
    {
        if (parent == null || slimeSprite == null) return null;
        var root = new GameObject("Title Coop Slimes", typeof(RectTransform), typeof(TitleCoopSlimeShow));
        var rect = (RectTransform)root.transform;
        rect.SetParent(parent, false);
        rect.SetAsFirstSibling();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        var show = root.GetComponent<TitleCoopSlimeShow>();
        show.Build(rect, slimeSprite);
        return show;
    }

    private void Build(RectTransform root, Sprite slimeSprite)
    {
        var leftStage = CreateAnchor(root, "Left Coop Stage", new Vector2(0f, 0f), new Vector2(316f, 236f));
        CreateLedge(leftStage, "Lower Ledge", new Vector2(0f, -8f), 148f);
        CreateLedge(leftStage, "Upper Ledge", new Vector2(-UpperLedgeOffsetX, UpperLedgeY - 8f), 104f);
        leftCarrier = CreateSlime(leftStage, "Slime 1P", slimeSprite, BlueSlime);
        leftRider = CreateSlime(leftStage, "Slime 2P", slimeSprite, YellowSlime);

        var rightStage = CreateAnchor(root, "Right Coop Stage", new Vector2(1f, 0f), new Vector2(-316f, 236f));
        CreateLedge(rightStage, "Lower Ledge", new Vector2(0f, -8f), 148f);
        CreateLedge(rightStage, "Upper Ledge", new Vector2(UpperLedgeOffsetX, UpperLedgeY - 8f), 104f);
        rightBooster = CreateSlime(rightStage, "Slime 3P", slimeSprite, GreenSlime);
        rightJumper = CreateSlime(rightStage, "Slime 4P", slimeSprite, CoralSlime);
    }

    private void Update()
    {
        if (leftCarrier == null) return;
        float now = Time.unscaledTime;
        AnimateThrowPair(leftCarrier, leftRider, Mathf.Repeat(now, CycleSeconds), -UpperLedgeOffsetX);
        AnimateBoostPair(rightBooster, rightJumper, Mathf.Repeat(now + CycleSeconds * 0.5f, CycleSeconds), UpperLedgeOffsetX);
    }

    private static void AnimateThrowPair(RectTransform carrier, RectTransform rider, float t, float upperX)
    {
        const float startCarrierX = -24f;
        const float startRiderX = 32f;
        const float carryX = -6f;

        if (t < 1.0f)
        {
            float idle = Mathf.Abs(Mathf.Sin(t * Mathf.PI * 2f));
            PlaceSlime(carrier, new Vector2(startCarrierX, idle * 6f), 1f, 1f - 0.06f * idle);
            float idle2 = Mathf.Abs(Mathf.Sin((t + 0.25f) * Mathf.PI * 2f));
            PlaceSlime(rider, new Vector2(startRiderX, idle2 * 8f), -1f, 1f - 0.07f * idle2);
        }
        else if (t < 1.75f)
        {
            float u = (t - 1.0f) / 0.75f;
            float cx = Mathf.Lerp(startCarrierX, 4f, Smooth(u));
            float crouch = u > 0.7f ? Mathf.Sin((u - 0.7f) / 0.3f * Mathf.PI) * 0.14f : 0f;
            PlaceSlime(carrier, new Vector2(cx, 0f), 1f, 1f - crouch);
            Vector2 hop = Parabola(new Vector2(startRiderX, 0f), new Vector2(4f, 40f), 44f, u);
            PlaceSlime(rider, hop, -1f, 1f + 0.08f * Mathf.Sin(u * Mathf.PI));
        }
        else if (t < 2.5f)
        {
            float u = (t - 1.75f) / 0.75f;
            float cx = Mathf.Lerp(4f, carryX, Smooth(u));
            float windup = u > 0.45f ? Smooth((u - 0.45f) / 0.55f) * 0.22f : 0.06f * Mathf.Sin(u * Mathf.PI * 4f);
            PlaceSlime(carrier, new Vector2(cx, 0f), -1f, 1f - windup);
            PlaceSlime(rider, new Vector2(cx, 40f - windup * 26f), -1f, 1f - windup * 0.5f);
        }
        else if (t < 3.4f)
        {
            float u = (t - 2.5f) / 0.9f;
            float stretch = u < 0.35f ? Mathf.Sin(u / 0.35f * Mathf.PI) * 0.20f : 0f;
            PlaceSlime(carrier, new Vector2(carryX, stretch * 16f), -1f, 1f + stretch);
            Vector2 arc = Parabola(new Vector2(carryX, 34f), new Vector2(upperX, UpperLedgeY), 64f, u);
            float landSquash = u > 0.82f ? Mathf.Sin((u - 0.82f) / 0.18f * Mathf.PI) * 0.16f : 0f;
            PlaceSlime(rider, arc, 1f, 1f + (u < 0.5f ? 0.12f * Mathf.Sin(u * 2f * Mathf.PI) : -landSquash));
        }
        else if (t < 4.6f)
        {
            float u = (t - 3.4f) / 1.2f;
            float cheer = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 2f));
            PlaceSlime(carrier, new Vector2(carryX, cheer * 12f), -1f, 1f + 0.08f * cheer);
            float cheerTop = Mathf.Abs(Mathf.Sin((u + 0.15f) * Mathf.PI * 2f));
            PlaceSlime(rider, new Vector2(upperX, UpperLedgeY + cheerTop * 16f), 1f, 1f + 0.10f * cheerTop);
        }
        else
        {
            float u = (t - 4.6f) / 1.0f;
            PlaceSlime(carrier, new Vector2(Mathf.Lerp(carryX, startCarrierX, Smooth(u)), 0f), 1f, 1f);
            Vector2 drop = Parabola(new Vector2(upperX, UpperLedgeY), new Vector2(startRiderX, 0f), 32f, u);
            float land = u > 0.82f ? Mathf.Sin((u - 0.82f) / 0.18f * Mathf.PI) * 0.18f : 0f;
            PlaceSlime(rider, drop, -1f, 1f - land);
        }
    }

    private static void AnimateBoostPair(RectTransform booster, RectTransform jumper, float t, float upperX)
    {
        const float boosterX = -4f;
        const float startJumperX = -46f;

        if (t < 1.1f)
        {
            float u = t / 1.1f;
            float crouch = Smooth(u) * 0.16f;
            PlaceSlime(booster, new Vector2(boosterX, 0f), -1f, 1f - crouch);
            float hop = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 2f));
            PlaceSlime(jumper, new Vector2(startJumperX, hop * 8f), 1f, 1f - 0.06f * hop);
        }
        else if (t < 1.85f)
        {
            float u = (t - 1.1f) / 0.75f;
            float impact = u > 0.72f ? Mathf.Sin((u - 0.72f) / 0.28f * Mathf.PI) * 0.14f : 0f;
            PlaceSlime(booster, new Vector2(boosterX, 0f), 1f, 0.84f - impact);
            Vector2 step = Parabola(new Vector2(startJumperX, 0f), new Vector2(boosterX, 34f), 36f, u);
            PlaceSlime(jumper, step, 1f, 1f + 0.08f * Mathf.Sin(u * Mathf.PI));
        }
        else if (t < 2.8f)
        {
            float u = (t - 1.85f) / 0.95f;
            float spring = u < 0.35f ? Mathf.Sin(u / 0.35f * Mathf.PI) * 0.22f : 0f;
            PlaceSlime(booster, new Vector2(boosterX, spring * 12f), 1f, 1f + spring);
            Vector2 vault = Parabola(new Vector2(boosterX, 34f), new Vector2(upperX, UpperLedgeY), 68f, u);
            float land = u > 0.82f ? Mathf.Sin((u - 0.82f) / 0.18f * Mathf.PI) * 0.16f : 0f;
            PlaceSlime(jumper, vault, -1f, 1f + (u < 0.45f ? 0.14f * Mathf.Sin(u * 2f * Mathf.PI) : -land));
        }
        else if (t < 4.5f)
        {
            float u = (t - 2.8f) / 1.7f;
            float cheerA = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 3f));
            float cheerB = Mathf.Abs(Mathf.Sin((u + 0.2f) * Mathf.PI * 3f));
            PlaceSlime(booster, new Vector2(boosterX, cheerA * 10f), 1f, 1f + 0.07f * cheerA);
            PlaceSlime(jumper, new Vector2(upperX, UpperLedgeY + cheerB * 14f), -1f, 1f + 0.09f * cheerB);
        }
        else
        {
            float u = (t - 4.5f) / 1.1f;
            PlaceSlime(booster, new Vector2(boosterX, 0f), -1f, 1f);
            Vector2 drop = Parabola(new Vector2(upperX, UpperLedgeY), new Vector2(startJumperX, 0f), 30f, u);
            float land = u > 0.82f ? Mathf.Sin((u - 0.82f) / 0.18f * Mathf.PI) * 0.16f : 0f;
            PlaceSlime(jumper, drop, 1f, 1f - land);
        }
    }

    private static void PlaceSlime(RectTransform slime, Vector2 pos, float facing, float verticalScale)
    {
        float sy = Mathf.Clamp(verticalScale, 0.68f, 1.28f);
        float sx = (2f - sy) * Mathf.Sign(facing);
        slime.anchoredPosition = new Vector2(Mathf.Round(pos.x), Mathf.Round(pos.y));
        slime.localScale = new Vector3(sx, sy, 1f);
    }

    private static float Smooth(float u)
    {
        u = Mathf.Clamp01(u);
        return u * u * (3f - 2f * u);
    }

    private static Vector2 Parabola(Vector2 from, Vector2 to, float arcHeight, float u)
    {
        u = Mathf.Clamp01(u);
        Vector2 linear = Vector2.Lerp(from, to, u);
        linear.y += 4f * arcHeight * u * (1f - u);
        return linear;
    }

    private static RectTransform CreateAnchor(RectTransform parent, string name, Vector2 anchor, Vector2 position)
    {
        var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = anchor;
        rect.pivot = new Vector2(0.5f, 0f);
        rect.anchoredPosition = position;
        rect.sizeDelta = Vector2.zero;
        return rect;
    }

    private static void CreateLedge(RectTransform parent, string name, Vector2 position, float width)
    {
        var body = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        body.raycastTarget = false;
        body.color = LedgeBodyColor;
        var rect = body.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.anchoredPosition = position;
        rect.sizeDelta = new Vector2(width, 16f);

        var top = new GameObject("Grass Top", typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        top.raycastTarget = false;
        top.color = LedgeTopColor;
        var topRect = top.rectTransform;
        topRect.SetParent(rect, false);
        topRect.anchorMin = new Vector2(0f, 1f);
        topRect.anchorMax = new Vector2(1f, 1f);
        topRect.pivot = new Vector2(0.5f, 1f);
        topRect.anchoredPosition = Vector2.zero;
        topRect.sizeDelta = new Vector2(0f, 4f);
    }

    private static RectTransform CreateSlime(RectTransform parent, string name, Sprite sprite, Color32 color)
    {
        var image = new GameObject(name, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
        image.raycastTarget = false;
        image.sprite = sprite;
        image.color = color;
        image.preserveAspect = true;
        var rect = image.rectTransform;
        rect.SetParent(parent, false);
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(SlimeSize, SlimeSize);
        return rect;
    }
}
