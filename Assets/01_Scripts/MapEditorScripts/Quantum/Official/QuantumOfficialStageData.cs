using System;
using UnityEngine;

namespace FlipFriends.Maps
{
    [Serializable]
    public struct QuantumStageArea
    {
        public Vector2 center;
        public Vector2 size;
    }

    // 작성기가 트랩 Collider에서 읽은 월드 좌표 판정과 표시 원본.
    [Serializable]
    public sealed class QuantumTrapSource
    {
        public string id;
        public Vector2 origin;
        public Vector2 direction;
        public Vector2 center;
        public float radius;
        public Vector2[] vertices;
        public Vector2 renderCenter, renderSize;
        public float renderAngle;
        public Sprite sprite;
        // 표시 전용. 원본 대포는 좌우 반전 배율로 방향을 보였고 작성 경로는 SpriteRenderer.flipX로 대신한다(해시 제외).
        public bool flipX;
    }

    [Serializable]
    public sealed class QuantumCannonSource
    {
        public string id;
        public Vector2 origin, direction;
        public float delay, interval, speed, distance, radius;
        public Sprite projectileSprite;
    }

    [Serializable]
    public sealed class QuantumLauncherSource
    {
        public string id;
        public int kind;
        public Vector2 origin, center;
        public float radius;
        public Vector2[] vertices;
        public Vector2 renderCenter, renderSize;
        public Sprite sprite;
    }

    // 일방통행 Tilemap의 한 행에서 같은 스프라이트로 이어진 칸 묶음. 판정은 윗변 한 줄이고 표시는 칸 높이 사각형이다.
    [Serializable]
    public sealed class QuantumOneWaySource
    {
        public string id;
        public float left, right, top;
        public Vector2 renderCenter, renderSize;
        public Sprite sprite;
    }

    // 공식 스테이지 프리팹에서 읽은 지형·장치 밖의 배치 원본. 실행 시 이 값으로 변환을 다시 만들어 해시를 대조한다.
    [Serializable]
    public sealed class QuantumOfficialStageData
    {
        public string stageId;
        public Vector2[] spawns;
        public Vector2[] boxes;
        public QuantumStageArea[] goals;
        public QuantumStageArea[] ropes;
        public QuantumStageArea[] boxOnlyTerrain;
        public QuantumTrapSource[] traps;
        public QuantumLauncherSource[] launchers;
        public QuantumMotionSource[] motions;
        public QuantumMotionResetSource[] motionResets;
        public QuantumStageSwitchSource[] switches;
        public QuantumConveyorSource[] conveyors;
        public QuantumCannonSource[] cannons;
        public QuantumOneWaySource[] oneWays;
        public Bounds renderBounds;
    }
}
