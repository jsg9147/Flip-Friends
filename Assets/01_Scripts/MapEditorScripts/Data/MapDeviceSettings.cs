using System;

public enum MapDeviceParameter
{
    Length,
    Distance,
    Speed,
    Direction,
    Interval,
    Link,
    State,
    Order
}

// 배치한 장치 하나의 설정. 전송·해시가 플랫폼과 무관하도록 정수만 두며 0은 "장치 기본값"이다.
[Serializable]
public sealed class MapDeviceSettings
{
    public int length;
    public int distance;
    public int speed;
    public int direction;
    public int interval;
    public int link;
    public int state;
    public int order;

    public int this[MapDeviceParameter parameter]
    {
        get => parameter switch
        {
            MapDeviceParameter.Length => length,
            MapDeviceParameter.Distance => distance,
            MapDeviceParameter.Speed => speed,
            MapDeviceParameter.Direction => direction,
            MapDeviceParameter.Interval => interval,
            MapDeviceParameter.Link => link,
            MapDeviceParameter.State => state,
            MapDeviceParameter.Order => order,
            _ => throw new ArgumentOutOfRangeException(nameof(parameter), parameter, null)
        };
        set
        {
            switch (parameter)
            {
                case MapDeviceParameter.Length: length = value; break;
                case MapDeviceParameter.Distance: distance = value; break;
                case MapDeviceParameter.Speed: speed = value; break;
                case MapDeviceParameter.Direction: direction = value; break;
                case MapDeviceParameter.Interval: interval = value; break;
                case MapDeviceParameter.Link: link = value; break;
                case MapDeviceParameter.State: state = value; break;
                case MapDeviceParameter.Order: order = value; break;
                default: throw new ArgumentOutOfRangeException(nameof(parameter), parameter, null);
            }
        }
    }

    public MapDeviceSettings Clone() => (MapDeviceSettings)MemberwiseClone();
}
