using UnityEngine;

public enum RoomType
{
    Empty,
    Entrance,
    MonsterDen,
    Treasure,
    Horror,
    Trap,
    Core
}

public class RoomData
{
    public RoomType type;
    public MonsterData monster;   // non-null only for MonsterDen
    public int gridX;
    public int gridY;
    public bool isOccupied;       // false = impassable wall cell

    // Runtime monster HP (reset on closure)
    public float currentMonsterHp;

    // Trap state — true once triggered; resets on dungeon closure
    public bool trapExposed;
    // Fortify multiplier applied to this monster den's stats (default 1.0, stacks 1.2× per purchase)
    public float fortifyMultiplier = 1.0f;
    // Set by False Hope: grants a 40%-strength treasure bonus when a hero next enters this room
    public bool hasBonusTreasure = false;
    // Disguise: room appears as a different type until a hero enters it
    public bool hasDisguise = false;   // true if placed with a disguise config; survives across waves
    public bool isDisguised = false;   // runtime state; reset to true by closure if hasDisguise
    public RoomType disguiseAs = RoomType.Empty;

    // Visual GameObjects (assigned by GridSystem)
    public GameObject cellVisual;
    public GameObject heroMarker;   // small rect shown when a hero occupies this room

    public RoomData(int x, int y)
    {
        gridX = x;
        gridY = y;
        type = RoomType.Empty;
        isOccupied = false;
    }

    // Passage state per direction — true = open, false = walled off
    public bool passRight = true;
    public bool passLeft = true;
    public bool passUp = true;
    public bool passDown = true;

    public bool GetPassage(Vector2Int dir)
    {
        if (dir.x > 0) return passRight;
        if (dir.x < 0) return passLeft;
        if (dir.y > 0) return passUp;
        return passDown;
    }

    public void SetPassage(Vector2Int dir, bool open)
    {
        if (dir.x > 0) passRight = open;
        else if (dir.x < 0) passLeft = open;
        else if (dir.y > 0) passUp = open;
        else passDown = open;
    }

    public bool HasLivingMonster()
    {
        return monster != null && currentMonsterHp > 0f;
    }

    public void ResetMonster()
    {
        if (monster != null)
            currentMonsterHp = monster.maxHp * fortifyMultiplier;
    }
}
