using UnityEngine;

public class WaveManager : MonoBehaviour
{
    [SerializeField] private GameObject heroPrefab;
    [SerializeField] private Vector2Int entranceCell = new Vector2Int(0, 0);
    [SerializeField] private float respawnDelay = 3.0f;

    private const int WIN_WAVES = 25;

    public int CurrentWave { get; private set; }

    private bool gameOver;
    private bool gameStarted;
    private bool spawnPending; // hero waiting to spawn while dungeon is closed

    void Start()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.Register(this);

        GameManager.OnHeroDied += OnHeroGone;
        GameManager.OnHeroFled += OnHeroGone;
        GameManager.OnDungeonOpened += OnDungeonOpened;
        GameManager.OnGameOver += OnGameOverReceived;
    }

    public void BeginGame()
    {
        if (gameStarted) return;
        gameStarted = true;

        GameManager.Instance?.Grid?.Initialise();

        if (GameManager.Instance?.Dread != null)
            GameManager.Instance.Dread.Initialise(GameManager.Instance.StartingDread);

        StartNextWave();
    }

    void OnDestroy()
    {
        GameManager.OnHeroDied -= OnHeroGone;
        GameManager.OnHeroFled -= OnHeroGone;
        GameManager.OnDungeonOpened -= OnDungeonOpened;
        GameManager.OnGameOver -= OnGameOverReceived;
    }

    private void OnHeroGone(HeroController _)
    {
        if (gameOver) return;

        CancelInvoke(nameof(StartNextWave));

        // Heal monsters slightly between waves
        GameManager.Instance?.DungeonState?.HealMonstersBetweenWaves();

        if (CheckLoseConditions()) return;

        // If dungeon is closed, queue the spawn for when it reopens
        if (GameManager.Instance?.DungeonState?.Mode == DungeonMode.Closed)
        {
            spawnPending = true;
            return;
        }

        Invoke(nameof(StartNextWave), respawnDelay);
    }

    private void OnDungeonOpened()
    {
        if (gameOver || !spawnPending) return;
        spawnPending = false;
        Invoke(nameof(StartNextWave), respawnDelay);
    }

    private void OnGameOverReceived(bool _)
    {
        gameOver = true;
    }

    private bool CheckLoseConditions()
    {
        DungeonStateManager dsm = GameManager.Instance?.DungeonState;

        if (dsm != null && dsm.ConsecutiveFlees >= 3)
        {
            GameManager.FireGameOver(false);
            return true;
        }

        float dread = GameManager.Instance?.Dread?.CurrentDread ?? 0f;
        bool hasMonsters = GameManager.Instance?.Grid?.HasAnyLivingMonster() ?? false;
        if (dread <= 0f && !hasMonsters)
        {
            GameManager.FireGameOver(false);
            return true;
        }

        return false;
    }

    public void StartNextWave()
    {
        if (gameOver) return;

        // Dungeon may have closed during the respawn delay window; defer until reopened
        if (GameManager.Instance?.DungeonState?.Mode == DungeonMode.Closed)
        {
            spawnPending = true;
            return;
        }

        CurrentWave++;

        if (CurrentWave > WIN_WAVES)
        {
            GameManager.FireGameOver(true);
            return;
        }

        GameManager.FireWaveStarted(CurrentWave);
        SpawnHero();
    }

    private void SpawnHero()
    {
        if (gameOver) return;
        if (heroPrefab == null)
        {
            Debug.LogError("WaveManager: heroPrefab is not assigned!");
            return;
        }

        Vector3 spawnPos = GameManager.Instance.Grid.GridToWorld(entranceCell);
        GameObject heroGO = Instantiate(heroPrefab, spawnPos, Quaternion.identity);
        HeroController hero = heroGO.GetComponent<HeroController>();

        hero.Initialize(CurrentWave, entranceCell);

        // Apply resolve penalty if any flee events are queued
        if (GameManager.Instance.DungeonState != null)
            hero.Stats.resolve = GameManager.Instance.DungeonState.DequeueResolve();

        if (GameManager.Instance.HUD != null)
            GameManager.Instance.HUD.OnHeroSpawned(hero);

        GameManager.Instance.Dread.StartTrackingHero(hero);
    }
}
