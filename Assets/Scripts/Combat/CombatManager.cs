using System.Collections;
using UnityEngine;

public class CombatManager : MonoBehaviour
{
    // Exposed for HUD polling
    public float MonsterCurrentHp  { get; private set; }
    public float MonsterMaxHp      { get; private set; }
    public bool  CombatActive      { get; private set; }

    private MonsterDenAnimator currentMonsterAnim;

    void Awake()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.Register(this);
    }

    public IEnumerator ResolveCombat(HeroController hero, RoomData room)
    {
        CombatActive = true;
        MonsterMaxHp = room.monster.maxHp * room.fortifyMultiplier;
        MonsterCurrentHp = room.currentMonsterHp; // already at fortified value from ResetMonster

        currentMonsterAnim = room.cellVisual?.GetComponentInChildren<MonsterDenAnimator>();

        // Add Terror to hero Fear on encounter start (plus any global whispers bonus)
        int terrorBonus = GameManager.Instance?.Upgrades?.GlobalTerrorBonus ?? 0;
        hero.Stats.AddFear(room.monster.terror + terrorBonus);

        // Use a single-element bool array so both coroutines share the reference
        bool[] active = { true };

        Coroutine heroAttack    = StartCoroutine(HeroAttackLoop(hero, room, active));
        Coroutine monsterAttack = StartCoroutine(MonsterAttackLoop(hero, room, active));

        // Wait until combat ends (one side sets active[0] = false)
        yield return new WaitUntil(() => !active[0]);

        StopCoroutine(heroAttack);
        StopCoroutine(monsterAttack);

        // Sync the room's HP back from our tracking field
        room.currentMonsterHp = MonsterCurrentHp;
        CombatActive = false;
    }

    private IEnumerator HeroAttackLoop(HeroController hero, RoomData room, bool[] active)
    {
        float interval = 1f / Mathf.Max(0.01f, hero.Stats.spd);

        while (active[0])
        {
            yield return new WaitForSeconds(interval);

            if (!active[0]) yield break;                    // combat ended while waiting
            if (hero == null || hero.Stats.IsDead) { active[0] = false; yield break; }

            hero.TriggerAttackAnim();

            float dmg = Mathf.Max(1f, hero.Stats.atk - room.monster.def * room.fortifyMultiplier);
            MonsterCurrentHp -= dmg;

            if (MonsterCurrentHp <= 0f)
            {
                MonsterCurrentHp = 0f;
                active[0] = false;
                currentMonsterAnim?.Die();
            }
            else
            {
                currentMonsterAnim?.TakeDamage();
            }
        }
    }

    private IEnumerator MonsterAttackLoop(HeroController hero, RoomData room, bool[] active)
    {
        float interval = 1f / Mathf.Max(0.01f, room.monster.spd);

        while (active[0])
        {
            yield return new WaitForSeconds(interval);

            if (!active[0]) yield break;
            if (hero == null) { active[0] = false; yield break; }

            currentMonsterAnim?.PlayAttack();

            float dmg = Mathf.Max(1f, room.monster.atk * room.fortifyMultiplier - hero.Stats.def);
            hero.ReceiveHit(dmg);   // ReceiveHit calls Die() internally if HP hits 0

            if (hero == null || hero.Stats.IsDead)
                active[0] = false;
        }
    }
}
