using UnityEngine;
using Unity.FPS.Game;
using Unity.FPS.Gameplay;

// Púa del Needler: después de salir del arma, busca al enemigo más cercano
// frente a ella y se va curvando poco a poco hacia él.
// Ponlo en el prefab del proyectil, junto al componente Projectile Standard.
[RequireComponent(typeof(ProjectileStandard))]
public class NeedleHoming : MonoBehaviour
{
    [Tooltip("Distancia máxima a la que la púa \"ve\" enemigos")]
    public float SeekRange = 25f;

    [Tooltip("Ángulo del cono de búsqueda (solo persigue enemigos que estén más o menos al frente)")]
    public float SeekAngle = 45f;

    [Tooltip("Qué tan fuerte se curva hacia el enemigo (grados por segundo)")]
    public float TurnSpeed = 180f;

    [Tooltip("Segundos que vuela derecho antes de empezar a seguir (para que no se curve pegado al arma)")]
    public float HomingDelay = 0.08f;

    ProjectileStandard m_Projectile;
    ProjectileBase m_Base;
    Collider m_Target;
    float m_StartTime;
    float m_NextSearch;

    void Awake()
    {
        m_Projectile = GetComponent<ProjectileStandard>();
        m_Base = GetComponent<ProjectileBase>();
        m_StartTime = Time.time;
    }

    void LateUpdate()
    {
        if (Time.time - m_StartTime < HomingDelay) return;

        // Buscar objetivo cada cierto tiempo (o si el actual murió)
        if (!m_Target || Time.time >= m_NextSearch)
        {
            m_NextSearch = Time.time + 0.2f;
            m_Target = FindTarget();
        }
        if (!m_Target) return;

        Vector3 velocity = m_Projectile.Velocity;
        float speed = velocity.magnitude;
        if (speed < 0.01f) return;

        Vector3 toTarget = (m_Target.bounds.center - transform.position).normalized;
        Vector3 newDir = Vector3.RotateTowards(velocity / speed, toTarget,
            TurnSpeed * Mathf.Deg2Rad * Time.deltaTime, 0f);
        m_Projectile.Velocity = newDir * speed;
    }

    Collider FindTarget()
    {
        GameObject owner = m_Base ? m_Base.Owner : null;
        Vector3 forward = m_Projectile.Velocity.sqrMagnitude > 0.01f
            ? m_Projectile.Velocity.normalized
            : transform.forward;

        Collider best = null;
        float bestScore = float.MaxValue;

        foreach (var col in Physics.OverlapSphere(transform.position, SeekRange, ~0, QueryTriggerInteraction.Collide))
        {
            var damageable = col.GetComponentInParent<Damageable>();
            if (!damageable || !damageable.Health) continue;
            if (damageable.Health.CurrentHealth <= 0f) continue;
            // No perseguir al que disparó (Master Chief)
            if (owner && damageable.Health.gameObject == owner) continue;

            Vector3 aim = col.bounds.center;
            Vector3 dir = aim - transform.position;
            float angle = Vector3.Angle(forward, dir);
            if (angle > SeekAngle) continue;

            // Preferir lo que está más al centro y más cerca
            float score = angle * 2f + dir.magnitude;
            if (score < bestScore)
            {
                bestScore = score;
                best = col;
            }
        }

        return best;
    }
}
