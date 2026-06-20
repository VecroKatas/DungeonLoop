using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

// Dungeon editor panel — visible during dungeon closure.
// Lets the player select a room type from the palette and click grid cells to place rooms.
// Created at runtime by DungeonStateManager.Start().
    
public enum PaletteMode { Remove, Place }

public class DungeonEditorUI : MonoBehaviour
{
    private DungeonStateManager dsm;

    private PaletteMode paletteMode = PaletteMode.Place;
    private RoomType selectedType = RoomType.Empty;
    private MonsterData selectedMonster;
    private RoomType selectedDisguiseAs = RoomType.Empty;

    [SerializeField] private GameObject editorPanel;
    [SerializeField] private TextMeshProUGUI costText;
    [SerializeField] private TextMeshProUGUI selectionText;
    [SerializeField] private GameObject pathErrorPanel;
    [SerializeField] private Button resetChangesButton;
    [SerializeField] private List<Button> roomButtons;

    private Vector3 savedCamPos;
    private float savedCamSize;

    void Awake()
    {
        GameManager.OnDungeonClosed += OnDungeonClosed;
        GameManager.OnDungeonOpened += OnDungeonOpened;
        GameManager.OnDungeonOpenFailed += ShowPathError;
        GameManager.OnGameOver += OnGameOver;
    }

    void OnDestroy()
    {
        GameManager.OnDungeonClosed -= OnDungeonClosed;
        GameManager.OnDungeonOpened -= OnDungeonOpened;
        GameManager.OnDungeonOpenFailed -= ShowPathError;
        GameManager.OnGameOver -= OnGameOver;
    }

    void Start()
    {
        dsm = GameManager.Instance.DungeonState;

        if (resetChangesButton != null)
            resetChangesButton.onClick.AddListener(OnResetChangesClicked);

        SetupPalette();
        editorPanel.SetActive(false);
        if (pathErrorPanel != null) 
            pathErrorPanel.gameObject.SetActive(false);
    }

    void Update()
    {
        if (GameManager.Instance?.DungeonState?.Mode != DungeonMode.Closed)
            return;

        UpdateInfoText();

        if (Mouse.current == null) return;

        bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        Vector2 mousePos = Mouse.current.position.ReadValue();
        Vector3 mouseWorld = Camera.main.ScreenToWorldPoint(new Vector3(mousePos.x, mousePos.y, 0f));
        mouseWorld.z = 0f;

        // Right-click: toggle wall between two adjacent rooms
        if (Mouse.current.rightButton.wasPressedThisFrame && !overUI)
        {
            if (GameManager.Instance.Grid.TryGetWallAt(mouseWorld, out Vector2Int wa, out Vector2Int wb))
                GameManager.Instance.Grid.TogglePassageBetween(wa, wb);
            return;
        }

        if (!Mouse.current.leftButton.wasPressedThisFrame || overUI) return;

        Vector2Int cell = GameManager.Instance.Grid.WorldToGrid(mouseWorld);
        if (cell.x < 0 || cell.x >= GridSystem.GRID_WIDTH ||
            cell.y < 0 || cell.y >= GridSystem.GRID_HEIGHT)
            return;

        if (cell == GameManager.Instance.Grid.EntranceCell)
            return;

        HandleCellClick(cell.x, cell.y);
    }

    private void HandleCellClick(int x, int y)
    {
        if (paletteMode == PaletteMode.Remove)
            dsm.TryRemoveRoom(x, y);
        else
            dsm.TryPlaceRoom(x, y, selectedType, selectedMonster, selectedDisguiseAs);
    }

    private void UpdateInfoText()
    {
        if (costText == null) 
            return;
        
        if (dsm == null) 
            return;

        int baseCost = GetSelectedBaseCost();
        int surcharge = dsm.ReconstructionCount;
        int total = dsm.GetNextPlacementCost(baseCost);
        float dread = GameManager.Instance?.Dread?.CurrentDread ?? 0f;

        costText.text = $"Dread: {dread:F1}  |  Next cost: {total} (base {baseCost} + {surcharge} surcharge)";
    }

    private void ShowPathError()
    {
        if (pathErrorPanel == null) 
            return;
        pathErrorPanel.gameObject.SetActive(true);
    }

    private void OnResetChangesClicked()
    {
        if (pathErrorPanel != null)
            pathErrorPanel.gameObject.SetActive(false);
        dsm.ResetToSnapshot();
    }

    private void UpdateSelectionText(string label)
    {
        if (selectionText != null)
            selectionText.text = $"Placing: {label}";
    }

    private int GetSelectedBaseCost()
    {
        if (paletteMode == PaletteMode.Remove) return 0;
        int baseCost;
        switch (selectedType)
        {
            case RoomType.MonsterDen: baseCost = selectedMonster != null ? selectedMonster.dreadCost : 1; break;
            case RoomType.Trap: baseCost = 1; break;
            case RoomType.Treasure: baseCost = 2; break;
            case RoomType.Horror: baseCost = 2; break;
            default: baseCost = 0; break;
        }
        if (selectedDisguiseAs != RoomType.Empty) baseCost *= 2;
        return baseCost;
    }

    // ── Open/close handlers ───────────────────────────────────────────────
    private void OnDungeonClosed()
    {
        editorPanel?.SetActive(true);
        GameManager.Instance?.Grid?.SetEditorMode(true);

        if (Camera.main != null)
        {
            savedCamPos = Camera.main.transform.position;
            savedCamSize = Camera.main.orthographicSize;
            Vector3 gridCenter = GameManager.Instance.Grid.GetGridWorldCenter();
            Camera.main.transform.position = new Vector3(gridCenter.x, gridCenter.y, savedCamPos.z);
            Camera.main.orthographicSize = 5f;
        }
    }

    private void OnDungeonOpened()
    {
        editorPanel?.SetActive(false);
        GameManager.Instance?.Grid?.SetEditorMode(false);
        
        if (pathErrorPanel != null) 
            pathErrorPanel.gameObject.SetActive(false);

        if (Camera.main != null)
        {
            Camera.main.orthographicSize = savedCamSize;
            GameManager.Instance?.Grid?.RecentreCamera();
        }
    }

    private void OnGameOver(bool _)
    {
        editorPanel?.SetActive(false);
    }

    private void SetupPalette()
    {
        foreach (var btn in roomButtons)
        {
            EditorRoomButton e = btn.GetComponent<EditorRoomButton>();
            btn.onClick.AddListener(() =>
            {
                paletteMode = e.PaletteMode;
                selectedType = e.RoomType;
                selectedMonster = e.MonsterData;
                selectedDisguiseAs = e.DisguiseAs;
                UpdateSelectionText(e.text.text.Replace("\n", " "));
            });
        }

        selectedType = RoomType.Empty;
        selectedMonster = null;
        selectedDisguiseAs = RoomType.Empty;
        paletteMode = PaletteMode.Place;
    }
}
