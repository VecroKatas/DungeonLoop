using UnityEngine;

public class HeroStats
{
    private const float BASE_HP = 100f;
    private const float BASE_ATK = 12f;
    private const float BASE_DEF = 3f;
    private const float BASE_SPD = 1.0f;

    public const float FEAR_PER_HIT = 5f; // flat Fear added each time hero is hit

    public float maxHp;
    public float currentHp;
    public float atk;
    public float def;
    public float spd;           // attacks per second
    public float currentFear;   // 0–100
    public float resolve;       // 1.0 default; reduced after hero flee events
    public int waveNumber;

    public float FearPercent => currentFear / 100f;
    public bool IsDead => currentHp <= 0f;
    public bool HasMaxFear => currentFear >= 100f;

    // wave 1 → no scaling bonus; wave 2+ scales up
    public static HeroStats CreateForWave(int wave)
    {
        int w = Mathf.Max(0, wave - 1);
        var s = new HeroStats
        {
            waveNumber = wave,
            resolve = 1.0f,
            currentFear = 0f,
            maxHp = BASE_HP * (1f + 0.10f * w),
            atk = BASE_ATK * (1f + 0.08f * w),
            def = BASE_DEF * (1f + 0.05f * w),
            spd = BASE_SPD
        };
        s.currentHp = s.maxHp;
        return s;
    }

    public void TakeDamage(float damage)
    {
        currentHp = Mathf.Max(0f, currentHp - damage);
    }

    public void Heal(float amount)
    {
        currentHp = Mathf.Min(maxHp, currentHp + amount);
    }

    // Adds Fear scaled by Resolve, clamped to 100.
    public void AddFear(float amount)
    {
        currentFear = Mathf.Min(100f, currentFear + amount * resolve);
    }
}
