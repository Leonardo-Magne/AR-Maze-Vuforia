using UnityEngine;

public class MazeGenerator : MonoBehaviour
{
    [Header("Входные данные")]
    [SerializeField] private Texture2D mazeMask;
    [Tooltip("Ширина поля в метрах (должна совпадать с Width у ImageTarget)")]
    [SerializeField] private float boardSize = 1.0f;

    [Header("Префабы")]
    [SerializeField] private GameObject wallPrefab;
    [SerializeField] private GameObject ballPrefab;
    [SerializeField] private GameObject goalPrefab;
    [SerializeField] private ParticleSystem confettiPrefab;

    [Header("Геометрия (для маски 45x45)")]
    [Tooltip("Высота стен в метрах")]
    [SerializeField] private float wallHeight = 0.06f;

    [Tooltip("Диаметр шарика в пикселях маски (подбирайте чуть меньше ширины коридора)")]
    [SerializeField] private float ballDiameterInPixels = 2.1f;

    [Tooltip("Диаметр лунки в пикселях маски")]
    [SerializeField] private float goalDiameterInPixels = 2.6f;

    [Tooltip("Необязательно: физматериал для невидимого пола (можно указать PM_Wall)")]
    [SerializeField] private PhysicsMaterial floorPhysicsMaterial;

    // Ссылки для GameManager
    public GameObject SpawnedBall { get; private set; }
    public Rigidbody BallRigidbody { get; private set; }
    public TiltGravityController BallController { get; private set; }
    public GoalTrigger GoalTrigger { get; private set; }
    public ParticleSystem Confetti { get; private set; }
    public Vector3 BallStartLocalPosition { get; private set; }

    private void Awake()
    {
        GenerateMaze();
    }

    private void GenerateMaze()
    {
        if (mazeMask == null)
        {
            Debug.LogError("[MazeGenerator] Не назначена текстура T_MazeMask!");
            return;
        }

        int width = mazeMask.width;
        int height = mazeMask.height;
        float cellSizeX = boardSize / width;
        float cellSizeZ = boardSize / height;
        float avgCellSize = (cellSizeX + cellSizeZ) * 0.5f;

        Color[] pixels = mazeMask.GetPixels();
        bool[,] isWall = new bool[width, height];

        Vector2 startSum = Vector2.zero;
        int startCount = 0;

        Vector2 goalSum = Vector2.zero;
        int goalCount = 0;

        // 1. Классифицируем каждый пиксель с допуском на лёгкое сглаживание
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                Color c = pixels[y * width + x];

                if (c.g > 0.6f && c.r < 0.4f && c.b < 0.4f) // Зелёный — старт
                {
                    startSum += new Vector2(x + 0.5f, y + 0.5f);
                    startCount++;
                }
                else if (c.r > 0.6f && c.g < 0.4f && c.b < 0.4f) // Красный — финиш
                {
                    goalSum += new Vector2(x + 0.5f, y + 0.5f);
                    goalCount++;
                }
                else if (c.r < 0.35f && c.g < 0.35f && c.b < 0.35f) // Чёрный — стена
                {
                    isWall[x, y] = true;
                }
            }
        }

        // 2. Создаём невидимый пол и потолок
        CreateInvisiblePlane("InvisibleFloor", -0.025f, 0.05f, floorPhysicsMaterial);
        CreateInvisiblePlane("InvisibleCeiling", wallHeight + 0.025f, 0.05f, null);

        // 3. Строим стены методом 2D Greedy Meshing (минимум коллайдеров, без стыков)
        Transform wallsContainer = new GameObject("Walls").transform;
        wallsContainer.SetParent(transform, false);

        bool[,] visited = new bool[width, height];
        int wallBlockCount = 0;

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                if (!isWall[x, y] || visited[x, y])
                    continue;

                // Расширяем прямоугольник вправо
                int rectW = 1;
                while (x + rectW < width && isWall[x + rectW, y] && !visited[x + rectW, y])
                    rectW++;

                // Расширяем прямоугольник вверх
                int rectH = 1;
                while (y + rectH < height)
                {
                    bool rowMatches = true;
                    for (int kx = 0; kx < rectW; kx++)
                    {
                        if (!isWall[x + kx, y + rectH] || visited[x + kx, y + rectH])
                        {
                            rowMatches = false;
                            break;
                        }
                    }

                    if (!rowMatches) break;
                    rectH++;
                }

                // Помечаем клетки как обработанные
                for (int ky = 0; ky < rectH; ky++)
                    for (int kx = 0; kx < rectW; kx++)
                        visited[x + kx, y + ky] = true;

                // Спавним один объединённый блок стены
                float centerPxX = x + rectW * 0.5f;
                float centerPxY = y + rectH * 0.5f;

                Vector3 localPos = PixelToLocalXZ(centerPxX, centerPxY, width, height, wallHeight * 0.5f);
                GameObject wall = Instantiate(wallPrefab, wallsContainer);
                wall.name = $"Wall_{wallBlockCount++}";
                wall.transform.localPosition = localPos;
                wall.transform.localRotation = Quaternion.identity;
                wall.transform.localScale = new Vector3(rectW * cellSizeX, wallHeight, rectH * cellSizeZ);
            }
        }

        // 4. Спавним шарик в центре зелёной зоны
        float ballDiameter = ballDiameterInPixels * avgCellSize;
        Vector2 startPx = startCount > 0 ? startSum / startCount : new Vector2(width * 0.5f, height * 0.5f);
        BallStartLocalPosition = PixelToLocalXZ(startPx.x, startPx.y, width, height, ballDiameter * 0.5f + 0.002f);

        SpawnedBall = Instantiate(ballPrefab, transform);
        SpawnedBall.name = "PlayerBall";
        SpawnedBall.transform.localPosition = BallStartLocalPosition;
        SpawnedBall.transform.localRotation = Quaternion.identity;
        SpawnedBall.transform.localScale = Vector3.one * ballDiameter;

        BallRigidbody = SpawnedBall.GetComponent<Rigidbody>();
        BallController = SpawnedBall.GetComponent<TiltGravityController>();
        if (BallController == null)
            BallController = SpawnedBall.AddComponent<TiltGravityController>();

        // 5. Спавним лунку и конфетти в центре красной зоны
        float goalDiameter = goalDiameterInPixels * avgCellSize;
        Vector2 goalPx = goalCount > 0 ? goalSum / goalCount : new Vector2(width * 0.8f, height * 0.8f);
        Vector3 goalLocalPos = PixelToLocalXZ(goalPx.x, goalPx.y, width, height, 0.002f);

        GameObject goalObj = Instantiate(goalPrefab, transform);
        goalObj.name = "GoalHole";
        goalObj.transform.localPosition = goalLocalPos;
        goalObj.transform.localRotation = Quaternion.identity;
        goalObj.transform.localScale = new Vector3(goalDiameter, 0.004f, goalDiameter);

        // Сужаем радиус триггера, чтобы победа засчитывалась, когда центр шарика зашёл в лунку
        SphereCollider goalCollider = goalObj.GetComponent<SphereCollider>();
        if (goalCollider != null)
        {
            goalCollider.isTrigger = true;
            goalCollider.radius = 0.35f;
        }

        GoalTrigger = goalObj.GetComponent<GoalTrigger>();
        if (GoalTrigger == null)
            GoalTrigger = goalObj.AddComponent<GoalTrigger>();

        if (confettiPrefab != null)
        {
            Confetti = Instantiate(confettiPrefab, transform);
            Confetti.name = "VictoryConfetti";
            Confetti.transform.localPosition = goalLocalPos + Vector3.up * 0.02f;
            Confetti.transform.localRotation = Quaternion.identity;
        }

        Debug.Log($"[MazeGenerator] Готово: {wallBlockCount} блоков стен, шарик Ø={ballDiameter:F3} м.");
    }

    private Vector3 PixelToLocalXZ(float pxX, float pxY, int texW, int texH, float localY)
    {
        float localX = (pxX / texW - 0.5f) * boardSize;
        float localZ = (pxY / texH - 0.5f) * boardSize;
        return new Vector3(localX, localY, localZ);
    }

    private void CreateInvisiblePlane(string objName, float centerY, float thickness, PhysicsMaterial physMat)
    {
        GameObject plane = new GameObject(objName);
        plane.transform.SetParent(transform, false);
        plane.transform.localPosition = new Vector3(0f, centerY, 0f);
        plane.transform.localRotation = Quaternion.identity;

        BoxCollider col = plane.AddComponent<BoxCollider>();
        col.size = new Vector3(boardSize, thickness, boardSize);
        if (physMat != null)
            col.material = physMat;
    }
}