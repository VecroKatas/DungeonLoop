using System.Collections;
using UnityEngine;

// Place on the root of a monster den's room art prefab.
// Handles idle, attack, take-damage, death, and reset for any monster animator.
// Parameter and state names are configurable to match each monster's animator controller.
public class MonsterDenAnimator : MonoBehaviour
{
    [Header("Animator Triggers")]
    [SerializeField] private string attackTrigger = "Attack";
    [SerializeField] private string hurtTrigger = "Hurt";
    [SerializeField] private string deathTrigger = "Death";

    [Header("State Names")]
    [SerializeField] private string idleStateName = "Idle";

    [Header("Attack Lock")]
    // How long to block further attacks/hurts after one attack fires.
    // Set this to match or slightly exceed your attack animation length.
    [SerializeField] private float attackLockDuration = 0.5f;

    [SerializeField] private Animator animator;
    private CombatAudioPlayer audio;
    private bool isDead;
    private bool isAttacking;
    private Coroutine attackTracker;

    void Awake()
    {
        if (animator == null)
            animator = GetComponent<Animator>();
        audio = GetComponent<CombatAudioPlayer>();
    }

    void Start()
    {
        if (animator != null)
            animator.Play(idleStateName, 0, 0f);
    }

    void OnEnable()
    {
        GameManager.OnDungeonOpened += ResetToIdle;
    }

    void OnDisable()
    {
        GameManager.OnDungeonOpened -= ResetToIdle;
    }

    // ── Public interface ──────────────────────────────────────────────────

    public void PlayAttack()
    {
        if (isDead || isAttacking || animator == null) return;
        isAttacking = true;
        animator.ResetTrigger(attackTrigger); // clear any stale queued trigger first
        animator.SetTrigger(attackTrigger);
        audio?.PlayAttack();

        if (attackTracker != null) StopCoroutine(attackTracker);
        attackTracker = StartCoroutine(TrackAttackEnd());
    }

    // Only plays if the monster is not currently mid-attack.
    public void TakeDamage()
    {
        if (isDead || isAttacking || animator == null) return;
        animator.ResetTrigger(hurtTrigger);
        animator.SetTrigger(hurtTrigger);
        audio?.PlayHurt();
    }

    public void Die()
    {
        if (isDead || animator == null) return;
        isDead = true;
        isAttacking = false;
        if (attackTracker != null) { StopCoroutine(attackTracker); attackTracker = null; }
        // Flush any queued triggers so they don't fire after the death state exits.
        animator.ResetTrigger(attackTrigger);
        animator.ResetTrigger(hurtTrigger);
        animator.SetTrigger(deathTrigger);
        audio?.PlayDeath();
    }

    // Called automatically when the dungeon reopens (new wave). Also callable directly.
    public void ResetToIdle()
    {
        isDead = false;
        isAttacking = false;
        if (attackTracker != null) { StopCoroutine(attackTracker); attackTracker = null; }
        if (animator != null)
        {
            animator.ResetTrigger(attackTrigger);
            animator.ResetTrigger(hurtTrigger);
            animator.ResetTrigger(deathTrigger);
            animator.Rebind();
            animator.Play(idleStateName, 0, 0f);
            animator.Update(0f);
        }
    }

    // ── Attack tracking ───────────────────────────────────────────────────
    private IEnumerator TrackAttackEnd()
    {
        yield return new WaitForSeconds(attackLockDuration);
        isAttacking = false;
        attackTracker = null;
    }
}
