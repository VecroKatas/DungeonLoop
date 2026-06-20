using System;
using UnityEngine;
using UnityEngine.InputSystem;

[DefaultExecutionOrder(-100)] // Awake before all other managers
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    [Header("Manager References")]
    public GridSystem Grid;
    public DreadManager Dread;
    public WaveManager Waves;
    public CombatManager Combat;
    public HUDController HUD;
    public DungeonStateManager DungeonState;
    public UpgradeManager Upgrades;

    [Header("Economy")]
    public float StartingDread = 10f;

    public static event Action<HeroController> OnHeroDied;
    public static event Action<HeroController> OnHeroFled;
    public static event Action<int> OnWaveStarted;
    public static event Action OnDungeonClosed;
    public static event Action OnDungeonOpened;
    public static event Action OnDungeonOpenFailed; // fired when open is blocked by invalid path
    public static event Action<bool> OnGameOver; // true = win, false = lose
    public static event Action<Vector2Int, HeroController> OnTreasureCollected;

    public static void FireHeroDied(HeroController hero) => OnHeroDied?.Invoke(hero);
    public static void FireHeroFled(HeroController hero) => OnHeroFled?.Invoke(hero);
    public static void FireWaveStarted(int wave) => OnWaveStarted?.Invoke(wave);
    public static void FireDungeonClosed() => OnDungeonClosed?.Invoke();
    public static void FireDungeonOpened() => OnDungeonOpened?.Invoke();
    public static void FireDungeonOpenFailed() => OnDungeonOpenFailed?.Invoke();
    public static void FireGameOver(bool win) => OnGameOver?.Invoke(win);
    public static void FireTreasureCollected(Vector2Int cell, HeroController hero) => OnTreasureCollected?.Invoke(cell, hero);

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        // Create DungeonStateManager if not already wired via inspector
        if (DungeonState == null)
        {
            var go = new GameObject("DungeonStateManager");
            go.transform.SetParent(transform);
            go.AddComponent<DungeonStateManager>(); // self-registers via Register()
        }

        if (Upgrades == null)
        {
            var go = new GameObject("UpgradeManager");
            go.transform.SetParent(transform);
            go.AddComponent<UpgradeManager>(); // self-registers via Register()
        }
    }

    // Called by each manager from its own Awake to self-register
    public void Register(GridSystem g) => Grid = g;
    public void Register(DreadManager d) => Dread = d;
    public void Register(WaveManager w) => Waves = w;
    public void Register(CombatManager c) => Combat = c;
    public void Register(HUDController h) => HUD = h;
    public void Register(DungeonStateManager d) => DungeonState = d;
    public void Register(UpgradeManager u) => Upgrades = u;

    void Update()
    {
        if (Keyboard.current.escapeKey.wasPressedThisFrame)
            Application.Quit();
    }

    void OnDestroy()
    {
        OnHeroDied = null;
        OnHeroFled = null;
        OnWaveStarted = null;
        OnDungeonClosed = null;
        OnDungeonOpened = null;
        OnDungeonOpenFailed = null;
        OnGameOver = null;
        OnTreasureCollected = null;
    }
}
