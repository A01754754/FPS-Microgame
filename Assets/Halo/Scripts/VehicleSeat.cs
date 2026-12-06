using UnityEngine;
using UnityEngine.InputSystem;
using Unity.FPS.Gameplay;
using Unity.FPS.UI;

// Permite que el jugador se suba y se baje de un vehículo con la tecla E.
// Ponlo en la raíz del vehículo, junto a un Collider con "Is Trigger" alrededor de la puerta.
public class VehicleSeat : MonoBehaviour
{
    [Tooltip("Script que maneja el vehículo (WarthogController, etc.). Se activa solo cuando vas manejando.")]
    public MonoBehaviour VehicleController;

    [Tooltip("Cámara del vehículo (hija del vehículo, detrás y arriba).")]
    public Camera VehicleCamera;

    [Tooltip("Punto donde se sienta el jugador (hijo del vehículo).")]
    public Transform SeatPoint;

    [Tooltip("Punto donde aparece el jugador al bajarse (hijo del vehículo, a un lado).")]
    public Transform ExitPoint;

    [Tooltip("Modelo de Master Chief sentado (opcional). Se muestra solo al manejar.")]
    public GameObject DriverModel;

    [Tooltip("Ocultar la mira del centro de la pantalla mientras vas manejando")]
    public bool HideCrosshairWhileDriving = true;

    PlayerCharacterController m_Player;
    bool m_PlayerNear;
    bool m_Driving;

    void Awake()
    {
        // Si los campos se quedaron vacíos en el Inspector, los buscamos solos
        if (!VehicleController) VehicleController = GetComponent<WarthogController>();
        if (!VehicleCamera) VehicleCamera = GetComponentInChildren<Camera>(true);
        // Las barras de vida de los enemigos buscan "Camera.main"; mientras manejas
        // la cámara del jugador está apagada, así que esta debe contar como principal
        if (VehicleCamera) VehicleCamera.tag = "MainCamera";
        // Si no se asignó a Master Chief, buscamos un personaje animado dentro del vehículo
        if (!DriverModel)
        {
            foreach (var animator in GetComponentsInChildren<Animator>(true))
            {
                if (animator.gameObject != gameObject)
                {
                    DriverModel = animator.gameObject;
                    break;
                }
            }
        }
        // Escondido desde el primer momento, antes de que se vea un solo frame
        if (DriverModel) DriverModel.SetActive(false);

        if (!VehicleController) Debug.LogWarning("VehicleSeat: falta asignar Vehicle Controller", this);
        if (!VehicleCamera) Debug.LogWarning("VehicleSeat: falta asignar Vehicle Camera", this);
    }

    void Start()
    {
        if (VehicleController) VehicleController.enabled = false;
        if (VehicleCamera) VehicleCamera.gameObject.SetActive(false);
        if (DriverModel) DriverModel.SetActive(false);
    }

    void OnTriggerEnter(Collider other)
    {
        var player = other.GetComponentInParent<PlayerCharacterController>();
        if (player)
        {
            m_Player = player;
            m_PlayerNear = true;
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (!m_Driving && m_Player && other.GetComponentInParent<PlayerCharacterController>() == m_Player)
            m_PlayerNear = false;
    }

    void Update()
    {
        if (Keyboard.current == null || !Keyboard.current.eKey.wasPressedThisFrame)
            return;

        if (!m_Driving && m_PlayerNear && m_Player)
            SetDriving(true);
        else if (m_Driving)
            SetDriving(false);
    }

    void SetDriving(bool driving)
    {
        m_Driving = driving;
        GameObject player = m_Player.gameObject;

        // Componentes del jugador que se apagan mientras maneja
        var characterController = player.GetComponent<CharacterController>();
        var weapons = player.GetComponent<PlayerWeaponsManager>();
        var jetpack = player.GetComponent<Jetpack>();

        m_Player.enabled = !driving;
        if (weapons) weapons.enabled = !driving;
        if (jetpack) jetpack.enabled = !driving;
        if (characterController) characterController.enabled = !driving;
        if (m_Player.PlayerCamera) m_Player.PlayerCamera.gameObject.SetActive(!driving);

        if (driving)
        {
            // El jugador viaja "pegado" al asiento, así los enemigos lo siguen viendo
            player.transform.SetParent(SeatPoint ? SeatPoint : transform, false);
            player.transform.localPosition = Vector3.zero;
            player.transform.localRotation = Quaternion.identity;
        }
        else
        {
            player.transform.SetParent(null, true);
            Transform exit = ExitPoint ? ExitPoint : transform;
            player.transform.position = exit.position;
            player.transform.rotation = Quaternion.Euler(0f, exit.eulerAngles.y, 0f);
            m_PlayerNear = true;
        }

        if (VehicleController) VehicleController.enabled = driving;
        if (VehicleCamera) VehicleCamera.gameObject.SetActive(driving);
        if (DriverModel) DriverModel.SetActive(driving);

        // Ocultar la mira mientras manejas (no se puede disparar desde el volante)
        if (HideCrosshairWhileDriving)
        {
            var crosshair = FindAnyObjectByType<CrosshairManager>();
            if (crosshair)
            {
                crosshair.enabled = !driving;
                if (crosshair.CrosshairImage) crosshair.CrosshairImage.enabled = !driving;
            }
        }
    }
}
