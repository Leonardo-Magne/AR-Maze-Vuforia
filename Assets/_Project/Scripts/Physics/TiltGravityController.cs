using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(Rigidbody))]
public class TiltGravityController : MonoBehaviour
{
    [Header("Параметры физики наклона")]
    [Tooltip("Сила ускорения шарика при наклоне")]
    [SerializeField] private float gravityStrength = 3.5f;

    [Tooltip("Ограничение максимальной скорости (м/с), чтобы шарик не пробивал стены")]
    [SerializeField] private float maxSpeed = 0.65f;

    [Tooltip("Мёртвая зона, чтобы шарик не дрожал на почти ровном листе")]
    [SerializeField] private float tiltDeadZone = 0.04f;

    [Tooltip("Лёгкое прижатие шарика к полу")]
    [SerializeField] private float floorStickForce = 6.0f;

    [Header("Калибровка (на случай нестандартной ориентации)")]
    [SerializeField] private bool invertX = false;
    [SerializeField] private bool invertZ = false;

    private Rigidbody rb;
    private Transform arCameraTransform;
    private Transform mazeRootTransform;
    private bool isControlActive;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    private void OnEnable()
    {
        // В новом Input System мобильные датчики выключены по умолчанию — включаем их явно
        if (GravitySensor.current != null && !GravitySensor.current.enabled)
            InputSystem.EnableDevice(GravitySensor.current);

        if (Accelerometer.current != null && !Accelerometer.current.enabled)
            InputSystem.EnableDevice(Accelerometer.current);
    }

    public void Initialize(Transform arCamera, Transform mazeRoot)
    {
        arCameraTransform = arCamera;
        mazeRootTransform = mazeRoot;
    }

    public void SetControlActive(bool active)
    {
        isControlActive = active;
    }

    private void FixedUpdate()
    {
        if (!isControlActive || rb.isKinematic || arCameraTransform == null || mazeRootTransform == null)
            return;

        Vector3 localTiltDir = ComputeLocalPlanarTilt();

        if (localTiltDir.magnitude > tiltDeadZone)
        {
            Vector3 worldMoveDir = mazeRootTransform.TransformDirection(localTiltDir);
            rb.AddForce(worldMoveDir * gravityStrength, ForceMode.Acceleration);
        }

        // Прижимаем шарик к полу лабиринта
        rb.AddForce(-mazeRootTransform.up * floorStickForce, ForceMode.Acceleration);

        // Ограничиваем скорость для предсказуемого управления
        if (rb.linearVelocity.magnitude > maxSpeed)
        {
            rb.linearVelocity = rb.linearVelocity.normalized * maxSpeed;
        }
    }

    private Vector3 ComputeLocalPlanarTilt()
    {
        // 1. Режим смартфона (Android / iOS) — используем датчик гравитации или акселерометр
        Vector3 rawSensor = Vector3.zero;
        bool hasSensor = false;

        if (GravitySensor.current != null && GravitySensor.current.enabled)
        {
            rawSensor = GravitySensor.current.gravity.ReadValue();
            hasSensor = rawSensor.sqrMagnitude > 0.001f;
        }
        else if (Accelerometer.current != null && Accelerometer.current.enabled)
        {
            rawSensor = Accelerometer.current.acceleration.ReadValue();
            hasSensor = rawSensor.sqrMagnitude > 0.001f;
        }

        if (hasSensor)
        {
            Vector3 gNorm = rawSensor.normalized;

            // Перевод из координат датчика (Portrait) в локальные координаты ARCamera:
            // у датчика +Z направлен на пользователя, у камеры +Z — вперёд от заднего объектива
            Vector3 gravityInCameraSpace = new Vector3(gNorm.x, gNorm.y, -gNorm.z);

            // Переводим реальную гравитацию в мировое пространство, а затем в пространство маркера
            Vector3 gravityWorld = arCameraTransform.TransformDirection(gravityInCameraSpace);
            Vector3 gravityLocal = mazeRootTransform.InverseTransformDirection(gravityWorld);

            float x = invertX ? -gravityLocal.x : gravityLocal.x;
            float z = invertZ ? -gravityLocal.z : gravityLocal.z;
            return new Vector3(x, 0f, z);
        }

        // 2. Запасной режим для теста в Unity Editor на ПК (клавиши WASD / стрелки)
        if (Keyboard.current != null)
        {
            float hx = 0f;
            float vz = 0f;
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) hx -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) hx += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) vz -= 1f;
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) vz += 1f;
            return Vector3.ClampMagnitude(new Vector3(hx, 0f, vz), 1f);
        }

        return Vector3.zero;
    }
}