using UnityEngine;

// Defines the configuration for one specific placeable room.
// Monster Dens have one asset per monster type (SkeletonDen, GolemDen, etc.).
// Non-den rooms have one asset per RoomType.
[CreateAssetMenu(fileName = "NewRoomType", menuName = "DungeonLoop/RoomTypeData")]
public class RoomTypeData : ScriptableObject
{
    [Header("Identity")]
    public RoomType roomType;
    public string displayName;
    // False for Entrance and Core — cannot be placed by the player.
    public bool isPlayerPlaceable = true;

    [Header("Visual")]
    public Color roomColor = Color.gray;
    // Optional art prefab instantiated inside the cell. Null = procedural colored quad only.
    public GameObject roomPrefab;

    [Header("Economy")]
    public int dreadCost = 1;

    [Header("Monster (MonsterDen only)")]
    // Reference to the monster that inhabits this den. Null for all non-den rooms.
    public MonsterData monster;

    [Header("On Entry Effects")]
    // Flat Fear added when the hero enters this room (used by Horror and Trap).
    // Monster Dens add Fear via monster.terror instead.
    public int fearOnEntry;
    // Flat Fear removed when the hero enters this room (Treasure rooms).
    public int fearReduction;
    // Flat HP damage dealt to the hero on entry (Trap rooms only).
    public float trapDamage;

    [Header("Hero Navigation")]
    // Heroes path toward magnet rooms. True for Treasure rooms.
    public bool isNavigationMagnet;
}
