using UnityEngine;

namespace FlipFriends.Maps
{
    [DisallowMultipleComponent]
    public sealed class QuantumStageMotionReset : MonoBehaviour
    {
        [SerializeField] private QuantumStageMotion target;
        [SerializeField] private Sprite pressedSprite;
        public QuantumStageMotion Target => target;
        public Sprite PressedSprite => pressedSprite;
    }
}
