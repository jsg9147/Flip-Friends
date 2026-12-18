using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace FlipFriends.Network
{
    [Serializable]
    public sealed class SlimeExpressions
    {
        internal const float IdleHeight = 0.42f;
        private const float SideOffset = 0.18f;
        private const float FaceSize = 0.91f;
        private const float SideWidth = 0.8f;

        [SerializeField] private Material unlit;
        [SerializeField] private Sprite smile;
        [SerializeField] private Sprite cheer;
        [SerializeField] private Sprite surprise;
        [SerializeField] private Sprite strain;
        [SerializeField] private Sprite blink;

        public Sprite Smile => smile;
        public Sprite Cheer => cheer;
        public Sprite Surprise => surprise;
        public Sprite Strain => strain;
        public Sprite Blink => blink;

        internal SpriteRenderer Attach(SpriteRenderer body)
        {
            // 두 플레이어가 겹칠 때 뒤쪽 플레이어의 얼굴만 앞으로 튀어나오지 않게 한다.
            var group = body.gameObject.AddComponent<SortingGroup>();
            group.sortingLayerID = body.sortingLayerID;
            group.sortingOrder = body.sortingOrder;
            var child = new GameObject("Face") { hideFlags = body.gameObject.hideFlags, layer = body.gameObject.layer };
            child.transform.SetParent(body.transform, false);
            var face = child.AddComponent<SpriteRenderer>();
            face.sharedMaterial = unlit;
            face.sortingLayerID = body.sortingLayerID;
            face.sortingOrder = body.sortingOrder + 1;
            SetPose(face, smile, IdleHeight, body.color.a);
            return face;
        }

        internal static void SetPose(SpriteRenderer face, Sprite expression, float height, float alpha)
        {
            face.enabled = expression != null;
            if (!face.enabled) return;
            face.sprite = expression;
            face.color = new Color(1, 1, 1, alpha);
            face.transform.localPosition = new Vector3(SideOffset, height - 0.5f, 0);
            var size = expression.bounds.size;
            face.transform.localScale = new Vector3(FaceSize * SideWidth / size.x, FaceSize / size.y, 1);
        }
    }
}
