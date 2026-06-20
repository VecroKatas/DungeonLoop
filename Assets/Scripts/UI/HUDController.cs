using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class HUDController : MonoBehaviour
{
    [Header("HUD Elements")]
    [SerializeField] private TextMeshProUGUI dreadText;
    [SerializeField] private Slider fearSlider;
    [SerializeField] private Slider heroHpSlider;
    [SerializeField] private Slider monsterHpSlider;
    [SerializeField] private TextMeshProUGUI waveText;

    private CombatManager combat;
    private HeroController activeHero;

    // Runtime-created controls
    [SerializeField] private Button closeDungeonButton;
    [SerializeField] private TextMeshProUGUI closeDungeonLabel;
    [SerializeField] private GameObject gameOverPanel;
    [SerializeField] private TextMeshProUGUI gameOverText;
    [SerializeField] private Button speedButton_3x;
    [SerializeField] private Button speedButton_2x;
    [SerializeField] private Button speedButton_1x;
    [SerializeField] private GameObject startPanel;
    [SerializeField] private Button startButton;

    [Header("Upgrade Panel")]
    [SerializeField] private GameObject upgradePanel;
    [SerializeField] private Button fortifyButton;
    [SerializeField] private Button whispersButton;
    [SerializeField] private Button falseHopeButton;
    [SerializeField] private Button fogButton;
    [SerializeField] private TextMeshProUGUI whispersCostText;
    [SerializeField] private TextMeshProUGUI falseHopeCostText;
    [SerializeField] private TextMeshProUGUI fogCostText;
    [SerializeField] private TextMeshProUGUI fortifyTooltip;

    private bool fortifyMode;

    void Awake()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.Register(this);

        GameManager.OnHeroDied += ClearHero;
        GameManager.OnHeroFled += ClearHero;
        GameManager.OnHeroDied += ShowUpgradePanel;
        GameManager.OnHeroFled += ShowUpgradePanel;
        GameManager.OnWaveStarted += HideUpgradePanelOnWave;
        GameManager.OnDungeonClosed += HideUpgradePanelOnClose;
    }

    void Start()
    {
        combat = GameManager.Instance.Combat;
        GameManager.OnGameOver += ShowGameOver;

        if (startButton != null)
            startButton.onClick.AddListener(OnStartClicked);

        if (fortifyButton != null)
            fortifyButton.onClick.AddListener(OnFortifyClicked);
        if (whispersButton != null)
            whispersButton.onClick.AddListener(OnWhispersClicked);
        if (falseHopeButton != null)
            falseHopeButton.onClick.AddListener(OnFalseHopeClicked);
        if (fogButton != null)
            fogButton.onClick.AddListener(OnFogClicked);

        if (whispersCostText != null) whispersCostText.text = "3 Dread";
        if (falseHopeCostText != null) falseHopeCostText.text = "2 Dread";
        if (fogCostText != null) fogCostText.text = "5 Dread (3 waves)";
        if (upgradePanel != null) upgradePanel.SetActive(false);
        if (fortifyTooltip != null) fortifyTooltip.gameObject.SetActive(false);
    }

    private void OnStartClicked()
    {
        if (startPanel != null)
            startPanel.SetActive(false);
        GameManager.Instance.Waves.BeginGame();
    }

    void OnDestroy()
    {
        GameManager.OnHeroDied -= ClearHero;
        GameManager.OnHeroFled -= ClearHero;
        GameManager.OnHeroDied -= ShowUpgradePanel;
        GameManager.OnHeroFled -= ShowUpgradePanel;
        GameManager.OnWaveStarted -= HideUpgradePanelOnWave;
        GameManager.OnDungeonClosed -= HideUpgradePanelOnClose;
        GameManager.OnGameOver -= ShowGameOver;
    }

    public void OnHeroSpawned(HeroController hero) => activeHero = hero;

    private void ClearHero(HeroController _) => activeHero = null;

    // ── Upgrade Panel ─────────────────────────────────────────────────────

    private void ShowUpgradePanel(HeroController _)
    {
        if (upgradePanel != null)
            upgradePanel.SetActive(true);
    }

    private void HideUpgradePanelOnWave(int _) => HideUpgradePanel();
    private void HideUpgradePanelOnClose() => HideUpgradePanel();

    private void HideUpgradePanel()
    {
        if (upgradePanel != null)
            upgradePanel.SetActive(false);
        ExitFortifyMode();
    }

    private void OnFortifyClicked()
    {
        fortifyMode = true;
        if (fortifyTooltip != null)
        {
            fortifyTooltip.gameObject.SetActive(true);
            fortifyTooltip.text = "Click a Monster Den to fortify (right-click to cancel)";
        }
    }

    private void OnWhispersClicked()
    {
        GameManager.Instance?.Upgrades?.PurchaseWhispers();
    }

    private void OnFalseHopeClicked()
    {
        GameManager.Instance?.Upgrades?.PurchaseFalseHope();
    }

    private void OnFogClicked()
    {
        GameManager.Instance?.Upgrades?.PurchaseFog();
    }

    private void ExitFortifyMode()
    {
        fortifyMode = false;
        if (fortifyTooltip != null)
            fortifyTooltip.gameObject.SetActive(false);
    }

    // ── Update ────────────────────────────────────────────────────────────

    void Update()
    {
        if (GameManager.Instance == null)
            return;

        dreadText.text = $"Dread: {GameManager.Instance.Dread.CurrentDread:F1}";
        waveText.text = $"Wave: {GameManager.Instance.Waves.CurrentWave}";

        bool alive = activeHero != null;
        fearSlider.value = alive ? activeHero.Stats.FearPercent : 0f;

        heroHpSlider.value = alive
            ? activeHero.Stats.currentHp / activeHero.Stats.maxHp : 0f;

        monsterHpSlider.value = (combat != null && combat.CombatActive && combat.MonsterMaxHp > 0f)
            ? combat.MonsterCurrentHp / combat.MonsterMaxHp : 0f;

        HandleFortifyMode();
    }

    private void HandleFortifyMode()
    {
        if (!fortifyMode) return;

        // Cancel on right-click
        if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
        {
            ExitFortifyMode();
            return;
        }

        if (Mouse.current == null || !Mouse.current.leftButton.wasPressedThisFrame)
            return;

        // Raycast mouse position to grid
        Camera cam = Camera.main;
        if (cam == null) return;

        Vector2 mouseScreen = Mouse.current.position.ReadValue();
        Vector3 mouseWorld = cam.ScreenToWorldPoint(new Vector3(mouseScreen.x, mouseScreen.y, -cam.transform.position.z));

        GridSystem grid = GameManager.Instance.Grid;
        Vector2Int cell = grid.WorldToGrid(mouseWorld);
        RoomData room = grid.GetRoom(cell);

        if (room != null && room.type == RoomType.MonsterDen && room.monster != null)
        {
            GameManager.Instance.Upgrades.PurchaseFortify(room);
            ExitFortifyMode();
        }
    }

    private void ShowGameOver(bool win)
    {
        gameOverPanel.SetActive(true);
        gameOverText.text = win
            ? "VICTORY\nYou survived all 25 waves!"
            : "DEFEAT\nYour dungeon has fallen.";
    }

    public void RestartGame()
    {
        Time.timeScale = 1f;
        UnityEngine.SceneManagement.SceneManager.LoadScene(
            UnityEngine.SceneManagement.SceneManager.GetActiveScene().buildIndex);
    }
}
