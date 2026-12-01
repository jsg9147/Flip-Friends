using UnityEngine;
using UnityEngine.UI;

// 포커스 링·화살표는 짙은 청록 겉선과 크림 안쪽 두 겹이다. 바탕과 같은 색인 겹은 묻히므로,
// 크림 패널 위에서는 두 색을 맞바꿔 안쪽(링 가운데·화살표 면)이 짙은 청록으로 보이게 한다.
public sealed class PixelFocusIndicatorPalette : MonoBehaviour
{
    [SerializeField] private Image[] inkParts;
    [SerializeField] private Image[] creamParts;
    [SerializeField] private Color ink = new Color32(7, 53, 56, 255);
    [SerializeField] private Color cream = new Color32(246, 241, 220, 255);

    public void ApplySurface(bool isOnDarkSurface)
    {
        SetColor(inkParts, isOnDarkSurface ? ink : cream);
        SetColor(creamParts, isOnDarkSurface ? cream : ink);
    }

    private static void SetColor(Image[] parts, Color color)
    {
        foreach (Image part in parts)
            if (part != null) part.color = color;
    }
}
