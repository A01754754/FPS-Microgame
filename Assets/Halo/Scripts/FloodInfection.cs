using UnityEngine;
using UnityEngine.AI;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using Unity.FPS.AI;

// IA de la forma de infección del Flood:
// - Se queda temblando en su lugar hasta que te ve.
// - Corre hacia ti muy rápido (en grupo se ven como enjambre).
// - Cuando está cerca da un salto hacia ti, te hace daño y revienta.
// - Muere de un solo disparo y revienta igual.
// No necesita animaciones: el movimiento (rebote, temblor y salto) se hace por código.
// Si el modelo trae su propia animación, también la reproduce.
[RequireComponent(typeof(NavMeshAgent), typeof(Health))]
public class FloodInfection : MonoBehaviour
{
    [Header("Modelo")]
    [Tooltip("El modelo 3D (hijo). Es lo que rebota y tiembla.")]
    public Transform Visual;

    [Header("Detección")]
    public float DetectionRange = 25f;
    [Tooltip("Distancia a la que salta hacia ti")]
    public float LeapRange = 4f;
    [Tooltip("Distancia a la que te alcanza y te hace daño")]
    public float AttackDistance = 1.3f;

    [Header("Movimiento")]
    public float RunSpeed = 4f;
    public float LeapSpeed = 8f;
    public float LeapHeight = 0.8f;

    [Header("Ataque")]
    public float Damage = 15f;
    [Tooltip("Revienta al atacarte (como en Halo). Si lo desmarcas, sigue atacando cada segundo.")]
    public bool PopOnAttack = true;

    [Header("Objetivo")]
    [Tooltip("Cuenta para el objetivo de eliminar a todos los enemigos")]
    public bool CountsForObjective = true;

    [Header("Efectos (opcionales)")]
    public GameObject PopVfx;
    public AudioClip PopSound;
    public AudioClip ChitterLoop;

    [Header("Animación procedural")]
    public float BobHeight = 0.06f;
    public float BobSpeed = 9f;
    public float SquashAmount = 0.06f;

    NavMeshAgent m_Agent;
    Health m_Health;
    Animator m_Animator;
    AudioSource m_Audio;
    PlayerCharacterController m_Player;
    Health m_PlayerHealth;

    Vector3 m_VisualStartPos;
    Vector3 m_VisualStartScale;
    bool m_Leaping;
    float m_LeapTime;
    Vector3 m_LeapStart, m_LeapEnd;
    float m_NextAttack;
    bool m_Dead;
    // Se avisa cuando salta para atacar (lo usa EnemySounds)
    public System.Action OnAttackStarted;

    bool m_UseManualMovement;
    EnemyManager m_EnemyManager;
    float m_ManualSpeed;
    float m_Moving;
    float m_BobPhase;

    void Awake()
    {
        m_Agent = GetComponent<NavMeshAgent>();
        m_Health = GetComponent<Health>();
        if (!Visual && transform.childCount > 0) Visual = transform.GetChild(0);

        // El agente se prende hasta que el Flood esté acomodado sobre el piso (en Start)
        m_Agent.enabled = false;

        if (Visual)
        {
            AutoFitToModel();
            m_VisualStartPos = Visual.localPosition;
            m_VisualStartScale = Visual.localScale;
            m_Animator = Visual.GetComponentInChildren<Animator>();
        }

        m_Agent.speed = RunSpeed;
        m_Agent.acceleration = 40f;
        m_Agent.angularSpeed = 720f;
        m_Agent.stoppingDistance = 0f;

        if (ChitterLoop)
        {
            m_Audio = gameObject.AddComponent<AudioSource>();
            m_Audio.clip = ChitterLoop;
            m_Audio.loop = true;
            m_Audio.spatialBlend = 1f;
            m_Audio.maxDistance = 25f;
            m_Audio.pitch = Random.Range(0.9f, 1.3f);
            m_Audio.Play();
        }
    }

    // Acomoda el objeto padre justo debajo del modelo (en sus "pies") y ajusta el collider
    // al tamaño real del modelo. Así no importa si el modelo hijo quedó movido o escalado.
    void AutoFitToModel()
    {
        var renderers = Visual.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0) return;

        Bounds bounds = renderers[0].bounds;
        foreach (var r in renderers) bounds.Encapsulate(r.bounds);

        // Mover el padre a la base del modelo sin mover el modelo
        Vector3 feet = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        Vector3 visualWorldPos = Visual.position;
        transform.position = feet;
        Visual.position = visualWorldPos;

        // Collider del tamaño del modelo (para que las balas le peguen)
        var sphere = GetComponent<SphereCollider>();
        if (sphere)
        {
            float scale = Mathf.Max(0.0001f, transform.lossyScale.x);
            sphere.center = transform.InverseTransformPoint(bounds.center);
            sphere.radius = Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z) / scale;
            sphere.isTrigger = false;
        }
    }

    void Start()
    {
        // Pegarlo al NavMesh más cercano (por si quedó flotando o hundido)
        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 15f, NavMesh.AllAreas))
        {
            Vector3 visualWorldPos = Visual ? Visual.position : Vector3.zero;
            Vector3 delta = hit.position - transform.position;
            transform.position = hit.position;
            if (Visual) Visual.position = visualWorldPos + delta;
            m_Agent.enabled = true;
        }
        else
        {
            m_UseManualMovement = true;
            Debug.LogWarning("FloodInfection: no hay NavMesh cerca, se moverá sin NavMesh. " +
                             "Para mejores resultados ponlo sobre el piso azul o vuelve a hacer Bake.", this);
        }

        m_Player = FindAnyObjectByType<PlayerCharacterController>();
        if (m_Player) m_PlayerHealth = m_Player.GetComponent<Health>();
        m_Health.OnDie += Pop;

        // Contar para el objetivo "Eliminate all the enemies" (igual que el Brute)
        if (CountsForObjective)
        {
            m_EnemyManager = FindAnyObjectByType<EnemyManager>();
            if (m_EnemyManager) m_EnemyManager.RegisterOtherEnemy(gameObject);
        }
    }

    void Update()
    {
        if (m_Dead || !m_Player) return;

        Vector3 target = m_Player.transform.position;
        float distance = Vector3.Distance(transform.position, target);
        // Si el jugador va manejando, solo lo persigue (y el Warthog lo puede atropellar)
        bool playerOnFoot = m_Player.enabled;

        if (m_Leaping)
        {
            UpdateLeap();
        }
        else if (m_UseManualMovement)
        {
            if (distance <= DetectionRange)
            {
                MoveManually(target);
                if (playerOnFoot && distance <= LeapRange && Time.time >= m_NextAttack)
                    StartLeap(target);
            }
        }
        else if (distance <= DetectionRange && m_Agent.isOnNavMesh)
        {
            m_Agent.isStopped = false;
            m_Agent.SetDestination(target);

            if (playerOnFoot && distance <= LeapRange && Time.time >= m_NextAttack)
                StartLeap(target);
        }
        else if (m_Agent.isOnNavMesh)
        {
            m_Agent.isStopped = true;
        }

        // ¿Te alcanzó?
        if (playerOnFoot && distance <= AttackDistance && Time.time >= m_NextAttack)
            Attack();

        AnimateVisual();
    }

    // Movimiento de respaldo si no hay NavMesh: va directo hacia ti y se pega al piso
    void MoveManually(Vector3 target)
    {
        Vector3 dir = target - transform.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) return;

        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(dir), Time.deltaTime * 10f);
        Vector3 next = transform.position + dir.normalized * RunSpeed * Time.deltaTime;

        foreach (var hit in Physics.RaycastAll(next + Vector3.up * 2f, Vector3.down, 6f, ~0, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.transform.IsChildOf(transform)) continue;
            next.y = hit.point.y;
            break;
        }
        transform.position = next;
        m_ManualSpeed = RunSpeed;
    }

    void StartLeap(Vector3 target)
    {
        m_Leaping = true;
        m_LeapTime = 0f;
        m_LeapStart = transform.position;
        // Salta hacia donde estás, un poco antes para no quedar "dentro" de ti
        Vector3 dir = (target - transform.position);
        dir.y = 0f;
        m_LeapEnd = transform.position + dir.normalized * Mathf.Max(0f, dir.magnitude - 0.5f);
        if (AgentReady)
        {
            m_Agent.isStopped = true;
            m_Agent.updatePosition = false;
        }

        OnAttackStarted?.Invoke();
    }

    bool AgentReady => m_Agent && m_Agent.enabled && m_Agent.isOnNavMesh;

    void UpdateLeap()
    {
        float duration = Mathf.Max(0.1f, Vector3.Distance(m_LeapStart, m_LeapEnd) / LeapSpeed);
        m_LeapTime += Time.deltaTime / duration;
        float t = Mathf.Clamp01(m_LeapTime);

        Vector3 pos = Vector3.Lerp(m_LeapStart, m_LeapEnd, t);
        pos.y += Mathf.Sin(t * Mathf.PI) * LeapHeight;
        transform.position = pos;

        if (t >= 1f)
        {
            m_Leaping = false;
            if (AgentReady)
            {
                m_Agent.Warp(m_LeapEnd);
                m_Agent.updatePosition = true;
            }
            m_NextAttack = Time.time + 0.5f; // pequeña pausa antes de otro salto
        }
    }

    void Attack()
    {
        m_NextAttack = Time.time + 1f;
        if (m_PlayerHealth) m_PlayerHealth.TakeDamage(Damage, gameObject);
        if (PopOnAttack) m_Health.Kill();
    }

    void AnimateVisual()
    {
        if (!Visual) return;

        float speed = m_Leaping ? LeapSpeed
            : m_UseManualMovement ? m_ManualSpeed
            : (AgentReady ? m_Agent.velocity.magnitude : 0f);
        m_ManualSpeed = 0f;

        // Suaviza el cambio entre quieto y corriendo para que no se vea brusco
        float targetMoving = Mathf.Clamp01(speed / Mathf.Max(0.1f, RunSpeed));
        m_Moving = Mathf.Lerp(m_Moving, targetMoving, Time.deltaTime * 4f);

        if (m_Animator)
        {
            // Si el modelo trae animación, la acelera un poco mientras corre
            m_Animator.speed = Mathf.Lerp(0.8f, 1.4f, m_Moving);
        }

        // El ritmo del rebote avanza según qué tan rápido se mueve (no según el reloj),
        // así al frenar los saltitos se van calmando en vez de cortarse de golpe
        m_BobPhase += Time.deltaTime * BobSpeed * Mathf.Lerp(0.25f, 1f, m_Moving);

        // Rebote suave: sube y baja con curva (no "picos" duros)
        float bob = (1f - Mathf.Cos(m_BobPhase)) * 0.5f * BobHeight * m_Moving;
        float shiver = (Mathf.PerlinNoise(Time.time * 4f, transform.position.x) - 0.5f) * 0.02f * (1f - m_Moving);
        Visual.localPosition = m_VisualStartPos + new Vector3(shiver, bob, 0f);

        // Se aplasta al tocar el piso y se estira en el aire, como algo blando
        float squash = Mathf.Cos(m_BobPhase) * SquashAmount * Mathf.Max(m_Moving, 0.2f);
        Visual.localScale = Vector3.Scale(m_VisualStartScale, new Vector3(1f + squash, 1f - squash, 1f + squash));
    }

    void Pop()
    {
        if (m_Dead) return;
        m_Dead = true;

        if (m_EnemyManager) m_EnemyManager.UnregisterOtherEnemy(gameObject);

        if (PopVfx)
        {
            var vfx = Instantiate(PopVfx, transform.position + Vector3.up * 0.3f, Quaternion.identity);
            Destroy(vfx, 5f);
        }
        if (PopSound) AudioSource.PlayClipAtPoint(PopSound, transform.position);

        Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (m_Health) m_Health.OnDie -= Pop;
    }
}
