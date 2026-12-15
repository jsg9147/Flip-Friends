using UnityEngine;

public static class PlatformMotion
{
    public static float Ease(float t, float amount)
    {
        float a = amount + 1;
        return Mathf.Pow(t, a) / (Mathf.Pow(t, a) + Mathf.Pow(1 - t, a));
    }
}
