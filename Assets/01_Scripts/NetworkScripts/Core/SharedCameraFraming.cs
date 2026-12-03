using System;

namespace FlipFriends.Network
{
    public enum SharedZoomDirection
    {
        Hold = 0,
        ZoomOut = 1,
        ZoomIn = 2
    }

    public readonly struct SharedZoomGoal
    {
        public float Size { get; }
        public SharedZoomDirection Direction { get; }
        public bool IsZoomingIn { get; }

        public SharedZoomGoal(float size, SharedZoomDirection direction, bool isZoomingIn)
        {
            Size = size;
            Direction = direction;
            IsZoomingIn = isZoomingIn;
        }
    }

    // 공유 화면이 점프 같은 짧은 높이 변화에 줌으로 반응하지 않게 하는 순수 판정이다.
    public static class SharedCameraFraming
    {
        private const float ZoomInSettleEpsilon = 0.01f;

        // 줌아웃은 화면 밖 이탈을 막으려 즉시 목표로 가고, 줌인은 차이가 데드존을 넘었을 때 시작해 목표에 닿을 때까지 이어 간다.
        // 데드존 안에서 멈추면 늘 데드존만큼 멀어진 채로 남기 때문에 한 번 시작한 줌인은 끝까지 진행한다.
        public static SharedZoomGoal ResolveZoomGoal(float currentSize, float requiredSize, float zoomInDeadZone, bool wasZoomingIn)
        {
            if (requiredSize >= currentSize)
                return new SharedZoomGoal(requiredSize, SharedZoomDirection.ZoomOut, isZoomingIn: false);

            float gap = currentSize - requiredSize;
            bool isZoomingIn = wasZoomingIn ? gap > ZoomInSettleEpsilon : gap > Math.Max(0f, zoomInDeadZone);
            return isZoomingIn
                ? new SharedZoomGoal(requiredSize, SharedZoomDirection.ZoomIn, isZoomingIn: true)
                : new SharedZoomGoal(currentSize, SharedZoomDirection.Hold, isZoomingIn: false);
        }

        // 공중에 뜬 플레이어는 마지막 착지 높이로 화면을 잡는다. 아래로 떨어지면 실제 높이를 따르고,
        // 착지 높이보다 riseAllowance 이상 올라가면 그 초과분만 따라가 위쪽 여백 안에 머물게 한다.
        public static float ResolveFramingHeight(float actualY, bool isGrounded, float? lastGroundedY, float riseAllowance)
        {
            if (isGrounded || !lastGroundedY.HasValue) return actualY;
            float groundY = lastGroundedY.Value;
            if (actualY <= groundY) return actualY;
            float allowance = Math.Max(0f, riseAllowance);
            return actualY - groundY > allowance ? actualY - allowance : groundY;
        }
    }
}
