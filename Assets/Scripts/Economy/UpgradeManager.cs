using System.Collections.Generic;
using UnityEngine;

public class UpgradeManager : MonoBehaviour
{
    public int GlobalTerrorBonus { get; private set; }
    public int FogWavesRemaining { get; private set; }
    public bool IsFogActive => FogWavesRemaining > 0;

    void Awake()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.Register(this);
    }

    void OnEnable()
    {
        GameManager.OnWaveStarted += OnWaveStarted;
    }

    void OnDisable()
    {
        GameManager.OnWaveStarted -= OnWaveStarted;
    }

    private void OnWaveStarted(int _)
    {
        if (FogWavesRemaining > 0) FogWavesRemaining--;
    }

    // Fortify: boost one monster den's stats by 20% (cumulative).
    // Returns false if room is invalid or insufficient Dread.
    public bool PurchaseFortify(RoomData room)
    {
        if (room == null || room.type != RoomType.MonsterDen || room.monster == null)
            return false;
        float cost = room.monster.dreadCost * 2f;
        if (!GameManager.Instance.Dread.SpendDread(cost))
            return false;
        room.fortifyMultiplier *= 1.2f;
        room.currentMonsterHp = room.monster.maxHp * room.fortifyMultiplier;
        return true;
    }

    // Whispers: permanently adds +5 Terror to all monsters for the run.
    public bool PurchaseWhispers()
    {
        if (!GameManager.Instance.Dread.SpendDread(3f))
            return false;
        GlobalTerrorBonus += 5;
        return true;
    }

    // False Hope: secretly mark a random existing room (not Entrance/Core) with a bonus treasure.
    // The hero gets 40% of a real treasure effect when they next enter that room.
    public bool PurchaseFalseHope()
    {
        if (!GameManager.Instance.Dread.SpendDread(2f))
            return false;

        GridSystem grid = GameManager.Instance.Grid;
        var candidates = new List<RoomData>();

        for (int x = 0; x < GridSystem.GRID_WIDTH; x++)
        {
            for (int y = 0; y < GridSystem.GRID_HEIGHT; y++)
            {
                RoomData room = grid.GetRoom(x, y);
                if (room == null || !room.isOccupied) continue;
                if (room.type == RoomType.Entrance || room.type == RoomType.Core) continue;
                if (room.hasBonusTreasure) continue; // already has one
                candidates.Add(room);
            }
        }

        if (candidates.Count == 0) return false;

        RoomData chosen = candidates[Random.Range(0, candidates.Count)];
        chosen.hasBonusTreasure = true;
        return true;
    }

    // Fog: for the next 3 waves, heroes cannot perceive room types before entering.
    public bool PurchaseFog()
    {
        if (!GameManager.Instance.Dread.SpendDread(5f))
            return false;
        FogWavesRemaining += 3;
        return true;
    }
}
