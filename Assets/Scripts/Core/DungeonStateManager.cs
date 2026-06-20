using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public enum DungeonMode { Open, Closed }

public class DungeonStateManager : MonoBehaviour
{
    public DungeonMode Mode { get; private set; } = DungeonMode.Open;
    public int ReconstructionCount { get; private set; }
    public int ConsecutiveFlees { get; private set; }

    // Resolve values queued for the next N heroes after a flee
    private static readonly float[] ResolveSequence = { 0.5f, 0.6f, 0.7f, 0.8f, 0.9f };
    private Queue<float> resolveQueue = new Queue<float>();
    
    private HeroController activeHero;

    private struct RoomSnapshot
    {
        public bool isOccupied;
        public RoomType type;
        public MonsterData monster;
        public float currentMonsterHp;
        public float fortifyMultiplier;
        public bool trapExposed;
        public bool hasBonusTreasure;
        public bool hasDisguise;
        public bool isDisguised;
        public RoomType disguiseAs;
        public bool passRight, passLeft, passUp, passDown;
    }
    private RoomSnapshot[,] closureSnapshot;
    private float dreadAtClosure;

    void Awake()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.Register(this);

        GameManager.OnHeroFled += OnHeroFled;
        GameManager.OnHeroDied += OnHeroDied;
    }

    void Start()
    {
        
    }

    void OnDestroy()
    {
        GameManager.OnHeroFled -= OnHeroFled;
        GameManager.OnHeroDied -= OnHeroDied;
    }

    public void OnHeroSpawned(HeroController hero) => activeHero = hero;

    private void ClearHero(HeroController _) => activeHero = null;

    public void TryCloseDungeon()
    {
        if (Mode == DungeonMode.Closed)
            return;

        Mode = DungeonMode.Closed;
        ReconstructionCount = 0;
        ResetTrapsOnGrid();
        ResetDisguisesOnGrid();
        TakeClosureSnapshot();
        GameManager.FireDungeonClosed();
    }

    public bool HasValidPath()
    {
        GridSystem grid = GameManager.Instance?.Grid;
        if (grid == null) return false;
        return grid.CanReach(grid.EntranceCell, grid.CoreCell);
    }

    public void OpenDungeon()
    {
        if (Mode == DungeonMode.Open) return;
        if (!HasValidPath())
        {
            GameManager.FireDungeonOpenFailed();
            return;
        }
        Mode = DungeonMode.Open;
        ResetAllMonsters();
        GameManager.FireDungeonOpened();
    }

    // Called by WaveManager between each wave (small heal)
    public void HealMonstersBetweenWaves()
    {
        HealMonsters(0.05f);
    }

    // Total cost = base room cost + reconstruction surcharge (how many rooms placed this session)
    public int GetNextPlacementCost(int baseCost)
    {
        return Mathf.Max(0, baseCost) + ReconstructionCount;
    }

    public bool TryPlaceRoom(int x, int y, RoomType type, MonsterData monster, RoomType disguiseAs = RoomType.Empty)
    {
        RoomData existing = GameManager.Instance.Grid.GetRoom(x, y);
        if (existing != null && existing.type == RoomType.Core)
            return false; // core cell is immovable

        int baseCost = GetBaseCost(type, monster);
        if (disguiseAs != RoomType.Empty) baseCost *= 2; // disguise doubles cost
        int totalCost = GetNextPlacementCost(baseCost);
        if (!GameManager.Instance.Dread.SpendDread(totalCost))
            return false;

        GameManager.Instance.Grid.SetRoomRuntime(x, y, type, monster);

        RoomData room = GameManager.Instance.Grid.GetRoom(x, y);
        bool hasDisguise = disguiseAs != RoomType.Empty;
        room.hasDisguise = hasDisguise;
        room.isDisguised = hasDisguise;
        room.disguiseAs = disguiseAs;
        if (hasDisguise)
            GameManager.Instance.Grid.RefreshCellColour(x, y);

        ReconstructionCount++;
        return true;
    }

    public bool TryRemoveRoom(int x, int y)
    {
        GridSystem grid = GameManager.Instance.Grid;
        RoomData room = grid.GetRoom(x, y);
        if (room == null || !room.isOccupied)
            return false;
        if (new Vector2Int(x, y) == grid.EntranceCell)
            return false; // entrance is locked
        if (room.type == RoomType.Core)
            return false; // core is locked

        int totalCost = GetNextPlacementCost(0); // removing costs only the surcharge
        if (!GameManager.Instance.Dread.SpendDread(totalCost))
            return false;

        grid.RemoveRoomRuntime(x, y);
        ReconstructionCount++;
        return true;
    }

    // Returns the resolve multiplier for the next hero (1.0 if no penalty active)
    public float DequeueResolve()
    {
        return resolveQueue.Count > 0 ? resolveQueue.Dequeue() : 1.0f;
    }

    private void OnHeroFled(HeroController hero)
    {
        ConsecutiveFlees++;
        // Queue resolve penalties for the next 5 heroes
        resolveQueue.Clear();
        foreach (float r in ResolveSequence)
            resolveQueue.Enqueue(r);
    }

    private void OnHeroDied(HeroController _)
    {
        ConsecutiveFlees = 0;
    }

    private void ResetTrapsOnGrid()
    {
        GridSystem grid = GameManager.Instance?.Grid;
        if (grid == null) return;

        for (int x = 0; x < GridSystem.GRID_WIDTH; x++)
            for (int y = 0; y < GridSystem.GRID_HEIGHT; y++)
            {
                RoomData room = grid.GetRoom(x, y);
                if (room != null && room.type == RoomType.Trap)
                    room.trapExposed = false;
            }
    }

    private void ResetDisguisesOnGrid()
    {
        GridSystem grid = GameManager.Instance?.Grid;
        if (grid == null) return;

        for (int x = 0; x < GridSystem.GRID_WIDTH; x++)
            for (int y = 0; y < GridSystem.GRID_HEIGHT; y++)
            {
                RoomData room = grid.GetRoom(x, y);
                if (room != null && room.hasDisguise && !room.isDisguised)
                {
                    room.isDisguised = true;
                    grid.RefreshCellColour(x, y);
                }
            }
    }

    private void ResetAllMonsters()
    {
        GridSystem grid = GameManager.Instance?.Grid;
        if (grid == null) return;
        for (int x = 0; x < GridSystem.GRID_WIDTH; x++)
            for (int y = 0; y < GridSystem.GRID_HEIGHT; y++)
            {
                RoomData room = grid.GetRoom(x, y);
                if (room != null && room.type == RoomType.MonsterDen && room.monster != null)
                    room.ResetMonster();
            }
    }

    private void HealMonsters(float fraction)
    {
        GridSystem grid = GameManager.Instance?.Grid;
        if (grid == null) return;
        for (int x = 0; x < GridSystem.GRID_WIDTH; x++)
            for (int y = 0; y < GridSystem.GRID_HEIGHT; y++)
            {
                RoomData room = grid.GetRoom(x, y);
                if (room != null && room.type == RoomType.MonsterDen
                    && room.monster != null && room.currentMonsterHp > 0f)
                {
                    var tmp = room.monster.maxHp * fraction;
                    room.currentMonsterHp = Mathf.Min(
                        room.currentMonsterHp + tmp,
                        room.monster.maxHp);
                }
            }
    }

    private int GetBaseCost(RoomType type, MonsterData monster)
    {
        switch (type)
        {
            case RoomType.MonsterDen: return monster != null ? monster.dreadCost : 1;
            case RoomType.Trap: return 1;
            case RoomType.Treasure: return 2;
            case RoomType.Horror: return 2;
            default: return 0; // Empty, Entrance
        }
    }

    private void TakeClosureSnapshot()
    {
        GridSystem grid = GameManager.Instance?.Grid;
        if (grid == null) return;

        dreadAtClosure = GameManager.Instance.Dread.CurrentDread;
        closureSnapshot = new RoomSnapshot[GridSystem.GRID_WIDTH, GridSystem.GRID_HEIGHT];

        for (int x = 0; x < GridSystem.GRID_WIDTH; x++)
            for (int y = 0; y < GridSystem.GRID_HEIGHT; y++)
            {
                RoomData room = grid.GetRoom(x, y);
                closureSnapshot[x, y] = new RoomSnapshot
                {
                    isOccupied = room.isOccupied,
                    type = room.type,
                    monster = room.monster,
                    currentMonsterHp = room.currentMonsterHp,
                    fortifyMultiplier = room.fortifyMultiplier,
                    trapExposed = room.trapExposed,
                    hasBonusTreasure = room.hasBonusTreasure,
                    hasDisguise = room.hasDisguise,
                    isDisguised = room.isDisguised,
                    disguiseAs = room.disguiseAs,
                    passRight = room.passRight,
                    passLeft = room.passLeft,
                    passUp = room.passUp,
                    passDown = room.passDown,
                };
            }
    }

    public void ResetToSnapshot()
    {
        if (closureSnapshot == null) return;
        GridSystem grid = GameManager.Instance?.Grid;
        if (grid == null) return;

        // Refund all dread spent this closure session
        float spent = dreadAtClosure - GameManager.Instance.Dread.CurrentDread;
        if (spent > 0f)
            GameManager.Instance.Dread.AddDread(spent);

        // Restore room data and sync visuals
        for (int x = 0; x < GridSystem.GRID_WIDTH; x++)
            for (int y = 0; y < GridSystem.GRID_HEIGHT; y++)
            {
                RoomSnapshot snap = closureSnapshot[x, y];
                RoomData room = grid.GetRoom(x, y);
                if (room == null) continue;

                room.isOccupied = snap.isOccupied;
                room.type = snap.type;
                room.monster = snap.monster;
                room.currentMonsterHp = snap.currentMonsterHp;
                room.fortifyMultiplier = snap.fortifyMultiplier;
                room.trapExposed = snap.trapExposed;
                room.hasBonusTreasure = snap.hasBonusTreasure;
                room.hasDisguise = snap.hasDisguise;
                room.isDisguised = snap.isDisguised;
                room.disguiseAs = snap.disguiseAs;
                room.passRight = snap.passRight;
                room.passLeft = snap.passLeft;
                room.passUp = snap.passUp;
                room.passDown = snap.passDown;

                grid.SyncRoomVisual(x, y);
            }

        grid.RebuildAllPassageVisuals();
        grid.RecentreCamera();
        ReconstructionCount = 0;
    }
}
