using UnityEngine;

public class TreasureRoomChest : MonoBehaviour
{
    [SerializeField] private GameObject chestObject;
    [SerializeField] private float healAmount = 30f;

    private Vector2Int myCell;
    private bool cellResolved;
    private bool chestActive = true;

    void Awake()
    {
        GameManager.OnTreasureCollected += OnTreasureCollected;
        GameManager.OnDungeonOpened += ResetChest;
    }

    void OnDestroy()
    {
        GameManager.OnTreasureCollected -= OnTreasureCollected;
        GameManager.OnDungeonOpened -= ResetChest;
    }

    private Vector2Int ResolveCell()
    {
        if (!cellResolved && GameManager.Instance?.Grid != null)
        {
            myCell = GameManager.Instance.Grid.WorldToGrid(transform.position);
            cellResolved = true;
        }
        return myCell;
    }

    private void OnTreasureCollected(Vector2Int cell, HeroController hero)
    {
        if (!chestActive) return;
        if (cell != ResolveCell()) return;

        hero.Stats.Heal(healAmount);
        SetChestActive(false);
    }

    private void ResetChest()
    {
        SetChestActive(true);
    }

    private void SetChestActive(bool active)
    {
        chestActive = active;
        if (chestObject != null)
            chestObject.SetActive(active);
    }
}
