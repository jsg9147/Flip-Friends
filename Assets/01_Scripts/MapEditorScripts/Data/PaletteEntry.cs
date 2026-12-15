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
    // 장치의 두 번째 모습. 눌린 버튼, 꺼진 블록, 대포알처럼 썸네일과 다른 그림이 필요할 때만 넣는다.
    [SerializeField] private Sprite activeSprite;
    [SerializeField] private Sprite[] compositeDisplaySprites = System.Array.Empty<Sprite>();
    [SerializeField] private Vector2[] compositeDisplayOffsets = System.Array.Empty<Vector2>();
    [SerializeField] private Vector3 defaultScale = Vector3.one;
    // 한 칸 안의 자리만 다른 부분 지형 묶음. 팔레트에는 묶음의 첫 항목만 보이고 배치할 때 마우스 위치로 항목을 고른다.
    [SerializeField] private string placementGroup = "";
    // 이 항목이 칸의 어느 자리(-1·0·1)를 차지하는지. 묶음이 쓰지 않는 축은 0으로 둔다.
    [SerializeField] private Vector2Int placementSlot;
    // 시트에 한쪽 그림만 있는 항목은 좌우 반전으로 반대쪽 자리도 맡는다.
    [SerializeField] private bool mirrorsToOppositeSlot;
    public MapObjectValidationRule validationRule = new();

    public Sprite ActiveSprite => activeSprite != null ? activeSprite : thumbnail;
    public Vector3 DefaultScale => defaultScale;
    public string PlacementGroup => placementGroup;
    public Vector2Int PlacementSlot => placementSlot;
    public bool MirrorsToOppositeSlot => mirrorsToOppositeSlot;
    public bool IsPlacementGroupMember => !string.IsNullOrEmpty(placementGroup);
    public Sprite[] CompositeDisplaySprites => compositeDisplaySprites;
    public Vector2[] CompositeDisplayOffsets => compositeDisplayOffsets;
}
