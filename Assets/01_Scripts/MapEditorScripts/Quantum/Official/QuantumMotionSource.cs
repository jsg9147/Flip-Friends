using System;
using UnityEngine;

namespace FlipFriends.Maps
{
    [Serializable]
    public sealed class QuantumMotionSource
    {
        public string id;
        public int kind;
        public Vector2 origin, size;
        public Vector2[] waypoints;
        public float speed, waitTime, returnDelay, easeAmount, initialWaitTime, rotationSpeed, randomRange;
        public bool cyclic, repeat, detectPlayer, disappearAfterComplete, disableColliderWhenFalling, randomRotation, isOneWay;
        public Vector2 renderCenter, renderSize;
        public float renderAngle;
        public Sprite sprite;
        public AnimationCurve warningShake;
        public float warningShakeDuration;
        public float[] rotationProfile;
        public Sprite[] spriteFrames;
        public string toggleTilemapPath;
        public string conveyorVisualPath;
        public string toggleGroup;
        public float toggleInterval;
        public bool initialActive;
        // 표시 전용. 늘리지 않고 한 칸 그림을 반복한다(해시 제외).
        public bool isTiledSprite;
    }

    [Serializable]
    public sealed class QuantumMotionResetSource
    {
        public string id, target;
        public Vector2 center, size;
        public bool isTrigger;
        public Vector2 renderCenter, renderSize;
        public Sprite idleSprite, pressedSprite;
    }

    [Serializable]
    public sealed class QuantumConveyorSource
    {
        public string id, group;
        public float interval;
        public bool initialClockwise;
    }

    [Serializable]
    public sealed class QuantumStageSwitchSource
    {
        public string id, targetGroup, carrierMotion;
        public Vector2 center, size;
        public float cooldown;
        public bool isDoor, detectPlayers, detectBoxes;
        public Vector2 renderCenter, renderSize;
        public Sprite idleSprite, activeSprite;
    }
}
