using UnityEngine;

namespace FlipFriends.Maps
{
    // 일방통행(원본 Through) Tilemap 표식. 칸마다 윗변만 판정하며, 위에서 내려올 때만 막고 아래·옆에서는 통과한다.
    // 같은 오브젝트의 TilemapCollider2D는 Scene 확인용이며 작성기는 칸 위치만 읽는다.
    [DisallowMultipleComponent]
    public sealed class QuantumStageOneWay : MonoBehaviour
    {
        [SerializeField] private bool useSpriteCollisionTop;
        public bool UseSpriteCollisionTop => useSpriteCollisionTop;
    }
}
