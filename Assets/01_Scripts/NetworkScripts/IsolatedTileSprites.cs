using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace FlipFriends.Network
{
    // 스프라이트 시트 안의 타일을 Tiled로 반복하면, 카메라가 픽셀 격자와 어긋날 때
    // 타일 경계에서 시트의 옆 칸 픽셀을 샘플링해 틈처럼 보인다.
    // 해당 칸만 독립 텍스처로 복사해 경계 샘플링이 자기 픽셀만 읽게 한다.
    public sealed class IsolatedTileSprites : IDisposable
    {
        private readonly Dictionary<Sprite, Sprite> cache = new();
        private readonly List<Texture2D> textures = new();

        public Sprite Get(Sprite source)
        {
            if (source == null) return null;
            if (cache.TryGetValue(source, out var isolated)) return isolated;
            isolated = CreateIsolated(source);
            cache[source] = isolated;
            return isolated;
        }

        private Sprite CreateIsolated(Sprite source)
        {
            var texture = source.texture;
            if (texture == null || source.packed || SystemInfo.copyTextureSupport == CopyTextureSupport.None)
                return source;

            var rect = source.textureRect;
            int x = Mathf.RoundToInt(rect.x);
            int y = Mathf.RoundToInt(rect.y);
            int width = Mathf.RoundToInt(rect.width);
            int height = Mathf.RoundToInt(rect.height);
            if (width <= 0 || height <= 0) return source;

            Texture2D copy = null;
            try
            {
                copy = new Texture2D(width, height, texture.graphicsFormat, TextureCreationFlags.None)
                {
                    name = source.name + " (Isolated)",
                    filterMode = texture.filterMode,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.DontSave
                };
                Graphics.CopyTexture(texture, 0, 0, x, y, width, height, copy, 0, 0, 0, 0);
            }
            catch (Exception exception)
            {
                // 압축 블록 정렬이 맞지 않는 등 복사가 불가능하면 원본 스프라이트로 그린다(틈은 남는다).
                Debug.LogWarning($"타일 스프라이트 '{source.name}'을 독립 텍스처로 복사하지 못해 원본을 사용합니다: {exception.Message}");
                if (copy != null) Object.Destroy(copy);
                return source;
            }

            textures.Add(copy);
            var pivot = new Vector2(source.pivot.x / source.rect.width, source.pivot.y / source.rect.height);
            var sprite = Sprite.Create(copy, new Rect(0, 0, width, height), pivot, source.pixelsPerUnit, 0, SpriteMeshType.FullRect);
            sprite.name = copy.name;
            return sprite;
        }

        public void Dispose()
        {
            foreach (var pair in cache)
                if (pair.Value != pair.Key && pair.Value != null) Object.Destroy(pair.Value);
            foreach (var texture in textures)
                if (texture != null) Object.Destroy(texture);
            cache.Clear();
            textures.Clear();
        }
    }
}
