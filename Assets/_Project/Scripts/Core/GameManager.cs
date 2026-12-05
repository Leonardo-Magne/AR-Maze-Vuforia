using System.Collections;
using UnityEngine;
using Vuforia;

public class GameManager : MonoBehaviour
{
    [Header("Ссылки на сцену")]
    [SerializeField] private MazeGenerator mazeGenerator;
    [SerializeField] private ObserverBehaviour imageTargetObserver;
    [SerializeField] private Transform arCameraTransform;

    [Header("UI")]
    [SerializeField] private GameObject victoryPanel;
    [Tooltip("Необязательно: подсказка 'Наведите камеру на маркер'")]
    [SerializeField] private GameObject trackingHintPanel;

    private bool isMarkerTracked;
    private bool isVictory;
    private bool isRestarting;
    private RigidbodyInterpolation savedInterpolation = RigidbodyInterpolation.Interpolate;
    private Coroutine restartCoroutine;

    private void Start()
    {
        if (victoryPanel != null)
            victoryPanel.SetActive(false);

        if (trackingHintPanel != null)
            trackingHintPanel.SetActive(true);

        if (mazeGenerator != null)
        {
            if (mazeGenerator.BallRigidbody != null)
                savedInterpolation = mazeGenerator.BallRigidbody.interpolation;

            if (mazeGenerator.BallController != null)
                mazeGenerator.BallController.Initialize(arCameraTransform, mazeGenerator.transform);

            if (mazeGenerator.GoalTrigger != null)
                mazeGenerator.GoalTrigger.OnBallReachedGoal += HandleVictory;
        }

        if (imageTargetObserver != null)
        {
            imageTargetObserver.OnTargetStatusChanged += HandleTargetStatusChanged;
        }

        SetPhysicsActive(false);
    }

    private void OnDestroy()
    {
        if (mazeGenerator != null && mazeGenerator.GoalTrigger != null)
            mazeGenerator.GoalTrigger.OnBallReachedGoal -= HandleVictory;

        if (imageTargetObserver != null)
            imageTargetObserver.OnTargetStatusChanged -= HandleTargetStatusChanged;
    }

    private void HandleTargetStatusChanged(ObserverBehaviour behaviour, TargetStatus targetStatus)
    {
        isMarkerTracked = targetStatus.Status == Status.TRACKED ||
                          targetStatus.Status == Status.EXTENDED_TRACKED;

        if (trackingHintPanel != null)
            trackingHintPanel.SetActive(!isMarkerTracked && !isVictory);

        if (isMarkerTracked && !isVictory && !isRestarting)
        {
            SetPhysicsActive(true);
        }
        else
        {
            SetPhysicsActive(false);
        }
    }

    private void HandleVictory()
    {
        if (isVictory || isRestarting) return;

        isVictory = true;
        SetPhysicsActive(false);

        if (mazeGenerator.Confetti != null)
            mazeGenerator.Confetti.Play();

        if (trackingHintPanel != null)
            trackingHintPanel.SetActive(false);

        if (victoryPanel != null)
            victoryPanel.SetActive(true);
    }

    // Вызывается кнопкой "Начать заново" в UI
    public void RestartGame()
    {
        if (restartCoroutine != null)
            StopCoroutine(restartCoroutine);

        restartCoroutine = StartCoroutine(RestartRoutine());
    }

    private IEnumerator RestartRoutine()
    {
        isRestarting = true;
        isVictory = false;

        if (victoryPanel != null)
            victoryPanel.SetActive(false);

        if (mazeGenerator.Confetti != null)
            mazeGenerator.Confetti.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        SetPhysicsActive(false);

        if (mazeGenerator != null && mazeGenerator.SpawnedBall != null && mazeGenerator.BallRigidbody != null)
        {
            Rigidbody rb = mazeGenerator.BallRigidbody;

            // Временно отключаем интерполяцию, чтобы сбросить старый буфер позиции на финише
            rb.interpolation = RigidbodyInterpolation.None;

            Vector3 worldStartPos = mazeGenerator.transform.TransformPoint(mazeGenerator.BallStartLocalPosition);
            Quaternion worldStartRot = mazeGenerator.transform.rotation;

            // Обновляем одновременно и Transform, и внутреннюю позицию PhysX
            mazeGenerator.SpawnedBall.transform.SetPositionAndRotation(worldStartPos, worldStartRot);
            rb.position = worldStartPos;
            rb.rotation = worldStartRot;

            Physics.SyncTransforms();

            // Ждём 1 физический тик, чтобы PhysX зафиксировал выход из триггера лунки
            yield return new WaitForFixedUpdate();

            rb.interpolation = savedInterpolation;
        }

        isRestarting = false;

        if (trackingHintPanel != null)
            trackingHintPanel.SetActive(!isMarkerTracked);

        if (isMarkerTracked)
            SetPhysicsActive(true);

        restartCoroutine = null;
    }

    private void SetPhysicsActive(bool active)
    {
        if (mazeGenerator == null || mazeGenerator.BallRigidbody == null)
            return;

        Rigidbody rb = mazeGenerator.BallRigidbody;

        if (!active)
        {
            if (!rb.isKinematic)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
            rb.isKinematic = true;
        }
        else
        {
            rb.isKinematic = false;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        if (mazeGenerator.BallController != null)
            mazeGenerator.BallController.SetControlActive(active);
    }
}