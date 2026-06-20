#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

public static class DungeonLoopSetup
{
    [MenuItem("Tools/Dungeon Loop/Create ScriptableObjects")]
    public static void CreateScriptableObjects()
    {
        EditorUtility.DisplayProgressBar("Dungeon Loop Setup", "Creating MonsterData assets...", 0.2f);
        MonsterData skeleton = CreateOrLoadMonsterAsset("Skeleton", 30f, 8f, 1f, 1.5f, 5,
            new Color(0.9f, 0.4f, 0.2f), 1);
        MonsterData golem = CreateOrLoadMonsterAsset("Golem", 80f, 6f, 6f, 0.5f, 10,
            new Color(0.5f, 0.2f, 0.6f), 3);
        MonsterData wraith = CreateOrLoadMonsterAsset("Wraith", 50f, 15f, 2f, 1.0f, 20,
            new Color(0.3f, 0.0f, 0.5f), 4);

        EditorUtility.DisplayProgressBar("Dungeon Loop Setup", "Creating RoomTypeData assets...", 0.6f);
        CreateRoomTypeAssets(skeleton, golem, wraith);

        EditorUtility.ClearProgressBar();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[DungeonLoop] ScriptableObjects created. Assign them to GridSystem in the inspector.");
    }

    // ── MonsterData ───────────────────────────────────────────────────────
    private static MonsterData CreateOrLoadMonsterAsset(string monsterName,
        float hp, float atk, float def, float spd, int terror, Color color, int cost)
    {
        string path = $"Assets/ScriptableObjects/Monsters/{monsterName}.asset";

        if (!AssetDatabase.IsValidFolder("Assets/ScriptableObjects"))
            AssetDatabase.CreateFolder("Assets", "ScriptableObjects");
        if (!AssetDatabase.IsValidFolder("Assets/ScriptableObjects/Monsters"))
            AssetDatabase.CreateFolder("Assets/ScriptableObjects", "Monsters");

        MonsterData existing = AssetDatabase.LoadAssetAtPath<MonsterData>(path);
        if (existing != null)
        {
            Debug.Log($"[DungeonLoop] {monsterName}.asset already exists — skipping.");
            return existing;
        }

        MonsterData data = ScriptableObject.CreateInstance<MonsterData>();
        data.monsterName = monsterName;
        data.maxHp = hp;
        data.atk = atk;
        data.def = def;
        data.spd = spd;
        data.terror = terror;
        data.displayColor = color;
        data.dreadCost = cost;

        AssetDatabase.CreateAsset(data, path);
        Debug.Log($"[DungeonLoop] Created {path}");
        return data;
    }

    // ── RoomTypeData ──────────────────────────────────────────────────────
    private static void CreateRoomTypeAssets(MonsterData skeleton, MonsterData golem, MonsterData wraith)
    {
        if (!AssetDatabase.IsValidFolder("Assets/ScriptableObjects"))
            AssetDatabase.CreateFolder("Assets", "ScriptableObjects");
        if (!AssetDatabase.IsValidFolder("Assets/ScriptableObjects/Rooms"))
            AssetDatabase.CreateFolder("Assets/ScriptableObjects", "Rooms");

        // (file, roomType, displayName, placeable, color, cost, monster, fearOnEntry, fearReduction, trapDamage, magnet)
        var defs = new (string file, RoomType type, string name, bool placeable,
                        Color color, int cost, MonsterData monster,
                        int fearOnEntry, int fearReduction, float trapDamage, bool magnet)[]
        {
            ("RoomEmpty",      RoomType.Empty,      "Empty Room",    true,  new Color(0.40f, 0.40f, 0.40f), 0, null,     0,  0,  0f,  false),
            ("RoomEntrance",   RoomType.Entrance,   "Entrance",      false, new Color(0.20f, 0.80f, 0.20f), 0, null,     0,  0,  0f,  false),
            ("RoomCore",       RoomType.Core,       "Dungeon Core",  false, new Color(0.10f, 0.60f, 0.95f), 0, null,     0,  0,  0f,  false),
            ("RoomSkeletonDen",RoomType.MonsterDen, "Skeleton Den",  true,  new Color(0.80f, 0.30f, 0.20f), 1, skeleton, 0,  0,  0f,  false),
            ("RoomGolemDen",   RoomType.MonsterDen, "Golem Den",     true,  new Color(0.80f, 0.30f, 0.20f), 3, golem,    0,  0,  0f,  false),
            ("RoomWraithDen",  RoomType.MonsterDen, "Wraith Den",    true,  new Color(0.80f, 0.30f, 0.20f), 2, wraith,   0,  0,  0f,  false),
            ("RoomTrap",       RoomType.Trap,       "Trap Room",     true,  new Color(0.50f, 0.50f, 0.10f), 1, null,     15, 0,  15f, false),
            ("RoomTreasure",   RoomType.Treasure,   "Treasure Room", true,  new Color(0.90f, 0.70f, 0.10f), 2, null,     0,  10, 0f,  true),
            ("RoomHorror",     RoomType.Horror,     "Horror Room",   true,  new Color(0.40f, 0.00f, 0.50f), 2, null,     25, 0,  0f,  false),
        };

        foreach (var d in defs)
        {
            string path = $"Assets/ScriptableObjects/Rooms/{d.file}.asset";
            if (AssetDatabase.LoadAssetAtPath<RoomTypeData>(path) != null)
            {
                Debug.Log($"[DungeonLoop] {d.file}.asset already exists — skipping.");
                continue;
            }

            RoomTypeData rt = ScriptableObject.CreateInstance<RoomTypeData>();
            rt.roomType = d.type;
            rt.displayName = d.name;
            rt.isPlayerPlaceable = d.placeable;
            rt.roomColor = d.color;
            rt.dreadCost = d.cost;
            rt.monster = d.monster;
            rt.fearOnEntry = d.fearOnEntry;
            rt.fearReduction = d.fearReduction;
            rt.trapDamage = d.trapDamage;
            rt.isNavigationMagnet = d.magnet;

            AssetDatabase.CreateAsset(rt, path);
            Debug.Log($"[DungeonLoop] Created {path}");
        }
    }
}
#endif
