using UnityEngine;
using UnityEngine.AI;
using Unity.FPS.Game;

// Hace que el enemigo se quede quieto un momento cada vez que recibe daño,
// para que no "patine" hacia adelante mientras hace la animación de golpe.
// Ponlo en la raíz del prefab del enemigo (Enemy_Brute), junto al NavMeshAgent y Health.
public class EnemyHitStagger : MonoBehaviour
{
    [Tooltip("Segundos que se queda quieto al recibir un golpe (más o menos lo que dura la animación Hit)")]
    public float StaggerTime = 0.6f;

    NavMeshAgent m_Agent;
    Health m_Health;
    float m_StaggerUntil;

    void Awake()
    {
        m_Agent = GetComponent<NavMeshAgent>();
        m_Health = GetComponent<Health>();
    }

    void OnEnable()
    {
        if (m_Health) m_Health.OnDamaged += OnDamaged;
    }

    void OnDisable()
    {
        if (m_Health) m_Health.OnDamaged -= OnDamaged;
    }

    void OnDamaged(float damage, GameObject source)
    {
        m_StaggerUntil = Time.time + StaggerTime;
        if (m_Agent && m_Agent.isOnNavMesh)
        {
            m_Agent.isStopped = true;
            m_Agent.velocity = Vector3.zero;
        }
    }

    void Update()
    {
        if (m_Agent && m_Agent.isOnNavMesh && m_Agent.isStopped && Time.time >= m_StaggerUntil)
            m_Agent.isStopped = false;
    }
}
