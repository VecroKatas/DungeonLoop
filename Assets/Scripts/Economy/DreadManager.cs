using System.Collections;
using UnityEngine;

public class DreadManager : MonoBehaviour
{
    [Header("Economy Tuning")]
    [SerializeField] private float baseLeak = 0.5f;       // Dread per tick at Fear 100
    [SerializeField] private float tickInterval = 2.0f;   // seconds between ticks
    [SerializeField] private float baseDeathBonus = 20f;  // base bonus on hero death

    public float CurrentDread { get; private set; }

    private Coroutine leakRoutine;
    private HeroController trackedHero;

    void Awake()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.Register(this);

        GameManager.OnHeroDied += OnHeroDied;
        GameManager.OnHeroFled += OnHeroFled;
    }

    void OnDestroy()
    {
        GameManager.OnHeroDied -= OnHeroDied;
        GameManager.OnHeroFled -= OnHeroFled;
    }

    public void Initialise(float startingDread)
    {
        CurrentDread = startingDread;
    }

    public void StartTrackingHero(HeroController hero)
    {
        trackedHero = hero;
        if (leakRoutine != null)
            StopCoroutine(leakRoutine);
        leakRoutine = StartCoroutine(LeakTick());
    }

    private void StopTracking()
    {
        trackedHero = null;
        if (leakRoutine != null)
        {
            StopCoroutine(leakRoutine);
            leakRoutine = null;
        }
    }

    // dread_per_tick = base_leak * (fear / 100) * power_level * resolve
    private IEnumerator LeakTick()
    {
        while (trackedHero != null)
        {
            yield return new WaitForSeconds(tickInterval);

            if (trackedHero == null) yield break;

            float leak = baseLeak
                * trackedHero.Stats.FearPercent
                * GetPowerLevel(trackedHero)
                * trackedHero.Stats.resolve;
            AddDread(leak);
        }
    }

    private void OnHeroDied(HeroController hero)
    {
        StopTracking();
        // death_dread = base_death_bonus * (fear_at_death / 100) * power_level
        float bonus = baseDeathBonus * hero.Stats.FearPercent * GetPowerLevel(hero);
        AddDread(bonus);
    }

    private void OnHeroFled(HeroController hero)
    {
        StopTracking();
    }

    public void AddDread(float amount)
    {
        CurrentDread += amount;
    }

    public bool SpendDread(float amount)
    {
        if (CurrentDread < amount) return false;
        CurrentDread -= amount;
        return true;
    }

    // Simple linear power level: wave 1 = 1.0, wave 2 = 1.1, etc.
    private float GetPowerLevel(HeroController hero)
    {
        return 1f + (hero.Stats.waveNumber - 1) * 0.1f;
    }
}
