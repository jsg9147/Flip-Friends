using System;
using UnityEngine;

public enum MapObjectCategory
{
    Essential,
    Terrain,
    Obstacle,
    Interactive,
    Decoration
}

[Serializable]
public class PaletteEntry
{
    public string id;
    public string displayName;
    public MapObjectCategory category;
    public GameObject prefab;
    public Sprite thumbnail;
    public Sprite paletteIcon;
    [SerializeField] private Sprite[] compositeDisplaySprites = System.Array.Empty<Sprite>();
    [SerializeField] private Vector2[] compositeDisplayOffsets = System.Array.Empty<Vector2>();
    [SerializeField] private Vector3 defaultScale = Vector3.one;
    public MapObjectValidationRule validationRule = new();

    public Vector3 DefaultScale => defaultScale;
    public Sprite[] CompositeDisplaySprites => compositeDisplaySprites;
    public Vector2[] CompositeDisplayOffsets => compositeDisplayOffsets;
}
