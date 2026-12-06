using UnityEngine;
using UnityEngine.InputSystem;
using Unity.FPS.Game;

// Manejo arcade sencillo (sin WheelColliders): W/S acelerar y frenar, A/D girar,
// R para voltear el vehículo si queda de cabeza. Atropella enemigos.
[RequireComponent(typeof(Rigidbody))]
public class WarthogController : MonoBehaviour
{
    [Header("Manejo")]
    public float Acceleration = 20f;
    public float MaxSpeed = 25f;
    public float TurnSpeed = 90f;
    [Tooltip("Qué tanto se frena el derrape lateral (más alto = más agarre)")]
    public float Grip = 4f;

    [Header("Suelo")]
    [Tooltip("Distancia extra (debajo del collider) para saber si las ruedas tocan el piso")]
    public float GroundCheckDistance = 0.5f;

    [Header("Atropellar")]
    public float RamDamage = 100f;
    public float MinRamSpeed = 5f;

    [Header("Sonido")]
    [Tooltip("Sonido que suena una vez al subirse (arranque del motor). Opcional.")]
    public AudioClip StartSound;
    [Tooltip("Sonido del motor en loop mientras vas manejando")]
    public AudioClip EngineLoop;
    [Range(0f, 1f)] public float EngineVolume = 0.6f;
    [Tooltip("Tono del motor cuando está quieto")]
    public float MinPitch = 0.8f;
    [Tooltip("Tono del motor a velocidad máxima")]
    public float MaxPitch = 1.8f;

    Rigidbody m_Rigidbody;
    AudioSource m_EngineSource;

    void Awake()
    {
        m_Rigidbody = GetComponent<Rigidbody>();
        // Centro de masa bajo para que no se voltee tan fácil
        m_Rigidbody.centerOfMass = new Vector3(0f, -0.5f, 0f);

        // Fuente de audio del motor (se crea sola, no hay que agregarla a mano)
        m_EngineSource = gameObject.AddComponent<AudioSource>();
        m_EngineSource.loop = true;
        m_EngineSource.playOnAwake = false;
        m_EngineSource.spatialBlend = 0.8f;
        m_EngineSource.minDistance = 5f;
        m_EngineSource.maxDistance = 60f;
    }

    void OnDisable()
    {
        // Al bajarse, el vehículo se va frenando solo y se apaga el motor
        if (m_Rigidbody) m_Rigidbody.linearDamping = 1f;
        if (m_EngineSource) m_EngineSource.Stop();
    }

    void OnEnable()
    {
        if (m_Rigidbody) m_Rigidbody.linearDamping = 0.1f;

        // Al subirse: sonido de arranque + motor en loop
        if (m_EngineSource)
        {
            if (StartSound) m_EngineSource.PlayOneShot(StartSound, EngineVolume);
            if (EngineLoop)
            {
                m_EngineSource.clip = EngineLoop;
                m_EngineSource.volume = EngineVolume;
                m_EngineSource.pitch = MinPitch;
                m_EngineSource.Play();
            }
        }
    }

    void Update()
    {
        UpdateEngineSound();

        var keyboard = Keyboard.current;
        if (keyboard != null && keyboard.rKey.wasPressedThisFrame)
        {
            // Enderezar el vehículo
            transform.position += Vector3.up * 1.5f;
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            m_Rigidbody.linearVelocity = Vector3.zero;
            m_Rigidbody.angularVelocity = Vector3.zero;
        }
    }

    void FixedUpdate()
    {
        var keyboard = Keyboard.current;
        if (keyboard == null) return;

        float throttle = (keyboard.wKey.isPressed ? 1f : 0f) - (keyboard.sKey.isPressed ? 1f : 0f);
        float steer = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);

        if (!IsGrounded()) return;

        Vector3 velocity = m_Rigidbody.linearVelocity;
        float forwardSpeed = Vector3.Dot(velocity, transform.forward);

        // Acelerar / reversa
        if (Mathf.Abs(forwardSpeed) < MaxSpeed || Mathf.Sign(throttle) != Mathf.Sign(forwardSpeed))
            m_Rigidbody.AddForce(transform.forward * throttle * Acceleration, ForceMode.Acceleration);

        // Girar (solo si se está moviendo; al ir en reversa se invierte como en un carro real)
        float speedFactor = Mathf.Clamp01(Mathf.Abs(forwardSpeed) / 5f);
        float turn = steer * TurnSpeed * speedFactor * Mathf.Sign(forwardSpeed == 0f ? 1f : forwardSpeed);
        m_Rigidbody.MoveRotation(m_Rigidbody.rotation * Quaternion.Euler(0f, turn * Time.fixedDeltaTime, 0f));

        // Quitar derrape lateral
        Vector3 sideways = Vector3.Dot(velocity, transform.right) * transform.right;
        m_Rigidbody.AddForce(-sideways * Grip, ForceMode.Acceleration);
    }

    // El motor suena más agudo mientras más rápido vas, y sube un poco al acelerar
    void UpdateEngineSound()
    {
        if (!m_EngineSource || !m_EngineSource.isPlaying) return;

        var keyboard = Keyboard.current;
        bool accelerating = keyboard != null && (keyboard.wKey.isPressed || keyboard.sKey.isPressed);

        float speed01 = Mathf.Clamp01(m_Rigidbody.linearVelocity.magnitude / MaxSpeed);
        float targetPitch = Mathf.Lerp(MinPitch, MaxPitch, speed01) + (accelerating ? 0.1f : 0f);
        m_EngineSource.pitch = Mathf.Lerp(m_EngineSource.pitch, targetPitch, Time.deltaTime * 3f);
    }

    // Lanza un rayo hacia abajo desde el centro del vehículo, ignorando sus propios colliders
    bool IsGrounded()
    {
        Bounds bounds = new Bounds(transform.position, Vector3.zero);
        bool hasBounds = false;
        foreach (var col in GetComponentsInChildren<Collider>())
        {
            if (col.isTrigger || !col.enabled) continue;
            if (!hasBounds) { bounds = col.bounds; hasBounds = true; }
            else bounds.Encapsulate(col.bounds);
        }

        float length = bounds.extents.y + GroundCheckDistance;
        var hits = Physics.RaycastAll(bounds.center, -transform.up, length, ~0, QueryTriggerInteraction.Ignore);
        foreach (var hit in hits)
        {
            if (hit.rigidbody != m_Rigidbody)
                return true;
        }
        return false;
    }

    void OnCollisionEnter(Collision collision)
    {
        if (!enabled) return;
        if (collision.relativeVelocity.magnitude < MinRamSpeed) return;

        var damageable = collision.collider.GetComponentInParent<Damageable>();
        if (damageable)
            damageable.InflictDamage(RamDamage, false, gameObject);
    }
}
