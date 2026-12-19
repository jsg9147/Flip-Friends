using UnityEngine;
using UnityEngine.UI;

[DisallowMultipleComponent]
public sealed class ResponsiveLayoutController : MonoBehaviour
{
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
        if (Screen.width == lastWidth && Screen.height == lastHeight || Screen.height <= 0) return;
        lastWidth = Screen.width;
        lastHeight = Screen.height;
        // 좁은 화면에서는 Expand가 남기는 세로 여백을 활용하되 가장 넓은 패널의 여유 폭을 보장한다.
        float width = Mathf.Clamp(reference.y * lastWidth / lastHeight, minimumWidth, reference.x);
        scaler.referenceResolution = new Vector2(width, reference.y);
    }
}
