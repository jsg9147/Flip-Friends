using System.Text.RegularExpressions;
using UnityEngine;

// MapData를 글자로 바꾸는 유일한 경로. 완료 기록과 온라인 합의가 이 바이트의 해시를 쓰므로,
// 장치 설정이 없는 오브젝트에는 새 필드를 적지 않아 장치 추가 이전 맵의 해시를 그대로 유지한다.
public static class MapDataJson
{
    // 문자열 값 안의 큰따옴표는 JsonUtility가 \"로 바꾸므로 맵 이름이 이 모양과 같아도 걸리지 않는다.
    private static readonly Regex EmptyDeviceField = new(
        ",\\s*\"device\":\\s*\\{(?:\\s*\"[a-z]+\":\\s*0\\s*,?)*\\s*\\}",
        RegexOptions.Compiled | RegexOptions.CultureInvariant);

    public static string Serialize(MapData data, bool prettyPrint = false) =>
        EmptyDeviceField.Replace(JsonUtility.ToJson(data, prettyPrint), string.Empty);
}
