using UnityEngine;
using UnityEngine.InputSystem;

// Hace que las llantas del Warthog rueden según la velocidad,
// y que las delanteras giren a los lados al presionar A/D.
// Ponlo en el padre Warthog (el que tiene el Rigidbody).
// Funciona aunque el "centro" (pivote) de cada llanta en el modelo esté mal puesto:
// el script crea un pivote nuevo justo en el centro de cada llanta.
[RequireComponent(typeof(Rigidbody))]
public class WarthogWheels : MonoBehaviour
{
    [Tooltip("Llantas delanteras (ruedan y giran con A/D)")]
    public Transform[] FrontWheels;

    [Tooltip("Llantas traseras (solo ruedan)")]
    public Transform[] RearWheels;

    [Tooltip("Ángulo máximo de giro de las llantas delanteras")]
    public float MaxSteerAngle = 30f;

    [Tooltip("Qué tan rápido giran las llantas delanteras hacia el ángulo deseado")]
    public float SteerSpeed = 6f;

    [Tooltip("Invierte el sentido en que ruedan (si se ven girando al revés)")]
    public bool InvertSpin = false;

    [Tooltip("Volante del Warthog (opcional), gira junto con las llantas")]
    public Transform SteeringWheel;
    public float SteeringWheelMaxAngle = 90f;
    [Tooltip("Eje local del volante sobre el que gira (prueba Z, Y o X si gira raro)")]
    public Vector3 SteeringWheelAxis = Vector3.forward;

    class WheelRig
    {
        public Transform Steer;   // gira a los lados
        public Transform Spin;    // rueda hacia adelante
        public float Radius;
        public float SpinAngle;
    }

    Rigidbody m_Rigidbody;
    WarthogController m_Controller;
    WheelRig[] m_Front;
    WheelRig[] m_Rear;
    float m_CurrentSteer;
    Quaternion m_SteeringWheelStartRotation;

    void Awake()
    {
        m_Rigidbody = GetComponent<Rigidbody>();
        m_Controller = GetComponent<WarthogController>();
        m_Front = BuildRigs(FrontWheels);
        m_Rear = BuildRigs(RearWheels);
        if (SteeringWheel) m_SteeringWheelStartRotation = SteeringWheel.localRotation;
    }

    WheelRig[] BuildRigs(Transform[] wheels)
    {
        if (wheels == null) return new WheelRig[0];

        var rigs = new WheelRig[wheels.Length];
        for (int i = 0; i < wheels.Length; i++)
        {
            Transform wheel = wheels[i];
            if (!wheel) continue;

            // Centro real de la llanta (según lo que se ve, no según su pivote)
            Bounds bounds = new Bounds(wheel.position, Vector3.zero);
            bool first = true;
            foreach (var r in wheel.GetComponentsInChildren<Renderer>())
            {
                if (first) { bounds = r.bounds; first = false; }
                else bounds.Encapsulate(r.bounds);
            }

            // Pivotes alineados con el carro: Steer (a los lados) > Spin (rodar) > llanta
            var steer = new GameObject(wheel.name + "_Steer").transform;
            steer.SetPositionAndRotation(bounds.center, transform.rotation);
            steer.SetParent(wheel.parent, true);

            var spin = new GameObject(wheel.name + "_Spin").transform;
            spin.SetPositionAndRotation(bounds.center, transform.rotation);
            spin.SetParent(steer, true);

            wheel.SetParent(spin, true);

            rigs[i] = new WheelRig
            {
                Steer = steer,
                Spin = spin,
                Radius = Mathf.Max(0.1f, bounds.extents.y),
            };
        }
        return rigs;
    }

    void Update()
    {
        // Giro de las llantas delanteras (solo si alguien va manejando)
        float steerInput = 0f;
        var keyboard = Keyboard.current;
        if (keyboard != null && m_Controller && m_Controller.enabled)
            steerInput = (keyboard.dKey.isPressed ? 1f : 0f) - (keyboard.aKey.isPressed ? 1f : 0f);

        m_CurrentSteer = Mathf.Lerp(m_CurrentSteer, steerInput * MaxSteerAngle, Time.deltaTime * SteerSpeed);

        // Velocidad hacia adelante (positiva) o atrás (negativa)
        float forwardSpeed = Vector3.Dot(m_Rigidbody.linearVelocity, transform.forward);

        UpdateRigs(m_Front, forwardSpeed, m_CurrentSteer);
        UpdateRigs(m_Rear, forwardSpeed, 0f);

        if (SteeringWheel)
        {
            float wheelAngle = -(m_CurrentSteer / MaxSteerAngle) * SteeringWheelMaxAngle;
            SteeringWheel.localRotation = m_SteeringWheelStartRotation * Quaternion.AngleAxis(wheelAngle, SteeringWheelAxis);
        }
    }

    void UpdateRigs(WheelRig[] rigs, float forwardSpeed, float steerAngle)
    {
        foreach (var rig in rigs)
        {
            if (rig == null) continue;

            // Grados que rueda la llanta = distancia recorrida / circunferencia * 360
            float degrees = forwardSpeed * Time.deltaTime / (2f * Mathf.PI * rig.Radius) * 360f;
            rig.SpinAngle += InvertSpin ? -degrees : degrees;
            rig.SpinAngle %= 360f;

            rig.Steer.localRotation = Quaternion.Inverse(rig.Steer.parent ? rig.Steer.parent.rotation : Quaternion.identity)
                                      * transform.rotation * Quaternion.Euler(0f, steerAngle, 0f);
            rig.Spin.localRotation = Quaternion.Euler(rig.SpinAngle, 0f, 0f);
        }
    }
}
