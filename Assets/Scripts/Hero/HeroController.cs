using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class HeroController : MonoBehaviour
{
    // ── State ─────────────────────────────────────────────────────────────
    public enum HeroState { Moving, InCombat, Fleeing, Dead, Escaped }
    public HeroState State { get; private set; }

    public HeroStats Stats { get; private set; }
    public Vector2Int CurrentCell { get; private set; }

    [SerializeField] private float moveInterval = 0.6f;
    [SerializeField] private float fleeInterval = 0.3f;
    [SerializeField] private bool noBlood = false;

    // ── Visuals ───────────────────────────────────────────────────────────
    // Offset applied to world position so the sprite sits within the room visually.
    private static readonly Vector3 VisualOffset = new Vector3(-0.15f, -.3f, 0f);

    private Animator animator;
    private SpriteRenderer spriteRenderer;
    private CombatAudioPlayer audio;
    private int attackCombo;

    // ── Navigation ────────────────────────────────────────────────────────
    private List<Vector2Int> fleePath = new List<Vector2Int>();
    private RoomData currentRoom;
    private HashSet<Vector2Int> visitedCells = new HashSet<Vector2Int>();
    private Vector2Int previousCell = new Vector2Int(-1, -1);

    // Safety cap: if hero takes too many steps without dying/fleeing, force flee.
    private const int MAX_MOVES = 50;
    private int moveCount;

    // ── Trap constants ────────────────────────────────────────────────────
    private const float TRAP_DAMAGE = 20f;
    private const float TRAP_FEAR = 10f;
    private const float TRAP_EXPOSED_CHANCE = 0.65f;
    private const float BONUS_TREASURE_FEAR_REDUCTION = 6f;

    // ── Lifecycle ─────────────────────────────────────────────────────────
    void Awake()
    {
        animator = GetComponent<Animator>();
        spriteRenderer = GetComponent<SpriteRenderer>();
        audio = GetComponent<CombatAudioPlayer>();

        // Grid-based movement: physics should not fight against direct position setting
        var rb = GetComponent<Rigidbody2D>();
        if (rb != null)
        {
            rb.bodyType = RigidbodyType2D.Kinematic;
            rb.gravityScale = 0f;
        }

        // Platformer sensors are irrelevant in grid mode
        string[] sensorNames = { "GroundSensor", "WallSensor_R1", "WallSensor_R2", "WallSensor_L1", "WallSensor_L2" };
        foreach (string n in sensorNames)
        {
            Transform t = transform.Find(n);
            if (t != null) t.gameObject.SetActive(false);
        }

        // Disable the asset-pack input controller if it was left on the prefab
        var legacy = GetComponent<HeroKnight>();
        if (legacy != null) legacy.enabled = false;

        if (animator != null)
        {
            animator.applyRootMotion = false;
            animator.SetBool("Grounded", true); // always grounded in grid mode
        }
    }

    // ── Init ──────────────────────────────────────────────────────────────
    public void Initialize(int waveNumber, Vector2Int startCell)
    {
        Stats = HeroStats.CreateForWave(waveNumber);
        CurrentCell = startCell;
        State = HeroState.Moving;
        moveCount = 0;
        attackCombo = 0;

        transform.position = GameManager.Instance.Grid.GridToWorld(startCell) + VisualOffset;
        EnterRoom(GameManager.Instance.Grid.GetRoom(startCell));
        StartCoroutine(MainLoop());
    }

    // ── Main loop ─────────────────────────────────────────────────────────
    private IEnumerator MainLoop()
    {
        while (State != HeroState.Dead && State != HeroState.Escaped)
        {
            float interval = (State == HeroState.Fleeing) ? fleeInterval : moveInterval;

            Vector2Int nextCell = GetNextCell();

            // No valid move found — force flee toward entrance
            if (nextCell == CurrentCell)
            {
                if (State == HeroState.Moving)
                    BeginFlee();
                yield return new WaitForSeconds(interval);
                continue;
            }

            moveCount++;
            if (moveCount >= MAX_MOVES && State == HeroState.Moving)
                BeginFlee();

            Vector3 targetPos = GameManager.Instance.Grid.GridToWorld(nextCell) + VisualOffset;
            MoveToCell(nextCell);

            yield return MoveAnimation(targetPos, interval);

            if (State == HeroState.Dead || State == HeroState.Escaped) yield break;

            RoomData room = currentRoom;
            if (room == null) continue;

            // Reached entrance while fleeing → escaped
            if (room.type == RoomType.Entrance && State == HeroState.Fleeing)
            {
                Escape();
                yield break;
            }

            // Traps always fire (even while fleeing), per GDD
            if (room.type == RoomType.Trap)
            {
                ApplyTrapEffect(room);
                if (State == HeroState.Dead || State == HeroState.Escaped) yield break;
            }

            // Core reached — hero wins, player loses
            if (room.type == RoomType.Core)
            {
                ReachCore();
                yield break;
            }

            // Other room effects only while Moving
            if (State == HeroState.Moving)
            {
                switch (room.type)
                {
                    case RoomType.MonsterDen:
                        if (room.HasLivingMonster())
                        {
                            State = HeroState.InCombat;
                            yield return GameManager.Instance.Combat.ResolveCombat(this, room);
                            if (State == HeroState.Dead || State == HeroState.Escaped)
                                yield break;
                            State = HeroState.Moving;
                        }
                        break;
                    case RoomType.Treasure:
                        ApplyTreasureEffect();
                        break;
                    case RoomType.Horror:
                        ApplyHorrorEffect();
                        break;
                }

                if (room.hasBonusTreasure && State != HeroState.Dead && State != HeroState.Escaped)
                {
                    room.hasBonusTreasure = false;
                    Stats.currentFear = Mathf.Max(0f, Stats.currentFear - BONUS_TREASURE_FEAR_REDUCTION);
                }

                if (Stats.HasMaxFear && State == HeroState.Moving)
                    BeginFlee();
            }
        }
    }

    // ── Movement animation ────────────────────────────────────────────────
    // Lerps the hero's world position to target over duration seconds,
    // playing the run animation. Uses smoothstep easing for natural feel.
    private IEnumerator MoveAnimation(Vector3 target, float duration)
    {
        Vector3 start = transform.position;
        float dx = target.x - start.x;

        if (spriteRenderer != null && Mathf.Abs(dx) > 0.01f)
            spriteRenderer.flipX = dx < 0;

        if (animator != null) animator.SetInteger("AnimState", 1);

        float elapsed = 0f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(elapsed / duration);
            float tEased = t * t * (3f - 2f * t); // smoothstep
            transform.position = Vector3.Lerp(start, target, tEased);
            yield return null;
        }
        transform.position = target;

        if (animator != null) animator.SetInteger("AnimState", 0);
    }

    // ── Room effects ──────────────────────────────────────────────────────
    private void ApplyTrapEffect(RoomData room)
    {
        if (!room.trapExposed)
        {
            room.trapExposed = true;
            Stats.TakeDamage(TRAP_DAMAGE);
            Stats.AddFear(TRAP_FEAR);
            if (Stats.IsDead) { Die(); return; }
        }
        else
        {
            float avoidFactor = Mathf.Clamp01(Stats.def / 20f);
            float hitChance = TRAP_EXPOSED_CHANCE * (1f - avoidFactor);
            if (Random.value < hitChance)
            {
                Stats.TakeDamage(TRAP_DAMAGE * 0.5f);
                Stats.AddFear(TRAP_FEAR * 0.5f);
                if (Stats.IsDead) { Die(); return; }
            }
        }
    }

    private void ApplyTreasureEffect()
    {
        Stats.currentFear = Mathf.Max(0f, Stats.currentFear - 15f);
        GameManager.FireTreasureCollected(CurrentCell, this);
    }

    private void ApplyHorrorEffect()
    {
        Stats.AddFear(30f);
    }

    // ── Navigation heuristic ──────────────────────────────────────────────
    private Vector2Int GetNextCell()
    {
        if (State == HeroState.Fleeing && fleePath.Count > 0)
        {
            var next = fleePath[0];
            fleePath.RemoveAt(0);
            return next;
        }

        GridSystem grid = GameManager.Instance.Grid;
        Vector2Int[] dirs = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

        float bestScore = float.MinValue;
        Vector2Int bestCell = CurrentCell;

        foreach (var dir in dirs)
        {
            Vector2Int neighbor = CurrentCell + dir;
            if (!grid.CanMove(CurrentCell, neighbor)) continue;
            RoomData room = grid.GetRoom(neighbor);

            float score = ScoreRoom(room, neighbor);
            if (score > bestScore)
            {
                bestScore = score;
                bestCell = neighbor;
            }
        }

        return bestCell;
    }

    private float ScoreRoom(RoomData room, Vector2Int cell)
    {
        float fearFactor = Stats.FearPercent;
        float unvisitedBonus = visitedCells.Contains(cell) ? -60f : 0f;
        float backstepPenalty = (cell == previousCell) ? -150f : 0f;

        RoomType apparent = room.type;
        if (room.type == RoomType.Trap && !room.trapExposed)
            apparent = RoomType.Empty;
        if (room.isDisguised)
            apparent = room.disguiseAs;
        bool fogActive = GameManager.Instance?.Upgrades?.IsFogActive ?? false;
        if (fogActive && !visitedCells.Contains(cell))
            apparent = RoomType.Empty;

        float baseScore;
        switch (apparent)
        {
            case RoomType.Treasure:
                baseScore = 100f + unvisitedBonus; break;
            case RoomType.Empty:
                baseScore = 20f + unvisitedBonus; break;
            case RoomType.Entrance:
                baseScore = -30f + unvisitedBonus; break;
            case RoomType.MonsterDen:
                baseScore = room.HasLivingMonster()
                    ? -10f - fearFactor * 30f
                    : 15f + unvisitedBonus;
                break;
            case RoomType.Horror:
                baseScore = -20f - fearFactor * 20f; break;
            case RoomType.Trap:
                baseScore = 5f - fearFactor * 10f; break;
            case RoomType.Core:
                baseScore = 200f; break;
            default:
                baseScore = unvisitedBonus; break;
        }
        return baseScore + backstepPenalty;
    }

    // ── Movement helpers ──────────────────────────────────────────────────
    private void MoveToCell(Vector2Int cell)
    {
        previousCell = CurrentCell;
        CurrentCell = cell;
        currentRoom = GameManager.Instance?.Grid?.GetRoom(cell);
        visitedCells.Add(cell);
        EnterRoom(currentRoom);
    }

    private void EnterRoom(RoomData room)
    {
        currentRoom = room;
        if (room != null)
        {
            visitedCells.Add(new Vector2Int(room.gridX, room.gridY));

            if (room.isDisguised)
            {
                room.isDisguised = false;
                GameManager.Instance?.Grid?.RefreshCellColour(room.gridX, room.gridY);
            }
        }
    }

    // ── Flee ──────────────────────────────────────────────────────────────
    private void BeginFlee()
    {
        State = HeroState.Fleeing;
        Vector2Int entrance = GameManager.Instance.Grid.EntranceCell;
        fleePath = GameManager.Instance.Grid.BFSPath(CurrentCell, entrance);
    }

    private void ReachCore()
    {
        if (State == HeroState.Dead || State == HeroState.Escaped) return;
        State = HeroState.Dead;
        GameManager.FireGameOver(false);
        Destroy(gameObject);
    }

    public void Die()
    {
        if (State == HeroState.Dead || State == HeroState.Escaped) return;
        State = HeroState.Dead;

        if (animator != null)
        {
            animator.SetBool("noBlood", noBlood);
            animator.SetTrigger("Death");
        }
        audio?.PlayDeath();

        GameManager.FireHeroDied(this);
        Destroy(gameObject, 1.5f);
    }

    private void Escape()
    {
        if (State == HeroState.Escaped || State == HeroState.Dead) return;
        State = HeroState.Escaped;
        GameManager.FireHeroFled(this);
        Destroy(gameObject);
    }

    // ── Hit reception (called by CombatManager) ───────────────────────────
    public void ReceiveHit(float damage)
    {
        Stats.TakeDamage(damage);
        Stats.AddFear(HeroStats.FEAR_PER_HIT);
        animator?.SetTrigger("Hurt");
        audio?.PlayHurt();
        if (Stats.IsDead) Die();
    }

    // ── Attack animation (called by CombatManager) ────────────────────────
    public void TriggerAttackAnim()
    {
        attackCombo = (attackCombo % 3) + 1;
        animator?.SetTrigger("Attack" + attackCombo);
        audio?.PlayAttack();
    }
}
