using System.Collections.Generic;
using UnityEngine;

public class GridSystem : MonoBehaviour
{
    // ── Constants ─────────────────────────────────────────────────────────
    public const int GRID_WIDTH = 8;
    public const int GRID_HEIGHT = 8;
    public const float CELL_SIZE = 1.0f;
    private const string RoomArtChildName = "RoomArt";

    // ── Inspector ─────────────────────────────────────────────────────────
    [SerializeField] private MonsterData skeletonData;
    [SerializeField] private MonsterData golemData;
    [SerializeField] private MonsterData wraithData;
    // One entry per placeable room configuration (including one per monster den type).
    [SerializeField] private RoomTypeData[] roomTypeConfigs;

    // ── Data ──────────────────────────────────────────────────────────────
    private RoomData[,] grid;
    private Vector2 worldOriginOffset; // centres occupied rooms at world origin
    public Vector2Int EntranceCell { get; private set; } = new Vector2Int(0, 0);
    public Vector2Int CoreCell { get; private set; }

    // Wall cell visuals (inactive during gameplay, active in editor mode)
    private List<GameObject> wallCellVisuals = new List<GameObject>();

    // Passage wall visuals: one per adjacent occupied-room pair
    private Dictionary<(Vector2Int, Vector2Int), GameObject> passageVisuals
        = new Dictionary<(Vector2Int, Vector2Int), GameObject>();
    private Sprite whiteSprite;

    private static readonly Vector2Int[] Dirs4 =
        { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

    // Public accessors for monster data (used by DungeonEditorUI palette)
    public MonsterData SkeletonData => skeletonData;
    public MonsterData GolemData => golemData;
    public MonsterData WraithData => wraithData;
    // All room type configs — used by the editor palette and visual lookup.
    public RoomTypeData[] RoomTypeConfigs => roomTypeConfigs;

    // Maps RoomType → first matching RoomTypeData (built from roomTypeConfigs in Initialise).
    private Dictionary<RoomType, RoomTypeData> roomTypeMap = new Dictionary<RoomType, RoomTypeData>();

    // ── Room colours ──────────────────────────────────────────────────────
    private static readonly Color ColWall = new Color(0.55f, 0.55f, 0.55f);
    private static readonly Color ColEntrance = new Color(0.20f, 0.80f, 0.20f);
    private static readonly Color ColEmpty = new Color(0.40f, 0.40f, 0.40f);
    private static readonly Color ColMonDen = new Color(0.80f, 0.30f, 0.20f);

    // ── Lifecycle ─────────────────────────────────────────────────────────
    void Awake()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.Register(this);
    }

    public void Initialise()
    {
        EnsureMonsterData();
        BuildRoomTypeMap();
        InitialiseGrid();
        CreateCellVisuals();
        CreatePassageVisuals();
        CentreCamera();
    }

    // Builds a RoomType → RoomTypeData lookup. Uses the first config found per type
    // so MonsterDen maps to the generic den color shared by all den configs.
    private void BuildRoomTypeMap()
    {
        roomTypeMap.Clear();
        if (roomTypeConfigs == null) return;
        foreach (var cfg in roomTypeConfigs)
        {
            if (cfg == null) continue;
            if (!roomTypeMap.ContainsKey(cfg.roomType))
                roomTypeMap[cfg.roomType] = cfg;
        }
    }

    // Returns the RoomTypeData for the given type, or null if not configured.
    public RoomTypeData GetRoomTypeData(RoomType type)
    {
        roomTypeMap.TryGetValue(type, out var cfg);
        return cfg;
    }

    // Returns the RoomTypeData whose monster field matches the given MonsterData, or null.
    public RoomTypeData GetRoomTypeDataForMonster(MonsterData monster)
    {
        if (roomTypeConfigs == null || monster == null) return null;
        foreach (var cfg in roomTypeConfigs)
            if (cfg != null && cfg.monster == monster)
                return cfg;
        return null;
    }

    // Returns the best-matching RoomTypeData for a room: per-monster for dens, type-based otherwise.
    private RoomTypeData GetRoomTypeDataForRoom(RoomData room)
    {
        if (!room.isOccupied) return null;
        if (room.type == RoomType.MonsterDen && room.monster != null)
            return GetRoomTypeDataForMonster(room.monster);
        return GetRoomTypeData(room.type);
    }

    // Instantiates the roomPrefab from the room's RoomTypeData as a child of cellVisual.
    // Destroys any previously instantiated art first. No-op if no prefab is configured.
    private void InstantiateRoomArt(RoomData room)
    {
        if (room.cellVisual == null) return;

        Transform existing = room.cellVisual.transform.Find(RoomArtChildName);
        if (existing != null) Destroy(existing.gameObject);

        RoomTypeData cfg = GetRoomTypeDataForRoom(room);
        if (cfg == null || cfg.roomPrefab == null) return;

        GameObject art = Instantiate(cfg.roomPrefab, room.cellVisual.transform);
        art.name = RoomArtChildName;
        art.transform.localPosition = Vector3.zero;
        art.transform.localScale = Vector3.one;
    }

    // Creates runtime MonsterData if inspector references aren't assigned.
    private void EnsureMonsterData()
    {
        if (skeletonData == null)
        {
            skeletonData = ScriptableObject.CreateInstance<MonsterData>();
            skeletonData.monsterName = "Skeleton";
            skeletonData.maxHp = 30f;
            skeletonData.atk = 8f;
            skeletonData.def = 1f;
            skeletonData.spd = 1.5f;
            skeletonData.terror = 5;
            skeletonData.displayColor = new Color(0.9f, 0.4f, 0.2f);
            skeletonData.dreadCost = 1;
        }

        if (golemData == null)
        {
            golemData = ScriptableObject.CreateInstance<MonsterData>();
            golemData.monsterName = "Golem";
            golemData.maxHp = 80f;
            golemData.atk = 6f;
            golemData.def = 6f;
            golemData.spd = 0.5f;
            golemData.terror = 10;
            golemData.displayColor = new Color(0.5f, 0.2f, 0.6f);
            golemData.dreadCost = 3;
        }

        if (wraithData == null)
        {
            wraithData = ScriptableObject.CreateInstance<MonsterData>();
            wraithData.monsterName = "Wraith";
            wraithData.maxHp = 50f;
            wraithData.atk = 15f;
            wraithData.def = 2f;
            wraithData.spd = 1.0f;
            wraithData.terror = 20;
            wraithData.displayColor = new Color(0.3f, 0.0f, 0.5f);
            wraithData.dreadCost = 4;
        }
    }

    // ── Grid init ─────────────────────────────────────────────────────────
    private void InitialiseGrid()
    {
        grid = new RoomData[GRID_WIDTH, GRID_HEIGHT];

        for (int x = 0; x < GRID_WIDTH; x++)
            for (int y = 0; y < GRID_HEIGHT; y++)
                grid[x, y] = new RoomData(x, y);

        PlaceHardcodedRooms();
    }

    // Vertical-slice layout: 6 rooms in a line along y=0.
    //   [0,0] Entrance → [1,0] Empty → [2,0] Skeleton → [3,0] Golem → [4,0] Wraith → [5,0] Core
    private void PlaceHardcodedRooms()
    {
        SetRoom(0, 0, RoomType.Entrance, null);
        SetRoom(1, 0, RoomType.Empty, null);
        SetRoom(2, 0, RoomType.MonsterDen, skeletonData);
        SetRoom(3, 0, RoomType.MonsterDen, golemData);
        SetRoom(4, 0, RoomType.MonsterDen, wraithData);
        SetRoom(5, 0, RoomType.Core, null);
        EntranceCell = new Vector2Int(0, 0);
        CoreCell = new Vector2Int(5, 0);
        ComputeOriginOffset();
    }

    // Computes worldOriginOffset so the bounding box of occupied rooms is centred at (0,0).
    private void ComputeOriginOffset()
    {
        int minX = int.MaxValue, maxX = int.MinValue;
        int minY = int.MaxValue, maxY = int.MinValue;
        for (int x = 0; x < GRID_WIDTH; x++)
            for (int y = 0; y < GRID_HEIGHT; y++)
                if (grid[x, y].isOccupied)
                {
                    minX = Mathf.Min(minX, x);
                    maxX = Mathf.Max(maxX, x);
                    minY = Mathf.Min(minY, y);
                    maxY = Mathf.Max(maxY, y);
                }
        float cx = (minX + maxX) * 0.5f * CELL_SIZE;
        float cy = (minY + maxY) * 0.5f * CELL_SIZE;
        worldOriginOffset = new Vector2(-cx, -cy);
    }

    private void SetRoom(int x, int y, RoomType type, MonsterData monster)
    {
        var room = grid[x, y];
        room.type = type;
        room.monster = monster;
        room.isOccupied = true;
        room.ResetMonster();
    }

    // ── Runtime room editing (called during dungeon closure) ───────────────
    public void SetRoomRuntime(int x, int y, RoomType type, MonsterData monster)
    {
        if (x < 0 || x >= GRID_WIDTH || y < 0 || y >= GRID_HEIGHT) return;
        RoomData room = grid[x, y];
        bool wasWall = !room.isOccupied;

        room.type = type;
        room.monster = monster;
        room.isOccupied = true;
        room.trapExposed = false;
        room.ResetMonster();

        if (room.cellVisual != null)
        {
            room.cellVisual.SetActive(true);
            InstantiateRoomArt(room);
            RefreshCellColour(x, y);
        }

        if (wasWall)
        {
            wallCellVisuals.Remove(room.cellVisual);
            // New room: auto-open passages to all adjacent occupied rooms
            Vector2Int cell = new Vector2Int(x, y);
            foreach (var dir in Dirs4)
            {
                Vector2Int nb = cell + dir;
                RoomData nbRoom = GetRoom(nb);
                if (nbRoom != null && nbRoom.isOccupied)
                {
                    room.SetPassage(dir, true);
                    nbRoom.SetPassage(-dir, true);
                    EnsurePassageVisual(cell, nb);
                    RefreshPassageVisual(cell, nb);
                }
            }
        }

        RecentreCamera();
    }

    public void RemoveRoomRuntime(int x, int y)
    {
        if (x < 0 || x >= GRID_WIDTH || y < 0 || y >= GRID_HEIGHT) return;
        RoomData room = grid[x, y];
        if (!room.isOccupied) return;

        Vector2Int cell = new Vector2Int(x, y);
        foreach (var dir in Dirs4)
        {
            Vector2Int nb = cell + dir;
            RoomData nbRoom = GetRoom(nb);
            if (nbRoom != null && nbRoom.isOccupied)
            {
                nbRoom.SetPassage(-dir, false);
                DestroyPassageVisual(cell, nb);
            }
        }

        room.type = RoomType.Empty;
        room.monster = null;
        room.isOccupied = false;
        room.currentMonsterHp = 0f;
        room.trapExposed = false;
        room.hasDisguise = false;
        room.isDisguised = false;
        room.disguiseAs = RoomType.Empty;
        room.passRight = room.passLeft = room.passUp = room.passDown = true;

        if (room.cellVisual != null)
        {
            Transform artChild = room.cellVisual.transform.Find(RoomArtChildName);
            if (artChild != null) Destroy(artChild.gameObject);
            room.cellVisual.GetComponent<SpriteRenderer>().color = ColWall;
            if (!wallCellVisuals.Contains(room.cellVisual))
                wallCellVisuals.Add(room.cellVisual);
        }

        RecentreCamera();
    }

    // World-space centre of the full 8×8 grid (for editor camera framing).
    public Vector3 GetGridWorldCenter()
    {
        float cx = (GRID_WIDTH - 1) * 0.5f * CELL_SIZE + worldOriginOffset.x;
        float cy = (GRID_HEIGHT - 1) * 0.5f * CELL_SIZE + worldOriginOffset.y;
        return new Vector3(cx, cy, 0f);
    }

    // Returns true if at least one MonsterDen has a living monster.
    public bool HasAnyLivingMonster()
    {
        for (int x = 0; x < GRID_WIDTH; x++)
            for (int y = 0; y < GRID_HEIGHT; y++)
            {
                RoomData room = grid[x, y];
                if (room != null && room.type == RoomType.MonsterDen && room.HasLivingMonster())
                    return true;
            }
        return false;
    }

    // ── Editor mode visuals ───────────────────────────────────────────────
    // Show/hide unoccupied wall cells so the player can click them to place rooms.
    public void SetEditorMode(bool editorOn)
    {
        foreach (var go in wallCellVisuals)
            if (go != null) go.SetActive(editorOn);
        RefreshAllPassageVisuals();
    }

    // ── Visuals ───────────────────────────────────────────────────────────
    private void CreateCellVisuals()
    {
        Texture2D tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        whiteSprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);

        GameObject parent = new GameObject("Grid Visuals");
        parent.transform.SetParent(transform);

        for (int x = 0; x < GRID_WIDTH; x++)
        {
            for (int y = 0; y < GRID_HEIGHT; y++)
            {
                RoomData room = grid[x, y];

                GameObject cell = new GameObject($"Cell_{x}_{y}");
                cell.transform.SetParent(parent.transform);
                cell.transform.position = GridToWorld(x, y);
                cell.transform.localScale = new Vector3(0.95f, 0.95f, 1f);

                SpriteRenderer cellSR = cell.AddComponent<SpriteRenderer>();
                cellSR.sprite = whiteSprite;
                cellSR.color = ColWall;
                cellSR.sortingOrder = 0;
                room.cellVisual = cell;

                // Hero marker: small rect, hidden until hero enters the room
                GameObject marker = new GameObject($"HeroMarker_{x}_{y}");
                marker.transform.SetParent(cell.transform);
                marker.transform.localPosition = Vector3.zero;
                marker.transform.localScale = new Vector3(0.35f, 0.35f, 1f);

                SpriteRenderer markerSR = marker.AddComponent<SpriteRenderer>();
                markerSR.sprite = whiteSprite;
                markerSR.color = new Color(1f, 0.92f, 0.1f);
                markerSR.sortingOrder = 10;
                marker.SetActive(false);
                room.heroMarker = marker;

                // Unoccupied cells start hidden; SetEditorMode() toggles them
                if (!room.isOccupied)
                {
                    cell.SetActive(false);
                    wallCellVisuals.Add(cell);
                }
                else
                {
                    InstantiateRoomArt(room);
                    RefreshCellColour(x, y);
                }
            }
        }
    }

    // Returns the type the hero (and visuals) should see for this room.
    public RoomType GetApparentType(RoomData room)
    {
        if (room.isDisguised) return room.disguiseAs;
        return room.type;
    }

    private Color GetRoomColour(RoomData room)
    {
        if (!room.isOccupied) return ColWall;
        RoomType apparent = GetApparentType(room);

        // Use SO color when available; fall back to hardcoded defaults.
        if (roomTypeMap.TryGetValue(apparent, out var cfg))
            return cfg.roomColor;

        return apparent switch
        {
            RoomType.Entrance => ColEntrance,
            RoomType.Empty => ColEmpty,
            RoomType.MonsterDen => ColMonDen,
            RoomType.Treasure => new Color(0.9f, 0.7f, 0.1f),
            RoomType.Horror => new Color(0.4f, 0.0f, 0.5f),
            RoomType.Trap => new Color(0.5f, 0.5f, 0.1f),
            RoomType.Core => new Color(0.1f, 0.6f, 0.95f),
            _ => ColEmpty
        };
    }

    public void RefreshCellColour(int x, int y)
    {
        RoomData room = GetRoom(x, y);
        if (room?.cellVisual == null) return;
        var sr = room.cellVisual.GetComponent<SpriteRenderer>();
        if (sr == null) return;
        // Hide the background quad when a prefab is supplying the art.
        bool hasArt = room.cellVisual.transform.Find(RoomArtChildName) != null;
        sr.color = hasArt ? Color.clear : GetRoomColour(room);
    }

    private void CentreCamera()
    {
        if (Camera.main == null) return;
        Vector3 pos = Camera.main.transform.position;
        Camera.main.transform.position = new Vector3(0f, 0f, pos.z);
    }

    // Recomputes the centroid of occupied rooms and snaps the camera to it.
    // Called after any runtime add/remove so new rooms stay in view.
    public void RecentreCamera()
    {
        if (Camera.main == null) return;

        int minX = int.MaxValue, maxX = int.MinValue;
        int minY = int.MaxValue, maxY = int.MinValue;
        bool any = false;

        for (int x = 0; x < GRID_WIDTH; x++)
            for (int y = 0; y < GRID_HEIGHT; y++)
                if (grid[x, y].isOccupied)
                {
                    minX = Mathf.Min(minX, x);
                    maxX = Mathf.Max(maxX, x);
                    minY = Mathf.Min(minY, y);
                    maxY = Mathf.Max(maxY, y);
                    any = true;
                }

        if (!any) return;

        float cx = (minX + maxX) * 0.5f * CELL_SIZE + worldOriginOffset.x;
        float cy = (minY + maxY) * 0.5f * CELL_SIZE + worldOriginOffset.y;
        float z = Camera.main.transform.position.z;
        Camera.main.transform.position = new Vector3(cx, cy, z);
    }

    // ── Spatial conversion ────────────────────────────────────────────────
    public Vector3 GridToWorld(int x, int y)
        => new Vector3(x * CELL_SIZE + worldOriginOffset.x, y * CELL_SIZE + worldOriginOffset.y, 0f);

    public Vector3 GridToWorld(Vector2Int cell)
        => GridToWorld(cell.x, cell.y);

    // WorldToGrid must account for worldOriginOffset to correctly invert GridToWorld.
    public Vector2Int WorldToGrid(Vector3 worldPos)
        => new Vector2Int(
            Mathf.RoundToInt((worldPos.x - worldOriginOffset.x) / CELL_SIZE),
            Mathf.RoundToInt((worldPos.y - worldOriginOffset.y) / CELL_SIZE));

    // ── Room access ───────────────────────────────────────────────────────
    public RoomData GetRoom(int x, int y)
    {
        if (x < 0 || x >= GRID_WIDTH || y < 0 || y >= GRID_HEIGHT) return null;
        return grid[x, y];
    }

    public RoomData GetRoom(Vector2Int cell) => GetRoom(cell.x, cell.y);

    // ── Reachability check ────────────────────────────────────────────────
    // Returns true if there is a traversable path between two cells.
    public bool CanReach(Vector2Int from, Vector2Int to)
    {
        if (from == to) return true;

        var visited = new HashSet<Vector2Int>();
        var queue = new Queue<Vector2Int>();
        queue.Enqueue(from);
        visited.Add(from);

        while (queue.Count > 0)
        {
            Vector2Int current = queue.Dequeue();
            foreach (var dir in Dirs4)
            {
                Vector2Int nb = current + dir;
                if (visited.Contains(nb)) continue;
                if (!CanMove(current, nb)) continue;
                if (nb == to) return true;
                visited.Add(nb);
                queue.Enqueue(nb);
            }
        }
        return false;
    }

    // ── BFS flee pathfinding ──────────────────────────────────────────────
    // Returns the shortest path of occupied cells from 'from' to 'to',
    // not including the starting cell. Used by the hero during flee.
    public List<Vector2Int> BFSPath(Vector2Int from, Vector2Int to)
    {
        if (from == to) return new List<Vector2Int> { from };

        var visited = new Dictionary<Vector2Int, Vector2Int>();
        var queue = new Queue<Vector2Int>();

        queue.Enqueue(from);
        visited[from] = from;

        while (queue.Count > 0)
        {
            Vector2Int current = queue.Dequeue();

            foreach (var dir in Dirs4)
            {
                Vector2Int neighbour = current + dir;
                if (visited.ContainsKey(neighbour)) continue;

                if (!CanMove(current, neighbour)) continue;

                visited[neighbour] = current;
                queue.Enqueue(neighbour);

                if (neighbour == to)
                    return ReconstructPath(visited, from, to);
            }
        }

        Debug.LogWarning($"GridSystem: No BFS path from {from} to {to}. Using fallback.");
        return new List<Vector2Int> { to };
    }

    private List<Vector2Int> ReconstructPath(Dictionary<Vector2Int, Vector2Int> visited,
                                              Vector2Int from, Vector2Int to)
    {
        var path = new List<Vector2Int>();
        Vector2Int curr = to;
        while (curr != from)
        {
            path.Add(curr);
            curr = visited[curr];
        }
        path.Reverse();
        return path;
    }

    // ── Passage / wall system ─────────────────────────────────────────────
    // Returns true if a hero can move between two adjacent occupied rooms.
    public bool CanMove(Vector2Int from, Vector2Int to)
    {
        RoomData fromRoom = GetRoom(from);
        RoomData toRoom = GetRoom(to);
        if (fromRoom == null || !fromRoom.isOccupied) return false;
        if (toRoom == null || !toRoom.isOccupied) return false;
        return fromRoom.GetPassage(to - from);
    }

    // Toggles the wall between two adjacent occupied rooms (both sides).
    public void TogglePassageBetween(Vector2Int a, Vector2Int b)
    {
        RoomData ra = GetRoom(a);
        RoomData rb = GetRoom(b);
        if (ra == null || !ra.isOccupied || rb == null || !rb.isOccupied) return;

        Vector2Int dir = b - a;
        bool newOpen = !ra.GetPassage(dir);
        ra.SetPassage(dir, newOpen);
        rb.SetPassage(-dir, newOpen);
        RefreshPassageVisual(a, b);
    }

    // Returns the wall pair nearest to worldPos within a threshold, if any.
    public bool TryGetWallAt(Vector3 worldPos, out Vector2Int a, out Vector2Int b)
    {
        const float threshold = 0.35f;
        a = b = Vector2Int.zero;
        float bestDist = float.MaxValue;
        bool found = false;

        foreach (var kvp in passageVisuals)
        {
            if (kvp.Value == null) continue;
            float dist = Vector2.Distance(worldPos, kvp.Value.transform.position);
            if (dist < threshold && dist < bestDist)
            {
                bestDist = dist;
                a = kvp.Key.Item1;
                b = kvp.Key.Item2;
                found = true;
            }
        }
        return found;
    }

    // Canonical key: smaller cell first (by x, then y).
    private (Vector2Int, Vector2Int) PassageKey(Vector2Int a, Vector2Int b)
        => (a.x < b.x || (a.x == b.x && a.y < b.y)) ? (a, b) : (b, a);

    // Creates passage visuals for all adjacent occupied pairs in the initial layout.
    private void CreatePassageVisuals()
    {
        for (int x = 0; x < GRID_WIDTH; x++)
            for (int y = 0; y < GRID_HEIGHT; y++)
            {
                if (!grid[x, y].isOccupied) continue;
                Vector2Int cell = new Vector2Int(x, y);
                // Only right/up to avoid duplicates
                foreach (var dir in new[] { Vector2Int.right, Vector2Int.up })
                {
                    Vector2Int nb = cell + dir;
                    RoomData nbRoom = GetRoom(nb);
                    if (nbRoom != null && nbRoom.isOccupied)
                        EnsurePassageVisual(cell, nb);
                }
            }
        RefreshAllPassageVisuals();
    }

    private void EnsurePassageVisual(Vector2Int a, Vector2Int b)
    {
        var key = PassageKey(a, b);
        if (passageVisuals.ContainsKey(key)) return;

        Vector3 mid = (GridToWorld(a) + GridToWorld(b)) * 0.5f;
        bool sameRow = a.y == b.y; // horizontal neighbours → vertical strip

        GameObject go = new GameObject($"Wall_{a.x},{a.y}_{b.x},{b.y}");
        go.transform.SetParent(transform);
        go.transform.position = mid;
        go.transform.localScale = sameRow
            ? new Vector3(0.12f, 0.9f, 1f)
            : new Vector3(0.9f, 0.12f, 1f);

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = whiteSprite;
        sr.sortingOrder = 5;

        passageVisuals[key] = go;
    }

    private void DestroyPassageVisual(Vector2Int a, Vector2Int b)
    {
        var key = PassageKey(a, b);
        if (passageVisuals.TryGetValue(key, out var go))
        {
            if (go != null) Destroy(go);
            passageVisuals.Remove(key);
        }
    }

    private void RefreshPassageVisual(Vector2Int a, Vector2Int b)
    {
        var key = PassageKey(a, b);
        if (!passageVisuals.TryGetValue(key, out var go) || go == null) return;

        RoomData ra = GetRoom(a);
        bool isOpen = ra != null && ra.GetPassage(b - a);
        bool editorMode = GameManager.Instance?.DungeonState?.Mode == DungeonMode.Closed;

        // Closed wall: always visible dark strip. Open: only visible in editor (green hint).
        go.SetActive(!isOpen || editorMode);
        go.GetComponent<SpriteRenderer>().color = isOpen
            ? new Color(0.25f, 0.55f, 0.25f, 0.55f)
            : new Color(0.30f, 0.30f, 0.30f);
    }

    public void RefreshAllPassageVisuals()
    {
        foreach (var kvp in passageVisuals)
            RefreshPassageVisual(kvp.Key.Item1, kvp.Key.Item2);
    }

    // Syncs a cell's visual to match its current isOccupied state.
    // Manages wallCellVisuals list and refreshes colour. Called after snapshot restore.
    public void SyncRoomVisual(int x, int y)
    {
        RoomData room = GetRoom(x, y);
        if (room?.cellVisual == null) return;

        if (room.isOccupied)
        {
            room.cellVisual.SetActive(true);
            InstantiateRoomArt(room);
            RefreshCellColour(x, y);
            wallCellVisuals.Remove(room.cellVisual);
        }
        else
        {
            Transform artChild = room.cellVisual.transform.Find(RoomArtChildName);
            if (artChild != null) Destroy(artChild.gameObject);
            room.cellVisual.GetComponent<SpriteRenderer>().color = ColWall;
            bool editorMode = GameManager.Instance?.DungeonState?.Mode == DungeonMode.Closed;
            room.cellVisual.SetActive(editorMode);
            if (!wallCellVisuals.Contains(room.cellVisual))
                wallCellVisuals.Add(room.cellVisual);
        }
    }

    // Destroys all passage visuals and rebuilds them from scratch based on current room data.
    public void RebuildAllPassageVisuals()
    {
        foreach (var kvp in passageVisuals)
            if (kvp.Value != null) Destroy(kvp.Value);
        passageVisuals.Clear();

        for (int x = 0; x < GRID_WIDTH; x++)
            for (int y = 0; y < GRID_HEIGHT; y++)
            {
                if (!grid[x, y].isOccupied) continue;
                Vector2Int cell = new Vector2Int(x, y);
                foreach (var dir in new[] { Vector2Int.right, Vector2Int.up })
                {
                    Vector2Int nb = cell + dir;
                    RoomData nbRoom = GetRoom(nb);
                    if (nbRoom != null && nbRoom.isOccupied)
                        EnsurePassageVisual(cell, nb);
                }
            }
        RefreshAllPassageVisuals();
    }
}
