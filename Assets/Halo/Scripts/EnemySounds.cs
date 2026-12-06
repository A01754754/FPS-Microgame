using UnityEngine;
using Unity.FPS.AI;
using Unity.FPS.Game;

// Sonidos de un enemigo: al atacar, al recibir daño y al morir.
// Sirve para el Brute (EnemyController) y para el Flood (FloodInfection).
// Ponlo en la raíz del enemigo. En cada lista puedes poner varios sonidos
// y se elige uno al azar cada vez, para que no suene repetitivo.
public class EnemySounds : MonoBehaviour
{
    [Header("Atacar")]
    [Tooltip("Gruñido o grito al atacar (Brute al disparar, Flood al saltar)")]
    public AudioClip[] AttackSounds;
    [Tooltip("Probabilidad de sonar en cada ataque (1 = siempre). Útil si dispara muy seguido.")]
    [Range(0f, 1f)] public float AttackChance = 0.4f;

    [Header("Recibir daño")]
    public AudioClip[] HurtSounds;
    [Tooltip("Tiempo mínimo entre quejidos (para que no se encimen con una ráfaga)")]
    public float HurtCooldown = 0.4f;

    [Header("Morir")]
    public AudioClip[] DeathSounds;

    [Header("Ajustes")]
    [Range(0f, 1f)] public float Volume = 1f;
    [Tooltip("Variación de tono al azar, para que cada sonido sea un poco distinto")]
    public float PitchVariation = 0.1f;
    [Tooltip("Qué tan lejos se escucha")]
    public float MaxDistance = 40f;

    AudioSource m_Source;
    Health m_Health;
    EnemyController m_Enemy;
    FloodInfection m_Flood;
    float m_NextHurt;
    float m_BasePitch = 1f;

    void Awake()
    {
        m_Source = gameObject.AddComponent<AudioSource>();
        m_Source.playOnAwake = false;
        m_Source.spatialBlend = 1f;
        m_Source.rolloffMode = AudioRolloffMode.Linear;
        m_Source.minDistance = 3f;
        m_Source.maxDistance = MaxDistance;

        m_Health = GetComponent<Health>();
        m_Enemy = GetComponent<EnemyController>();
        m_Flood = GetComponent<FloodInfection>();
    }

    void OnEnable()
    {
        if (m_Health)
        {
            m_Health.OnDamaged += OnDamaged;
            m_Health.OnDie += OnDie;
        }
        if (m_Enemy) m_Enemy.onAttack += OnAttack;
        if (m_Flood) m_Flood.OnAttackStarted += OnAttack;
    }

    void OnDisable()
    {
        if (m_Health)
        {
            m_Health.OnDamaged -= OnDamaged;
            m_Health.OnDie -= OnDie;
        }
        if (m_Enemy) m_Enemy.onAttack -= OnAttack;
        if (m_Flood) m_Flood.OnAttackStarted -= OnAttack;
    }

    void OnAttack()
    {
        if (Random.value <= AttackChance)
            Play(AttackSounds);
    }

    void OnDamaged(float damage, GameObject source)
    {
        if (m_Health && m_Health.CurrentHealth <= 0f) return; // si murió, suena el de muerte
        if (Time.time < m_NextHurt) return;
        m_NextHurt = Time.time + HurtCooldown;
        Play(HurtSounds);
    }

    void OnDie()
    {
        // El enemigo se destruye al morir, así que el sonido se toca en un objeto aparte
        AudioClip clip = Pick(DeathSounds);
        if (!clip) return;

        var go = new GameObject("DeathSound");
        go.transform.position = transform.position;
        var src = go.AddComponent<AudioSource>();
        src.clip = clip;
        src.volume = Volume;
        src.spatialBlend = 1f;
        src.rolloffMode = AudioRolloffMode.Linear;
        src.minDistance = 3f;
        src.maxDistance = MaxDistance;
        src.pitch = m_BasePitch + Random.Range(-PitchVariation, PitchVariation);
        src.Play();
        Destroy(go, clip.length / Mathf.Max(0.1f, src.pitch) + 0.1f);
    }

    void Play(AudioClip[] clips)
    {
        AudioClip clip = Pick(clips);
        if (!clip) return;
        m_Source.pitch = m_BasePitch + Random.Range(-PitchVariation, PitchVariation);
        m_Source.PlayOneShot(clip, Volume);
    }

    static AudioClip Pick(AudioClip[] clips)
    {
        if (clips == null || clips.Length == 0) return null;
        return clips[Random.Range(0, clips.Length)];
    }
}
