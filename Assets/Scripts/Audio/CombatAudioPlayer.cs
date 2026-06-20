using UnityEngine;

// Add to the same GameObject as HeroController or MonsterDenAnimator.
// Requires an AudioSource on the same object (added automatically by Unity).
[RequireComponent(typeof(AudioSource))]
public class CombatAudioPlayer : MonoBehaviour
{
    [Header("Attack")]
    [SerializeField] private AudioClip[] attackClips;
    [SerializeField] [Range(0f, 1f)] private float attackVolume = 1f;

    [Header("Hurt")]
    [SerializeField] private AudioClip[] hurtClips;
    [SerializeField] [Range(0f, 1f)] private float hurtVolume = 1f;

    [Header("Death")]
    [SerializeField] private AudioClip[] deathClips;
    [SerializeField] [Range(0f, 1f)] private float deathVolume = 1f;

    private AudioSource audioSource;

    void Awake()
    {
        audioSource = GetComponent<AudioSource>();
        audioSource.playOnAwake = false;
    }

    public void PlayAttack() => PlayRandom(attackClips, attackVolume);
    public void PlayHurt() => PlayRandom(hurtClips, hurtVolume);
    public void PlayDeath() => PlayRandom(deathClips, deathVolume);

    private void PlayRandom(AudioClip[] clips, float volume)
    {
        if (clips == null || clips.Length == 0) return;
        AudioClip clip = clips[Random.Range(0, clips.Length)];
        if (clip != null) audioSource.PlayOneShot(clip, volume);
    }
}
