using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ResponsiveLayoutController : MonoBehaviour
{
    internal const string ScaleKey = "UI.Scale";
    internal static int Scale { get; private set; } = Mathf.Clamp(PlayerPrefs.GetInt(ScaleKey, 100), 90, 120);

    internal static void CycleScale()
    {
        Scale = Scale >= 120 ? 90 : Scale + 10;
        PlayerPrefs.SetInt(ScaleKey, Scale);
        PlayerPrefs.Save();
    }

    private int lastScale;
    private CanvasScaler scaler;
    private Vector2 reference;
    private int minimumWidth;
    private int lastWidth, lastHeight;

    public static void Attach(Transform content, int minimumWidth)
    {
        var canvas = content.GetComponentInParent<Canvas>(true)?.rootCanvas;
        if (canvas == null || !canvas.TryGetComponent<CanvasScaler>(out var scaler) ||
            canvas.TryGetComponent<ResponsiveLayoutController>(out _)) return;
        var controller = canvas.gameObject.AddComponent<ResponsiveLayoutController>();
        controller.scaler = scaler;
        controller.reference = scaler.referenceResolution;
        controller.minimumWidth = minimumWidth;
        controller.Update();
    }

    private void Update()
    {
        if (Screen.width == lastWidth && Screen.height == lastHeight && lastScale == Scale || Screen.height <= 0) return;
        lastWidth = Screen.width;
        lastHeight = Screen.height;
        // 좁은 화면에서는 Expand가 남기는 세로 여백을 활용하되 가장 넓은 패널의 여유 폭을 보장한다.
        float width = Mathf.Clamp(reference.y * lastWidth / lastHeight, minimumWidth, reference.x);
        lastScale = Scale;
        // 고정 크기 패널이 화면 밖으로 나가지 않도록 확대 상한을 둔다.
        float factor = Mathf.Min(Scale / 100f, width / minimumWidth);
        if (minimumWidth == 1600) factor = Mathf.Min(factor, reference.y / 1000f);
        scaler.referenceResolution = new Vector2(width, reference.y) / factor;
    }
}
