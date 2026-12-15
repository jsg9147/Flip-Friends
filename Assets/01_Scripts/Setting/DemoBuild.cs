// 체험판 여부의 단일 기준. 빌드는 정의 기호로, 에디터는 메뉴로 켠 미리보기 상태로 정한다.
public static class DemoBuild
{
    public const string DefineSymbol = "SLIME_CLIMB_DEMO";

#if UNITY_EDITOR
    public const string EditorPreviewKey = "SlimeClimb.DemoPreview";
    public static bool IsActive => UnityEditor.SessionState.GetBool(EditorPreviewKey, false);
#elif SLIME_CLIMB_DEMO
    public static bool IsActive => true;
#else
    public static bool IsActive => false;
#endif
}
