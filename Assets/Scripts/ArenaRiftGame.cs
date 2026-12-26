using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ARENA RIFT 3D — офлайн-арена 3×3 на Unity.
/// Вся сцена (камера, свет, арена, бойцы, снаряды, HUD) строится кодом.
/// Управление: WASD, мышь — прицел, ЛКМ — огонь, ПКМ/Пробел — супер, Esc — пауза.
/// </summary>
public class ArenaRiftGame : MonoBehaviour
{
    const float ARENA_HALF = 20f;
    const int WIN_SCORE = 10;
    const float MATCH_TIME = 120f;
    const int NAV_N = 40;

    enum GameState { Menu, Play, Over }
    enum GameMode { Deathmatch, Gems, HotZone, Showdown }

    class GemPickup { public GameObject go; public float x, z; }
    class CubePickup { public GameObject go; public float x, z; }
    class Crate { public GameObject go; public float x, z, hp, maxHp; }
    class BushZone { public float x, z, hw, hd; }
    const float ZONE_X = 9f, ZONE_Z = 8f, ZONE_R = 2.8f;

    class BrawlerDef
    {
        public string key, name, role, desc, superName;
        public float hp, speed;
        public Color color;
        public int shotCount;
        public float shotSpread, shotDmg, shotSpeed, shotRange, shotRadius, shotReload;
        public string superType;
        public int superCount;
        public float superSpread, superDmg, superSpeed, superRange, superRadius;
        public string gadgetName, gadgetDesc, starName, starDesc;
        public string gadgetType, starType;
        public float splash;
        public int unlockTrophies, unlockGems;
    }

    class Wall { public float minX, maxX, minZ, maxZ, h; }

    class SkinDef
    {
        public string id, name;
        public Color body;     // alpha 0 — родной цвет бойца
        public Color visor;
        public bool emissive;
        public int priceCoins, priceGems;
        public string unlock;  // default | road | shop
    }

    class Particle { public GameObject go; public Vector3 vel; public float life, maxLife, size; }

    class Unit
    {
        public BrawlerDef def;
        public int team;
        public bool isPlayer;
        public float x, z;
        public float hp, maxHp;
        public int ammo = 3, maxAmmo = 3;
        public float reloadTimer, shootCd, superCd, superCharge;
        public bool alive = true;
        public float respawn;
        public float aim;
        public float spawnX, spawnZ;
        public GameObject go;
        public float strafeDir = 1f, strafeTimer = 1f, botShootTimer = 0.6f;
        public List<Vector2> path;
        public float pathTimer;
        public bool moving;
        public float bobT;
        public int gems;
        public int cubes;
        public float baseMaxHp;
        public float dmgMul = 1f;
        public bool hidden;
        public int gadgetCharges;
        public float gadgetCd;
        public float shield, shieldT;
        public float power = 1f;
        public Transform legL, legR, armL, armR;
    }

    class Projectile
    {
        public Unit owner;
        public int team;
        public float x, z, dx, dz;
        public float speed, traveled, range, dmg, radius, splash;
        public bool pierce;
        public bool boomed;
        public HashSet<Unit> hit = new HashSet<Unit>();
        public GameObject go;
    }

    class FeedItem { public string text; public float time; public Color color; }
    class Fx { public GameObject go; public float life, maxLife, grow; public bool ring; }

    BrawlerDef[] defs;
    readonly List<Wall> walls = new List<Wall>();
    readonly List<Unit> units = new List<Unit>();
    readonly List<Projectile> projectiles = new List<Projectile>();
    readonly List<Fx> effects = new List<Fx>();
    readonly List<Particle> particles = new List<Particle>();
    readonly List<FeedItem> feed = new List<FeedItem>();
    readonly List<GemPickup> gemsOnField = new List<GemPickup>();
    readonly List<CubePickup> cubePickups = new List<CubePickup>();
    readonly List<Crate> crates = new List<Crate>();
    readonly List<BushZone> bushZones = new List<BushZone>();
    readonly List<Wall> waters = new List<Wall>();
    Texture2D brickTex, waterTex;
    Material waterMat;
    GameMode mode = GameMode.Deathmatch;
    float gemSpawnTimer = 0f;
    float gemCountdownVal = 0f;
    int gemCountdownTeam = -1;
    float[] zoneProgress = new float[2];
    float zoneRadius = 30f;
    float zoneDps = 220f;
    float showdownTime = 0f;
    int showdownPlace = 0;
    Texture2D crateTex;
    GameObject zoneVisual;
    AudioClip clipGem;
    readonly bool[,] navBlocked = new bool[NAV_N, NAV_N];

    GameState state = GameState.Menu;
    bool paused = false;
    int[] score = { 0, 0 };
    float timeLeft = MATCH_TIME;
    string selectedKey = "blitz";
    float camX = 0f, camZ = 0f;
    Camera cam;
    Transform arenaRoot;

    string centerText = "";
    Color centerColor = Color.white;
    float centerTimer = 0f;

    Texture2D whiteTex;
    Texture2D vignetteTex;
    GUIStyle styleText, styleTitle, styleSmall, styleBtn, styleInvisible;
    SkinDef[] skins;
    string menuToast = "";
    float menuToastT = 0f;

    const int SR = 44100;
    AudioSource musicSource, sfxSource;
    AudioClip clipShot, clipHit, clipDeath, clipSuper, clipClick, clipGadget;

    int moveTouchId = -1, aimTouchId = -1;
    Vector2 moveOrigin, aimOrigin;
    float touchMoveX, touchMoveY;
    float touchAimDx, touchAimDy;
    bool touchAimActive;

    bool autoTest = false;
    float testT = 0f, testSimY = 0f, testSimX = 0f, testStartZ = 0f, testStartX = 0f;
    bool testReported = false;
    bool shotMenu = false;
    float shotT = 0f;

    Transform sunT;
    Transform menuStage;
    GameObject[] menuModels;
    Mesh sphereMesh, capsuleMesh, coneMesh;
    GameObject shadowPrefab;
    Texture2D menuBg;
    int testSkin = -1;
    RenderTexture menuRT;
    RenderTexture gameRT;
    readonly Dictionary<Mesh, Mesh> smoothedMeshes = new Dictionary<Mesh, Mesh>();
    int menuPanel = 0;
    int shopTab = 0;
    int detailIndex = 0;
    readonly Dictionary<string, GUIStyle> roundStyles = new Dictionary<string, GUIStyle>();

    int[] trophies;
    int lastTrophyDelta = 0;
    int lastPowerGain = 0, lastCoinGain = 0, lastPassGain = 0;
    const int MAX_LEVEL = 11;
    const int PASS_TIERS = 20;
    const int PASS_STEP = 100;
    const int PASS_PREMIUM_PRICE = 80;
    RoadReward[] passFree, passPremium;
    Vector2 passScroll;
    int boxes;
    string boxResult = "";
    bool trailerMode = false;
    bool simShowdown = false;
    bool shotTaken = false;
    float simT = 0f;
    int trailerFrame = 0;
    string trailerDir = "";
    int coins = 0, gems = 0;
    Vector2 roadScroll = Vector2.zero;
    readonly List<string> lastRewards = new List<string>();

    class RoadReward
    {
        public int threshold;
        public string kind;
        public int amount;
        public string skinKey;
        public string label;
    }
    RoadReward[] road;

    /* ============================================================ init */

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (FindObjectOfType<ArenaRiftGame>() == null)
        {
            var go = new GameObject("ArenaRift");
            go.AddComponent<ArenaRiftGame>();
        }
    }

    void Awake()
    {
        shadowPrefab = Resources.Load<GameObject>("PurpleX_Character");
        menuBg = Resources.Load<Texture2D>("background");
        SetupDefs();
        road = new[]
        {
            new RoadReward { threshold = 10, kind = "box", amount = 2, label = "2 лутбокса" },
            new RoadReward { threshold = 15, kind = "brawler", skinKey = "vector", label = "Боец: Вектор" },
            new RoadReward { threshold = 20, kind = "skin", skinKey = "gold_blitz", label = "Золотой Блиц" },
            new RoadReward { threshold = 25, kind = "mode", skinKey = "gems", label = "Режим: Кристаллы" },
            new RoadReward { threshold = 30, kind = "gems", amount = 10, label = "10 гемов" },
            new RoadReward { threshold = 40, kind = "brawler", skinKey = "beam", label = "Боец: Луч" },
            new RoadReward { threshold = 50, kind = "skin", skinKey = "gold_vector", label = "Золотой Вектор" },
            new RoadReward { threshold = 60, kind = "mode", skinKey = "hotzone", label = "Режим: Горячая зона" },
            new RoadReward { threshold = 75, kind = "box", amount = 3, label = "3 лутбокса" },
            new RoadReward { threshold = 100, kind = "skin", skinKey = "gold_beam", label = "Золотой Луч" },
            new RoadReward { threshold = 120, kind = "brawler", skinKey = "tank", label = "Боец: Буран" },
            new RoadReward { threshold = 150, kind = "gems", amount = 20, label = "20 гемов" },
            new RoadReward { threshold = 200, kind = "box", amount = 5, label = "5 лутбоксов" },
            new RoadReward { threshold = 250, kind = "skin", skinKey = "gold_tank", label = "Золотой Буран" },
            new RoadReward { threshold = 300, kind = "gems", amount = 50, label = "50 гемов" },
            new RoadReward { threshold = 350, kind = "skin", skinKey = "gold_bomber", label = "Золотой Гром" },
            new RoadReward { threshold = 450, kind = "skin", skinKey = "gold_medic", label = "Золотая Искра" },
            new RoadReward { threshold = 500, kind = "box", amount = 10, label = "10 лутбоксов" },
            new RoadReward { threshold = 600, kind = "skin", skinKey = "gold_phantom", label = "Золотой Фантом" }
        };
        coins = PlayerPrefs.GetInt("coins", 0);
        gems = PlayerPrefs.GetInt("gems", 0);
        boxes = PlayerPrefs.GetInt("boxes", 0);
        passFree = new[]
        {
            new RoadReward { kind = "box", amount = 1, label = "1 лутбокс" },
            new RoadReward { kind = "power", amount = 40, label = "40 ОП" },
            new RoadReward { kind = "coins", amount = 60, label = "60 монет" },
            new RoadReward { kind = "gems", amount = 5, label = "5 гемов" },
            new RoadReward { kind = "power", amount = 60, label = "60 ОП" },
            new RoadReward { kind = "box", amount = 2, label = "2 лутбокса" },
            new RoadReward { kind = "gems", amount = 8, label = "8 гемов" },
            new RoadReward { kind = "power", amount = 80, label = "80 ОП" },
            new RoadReward { kind = "coins", amount = 100, label = "100 монет" },
            new RoadReward { kind = "gems", amount = 10, label = "10 гемов" },
            new RoadReward { kind = "box", amount = 2, label = "2 лутбокса" },
            new RoadReward { kind = "coins", amount = 120, label = "120 монет" },
            new RoadReward { kind = "gems", amount = 12, label = "12 гемов" },
            new RoadReward { kind = "power", amount = 120, label = "120 ОП" },
            new RoadReward { kind = "coins", amount = 150, label = "150 монет" },
            new RoadReward { kind = "box", amount = 3, label = "3 лутбокса" },
            new RoadReward { kind = "power", amount = 150, label = "150 ОП" },
            new RoadReward { kind = "coins", amount = 180, label = "180 монет" },
            new RoadReward { kind = "gems", amount = 20, label = "20 гемов" },
            new RoadReward { kind = "box", amount = 5, label = "5 лутбоксов" }
        };
        passPremium = new[]
        {
            new RoadReward { kind = "gems", amount = 10, label = "10 гемов" },
            new RoadReward { kind = "box", amount = 2, label = "2 лутбокса" },
            new RoadReward { kind = "power", amount = 80, label = "80 ОП" },
            new RoadReward { kind = "skin", skinKey = "neon", label = "Скин: Неон" },
            new RoadReward { kind = "box", amount = 3, label = "3 лутбокса" },
            new RoadReward { kind = "skin", skinKey = "flame", label = "Скин: Пламя" },
            new RoadReward { kind = "gems", amount = 20, label = "20 гемов" },
            new RoadReward { kind = "power", amount = 150, label = "150 ОП" },
            new RoadReward { kind = "skin", skinKey = "ice", label = "Скин: Лёд" },
            new RoadReward { kind = "box", amount = 4, label = "4 лутбокса" },
            new RoadReward { kind = "skin", skinKey = "storm", label = "Скин: Гроза" },
            new RoadReward { kind = "gems", amount = 30, label = "30 гемов" },
            new RoadReward { kind = "power", amount = 200, label = "200 ОП" },
            new RoadReward { kind = "gold", skinKey = "blitz", label = "Золотой Блиц" },
            new RoadReward { kind = "box", amount = 5, label = "5 лутбоксов" },
            new RoadReward { kind = "gold", skinKey = "vector", label = "Золотой Вектор" },
            new RoadReward { kind = "gems", amount = 40, label = "40 гемов" },
            new RoadReward { kind = "gold", skinKey = "beam", label = "Золотой Луч" },
            new RoadReward { kind = "gold", skinKey = "tank", label = "Золотой Буран" },
            new RoadReward { kind = "brawler", skinKey = "phantom", label = "Боец: Фантом" }
        };
        trophies = new int[defs.Length];
        for (int i = 0; i < defs.Length; i++)
            trophies[i] = PlayerPrefs.GetInt("trophy_" + defs[i].key, 0);
        if (!System.Array.Exists(System.Environment.GetCommandLineArgs(), a => a == "-shotmenu" || a == "-shotbrawlers" || a == "-shotend" || a == "-shotroad" || a == "-shotshop" || a == "-shotmodes" || a == "-shothot" || a == "-shotshowdown" || a == "-simshowdown" || a == "-trailer" || a.StartsWith("-shotgear") || a == "-shotvector"))
            CheckTrophyRoad();
        SetupCameraAndLights();
        BuildAudio();
        BuildArena();
        BuildMenuStage();
        BuildNavGrid();
        UpdateCamera(1f);
        whiteTex = new Texture2D(1, 1);
        whiteTex.SetPixel(0, 0, Color.white);
        whiteTex.Apply();
        vignetteTex = MakeVignette();

        string[] args = System.Environment.GetCommandLineArgs();
        if (System.Array.IndexOf(args, "-trailer") >= 0)
        {
            trailerMode = true;
            trailerDir = System.IO.Path.Combine(Application.dataPath, "..", "trailer_frames");
            if (!System.IO.Directory.Exists(trailerDir)) System.IO.Directory.CreateDirectory(trailerDir);
            foreach (var oldFrame in System.IO.Directory.GetFiles(trailerDir, "f*.png")) System.IO.File.Delete(oldFrame);
            Time.captureFramerate = 30;
            StartCoroutine(TrailerCapture());
        }
        if (System.Array.IndexOf(args, "-autotest") >= 0)
        {
            autoTest = true;
            StartGame("blitz");
            testStartZ = GetPlayer().z;
            testStartX = GetPlayer().x;
        }
        if (System.Array.IndexOf(args, "-shotmenu") >= 0)
        {
            shotMenu = true;
        }
        if (System.Array.IndexOf(args, "-shotbrawlers") >= 0)
        {
            shotMenu = true;
            menuPanel = 1;
        }
        if (System.Array.IndexOf(args, "-shotroad") >= 0)
        {
            shotMenu = true;
            menuPanel = 4;
        }
        if (System.Array.IndexOf(args, "-shotshop") >= 0)
        {
            shotMenu = true;
            menuPanel = 2;
        }
        if (System.Array.IndexOf(args, "-shotshop2") >= 0)
        {
            shotMenu = true;
            menuPanel = 2;
            shopTab = 1;
        }
        if (System.Array.IndexOf(args, "-shotshop3") >= 0)
        {
            shotMenu = true;
            menuPanel = 2;
            shopTab = 2;
        }
        if (System.Array.IndexOf(args, "-shotplay") >= 0)
        {
            shotMenu = true;
            StartGame("blitz");
        }
        if (System.Array.IndexOf(args, "-shotgems") >= 0)
        {
            shotMenu = true;
            mode = GameMode.Gems;
            StartGame("blitz");
        }
        if (System.Array.IndexOf(args, "-shothot") >= 0)
        {
            shotMenu = true;
            mode = GameMode.HotZone;
            StartGame("blitz");
        }
        if (System.Array.IndexOf(args, "-shotmodes") >= 0)
        {
            shotMenu = true;
            menuPanel = 5;
        }
        if (System.Array.IndexOf(args, "-shotdetail") >= 0)
        {
            shotMenu = true;
            menuPanel = 6;
        }
        if (System.Array.IndexOf(args, "-shotpass") >= 0)
        {
            shotMenu = true;
            menuPanel = 7;
        }
        if (System.Array.IndexOf(args, "-shotbox") >= 0)
        {
            shotMenu = true;
            menuPanel = 8;
        }
        for (int gi = 0; gi < 6; gi++)
        {
            if (System.Array.IndexOf(args, "-shotgear" + gi) >= 0)
            {
                testSkin = gi;
                shotMenu = true;
                RefreshMenuSkins();
            }
        }
        if (System.Array.IndexOf(args, "-shotvector") >= 0)
        {
            shotMenu = true;
            selectedKey = "vector";
            for (int k = 0; k < menuModels.Length; k++)
                if (menuModels[k] != null) menuModels[k].SetActive(k == 1);
        }
        if (System.Array.IndexOf(args, "-shotphantom") >= 0)
        {
            shotMenu = true;
            menuPanel = 6;
            detailIndex = defs.Length - 1;
        }
        if (System.Array.IndexOf(args, "-shotphantom3d") >= 0)
        {
            shotMenu = true;
            selectedKey = "phantom";
            for (int k = 0; k < menuModels.Length; k++)
                if (menuModels[k] != null) menuModels[k].SetActive(k == defs.Length - 1);
        }
        if (System.Array.IndexOf(args, "-shotphantomplay") >= 0)
        {
            shotMenu = true;
            selectedKey = "phantom";
            StartGame("phantom");
        }
        if (System.Array.IndexOf(args, "-shotshowdown") >= 0)
        {
            shotMenu = true;
            mode = GameMode.Showdown;
            StartGame("phantom");
        }
        if (System.Array.IndexOf(args, "-simshowdown") >= 0)
        {
            simShowdown = true;
            mode = GameMode.Showdown;
            Time.timeScale = 4f;
            StartGame("phantom");
        }
        if (System.Array.IndexOf(args, "-shotend") >= 0)
        {
            shotMenu = true;
            StartGame("blitz");
            score[0] = 10;
            score[1] = 6;
            EndGame();
        }
    }

    void SetupDefs()
    {
        defs = new BrawlerDef[]
        {
            new BrawlerDef {
                key = "blitz", name = "БЛИЦ", role = "штурмовик",
                desc = "Дробовик в упор: пять дробинок. Супер — ударная волна вокруг себя.",
                superName = "Ударная волна",
                hp = 2800f, speed = 5.1f, color = new Color(0.31f, 0.56f, 0.87f),
                shotCount = 5, shotSpread = 0.46f, shotDmg = 320f, shotSpeed = 20f,
                shotRange = 8.5f, shotRadius = 0.22f, shotReload = 1.35f,
                superType = "nova", superRadius = 4.4f, superDmg = 1100f,
                gadgetName = "Рывок", gadgetDesc = "Быстрый рывок вперёд",
                starName = "Броня", starDesc = "−25% получаемого урона",
                gadgetType = "dash", starType = "armor"
            },
            new BrawlerDef {
                key = "vector", name = "ВЕКТОР", role = "стрелок",
                desc = "Одиночные точные выстрелы. Супер — залп из трёх тяжёлых снарядов.",
                superName = "Залп",
                hp = 2400f, speed = 5.6f, color = new Color(0.21f, 0.79f, 0.55f),
                shotCount = 1, shotSpread = 0f, shotDmg = 520f, shotSpeed = 26f,
                shotRange = 15f, shotRadius = 0.28f, shotReload = 1.2f,
                superType = "volley", superCount = 3, superSpread = 0.16f, superDmg = 700f,
                superSpeed = 24f, superRange = 16f, superRadius = 0.42f,
                gadgetName = "Перезарядка", gadgetDesc = "Мгновенно заполняет патроны",
                starName = "Точность", starDesc = "+20% урона",
                gadgetType = "reload", starType = "damage",
                unlockTrophies = 15
            },
            new BrawlerDef {
                key = "beam", name = "ЛУЧ", role = "снайпер",
                desc = "Дальний бой, один мощный выстрел. Супер — пробивающий луч.",
                superName = "Прожигающий луч",
                hp = 2000f, speed = 5.3f, color = new Color(0.63f, 0.42f, 1f),
                shotCount = 1, shotSpread = 0f, shotDmg = 760f, shotSpeed = 34f,
                shotRange = 22f, shotRadius = 0.24f, shotReload = 1.7f,
                superType = "rail", superDmg = 1600f, superSpeed = 46f,
                superRange = 26f, superRadius = 0.3f,
                gadgetName = "Щит", gadgetDesc = "Щит на 900 урона, 3 секунды",
                starName = "Хищник", starDesc = "+35% урона по целям дальше 9",
                gadgetType = "shield", starType = "far",
                unlockTrophies = 40
            },
            new BrawlerDef {
                key = "tank", name = "БУРАН", role = "танк",
                desc = "Тяжёлый боец: четыре крупные дробины в упор. Супер — ударная волна с отбросом.",
                superName = "Сокрушение",
                hp = 4200f, speed = 4.5f, color = new Color(0.85f, 0.48f, 0.18f),
                shotCount = 4, shotSpread = 0.34f, shotDmg = 470f, shotSpeed = 18f,
                shotRange = 7.5f, shotRadius = 0.26f, shotReload = 1.5f,
                superType = "nova", superRadius = 4.6f, superDmg = 1300f,
                gadgetName = "Щит", gadgetDesc = "Щит на 900 урона, 3 секунды",
                starName = "Броня", starDesc = "−25% получаемого урона",
                gadgetType = "shield", starType = "armor",
                unlockTrophies = 120
            },
            new BrawlerDef {
                key = "bomber", name = "ГРОМ", role = "гранатомётчик",
                desc = "Снаряд с взрывом по площади. Супер — залп из трёх гранат.",
                superName = "Град",
                hp = 2600f, speed = 5.0f, color = new Color(0.9f, 0.72f, 0.22f),
                shotCount = 1, shotSpread = 0f, shotDmg = 560f, shotSpeed = 16f,
                shotRange = 10f, shotRadius = 0.3f, shotReload = 1.6f,
                splash = 2.1f,
                superType = "volley", superCount = 3, superSpread = 0.22f, superDmg = 620f,
                superSpeed = 16f, superRange = 11f, superRadius = 0.34f,
                gadgetName = "Рывок", gadgetDesc = "Быстрый рывок вперёд",
                starName = "Осколки", starDesc = "+35% радиус взрыва",
                gadgetType = "dash", starType = "splash",
                unlockGems = 60
            },
            new BrawlerDef {
                key = "medic", name = "ИСКРА", role = "поддержка",
                desc = "Лечит себя и союзников рядом. Супер — поле лечения.",
                superName = "Поле лечения",
                hp = 2400f, speed = 5.3f, color = new Color(0.35f, 0.85f, 0.55f),
                shotCount = 1, shotSpread = 0f, shotDmg = 420f, shotSpeed = 22f,
                shotRange = 12f, shotRadius = 0.26f, shotReload = 1.15f,
                superType = "heal", superRadius = 5f, superDmg = 900f,
                gadgetName = "Аптечка", gadgetDesc = "Лечит 900 HP",
                starName = "Пульс", starDesc = "+25% лечения",
                gadgetType = "heal", starType = "heal",
                unlockGems = 90
            },
            new BrawlerDef {
                key = "phantom", name = "ФАНТОМ", role = "ниндзя",
                desc = "Быстрые сюрикены и рывок сквозь бой. Супер — теневой рывок с ударом по области.",
                superName = "Теневой рывок",
                hp = 2300f, speed = 5.7f, color = new Color(0.52f, 0.2f, 0.95f),
                shotCount = 3, shotSpread = 0.16f, shotDmg = 240f, shotSpeed = 30f,
                shotRange = 13f, shotRadius = 0.18f, shotReload = 1.1f,
                superType = "blink", superRadius = 2.4f, superDmg = 900f,
                gadgetName = "Прыжок", gadgetDesc = "Быстрый рывок вперёд",
                starName = "Точность", starDesc = "+20% урона",
                gadgetType = "dash", starType = "damage",
                unlockGems = 120
            }
        };

        skins = new[]
        {
            new SkinDef { id = "default", name = "Классика", body = new Color(0f, 0f, 0f, 0f), visor = new Color(0.05f, 0.07f, 0.12f), unlock = "default" },
            new SkinDef { id = "gold", name = "Золото", body = new Color(1f, 0.78f, 0.2f), visor = new Color(0.25f, 0.16f, 0.03f), unlock = "road" },
            new SkinDef { id = "neon", name = "Неон", body = new Color(0.15f, 0.9f, 1f), visor = new Color(0.75f, 1f, 1f), emissive = true, priceGems = 60, unlock = "shop" },
            new SkinDef { id = "flame", name = "Пламя", body = new Color(1f, 0.38f, 0.1f), visor = new Color(1f, 0.82f, 0.35f), emissive = true, priceGems = 110, unlock = "shop" },
            new SkinDef { id = "ice", name = "Лёд", body = new Color(0.6f, 0.85f, 1f), visor = new Color(0.9f, 1f, 1f), emissive = true, priceGems = 40, unlock = "shop" },
            new SkinDef { id = "storm", name = "Гроза", body = new Color(0.75f, 0.55f, 1f), visor = new Color(1f, 0.95f, 1f), emissive = true, priceGems = 60, unlock = "shop" }
        };
    }

    /* ============================================================ pass */

    int PassTokens()
    {
        if (trailerMode) return 640;
        return PlayerPrefs.GetInt("bp_tokens", 0);
    }

    string PassButtonText()
    {
        int tokens = PassTokens();
        int tier = Mathf.Min(PASS_TIERS, tokens / PASS_STEP);
        bool prem = PlayerPrefs.GetInt("bp_premium", 0) == 1;
        int freeMask = PlayerPrefs.GetInt("bp_free_mask", 0);
        int premMask = PlayerPrefs.GetInt("bp_prem_mask", 0);
        int claimable = 0;
        for (int i = 0; i < PASS_TIERS; i++)
        {
            if (tier < i + 1) continue;
            if ((freeMask & (1 << i)) == 0) claimable++;
            if (prem && (premMask & (1 << i)) == 0) claimable++;
        }
        return claimable > 0 ? ("ПАСС  +" + claimable) : "ПАСС";
    }

    bool BuyPremiumPass()
    {
        if (PlayerPrefs.GetInt("bp_premium", 0) == 1) return true;
        if (gems < PASS_PREMIUM_PRICE)
        {
            menuToast = "Не хватает гемов";
            menuToastT = 1.8f;
            return false;
        }
        gems -= PASS_PREMIUM_PRICE;
        PlayerPrefs.SetInt("gems", gems);
        PlayerPrefs.SetInt("bp_premium", 1);
        PlayerPrefs.Save();
        menuToast = "Премиум-пасс активен!";
        menuToastT = 2f;
        return true;
    }

    void ApplyPassReward(RoadReward r)
    {
        if (r.kind == "coins")
        {
            coins += r.amount;
            PlayerPrefs.SetInt("coins", coins);
        }
        else if (r.kind == "box")
        {
            boxes += r.amount;
            PlayerPrefs.SetInt("boxes", boxes);
        }
        else if (r.kind == "gems")
        {
            gems += r.amount;
            PlayerPrefs.SetInt("gems", gems);
        }
        else if (r.kind == "power")
        {
            string key = selectedKey;
            int lvl = LevelOf(key);
            if (lvl < MAX_LEVEL)
            {
                int pp = Mathf.Min(PPCostFor(lvl), PowerPointsOf(key) + r.amount);
                PlayerPrefs.SetInt("pp_" + key, pp);
            }
            else
            {
                coins += r.amount * 2;
                PlayerPrefs.SetInt("coins", coins);
            }
        }
        else if (r.kind == "skin")
        {
            for (int k = 2; k < skins.Length; k++)
            {
                if (skins[k].id == r.skinKey)
                {
                    PlayerPrefs.SetInt("shop_skins", PlayerPrefs.GetInt("shop_skins", 0) | (1 << (k - 2)));
                    break;
                }
            }
        }
        else if (r.kind == "gold")
        {
            PlayerPrefs.SetInt("skin_gold_" + r.skinKey, 1);
        }
        else if (r.kind == "brawler")
        {
            PlayerPrefs.SetInt("unlocked_" + r.skinKey, 1);
        }
        PlayerPrefs.Save();
    }

    bool ClaimPass(int tier, bool premium)
    {
        string maskKey = premium ? "bp_prem_mask" : "bp_free_mask";
        int mask = PlayerPrefs.GetInt(maskKey, 0);
        if ((mask & (1 << tier)) != 0) return false;
        if (premium && PlayerPrefs.GetInt("bp_premium", 0) == 0) return false;
        RoadReward r = premium ? passPremium[tier] : passFree[tier];
        ApplyPassReward(r);
        mask |= 1 << tier;
        PlayerPrefs.SetInt(maskKey, mask);
        PlayerPrefs.Save();
        menuToast = "Получено: " + r.label;
        menuToastT = 1.6f;
        return true;
    }

    void DrawPassCell(Rect r, RoadReward rw, bool reached, bool claimed, bool premium, int tier, float s)
    {
        bool premiumLocked = premium && !claimed && PlayerPrefs.GetInt("bp_premium", 0) == 0;
        Color fill = claimed ? new Color(0.10f, 0.2f, 0.18f, 1f)
            : (reached ? (premium ? new Color(0.16f, 0.12f, 0.26f, 1f) : new Color(0.08f, 0.12f, 0.18f, 1f)) : new Color(0.06f, 0.07f, 0.11f, 1f));
        Color border = claimed ? new Color(0.3f, 0.7f, 0.55f, 1f)
            : (reached ? (premium ? new Color(1f, 0.78f, 0.3f, 1f) : new Color(0.35f, 0.65f, 0.6f, 1f)) : new Color(0.16f, 0.2f, 0.3f, 1f));
        DrawRound(r, fill, border, 10);

        Rect ic = new Rect(r.x + r.width / 2f - 16 * s, r.y + 8 * s, 32 * s, 32 * s);
        Color icc = new Color(0.35f, 0.65f, 1f);
        string letter = "?";
        if (rw.kind == "coins") { icc = new Color(1f, 0.8f, 0.25f); letter = "М"; }
        else if (rw.kind == "gems") { icc = new Color(0.3f, 0.9f, 0.85f); letter = "Г"; }
        else if (rw.kind == "power") { icc = new Color(0.35f, 0.65f, 1f); letter = "ОП"; }
        else if (rw.kind == "skin") { icc = new Color(0.55f, 0.35f, 0.95f); letter = "С"; }
        else if (rw.kind == "gold") { icc = new Color(1f, 0.78f, 0.2f); letter = "З"; }
        else if (rw.kind == "brawler") { icc = new Color(0.8f, 0.5f, 0.3f); letter = "Б"; }
        else if (rw.kind == "box") { icc = new Color(1f, 0.62f, 0.2f); letter = "Л"; }
        DrawRound(ic, icc, new Color(0.05f, 0.06f, 0.1f, 0.7f), 8);
        Txt(ic, letter, 11 * s, new Color(0.05f, 0.05f, 0.1f), TextAnchor.MiddleCenter, FontStyle.Bold);

        Txt(new Rect(r.x + 3 * s, r.y + 44 * s, r.width - 6 * s, 46 * s), rw.label, 9.5f * s,
            new Color(0.86f, 0.9f, 0.98f), TextAnchor.UpperCenter, FontStyle.Bold, true);

        Rect btn = new Rect(r.x + 5 * s, r.y + r.height - 34 * s, r.width - 10 * s, 28 * s);
        if (claimed)
        {
            Txt(btn, "ПОЛУЧЕНО", 9 * s, new Color(0.55f, 0.85f, 0.75f), TextAnchor.MiddleCenter, FontStyle.Bold);
        }
        else if (premiumLocked)
        {
            Txt(btn, "ПРЕМИУМ", 9 * s, new Color(0.65f, 0.7f, 0.82f), TextAnchor.MiddleCenter, FontStyle.Bold);
        }
        else if (!reached)
        {
            Txt(btn, "Ур. " + (tier + 1), 9 * s, new Color(0.55f, 0.6f, 0.75f), TextAnchor.MiddleCenter, FontStyle.Bold);
        }
        else
        {
            if (RoundButton(btn, "ПОЛУЧИТЬ",
                premium ? new Color(0.75f, 0.5f, 0.15f, 1f) : new Color(0.25f, 0.84f, 0.78f, 1f),
                premium ? new Color(0.86f, 0.6f, 0.2f, 1f) : new Color(0.36f, 0.95f, 0.87f, 1f),
                new Color(0.04f, 0.15f, 0.13f, 1f), 9 * s, new Color(0.02f, 0.08f, 0.07f)))
            {
                ClaimPass(tier, premium);
            }
        }
    }

    void DrawPassPanel(float w, float h, float s)
    {
        float pw = 880 * s, ph = 570 * s;
        Rect p = new Rect((w - pw) / 2f, (h - ph) / 2f, pw, ph);
        DrawRound(p, new Color(0.05f, 0.08f, 0.13f, 0.97f), new Color(0.22f, 0.32f, 0.48f, 1f), 24);
        Txt(new Rect(p.x, p.y + 10 * s, pw, 34 * s), "ПАСС  ·  СЕЗОН 1", 22 * s, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);

        Rect close = new Rect(p.x + pw - 48 * s, p.y + 10 * s, 36 * s, 36 * s);
        if (RoundButton(close, "×", new Color(0.18f, 0.22f, 0.3f, 1f), new Color(0.3f, 0.15f, 0.2f, 1f), new Color(0.3f, 0.38f, 0.5f, 0.9f), 20 * s, new Color(0.9f, 0.93f, 1f, 1f)))
            menuPanel = 0;

        int tokens = PassTokens();
        int tier = Mathf.Min(PASS_TIERS, tokens / PASS_STEP);
        Rect barBg = new Rect(p.x + 30 * s, p.y + 56 * s, pw - 320 * s, 14 * s);
        DrawRound(barBg, new Color(1f, 1f, 1f, 0.1f), new Color(0f, 0f, 0f, 0f), 7);
        float frac = tier >= PASS_TIERS ? 1f : Mathf.Clamp01((tokens % PASS_STEP) / (float)PASS_STEP);
        if (frac > 0f)
            DrawRound(new Rect(barBg.x, barBg.y, barBg.width * frac, barBg.height), new Color(0.55f, 0.4f, 0.95f, 1f), new Color(0f, 0f, 0f, 0f), 7);
        string subText = tier >= PASS_TIERS
            ? "Все 20 уровней пройдены"
            : ("Уровень " + tier + "  ·  жетоны " + tokens + " / " + ((tier + 1) * PASS_STEP));
        Txt(new Rect(p.x + 30 * s, p.y + 74 * s, pw - 320 * s, 22 * s), subText, 12 * s, new Color(0.72f, 0.78f, 0.94f), TextAnchor.MiddleLeft, FontStyle.Bold);

        bool prem = PlayerPrefs.GetInt("bp_premium", 0) == 1;
        Rect premBtn = new Rect(p.x + pw - 250 * s, p.y + 50 * s, 220 * s, 42 * s);
        if (prem)
        {
            DrawRound(premBtn, new Color(0.16f, 0.12f, 0.26f, 1f), new Color(1f, 0.78f, 0.3f, 1f), 12);
            Txt(premBtn, "ПРЕМИУМ-ПАСС АКТИВЕН", 12 * s, new Color(1f, 0.86f, 0.45f), TextAnchor.MiddleCenter, FontStyle.Bold);
        }
        else if (RoundButton(premBtn, "ПРЕМИУМ-ПАСС · " + PASS_PREMIUM_PRICE + " гемов", new Color(0.75f, 0.5f, 0.15f, 1f), new Color(0.86f, 0.6f, 0.2f, 1f), new Color(0.35f, 0.22f, 0.05f, 1f), 12 * s, new Color(0.1f, 0.06f, 0.01f)))
            BuyPremiumPass();

        Txt(new Rect(p.x + 30 * s, p.y + 94 * s, pw - 60 * s, 18 * s),
            "Верхний ряд — бесплатно · нижний — премиум-пасс", 10 * s, new Color(0.55f, 0.62f, 0.78f), TextAnchor.MiddleLeft);

        Rect view = new Rect(p.x + 16 * s, p.y + 120 * s, pw - 32 * s, ph - 142 * s);
        float cellW = 96 * s, cellH = 300 * s, gap = 6 * s;
        float contentW = cellW * PASS_TIERS + gap * (PASS_TIERS - 1);
        float rowH = view.height;
        passScroll = GUI.BeginScrollView(view, passScroll, new Rect(0, 0, contentW, rowH), false, false);
        float cy0 = (rowH - cellH) / 2f;
        int freeMask = PlayerPrefs.GetInt("bp_free_mask", 0);
        int premMask = PlayerPrefs.GetInt("bp_prem_mask", 0);
        for (int i = 0; i < PASS_TIERS; i++)
        {
            float cx = i * (cellW + gap);
            bool reached = tier >= i + 1;
            Txt(new Rect(cx, cy0, cellW, 20 * s), "Ур. " + (i + 1), 12 * s,
                reached ? new Color(1f, 0.86f, 0.45f) : new Color(0.55f, 0.62f, 0.78f), TextAnchor.MiddleCenter, FontStyle.Bold);
            Rect freeCell = new Rect(cx, cy0 + 22 * s, cellW, 132 * s);
            DrawPassCell(freeCell, passFree[i], reached, (freeMask & (1 << i)) != 0, false, i, s);
            Rect premCell = new Rect(cx, cy0 + 162 * s, cellW, 132 * s);
            DrawPassCell(premCell, passPremium[i], reached, (premMask & (1 << i)) != 0, true, i, s);
        }
        GUI.EndScrollView();

        if (menuToastT > 0f)
            Txt(new Rect(p.x, p.y + ph - 26 * s, pw, 22 * s), menuToast, 12 * s, new Color(1f, 0.86f, 0.45f), TextAnchor.MiddleCenter, FontStyle.Bold);
    }

    void OpenLootBox()
    {
        if (boxes <= 0) { menuToast = "Нет лутбоксов"; menuToastT = 1.6f; return; }
        boxes--;
        PlayerPrefs.SetInt("boxes", boxes);
        float r = Random.value;
        if (r < 0.4f)
        {
            int amt = Random.Range(30, 81);
            coins += amt;
            PlayerPrefs.SetInt("coins", coins);
            boxResult = amt + " монет";
        }
        else if (r < 0.7f)
        {
            int amt = Random.Range(25, 71);
            ApplyPassReward(new RoadReward { kind = "power", amount = amt });
            boxResult = amt + " ОП (" + defs[SelectedIndex()].name + ")";
        }
        else if (r < 0.85f)
        {
            int amt = Random.Range(4, 13);
            gems += amt;
            PlayerPrefs.SetInt("gems", gems);
            boxResult = amt + " гемов";
        }
        else if (r < 0.95f)
        {
            var list = new List<int>();
            for (int k = 2; k < skins.Length; k++)
                if ((PlayerPrefs.GetInt("shop_skins", 0) & (1 << (k - 2))) == 0) list.Add(k);
            if (list.Count == 0)
            {
                coins += 100;
                PlayerPrefs.SetInt("coins", coins);
                boxResult = "100 монет (все скины собраны)";
            }
            else
            {
                int k = list[Random.Range(0, list.Count)];
                ApplyPassReward(new RoadReward { kind = "skin", skinKey = skins[k].id });
                boxResult = "Скин: " + skins[k].name;
            }
        }
        else
        {
            var list = new List<int>();
            for (int i = 0; i < defs.Length; i++)
                if (PlayerPrefs.GetInt("skin_gold_" + defs[i].key, 0) != 1) list.Add(i);
            if (list.Count == 0)
            {
                gems += 20;
                PlayerPrefs.SetInt("gems", gems);
                boxResult = "20 гемов (все золотые есть)";
            }
            else
            {
                int i = list[Random.Range(0, list.Count)];
                ApplyPassReward(new RoadReward { kind = "gold", skinKey = defs[i].key });
                boxResult = "Золотой скин: " + defs[i].name;
            }
        }
        PlayerPrefs.Save();
        RefreshMenuSkins();
        PlaySfx(clipSuper);
    }

    void BuyLootBox()
    {
        if (coins < 150)
        {
            menuToast = "Не хватает монет";
            menuToastT = 1.6f;
            return;
        }
        coins -= 150;
        boxes++;
        PlayerPrefs.SetInt("coins", coins);
        PlayerPrefs.SetInt("boxes", boxes);
        PlayerPrefs.Save();
        menuToast = "Лутбокс куплен";
        menuToastT = 1.4f;
    }

    void DrawLootboxPanel(float w, float h, float s)
    {
        float pw = 640 * s, ph = 470 * s;
        Rect p = new Rect((w - pw) / 2f, (h - ph) / 2f, pw, ph);
        DrawRound(p, new Color(0.05f, 0.08f, 0.13f, 0.97f), new Color(0.22f, 0.32f, 0.48f, 1f), 24);
        Txt(new Rect(p.x, p.y + 10 * s, pw, 34 * s), "ЛУТБОКСЫ", 22 * s, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);

        Rect close = new Rect(p.x + pw - 48 * s, p.y + 10 * s, 36 * s, 36 * s);
        if (RoundButton(close, "×", new Color(0.18f, 0.22f, 0.3f, 1f), new Color(0.3f, 0.15f, 0.2f, 1f), new Color(0.3f, 0.38f, 0.5f, 0.9f), 20 * s, new Color(0.9f, 0.93f, 1f, 1f)))
            menuPanel = 0;

        Txt(new Rect(p.x, p.y + 56 * s, pw, 24 * s), "Лутбоксов: " + boxes, 16 * s, new Color(1f, 0.86f, 0.45f), TextAnchor.MiddleCenter, FontStyle.Bold);

        float cx = p.x + pw / 2f;
        Rect box = new Rect(cx - 70 * s, p.y + 96 * s, 140 * s, 128 * s);
        DrawRound(box, new Color(0.62f, 0.35f, 0.12f, 1f), new Color(1f, 0.82f, 0.35f, 1f), 18);
        DrawRound(new Rect(box.x, box.y, box.width, box.height * 0.28f), new Color(0.72f, 0.42f, 0.16f, 1f), new Color(1f, 0.82f, 0.35f, 1f), 14);
        DrawRound(new Rect(cx - 14 * s, box.y, 28 * s, box.height), new Color(1f, 0.82f, 0.35f, 1f), new Color(0.6f, 0.4f, 0.1f, 1f), 6);
        DrawRound(new Rect(cx - 26 * s, box.y + box.height * 0.42f, 52 * s, 44 * s), new Color(0.95f, 0.9f, 0.7f, 1f), new Color(0.55f, 0.4f, 0.1f, 1f), 12);
        Txt(new Rect(cx - 26 * s, box.y + box.height * 0.42f, 52 * s, 44 * s), "?", 26 * s, new Color(0.25f, 0.16f, 0.05f), TextAnchor.MiddleCenter, FontStyle.Bold);

        if (!string.IsNullOrEmpty(boxResult))
            Txt(new Rect(p.x + 20 * s, p.y + 232 * s, pw - 40 * s, 32 * s), "Выпало: " + boxResult, 17 * s, new Color(0.6f, 0.95f, 0.75f), TextAnchor.MiddleCenter, FontStyle.Bold, true);

        Txt(new Rect(p.x + 20 * s, p.y + 268 * s, pw - 40 * s, 34 * s),
            "Шансы: монеты 40% · ОП 30% · гемы 15% · скин 10% · золотой скин 5%", 10 * s, new Color(0.55f, 0.62f, 0.78f), TextAnchor.MiddleCenter, FontStyle.Normal, true);

        Rect open = new Rect(p.x + 40 * s, p.y + ph - 124 * s, pw - 80 * s, 48 * s);
        if (boxes > 0)
        {
            if (RoundButton(open, "ОТКРЫТЬ БОКС", new Color(0.75f, 0.5f, 0.15f, 1f), new Color(0.86f, 0.6f, 0.2f, 1f), new Color(0.35f, 0.22f, 0.05f, 1f), 16 * s, new Color(0.1f, 0.06f, 0.01f)))
                OpenLootBox();
        }
        else
        {
            DrawRound(open, new Color(0.12f, 0.14f, 0.2f, 1f), new Color(0.25f, 0.3f, 0.42f, 1f), 12);
            Txt(open, "НЕТ ЛУТБОКСОВ", 15 * s, new Color(0.55f, 0.6f, 0.75f), TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        Rect buy = new Rect(p.x + 40 * s, p.y + ph - 66 * s, pw - 80 * s, 42 * s);
        if (RoundButton(buy, "КУПИТЬ БОКС · 150 МОНЕТ", new Color(0.16f, 0.22f, 0.36f, 1f), new Color(0.22f, 0.3f, 0.48f, 1f), new Color(0.2f, 0.26f, 0.4f, 1f), 14 * s, new Color(0.9f, 0.93f, 1f)))
            BuyLootBox();

        if (menuToastT > 0f)
            Txt(new Rect(p.x, p.y + ph - 26 * s, pw, 22 * s), menuToast, 12 * s, new Color(1f, 0.86f, 0.45f), TextAnchor.MiddleCenter, FontStyle.Bold);
    }

    bool IsUnlocked(string key)
    {
        if (trailerMode) return true;
        if (key == "blitz") return true;
        return PlayerPrefs.GetInt("unlocked_" + key, 0) == 1;
    }

    bool TryUnlockWithGems(int idx)
    {
        BrawlerDef d = defs[idx];
        if (IsUnlocked(d.key)) { SelectBrawler(idx); return true; }
        if (d.unlockGems <= 0) return false;
        if (gems < d.unlockGems)
        {
            menuToast = "Не хватает гемов";
            menuToastT = 1.8f;
            return false;
        }
        gems -= d.unlockGems;
        PlayerPrefs.SetInt("gems", gems);
        PlayerPrefs.SetInt("unlocked_" + d.key, 1);
        PlayerPrefs.Save();
        menuToast = "Боец открыт: " + d.name;
        menuToastT = 2.0f;
        SelectBrawler(idx);
        return true;
    }

    bool SkinOwned(string bkey, int idx)    {
        if (idx <= 0) return true;
        if (idx == 1) return PlayerPrefs.GetInt("skin_gold_" + bkey, 0) == 1;
        return (PlayerPrefs.GetInt("shop_skins", 0) & (1 << (idx - 2))) != 0;
    }

    int EquippedSkin(string bkey)
    {
        if (testSkin >= 0) return Mathf.Clamp(testSkin, 0, skins.Length - 1);
        int idx = Mathf.Clamp(PlayerPrefs.GetInt("equip_" + bkey, 0), 0, skins.Length - 1);
        if (!SkinOwned(bkey, idx)) idx = 0;
        return idx;
    }

    void EquipSkin(string bkey, int idx)
    {
        PlayerPrefs.SetInt("equip_" + bkey, idx);
        PlayerPrefs.Save();
        RefreshMenuSkins();
    }

    int NextOwnedSkin(string bkey, int cur)
    {
        for (int k = 1; k < skins.Length; k++)
        {
            int idx = (cur + k) % skins.Length;
            if (SkinOwned(bkey, idx)) return idx;
        }
        return 0;
    }

    BrawlerDef GetDef(string key)
    {
        foreach (var d in defs) if (d.key == key) return d;
        return defs[0];
    }

    Material Mat(Color c, bool emissive = false)
    {
        Shader sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Legacy Shaders/Diffuse");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        Material m = new Material(sh);
        m.color = c;
        if (emissive && m.HasProperty("_EmissionColor"))
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * 1.8f);
        }
        return m;
    }

    void SetupCameraAndLights()
    {
        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 48f;
        cam.nearClipPlane = 0.1f;
        cam.farClipPlane = 300f;
        cam.backgroundColor = new Color(0.035f, 0.05f, 0.09f, 1f);
        cam.clearFlags = CameraClearFlags.SolidColor;
        camGo.AddComponent<AudioListener>();
        camGo.transform.position = new Vector3(0f, 13.5f, 10f);
        camGo.transform.LookAt(new Vector3(0f, 0f, -1f));

        var lightGo = new GameObject("Sun");
        var l = lightGo.AddComponent<Light>();
        l.type = LightType.Directional;
        l.intensity = 0.9f;
        l.color = new Color(1f, 0.97f, 0.93f);
        l.shadows = LightShadows.Soft;
        lightGo.transform.rotation = Quaternion.Euler(52f, -28f, 0f);
        lightGo.transform.position = new Vector3(14f, 28f, 10f);
        sunT = lightGo.transform;

        // заполняющий свет с противоположной стороны
        var fillGo = new GameObject("Fill");
        var fl = fillGo.AddComponent<Light>();
        fl.type = LightType.Directional;
        fl.intensity = 0.15f;
        fl.color = new Color(0.5f, 0.62f, 1f);
        fl.shadows = LightShadows.None;
        fillGo.transform.rotation = Quaternion.Euler(36f, 150f, 0f);

        RenderSettings.ambientLight = new Color(0.38f, 0.4f, 0.43f);
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(0.035f, 0.05f, 0.09f);
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 42f;
        RenderSettings.fogEndDistance = 85f;
    }

    void BuildAudio()
    {
        var go = new GameObject("Audio");
        musicSource = go.AddComponent<AudioSource>();
        musicSource.loop = true;
        musicSource.playOnAwake = false;
        musicSource.volume = 0.30f;
        musicSource.spatialBlend = 0f;

        sfxSource = go.AddComponent<AudioSource>();
        sfxSource.volume = 0.65f;
        sfxSource.spatialBlend = 0f;

        float[] bgm = MakeBgmLoop();
        AudioClip bgmClip = AudioClip.Create("bgm", bgm.Length, 1, SR, false);
        bgmClip.SetData(bgm, 0);
        musicSource.clip = bgmClip;
        musicSource.mute = PlayerPrefs.GetInt("music", 1) == 0;

        clipShot = MakeClip("shot", 0.14f, 0);
        clipHit = MakeClip("hit", 0.12f, 1);
        clipDeath = MakeClip("death", 0.35f, 2);
        clipSuper = MakeClip("super", 0.5f, 3);
        clipClick = MakeClip("click", 0.06f, 4);
        clipGem = MakeClip("gem", 0.12f, 5);
        clipGadget = MakeClip("gadget", 0.3f, 6);

        musicSource.Play();
    }

    void AddNote(float[] buf, float tStart, float dur, float freq, float amp, int wave, float attack, float release)
    {
        int s0 = (int)(tStart * SR);
        int len = (int)(dur * SR);
        for (int i = 0; i < len; i++)
        {
            int idx = s0 + i;
            if (idx >= buf.Length) break;
            float t = i / (float)SR;
            float env = 1f;
            if (t < attack) env = t / attack;
            float rel = dur - t;
            if (rel < release) env *= Mathf.Clamp01(rel / release);
            float ph = 2f * Mathf.PI * freq * t;
            float v;
            if (wave == 1) v = 0.55f * Mathf.Sin(ph) + 0.35f * Mathf.Sign(Mathf.Sin(ph));
            else if (wave == 2) v = Mathf.Sin(ph) + 0.5f * Mathf.Sin(ph * 2f);
            else v = Mathf.Sin(ph) + 0.35f * Mathf.Sin(ph * 2f);
            buf[idx] += v * amp * env;
        }
    }

    void AddKick(float[] buf, float tStart, float amp)
    {
        int s0 = (int)(tStart * SR);
        int len = (int)(0.18f * SR);
        for (int i = 0; i < len; i++)
        {
            int idx = s0 + i; if (idx >= buf.Length) break;
            float t = i / (float)SR;
            float f = 120f * Mathf.Exp(-t * 18f) + 42f;
            buf[idx] += Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-t * 14f) * amp;
        }
    }

    void AddSnare(float[] buf, float tStart, float amp)
    {
        int s0 = (int)(tStart * SR);
        int len = (int)(0.16f * SR);
        for (int i = 0; i < len; i++)
        {
            int idx = s0 + i; if (idx >= buf.Length) break;
            float t = i / (float)SR;
            float env = Mathf.Exp(-t * 26f);
            float n = Random.value * 2f - 1f;
            buf[idx] += (n * 0.7f + Mathf.Sin(2f * Mathf.PI * 190f * t) * 0.3f) * env * amp;
        }
    }

    void AddHat(float[] buf, float tStart, float amp)
    {
        int s0 = (int)(tStart * SR);
        int len = (int)(0.05f * SR);
        for (int i = 0; i < len; i++)
        {
            int idx = s0 + i; if (idx >= buf.Length) break;
            float t = i / (float)SR;
            float n = Random.value * 2f - 1f;
            buf[idx] += n * Mathf.Exp(-t * 70f) * amp;
        }
    }

    float[] MakeBgmLoop()
    {
        float beat = 0.5f;          // 120 BPM
        float bar = beat * 4f;
        float total = bar * 4f;
        int n = (int)(SR * total);
        float[] buf = new float[n];

        float[] roots = { 110f, 87.31f, 130.81f, 98f }; // Am F C G
        float[][] chords =
        {
            new[] { 220f, 261.63f, 329.63f },
            new[] { 174.61f, 220f, 261.63f },
            new[] { 261.63f, 329.63f, 392f },
            new[] { 196f, 246.94f, 293.66f }
        };

        for (int b = 0; b < 4; b++)
        {
            float t0 = b * bar;
            float root = roots[b];
            for (int e = 0; e < 8; e++)
            {
                float f = root * ((e % 4 == 3) ? 1.5f : 1f);
                AddNote(buf, t0 + e * beat * 0.5f, beat * 0.45f, f, 0.20f, 0, 0.02f, 0.12f);
            }
            float[] ch = chords[b];
            for (int st = 0; st < 16; st++)
            {
                float f = ch[st % 3] * 2f;
                AddNote(buf, t0 + st * beat * 0.25f, 0.14f, f, 0.055f, 1, 0.005f, 0.08f);
            }
            for (int c = 0; c < 3; c++)
                AddNote(buf, t0, bar * 0.95f, ch[c], 0.03f, 2, 0.3f, 0.3f);
        }

        for (int i = 0; i < 16; i++)
        {
            float t = i * beat;
            if (i % 4 == 0 || i % 4 == 2) AddKick(buf, t, 0.5f);
            if (i % 4 == 1 || i % 4 == 3) AddSnare(buf, t, 0.2f);
            AddHat(buf, t, 0.07f);
            AddHat(buf, t + beat * 0.5f, 0.045f);
        }

        float max = 0.0001f;
        for (int i = 0; i < n; i++) max = Mathf.Max(max, Mathf.Abs(buf[i]));
        if (max > 0.95f) for (int i = 0; i < n; i++) buf[i] *= 0.95f / max;
        return buf;
    }

    AudioClip MakeClip(string name, float dur, int kind)
    {
        int len = (int)(dur * SR);
        float[] d = new float[len];
        for (int i = 0; i < len; i++)
        {
            float t = i / (float)SR;
            float u = t / dur;
            float v;
            if (kind == 0)
            {
                float f = Mathf.Lerp(900f, 220f, u);
                v = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-u * 5f) * 0.5f + (Random.value * 2f - 1f) * Mathf.Exp(-u * 12f) * 0.35f;
            }
            else if (kind == 1)
            {
                v = Mathf.Sin(2f * Mathf.PI * 520f * t) * Mathf.Exp(-u * 8f) * 0.5f;
            }
            else if (kind == 2)
            {
                float f = Mathf.Lerp(400f, 60f, u);
                v = Mathf.Sign(Mathf.Sin(2f * Mathf.PI * f * t)) * Mathf.Exp(-u * 3f) * 0.35f;
            }
            else if (kind == 3)
            {
                float f = Mathf.Lerp(160f, 900f, u);
                v = (Mathf.Sin(2f * Mathf.PI * f * t) + 0.4f * (Random.value * 2f - 1f)) * Mathf.Exp(-u * 2.5f) * 0.45f;
            }
            else if (kind == 5)
            {
                float f = Mathf.Lerp(600f, 1300f, u);
                v = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-u * 6f) * 0.4f;
            }
            else if (kind == 6)
            {
                float f = Mathf.Lerp(300f, 1400f, u);
                v = Mathf.Sin(2f * Mathf.PI * f * t) * Mathf.Exp(-u * 3f) * 0.4f + (Random.value * 2f - 1f) * Mathf.Exp(-u * 20f) * 0.15f;
            }
            else
            {
                v = Mathf.Sin(2f * Mathf.PI * 1200f * t) * Mathf.Exp(-u * 18f) * 0.4f;
            }
            d[i] = v;
        }
        AudioClip c = AudioClip.Create(name, len, 1, SR, false);
        c.SetData(d, 0);
        return c;
    }

    void PlaySfx(AudioClip c)
    {
        if (c == null || sfxSource == null) return;
        if (PlayerPrefs.GetInt("sfx", 1) == 0) return;
        sfxSource.PlayOneShot(c);
    }

    void AddTileSym(int i0, int j0, int wi, int wj, float h)
    {
        AddTileRect(i0, j0, wi, wj, h);
        AddTileRect(-i0 - wi, j0, wi, wj, h);
        AddTileRect(i0, -j0 - wj, wi, wj, h);
        AddTileRect(-i0 - wi, -j0 - wj, wi, wj, h);
    }

    void AddTileRect(int i0, int j0, int wi, int wj, float h)
    {
        AddWall(2f * i0 + wi, 2f * j0 + wj, 2f * wi, 2f * wj, h);
    }

    void AddWall(float cx, float cz, float w, float d, float h)
    {
        walls.Add(new Wall
        {
            minX = cx - w / 2f, maxX = cx + w / 2f,
            minZ = cz - d / 2f, maxZ = cz + d / 2f, h = h
        });

        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "Wall";
        go.transform.SetParent(arenaRoot, false);
        go.transform.localScale = new Vector3(w, h, d);
        go.transform.position = new Vector3(cx, h / 2f, cz);
        Material bm = Mat(Color.white);
        bm.mainTexture = brickTex;
        bm.mainTextureScale = new Vector2(Mathf.Max(0.5f, w / 2f), Mathf.Max(0.35f, h / 2f));
        bm.SetFloat("_Glossiness", 0.1f);
        go.GetComponent<Renderer>().material = bm;
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);

        // тёмная окантовка и розовая крышка, как у игрушечных кирпичных стен
        var trim = GameObject.CreatePrimitive(PrimitiveType.Cube);
        trim.name = "WallTrim";
        trim.transform.SetParent(arenaRoot, false);
        trim.transform.localScale = new Vector3(w + 0.16f, 0.07f, d + 0.16f);
        trim.transform.position = new Vector3(cx, h + 0.005f, cz);
        trim.GetComponent<Renderer>().material = Mat(new Color(0.2f, 0.09f, 0.15f));
        var tc = trim.GetComponent<Collider>();
        if (tc != null) Destroy(tc);

        var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cap.name = "WallCap";
        cap.transform.SetParent(arenaRoot, false);
        cap.transform.localScale = new Vector3(w + 0.08f, 0.16f, d + 0.08f);
        cap.transform.position = new Vector3(cx, h + 0.11f, cz);
        cap.GetComponent<Renderer>().material = Mat(new Color(0.93f, 0.58f, 0.7f));
        var cc = cap.GetComponent<Collider>();
        if (cc != null) Destroy(cc);
    }

    void AddBushSym(int i0, int j0, int wi, int wj)
    {
        AddBushCluster(i0, j0, wi, wj);
        AddBushCluster(-i0 - wi, j0, wi, wj);
        AddBushCluster(i0, -j0 - wj, wi, wj);
        AddBushCluster(-i0 - wi, -j0 - wj, wi, wj);
    }

    void AddBushCluster(int i0, int j0, int wi, int wj)
    {
        bushZones.Add(new BushZone { x = 2f * i0 + wi, z = 2f * j0 + wj, hw = wi, hd = wj });
        Color[] leaves =
        {
            new Color(0.17f, 0.47f, 0.27f),
            new Color(0.22f, 0.55f, 0.3f),
            new Color(0.29f, 0.64f, 0.35f)
        };
        Color[] petals = { new Color(0.62f, 0.36f, 0.86f), new Color(0.76f, 0.52f, 1f) };
        for (int ti = i0; ti < i0 + wi; ti++)
        {
            for (int tj = j0; tj < j0 + wj; tj++)
            {
                float tx = 2f * ti + 1f, tz = 2f * tj + 1f;
                for (int k = 0; k < 4; k++)
                {
                    float ox = (k == 0 || k == 2) ? -0.42f : 0.42f;
                    float oz = k < 2 ? -0.42f : 0.42f;
                    float sz = 0.8f + 0.08f * ((k + ti + tj) % 3);
                    AddBall(arenaRoot, "BushLeaf", new Vector3(tx + ox, 0.4f, tz + oz),
                        new Vector3(sz, sz * 0.8f, sz), leaves[((k + ti + tj) % 3 + 3) % 3]);
                }
                AddBall(arenaRoot, "BushLeaf", new Vector3(tx, 0.5f, tz),
                    new Vector3(0.86f, 0.66f, 0.86f), leaves[0]);
                for (int k = 0; k < 4; k++)
                {
                    float ox = Random.Range(-0.55f, 0.55f);
                    float oz = Random.Range(-0.55f, 0.55f);
                    float hgt = Random.Range(0.28f, 0.46f);
                    AddCone(arenaRoot, "BushFlower",
                        new Vector3(tx + ox, 0.78f + hgt * 0.5f, tz + oz),
                        new Vector3(0.17f, hgt, 0.17f), petals[k % 2], 0f, Random.Range(-16f, 16f));
                }
            }
        }
    }

    void AddWaterSym(int i0, int j0, int wi, int wj)
    {
        AddWaterCluster(i0, j0, wi, wj);
        AddWaterCluster(-i0 - wi, j0, wi, wj);
        AddWaterCluster(i0, -j0 - wj, wi, wj);
        AddWaterCluster(-i0 - wi, -j0 - wj, wi, wj);
    }

    void AddWaterCluster(int i0, int j0, int wi, int wj)
    {
        float w = wi * 2f, d = wj * 2f;
        float cx = 2f * i0 + w / 2f, cz = 2f * j0 + d / 2f;
        waters.Add(new Wall
        {
            minX = cx - w / 2f, maxX = cx + w / 2f,
            minZ = cz - d / 2f, maxZ = cz + d / 2f
        });
        var go = GameObject.CreatePrimitive(PrimitiveType.Plane);
        go.name = "Water";
        go.transform.SetParent(arenaRoot, false);
        go.transform.localScale = new Vector3(w / 10f, 1f, d / 10f);
        go.transform.position = new Vector3(cx, 0.025f, cz);
        go.GetComponent<Renderer>().material = waterMat;
        var c = go.GetComponent<Collider>();
        if (c != null) Destroy(c);
    }

    void AddSpawnRing(float x, float z, Color c)
    {
        var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "SpawnRing";
        ring.transform.SetParent(arenaRoot, false);
        ring.transform.localScale = new Vector3(4.4f, 0.004f, 4.4f);
        ring.transform.position = new Vector3(x, 0.015f, z);
        ring.GetComponent<Renderer>().material = Mat(new Color(c.r * 0.3f, c.g * 0.3f, c.b * 0.3f), true);
        var col = ring.GetComponent<Collider>();
        if (col != null) Destroy(col);
    }

    Texture2D MakeGroundTex()
    {
        const int S = 128;
        var t = new Texture2D(S, S, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Repeat;
        t.filterMode = FilterMode.Bilinear;
        Color light = new Color(0.9f, 0.855f, 0.6f);
        Color dark = new Color(0.68f, 0.84f, 0.64f);
        for (int y = 0; y < S; y++)
        {
            for (int x = 0; x < S; x++)
            {
                bool even = ((x / 64) + (y / 64)) % 2 == 0;
                Color c = even ? light : dark;
                // периодический шум без шва на границе тайла
                float n = (Mathf.Sin(x * 0.098f) * Mathf.Cos(y * 0.098f) + Mathf.Sin((x + y) * 0.049f)) * 0.018f;
                c = new Color(Mathf.Clamp01(c.r + n), Mathf.Clamp01(c.g + n), Mathf.Clamp01(c.b + n), 1f);
                // мелкие травинки
                if (((x * 37 + y * 91 + x * y * 13) % 173) == 0)
                    c = Color.Lerp(c, even ? new Color(0.84f, 0.8f, 0.52f) : new Color(0.6f, 0.78f, 0.56f), 0.5f);
                if (((x * 53 + y * 29 + x * y * 7) % 211) == 0)
                    c = Color.Lerp(c, new Color(0.98f, 0.97f, 0.9f), 0.55f);
                t.SetPixel(x, y, c);
            }
        }
        t.Apply();
        return t;
    }

    Texture2D MakeBrickTex()
    {
        const int S = 128;
        var t = new Texture2D(S, S, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Repeat;
        t.filterMode = FilterMode.Bilinear;
        Color top = new Color(0.94f, 0.57f, 0.69f);
        Color bot = new Color(0.83f, 0.42f, 0.56f);
        Color mortar = new Color(0.55f, 0.25f, 0.38f);
        for (int y = 0; y < S; y++)
        {
            for (int x = 0; x < S; x++)
            {
                int row = y / 32;
                int bx = (x + (row % 2) * 32) % 64;
                bool mortarPx = (y % 32) < 4 || bx < 4;
                Color c = mortar;
                if (!mortarPx)
                {
                    float g = (y % 32) / 32f;
                    c = Color.Lerp(bot, top, g);
                    int ly = y % 32;
                    if (ly > 26) c = Color.Lerp(c, new Color(1f, 0.8f, 0.86f), 0.35f);
                    else if (ly < 8) c *= 0.94f;
                }
                float n = (((x * 37 + y * 91) % 17) - 8) / 8f * 0.015f;
                t.SetPixel(x, y, new Color(Mathf.Clamp01(c.r + n), Mathf.Clamp01(c.g + n), Mathf.Clamp01(c.b + n), 1f));
            }
        }
        t.Apply();
        return t;
    }

    Texture2D MakeCrateTex()
    {
        const int S = 64;
        var t = new Texture2D(S, S, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < S; y++)
        {
            for (int x = 0; x < S; x++)
            {
                Color c = new Color(0.66f, 0.45f, 0.22f);
                int plank = y / 16;
                int off = (plank % 2) * 16;
                if ((x + off) % 32 < 3 || y % 16 < 3)
                    c = new Color(0.38f, 0.24f, 0.11f);
                else
                {
                    float g = 0.88f + 0.12f * Mathf.Sin(x * 0.4f + y * 0.9f + plank * 1.7f);
                    c = new Color(c.r * g, c.g * g, c.b * g);
                }
                if ((x < 6 || x > S - 7) && (y < 6 || y > S - 7))
                    c = new Color(0.5f, 0.52f, 0.56f);
                t.SetPixel(x, y, c);
            }
        }
        t.Apply();
        return t;
    }

    Texture2D MakeWaterTex()
    {
        const int S = 128;
        var t = new Texture2D(S, S, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Repeat;
        t.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < S; y++)
        {
            for (int x = 0; x < S; x++)
            {
                float n = (Mathf.Sin((x + y) * 0.1f) + Mathf.Sin((x - y) * 0.07f)) * 0.5f;
                Color c = Color.Lerp(new Color(0.04f, 0.55f, 0.88f), new Color(0.2f, 0.78f, 0.98f), 0.5f + n * 0.3f);
                bool dash = ((x + (y / 32) * 23) % 64) < 22 && (y % 32) >= 12 && (y % 32) <= 16;
                if (dash) c = Color.Lerp(c, Color.white, 0.85f);
                t.SetPixel(x, y, c);
            }
        }
        t.Apply();
        return t;
    }

    Texture2D MakeVignette()
    {
        const int S = 128;
        var t = new Texture2D(S, S, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < S; y++)
        {
            for (int x = 0; x < S; x++)
            {
                float nx = (x + 0.5f) / S * 2f - 1f;
                float ny = (y + 0.5f) / S * 2f - 1f;
                float d = Mathf.Sqrt(nx * nx + ny * ny);
                float a = Mathf.Clamp01((d - 0.55f) / 0.65f) * 0.3f;
                t.SetPixel(x, y, new Color(0f, 0f, 0f, a));
            }
        }
        t.Apply();
        return t;
    }

    void BuildArena()
    {
        arenaRoot = new GameObject("Arena").transform;
        brickTex = MakeBrickTex();
        crateTex = MakeCrateTex();
        waterTex = MakeWaterTex();
        waterMat = Mat(Color.white);
        waterMat.mainTexture = waterTex;
        waterMat.mainTextureScale = new Vector2(2f, 1f);
        waterMat.SetFloat("_Glossiness", 0.2f);

        var ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.SetParent(arenaRoot, false);
        ground.transform.localScale = new Vector3(4.4f, 1f, 4.4f);
        ground.transform.position = new Vector3(0f, 0f, 0f);
        Material gm = Mat(Color.white);
        gm.mainTexture = MakeGroundTex();
        gm.mainTextureScale = new Vector2(11f, 11f);
        gm.SetFloat("_Glossiness", 0.05f);
        ground.GetComponent<Renderer>().material = gm;
        var gc = ground.GetComponent<Collider>();
        if (gc != null) Destroy(gc);

        // внешние стены
        AddWall(0f, -ARENA_HALF - 0.5f, ARENA_HALF * 2f + 2f, 1f, 1.2f);
        AddWall(0f, ARENA_HALF + 0.5f, ARENA_HALF * 2f + 2f, 1f, 1.2f);
        AddWall(-ARENA_HALF - 0.5f, 0f, 1f, ARENA_HALF * 2f + 2f, 1.2f);
        AddWall(ARENA_HALF + 0.5f, 0f, 1f, ARENA_HALF * 2f + 2f, 1.2f);

        // внутренние стены: тайл 2×2, квадрант + зеркала по x и z (одинаковая высота — без стыков)
        AddTileSym(0, 0, 1, 1, 1.7f);    // центр
        AddTileSym(0, 5, 1, 1, 1.7f);    // сверху и снизу от центра
        AddTileSym(0, 8, 1, 1, 1.7f);    // у верхнего и нижнего края
        AddTileSym(2, 6, 3, 1, 1.7f);    // Т-образная: перекладина
        AddTileSym(3, 5, 1, 1, 1.7f);    // Т-образная: ножка
        AddTileSym(6, 6, 1, 2, 1.7f);    // Г-образная: длинная часть
        AddTileSym(7, 6, 1, 1, 1.7f);    // Г-образная: короткая часть
        AddTileSym(7, 8, 1, 1, 1.7f);    // квадрат у угла
        AddTileSym(9, 2, 1, 2, 1.7f);    // выступ у боковой стены

        // кусты с фиолетовыми цветами
        AddBushSym(4, 8, 2, 1);
        AddBushSym(7, 2, 1, 2);
        AddBushSym(1, 3, 1, 1);

        // вода: блокирует проход бойцам, но не снарядам
        AddWaterSym(1, 8, 2, 1);

        AddSpawnRing(-17f, 17f, new Color(0.25f, 0.84f, 0.78f));
        AddSpawnRing(17f, -17f, new Color(1f, 0.29f, 0.36f));

        // горячая зона (видна только в режиме «Горячая зона»)
        var zv = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        zv.name = "HotZone";
        zv.transform.SetParent(arenaRoot, false);
        zv.transform.localScale = new Vector3(ZONE_R * 2f, 0.006f, ZONE_R * 2f);
        zv.transform.position = new Vector3(ZONE_X, 0.012f, ZONE_Z);
        zv.GetComponent<Renderer>().material = Mat(new Color(0.85f, 0.35f, 0.1f), true);
        var zc = zv.GetComponent<Collider>();
        if (zc != null) Destroy(zc);
        zoneVisual = zv;
        zv.SetActive(false);
    }

    /* ============================================================ collisions */

    bool PointInWall(float x, float z, float r)
    {
        for (int i = 0; i < walls.Count; i++)
        {
            var w = walls[i];
            if (x > w.minX - r && x < w.maxX + r && z > w.minZ - r && z < w.maxZ + r) return true;
        }
        return false;
    }

    bool Collides(float x, float z, float r)
    {
        if (Mathf.Abs(x) > ARENA_HALF - r || Mathf.Abs(z) > ARENA_HALF - r) return true;
        if (PointInWall(x, z, r)) return true;
        for (int i = 0; i < waters.Count; i++)
        {
            Wall w = waters[i];
            if (x > w.minX - r && x < w.maxX + r && z > w.minZ - r && z < w.maxZ + r) return true;
        }
        return false;
    }

    void MoveEntity(Unit e, float dx, float dz)
    {
        const float r = 0.45f;
        if (!Collides(e.x + dx, e.z, r) && !PointInCrate(e.x + dx, e.z, r)) e.x += dx;
        if (!Collides(e.x, e.z + dz, r) && !PointInCrate(e.x, e.z + dz, r)) e.z += dz;
        e.x = Mathf.Clamp(e.x, -ARENA_HALF + 0.5f, ARENA_HALF - 0.5f);
        e.z = Mathf.Clamp(e.z, -ARENA_HALF + 0.5f, ARENA_HALF - 0.5f);
    }

    static bool SegRect(float x1, float z1, float x2, float z2, float minX, float minZ, float maxX, float maxZ)
    {
        float t0 = 0f, t1 = 1f;
        float dx = x2 - x1, dz = z2 - z1;
        float[] p = { -dx, dx, -dz, dz };
        float[] q = { x1 - minX, maxX - x1, z1 - minZ, maxZ - z1 };
        for (int i = 0; i < 4; i++)
        {
            if (Mathf.Abs(p[i]) < 1e-9f)
            {
                if (q[i] < 0f) return false;
            }
            else
            {
                float r = q[i] / p[i];
                if (p[i] < 0f) { if (r > t1) return false; if (r > t0) t0 = r; }
                else { if (r < t0) return false; if (r < t1) t1 = r; }
            }
        }
        return true;
    }

    bool HasLOS(float x1, float z1, float x2, float z2)
    {
        for (int i = 0; i < walls.Count; i++)
        {
            var w = walls[i];
            if (SegRect(x1, z1, x2, z2, w.minX, w.minZ, w.maxX, w.maxZ)) return false;
        }
        return true;
    }

    /* ============================================================ navigation */

    void BuildNavGrid()
    {
        for (int cz = 0; cz < NAV_N; cz++)
        {
            for (int cx = 0; cx < NAV_N; cx++)
            {
                float x = -ARENA_HALF + cx + 0.5f;
                float z = -ARENA_HALF + cz + 0.5f;
                navBlocked[cz, cx] = Collides(x, z, 0.55f);
            }
        }
    }

    int NavIndex(float x, float z)
    {
        int cx = Mathf.FloorToInt(x + ARENA_HALF);
        int cz = Mathf.FloorToInt(z + ARENA_HALF);
        if (cx < 0 || cz < 0 || cx >= NAV_N || cz >= NAV_N) return -1;
        return cz * NAV_N + cx;
    }

    Vector2 NavCenter(int idx)
    {
        int cx = idx % NAV_N, cz = idx / NAV_N;
        return new Vector2(-ARENA_HALF + cx + 0.5f, -ARENA_HALF + cz + 0.5f);
    }

    int NearestFreeCell(int idx)
    {
        int cx = idx % NAV_N, cz = idx / NAV_N;
        for (int r = 1; r <= 6; r++)
        {
            for (int dz = -r; dz <= r; dz++)
            {
                for (int dx = -r; dx <= r; dx++)
                {
                    if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dz)) != r) continue;
                    int nx = cx + dx, nz = cz + dz;
                    if (nx < 0 || nz < 0 || nx >= NAV_N || nz >= NAV_N) continue;
                    if (!navBlocked[nz, nx]) return nz * NAV_N + nx;
                }
            }
        }
        return -1;
    }

    List<Vector2> FindPath(float sx, float sz, float tx, float tz)
    {
        int start = NavIndex(sx, sz);
        int goal = NavIndex(tx, tz);
        if (start < 0 || goal < 0) return null;
        if (navBlocked[start / NAV_N, start % NAV_N]) start = NearestFreeCell(start);
        if (navBlocked[goal / NAV_N, goal % NAV_N]) goal = NearestFreeCell(goal);
        if (start < 0 || goal < 0) return null;
        if (start == goal) return new List<Vector2> { new Vector2(tx, tz) };

        int total = NAV_N * NAV_N;
        float[] gScore = new float[total];
        float[] fScore = new float[total];
        int[] parent = new int[total];
        bool[] closed = new bool[total];
        for (int i = 0; i < total; i++) { gScore[i] = float.MaxValue; fScore[i] = float.MaxValue; parent[i] = -1; }

        List<int> open = new List<int>();
        gScore[start] = 0f;
        fScore[start] = Heuristic(start, goal);
        open.Add(start);

        while (open.Count > 0)
        {
            int bi = 0;
            for (int i = 1; i < open.Count; i++) if (fScore[open[i]] < fScore[open[bi]]) bi = i;
            int cur = open[bi];
            open.RemoveAt(bi);
            if (cur == goal) break;
            if (closed[cur]) continue;
            closed[cur] = true;

            int cx = cur % NAV_N, cz = cur / NAV_N;
            for (int dz = -1; dz <= 1; dz++)
            {
                for (int dx = -1; dx <= 1; dx++)
                {
                    if (dx == 0 && dz == 0) continue;
                    int nx = cx + dx, nz = cz + dz;
                    if (nx < 0 || nz < 0 || nx >= NAV_N || nz >= NAV_N) continue;
                    int ni = nz * NAV_N + nx;
                    if (navBlocked[nz, nx] || closed[ni]) continue;
                    if (dx != 0 && dz != 0)
                    {
                        if (navBlocked[cz, nx] || navBlocked[nz, cx]) continue;
                    }
                    float ng = gScore[cur] + ((dx != 0 && dz != 0) ? 1.4142f : 1f);
                    if (ng < gScore[ni])
                    {
                        gScore[ni] = ng;
                        fScore[ni] = ng + Heuristic(ni, goal);
                        parent[ni] = cur;
                        open.Add(ni);
                    }
                }
            }
        }

        if (gScore[goal] == float.MaxValue) return null;

        List<Vector2> path = new List<Vector2>();
        int c = goal;
        while (c != -1 && c != start)
        {
            path.Add(NavCenter(c));
            c = parent[c];
        }
        path.Reverse();
        if (path.Count > 0) path[path.Count - 1] = new Vector2(tx, tz);
        return path;
    }

    float Heuristic(int a, int goal)
    {
        int ax = a % NAV_N, az = a / NAV_N;
        int bx = goal % NAV_N, bz = goal / NAV_N;
        return Mathf.Max(Mathf.Abs(ax - bx), Mathf.Abs(az - bz));
    }

    /* ============================================================ match */

    void Cleanup()
    {
        foreach (var u in units) if (u.go != null) Destroy(u.go);
        foreach (var p in projectiles) if (p.go != null) Destroy(p.go);
        foreach (var f in effects) if (f.go != null) Destroy(f.go);
        foreach (var pt in particles) if (pt.go != null) Destroy(pt.go);
        foreach (var g in gemsOnField) if (g.go != null) Destroy(g.go);
        foreach (var cr in crates) if (cr != null && cr.go != null) Destroy(cr.go);
        foreach (var cp in cubePickups) if (cp.go != null) Destroy(cp.go);
        units.Clear();
        projectiles.Clear();
        effects.Clear();
        particles.Clear();
        gemsOnField.Clear();
        crates.Clear();
        cubePickups.Clear();
    }

    Unit CreateUnit(string key, int team, Vector2 pos, bool isPlayer)
    {
        BrawlerDef def = GetDef(key);
        float power = isPlayer ? PowerOf(key) : 1f;
        Unit u = new Unit
        {
            def = def, team = team, isPlayer = isPlayer,
            x = pos.x, z = pos.y, hp = def.hp * power, maxHp = def.hp * power, baseMaxHp = def.hp * power,
            spawnX = pos.x, spawnZ = pos.y,
            power = power,
            strafeDir = Random.value < 0.5f ? 1f : -1f,
            strafeTimer = Random.Range(0.5f, 2.5f),
            botShootTimer = Random.Range(0.3f, 1.2f),
            gadgetCharges = 3
        };
        u.go = CreateUnitVisual(def, team);
        u.go.transform.position = new Vector3(u.x, 0f, u.z);
        u.legL = u.go.transform.Find("LegL");
        u.legR = u.go.transform.Find("LegR");
        u.armL = u.go.transform.Find("ArmL");
        u.armR = u.go.transform.Find("ArmR");
        units.Add(u);
        return u;
    }

    Mesh BuildLathe(List<float> ys, List<float> rs, int seg)
    {
        int rings = ys.Count;
        var verts = new List<Vector3>();
        var tris = new List<int>();
        for (int j = 0; j < rings; j++)
        {
            for (int i = 0; i < seg; i++)
            {
                float a = Mathf.PI * 2f * i / seg;
                verts.Add(new Vector3(Mathf.Cos(a) * rs[j], ys[j], Mathf.Sin(a) * rs[j]));
            }
        }
        for (int j = 0; j < rings - 1; j++)
        {
            for (int i = 0; i < seg; i++)
            {
                int a0 = j * seg + i;
                int a1 = j * seg + (i + 1) % seg;
                int b0 = (j + 1) * seg + i;
                int b1 = (j + 1) * seg + (i + 1) % seg;
                tris.Add(a0); tris.Add(b1); tris.Add(a1);
                tris.Add(a0); tris.Add(b0); tris.Add(b1);
            }
        }
        var m = new Mesh();
        m.SetVertices(verts);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    Mesh GetSphereMesh()
    {
        if (sphereMesh != null) return sphereMesh;
        const int seg = 20, rings = 14;
        var ys = new List<float>();
        var rs = new List<float>();
        for (int j = 0; j <= rings; j++)
        {
            float lat = Mathf.PI * ((float)j / rings - 0.5f);
            ys.Add(Mathf.Sin(lat) * 0.5f);
            rs.Add(Mathf.Cos(lat) * 0.5f);
        }
        sphereMesh = BuildLathe(ys, rs, seg);
        return sphereMesh;
    }

    Mesh GetCapsuleMesh()
    {
        if (capsuleMesh != null) return capsuleMesh;
        const int capSteps = 6;
        const float halfCyl = 0.55f;
        var ys = new List<float>();
        var rs = new List<float>();
        for (int i = 0; i <= capSteps; i++)
        {
            float t = Mathf.PI * 0.5f * i / capSteps;
            ys.Add(-halfCyl - Mathf.Cos(t));
            rs.Add(Mathf.Sin(t));
        }
        ys.Add(halfCyl); rs.Add(1f);
        for (int i = 1; i <= capSteps; i++)
        {
            float t = Mathf.PI * 0.5f * i / capSteps;
            ys.Add(halfCyl + Mathf.Sin(t));
            rs.Add(Mathf.Cos(t));
        }
        capsuleMesh = BuildLathe(ys, rs, 14);
        return capsuleMesh;
    }

    Mesh GetConeMesh()
    {
        if (coneMesh != null) return coneMesh;
        var ys = new List<float> { 0f, 0.1f, 0.3f, 0.55f, 0.78f, 0.92f, 1f };
        var rs = new List<float> { 1f, 1f, 0.9f, 0.72f, 0.48f, 0.25f, 0f };
        coneMesh = BuildLathe(ys, rs, 12);
        return coneMesh;
    }

    GameObject AddCone(Transform parent, string name, Vector3 pos, Vector3 scale, Color c, float rotX = 0f, float rotZ = 0f, float rotY = 0f, bool emissive = false)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.transform.localRotation = Quaternion.Euler(rotX, rotY, rotZ);
        go.AddComponent<MeshFilter>().sharedMesh = GetConeMesh();
        go.AddComponent<MeshRenderer>().material = Mat(c, emissive);
        return go;
    }

    GameObject AddBox(Transform parent, string name, Vector3 pos, Vector3 scale, Color c, float rotX = 0f, float rotZ = 0f, float rotY = 0f, bool emissive = false)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.transform.localRotation = Quaternion.Euler(rotX, rotY, rotZ);
        go.GetComponent<Renderer>().material = Mat(c, emissive);
        return go;
    }

    GameObject AddBall(Transform parent, string name, Vector3 pos, Vector3 scale, Color c, bool emissive = false)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = GetSphereMesh();
        go.AddComponent<MeshRenderer>().material = Mat(c, emissive);
        return go;
    }

    GameObject AddCapsulePart(Transform parent, string name, Vector3 pos, Vector3 scale, Color c, bool emissive = false, float rotZ = 0f, float rotX = 0f)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.transform.localRotation = Quaternion.Euler(rotX, 0f, rotZ);
        go.AddComponent<MeshFilter>().sharedMesh = GetCapsuleMesh();
        go.AddComponent<MeshRenderer>().material = Mat(c, emissive);
        return go;
    }

    Mesh SmoothMesh(Mesh src, float k)
    {
        if (src == null || !src.isReadable) return src;
        Mesh cached;
        if (smoothedMeshes.TryGetValue(src, out cached)) return cached;

        Mesh m = Instantiate(src);
        Vector3[] v = m.vertices;
        int[] t = m.triangles;
        Vector3[] sum = new Vector3[v.Length];
        int[] cnt = new int[v.Length];
        for (int i = 0; i < t.Length; i += 3)
        {
            int a = t[i], b = t[i + 1], c = t[i + 2];
            sum[a] += v[b] + v[c]; cnt[a] += 2;
            sum[b] += v[a] + v[c]; cnt[b] += 2;
            sum[c] += v[a] + v[b]; cnt[c] += 2;
        }
        for (int i = 0; i < v.Length; i++)
        {
            if (cnt[i] == 0) continue;
            v[i] = Vector3.Lerp(v[i], sum[i] / cnt[i], k);
        }
        m.vertices = v;
        m.RecalculateNormals();
        m.RecalculateBounds();
        smoothedMeshes[src] = m;
        return m;
    }

    void SmoothPhantomMeshes(GameObject mdl)
    {
        foreach (var mf in mdl.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.sharedMesh != null)
                mf.sharedMesh = SmoothMesh(mf.sharedMesh, 0.32f);
        }
    }

    void BuildPhantomModel(GameObject root, int team, SkinDef skin, Color bodyC, Color teamC, bool defaultSkin)
    {
        var mdl = Instantiate(shadowPrefab, root.transform);
        mdl.name = "ShadowModel";
        mdl.transform.localPosition = Vector3.zero;
        mdl.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        mdl.transform.localScale = Vector3.one * 0.95f;

        foreach (var r in mdl.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.materials;
            for (int i = 0; i < mats.Length; i++)
            {
                string n = mats[i].name.ToLowerInvariant();

                float smooth = 0.34f;
                if (n.Contains("hair")) smooth = 0.46f;
                else if (n.Contains("eye") || n.Contains("white")) smooth = 0.5f;
                else if (n.Contains("skin")) smooth = 0.24f;
                else if (n.Contains("black") || n.Contains("dark")) smooth = 0.32f;
                else if (n.Contains("grey")) smooth = 0.4f;
                if (mats[i].HasProperty("_Glossiness")) mats[i].SetFloat("_Glossiness", smooth);
                if (mats[i].HasProperty("_Metallic")) mats[i].SetFloat("_Metallic", 0f);

                // для классического скина оставляем родные цвета модели
                if (defaultSkin) continue;

                bool isHair = n.Contains("hair");
                bool isBody = n.Contains("purple") || n.Contains("bright") || n.Contains("lav");
                if (!isHair && !isBody) continue;
                Color c;
                if (n.Contains("hairhi")) c = bodyC;
                else if (n.Contains("hair2")) c = new Color(bodyC.r * 0.72f, bodyC.g * 0.72f, bodyC.b * 0.72f);
                else if (isHair) c = new Color(bodyC.r * 0.5f, bodyC.g * 0.5f, bodyC.b * 0.5f + 0.06f);
                else if (n.Contains("lav")) c = Color.Lerp(bodyC, Color.white, 0.32f);
                else if (n.Contains("purple")) c = new Color(bodyC.r * 0.85f, bodyC.g * 0.85f, bodyC.b * 0.85f);
                else c = bodyC;
                mats[i].color = c;
                if (mats[i].HasProperty("_EmissionColor"))
                {
                    if (skin.emissive)
                    {
                        mats[i].EnableKeyword("_EMISSION");
                        mats[i].SetColor("_EmissionColor", c * 1.8f);
                    }
                    else
                    {
                        mats[i].DisableKeyword("_EMISSION");
                        mats[i].SetColor("_EmissionColor", Color.black);
                    }
                }
            }
            r.materials = mats;
        }

        var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "Ring";
        ring.transform.SetParent(root.transform, false);
        ring.transform.localScale = new Vector3(1.2f, 0.02f, 1.2f);
        ring.transform.localPosition = new Vector3(0f, 0.03f, 0f);
        ring.GetComponent<Renderer>().material = Mat(teamC);

        foreach (var c in root.GetComponentsInChildren<Collider>()) Destroy(c);
    }

    void AddSpikyHair(Transform root, Color dark, Color hi)
    {
        AddBall(root, "HairBase", new Vector3(0f, 2.3f, -0.06f), new Vector3(1.0f, 0.52f, 0.94f), dark);
        AddCone(root, "Spike1", new Vector3(-0.46f, 2.4f, -0.1f), new Vector3(0.3f, 0.52f, 0.3f), hi, 0f, 32f);
        AddCone(root, "Spike2", new Vector3(-0.2f, 2.48f, 0.08f), new Vector3(0.32f, 0.62f, 0.32f), hi, 12f, 12f);
        AddCone(root, "Spike3", new Vector3(0.14f, 2.5f, -0.04f), new Vector3(0.3f, 0.58f, 0.3f), dark, -8f, -10f);
        AddCone(root, "Spike4", new Vector3(0.42f, 2.4f, -0.1f), new Vector3(0.28f, 0.5f, 0.28f), hi, 0f, -34f);
        AddCone(root, "Spike5", new Vector3(-0.56f, 2.2f, 0f), new Vector3(0.26f, 0.44f, 0.26f), dark, 0f, 58f);
        AddCone(root, "Spike6", new Vector3(0.56f, 2.2f, 0f), new Vector3(0.26f, 0.44f, 0.26f), dark, 0f, -58f);
        AddBall(root, "Fringe", new Vector3(-0.06f, 2.38f, 0.32f), new Vector3(0.86f, 0.22f, 0.38f), dark);
    }

    void BuildChibi(GameObject rootObj, BrawlerDef def, SkinDef skin, Color bodyC, Color teamC)
    {
        Transform root = rootObj.transform;
        Color skinC = new Color(0.96f, 0.75f, 0.62f);
        Color skinD = new Color(0.9f, 0.68f, 0.56f);
        Color pantsC = new Color(0.11f, 0.12f, 0.2f);
        Color darkC = new Color(0.08f, 0.09f, 0.15f);
        Color soleC = new Color(0.9f, 0.92f, 0.98f);
        Color hairC = new Color(bodyC.r * 0.5f, bodyC.g * 0.5f, bodyC.b * 0.5f + 0.06f);
        Color hairHi = bodyC;
        Color lightC = Color.Lerp(bodyC, Color.white, 0.35f);

        // одежда под скин
        if (skin.id == "gold") { pantsC = new Color(0.33f, 0.12f, 0.16f); darkC = new Color(0.25f, 0.09f, 0.12f); soleC = new Color(0.95f, 0.8f, 0.35f); }
        else if (skin.id == "neon") { pantsC = new Color(0.04f, 0.07f, 0.12f); darkC = new Color(0.02f, 0.04f, 0.08f); soleC = new Color(0.2f, 0.95f, 1f); }
        else if (skin.id == "flame") { pantsC = new Color(0.1f, 0.07f, 0.07f); darkC = new Color(0.08f, 0.05f, 0.05f); soleC = new Color(1f, 0.5f, 0.15f); }
        else if (skin.id == "ice") { pantsC = new Color(0.72f, 0.86f, 0.96f); darkC = new Color(0.4f, 0.6f, 0.78f); soleC = new Color(0.95f, 0.99f, 1f); }
        else if (skin.id == "storm") { pantsC = new Color(0.15f, 0.11f, 0.26f); darkC = new Color(0.1f, 0.07f, 0.18f); soleC = new Color(1f, 0.88f, 0.3f); }

        // ноги с кедами: пивот в бедре
        for (int sgn = -1; sgn <= 1; sgn += 2)
        {
            var pivot = new GameObject(sgn < 0 ? "LegL" : "LegR").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = new Vector3(0.19f * sgn, 0.8f, 0f);
            AddCapsulePart(pivot, "LegMesh", new Vector3(0f, -0.26f, 0f), new Vector3(0.13f, 0.2f, 0.13f), pantsC);
            AddBall(pivot, "Boot", new Vector3(0f, -0.54f, 0.06f), new Vector3(0.34f, 0.28f, 0.5f), bodyC, skin.emissive);
            AddBox(pivot, "Sole", new Vector3(0f, -0.66f, 0.08f), new Vector3(0.36f, 0.08f, 0.56f), soleC);
            AddBall(pivot, "BootCuff", new Vector3(0f, -0.43f, 0.02f), new Vector3(0.32f, 0.12f, 0.32f), darkC);
            AddBox(pivot, "Laces", new Vector3(0f, -0.44f, 0.3f), new Vector3(0.16f, 0.06f, 0.1f), soleC);
        }

        // таз, куртка, капюшон, воротник, пояс, молния, нашивки
        AddBall(root, "Hips", new Vector3(0f, 0.92f, 0f), new Vector3(0.72f, 0.42f, 0.58f), pantsC);
        AddBall(root, "Body", new Vector3(0f, 1.26f, 0f), new Vector3(0.92f, 0.86f, 0.76f), bodyC, skin.emissive);
        AddBall(root, "Hood", new Vector3(0f, 1.52f, -0.34f), new Vector3(0.86f, 0.52f, 0.44f), new Color(bodyC.r * 0.82f, bodyC.g * 0.82f, bodyC.b * 0.82f));
        AddBall(root, "Collar", new Vector3(0f, 1.57f, 0.02f), new Vector3(0.8f, 0.26f, 0.68f), lightC);
        AddBall(root, "Belt", new Vector3(0f, 0.94f, 0f), new Vector3(0.8f, 0.13f, 0.62f), darkC);
        AddBox(root, "Buckle", new Vector3(0f, 0.94f, 0.4f), new Vector3(0.2f, 0.16f, 0.1f), new Color(0.74f, 0.76f, 0.84f));
        AddBox(root, "Zipper", new Vector3(0f, 1.28f, 0.41f), new Vector3(0.05f, 0.5f, 0.05f), new Color(0.78f, 0.8f, 0.88f));
        AddBox(root, "PatchA", new Vector3(-0.16f, 1.38f, 0.4f), new Vector3(0.2f, 0.06f, 0.05f), new Color(0.93f, 0.94f, 0.98f), 0f, 45f);
        AddBox(root, "PatchB", new Vector3(-0.16f, 1.38f, 0.4f), new Vector3(0.2f, 0.06f, 0.05f), new Color(0.93f, 0.94f, 0.98f), 0f, -45f);

        // руки с перчатками: пивот в плече
        for (int sgn = -1; sgn <= 1; sgn += 2)
        {
            var pivot = new GameObject(sgn < 0 ? "ArmL" : "ArmR").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = new Vector3(0.46f * sgn, 1.5f, 0f);
            pivot.localRotation = Quaternion.Euler(0f, 0f, -14f * sgn);
            AddCapsulePart(pivot, "ArmMesh", new Vector3(0.04f * sgn, -0.3f, 0f), new Vector3(0.115f, 0.19f, 0.115f), bodyC, skin.emissive);
            AddBall(pivot, "Cuff", new Vector3(0.05f * sgn, -0.47f, 0f), new Vector3(0.27f, 0.12f, 0.27f), lightC);
            AddBall(pivot, "Hand", new Vector3(0.07f * sgn, -0.6f, 0.02f), new Vector3(0.24f, 0.22f, 0.24f), skinC);
        }

        // голова, уши, нос, рот
        AddBall(root, "Head", new Vector3(0f, 1.98f, 0f), new Vector3(0.94f, 0.86f, 0.9f), skinC);
        AddBall(root, "EarL", new Vector3(-0.46f, 1.96f, 0f), new Vector3(0.18f, 0.22f, 0.16f), skinD);
        AddBall(root, "EarR", new Vector3(0.46f, 1.96f, 0f), new Vector3(0.18f, 0.22f, 0.16f), skinD);
        AddBall(root, "Nose", new Vector3(0f, 1.9f, 0.46f), new Vector3(0.14f, 0.13f, 0.13f), skinD);
        AddBall(root, "Mouth", new Vector3(0f, 1.79f, 0.41f), new Vector3(0.26f, 0.07f, 0.09f), new Color(0.5f, 0.28f, 0.26f));

        // большие глаза: белки, зрачки («Visor»/«Visor2» — цвет от скина), брови
        AddBall(root, "EyeL", new Vector3(-0.2f, 2.03f, 0.42f), new Vector3(0.28f, 0.32f, 0.16f), new Color(0.97f, 0.97f, 1f));
        AddBall(root, "EyeR", new Vector3(0.2f, 2.03f, 0.42f), new Vector3(0.28f, 0.32f, 0.16f), new Color(0.97f, 0.97f, 1f));
        AddBall(root, "Visor", new Vector3(-0.2f, 2.01f, 0.5f), new Vector3(0.15f, 0.2f, 0.1f), skin.visor, false);
        AddBall(root, "Visor2", new Vector3(0.2f, 2.01f, 0.5f), new Vector3(0.15f, 0.2f, 0.1f), skin.visor, false);
        AddBox(root, "BrowL", new Vector3(-0.2f, 2.23f, 0.4f), new Vector3(0.3f, 0.07f, 0.1f), hairC, 0f, -14f);
        AddBox(root, "BrowR", new Vector3(0.2f, 2.23f, 0.4f), new Vector3(0.3f, 0.07f, 0.1f), hairC, 0f, 14f);

        Color gunC = new Color(0.12f, 0.15f, 0.22f);

        if (def.key == "blitz")
        {
            AddSpikyHair(root, hairC, hairHi);
            for (int sgn = -1; sgn <= 1; sgn += 2)
                AddBall(root, "Pad", new Vector3(0.54f * sgn, 1.62f, 0f), new Vector3(0.5f, 0.38f, 0.5f), new Color(0.72f, 0.76f, 0.84f), skin.emissive);
            AddCapsulePart(root, "Gun", new Vector3(0.36f, 1.02f, 0.62f), new Vector3(0.08f, 0.26f, 0.08f), gunC, false, 0f, 90f);
            AddCapsulePart(root, "Gun2", new Vector3(0.52f, 1.02f, 0.62f), new Vector3(0.08f, 0.26f, 0.08f), gunC, false, 0f, 90f);
            AddBall(root, "GunGrip", new Vector3(0.44f, 0.94f, 0.2f), new Vector3(0.28f, 0.2f, 0.34f), new Color(0.16f, 0.12f, 0.1f));
        }
        else if (def.key == "vector")
        {
            AddSpikyHair(root, hairC, hairHi);
            AddBall(root, "Cap", new Vector3(0f, 2.42f, 0f), new Vector3(1.0f, 0.34f, 0.96f), bodyC, skin.emissive);
            AddBall(root, "Brim", new Vector3(0f, 2.34f, 0.44f), new Vector3(0.78f, 0.1f, 0.54f), bodyC, skin.emissive);
            AddBall(root, "Scarf", new Vector3(0f, 1.62f, 0f), new Vector3(0.82f, 0.22f, 0.72f), teamC, true);
            AddCapsulePart(root, "Gun", new Vector3(0.5f, 1.02f, 0.62f), new Vector3(0.06f, 0.32f, 0.06f), gunC, false, 0f, 90f);
            AddBall(root, "Scope", new Vector3(0.5f, 1.16f, 0.34f), new Vector3(0.16f, 0.14f, 0.26f), new Color(0.2f, 0.55f, 0.48f), true);
            AddBall(root, "GunGrip", new Vector3(0.5f, 0.92f, 0.22f), new Vector3(0.2f, 0.18f, 0.3f), new Color(0.16f, 0.12f, 0.1f));
        }
        else if (def.key == "beam")
        {
            AddBall(root, "Hood", new Vector3(0f, 2.02f, -0.2f), new Vector3(1.04f, 0.94f, 0.96f), new Color(0.1f, 0.09f, 0.2f), skin.emissive);
            AddBall(root, "Cloak", new Vector3(0f, 1.28f, -0.32f), new Vector3(0.86f, 0.96f, 0.42f), new Color(0.09f, 0.08f, 0.18f));
            AddCapsulePart(root, "Antenna", new Vector3(0.26f, 2.56f, -0.05f), new Vector3(0.03f, 0.14f, 0.03f), new Color(0.9f, 0.85f, 1f), true);
            AddBall(root, "AntTip", new Vector3(0.26f, 2.76f, -0.05f), new Vector3(0.13f, 0.13f, 0.13f), new Color(0.9f, 0.3f, 1f), true);
            AddCapsulePart(root, "Gun", new Vector3(0.5f, 1.02f, 0.68f), new Vector3(0.055f, 0.46f, 0.055f), gunC, false, 0f, 90f);
            AddBall(root, "Scope", new Vector3(0.5f, 1.16f, 0.5f), new Vector3(0.16f, 0.14f, 0.34f), new Color(0.75f, 0.55f, 1f), true);
        }
        else if (def.key == "tank")
        {
            AddBall(root, "Helmet", new Vector3(0f, 2.32f, -0.02f), new Vector3(1.12f, 0.56f, 1.04f), new Color(0.7f, 0.74f, 0.82f), skin.emissive);
            AddCone(root, "HornL", new Vector3(-0.42f, 2.54f, 0f), new Vector3(0.16f, 0.32f, 0.16f), new Color(0.92f, 0.88f, 0.82f), 0f, 26f);
            AddCone(root, "HornR", new Vector3(0.42f, 2.54f, 0f), new Vector3(0.16f, 0.32f, 0.16f), new Color(0.92f, 0.88f, 0.82f), 0f, -26f);
            for (int sgn = -1; sgn <= 1; sgn += 2)
                AddBall(root, "Pad", new Vector3(0.6f * sgn, 1.66f, 0f), new Vector3(0.62f, 0.46f, 0.58f), new Color(0.62f, 0.66f, 0.76f), skin.emissive);
            AddBall(root, "Chest", new Vector3(0f, 1.4f, 0.2f), new Vector3(0.62f, 0.52f, 0.34f), new Color(0.55f, 0.6f, 0.7f), skin.emissive);
            AddCapsulePart(root, "Gun", new Vector3(0.5f, 1.0f, 0.58f), new Vector3(0.14f, 0.3f, 0.14f), new Color(0.1f, 0.12f, 0.16f), false, 0f, 90f);
            AddBall(root, "Muzzle", new Vector3(0.5f, 1.0f, 0.96f), new Vector3(0.3f, 0.3f, 0.2f), new Color(0.1f, 0.12f, 0.16f));
        }
        else if (def.key == "bomber")
        {
            AddSpikyHair(root, hairC, hairHi);
            AddBall(root, "Cap", new Vector3(0f, 2.42f, 0f), new Vector3(0.98f, 0.34f, 0.94f), bodyC, skin.emissive);
            AddBall(root, "Brim", new Vector3(0f, 2.34f, 0.44f), new Vector3(0.78f, 0.1f, 0.54f), bodyC, skin.emissive);
            AddBall(root, "Bag", new Vector3(-0.5f, 0.95f, 0f), new Vector3(0.36f, 0.36f, 0.3f), new Color(0.45f, 0.32f, 0.18f));
            AddBall(root, "Drum", new Vector3(0.4f, 0.98f, 0.42f), new Vector3(0.34f, 0.34f, 0.34f), new Color(0.2f, 0.24f, 0.3f));
            AddCapsulePart(root, "Gun", new Vector3(0.46f, 1.06f, 0.62f), new Vector3(0.09f, 0.24f, 0.09f), gunC, false, 0f, 82f);
        }
        else
        {
            AddSpikyHair(root, new Color(0.85f, 0.8f, 0.95f), new Color(0.95f, 0.92f, 1f));
            AddBall(root, "Cap", new Vector3(0f, 2.42f, 0f), new Vector3(0.92f, 0.3f, 0.88f), new Color(0.92f, 0.95f, 0.98f));
            AddBox(root, "CapCrossA", new Vector3(0f, 2.52f, 0.3f), new Vector3(0.26f, 0.08f, 0.06f), new Color(0.25f, 0.8f, 0.45f), 0f, 0f, 0f, true);
            AddBox(root, "CapCrossB", new Vector3(0f, 2.52f, 0.3f), new Vector3(0.08f, 0.26f, 0.06f), new Color(0.25f, 0.8f, 0.45f), 0f, 0f, 0f, true);
            AddBox(root, "CrossA", new Vector3(0f, 1.44f, 0.42f), new Vector3(0.26f, 0.08f, 0.06f), new Color(0.95f, 0.97f, 1f), 0f, 0f, 0f, true);
            AddBox(root, "CrossB", new Vector3(0f, 1.44f, 0.42f), new Vector3(0.08f, 0.26f, 0.06f), new Color(0.95f, 0.97f, 1f), 0f, 0f, 0f, true);
            AddBall(root, "Pack", new Vector3(0f, 1.3f, -0.42f), new Vector3(0.66f, 0.7f, 0.34f), new Color(0.85f, 0.9f, 0.94f));
            AddCapsulePart(root, "Gun", new Vector3(0.48f, 1.02f, 0.4f), new Vector3(0.06f, 0.2f, 0.06f), new Color(0.85f, 0.92f, 0.95f), false, 0f, 90f);
            AddBall(root, "Injector", new Vector3(0.48f, 1.02f, 0.62f), new Vector3(0.18f, 0.18f, 0.28f), new Color(0.45f, 0.9f, 0.65f), true);
        }
    }

    void BuildOldBlitz(GameObject rootObj, SkinDef skin, Color bodyC, Color teamC)
    {
        Transform root = rootObj.transform;
        Color skinC = new Color(0.94f, 0.78f, 0.63f);
        Color darkC = new Color(0.12f, 0.14f, 0.2f);
        Color gunC = new Color(0.12f, 0.15f, 0.22f);
        Color bootC = new Color(0.09f, 0.1f, 0.15f);
        if (skin.id == "gold") { darkC = new Color(0.3f, 0.11f, 0.14f); bootC = new Color(0.95f, 0.78f, 0.3f); }
        else if (skin.id == "neon") { darkC = new Color(0.04f, 0.07f, 0.12f); bootC = new Color(0.2f, 0.95f, 1f); }
        else if (skin.id == "flame") { darkC = new Color(0.1f, 0.07f, 0.07f); bootC = new Color(0.9f, 0.38f, 0.1f); }
        else if (skin.id == "ice") { darkC = new Color(0.55f, 0.72f, 0.88f); bootC = new Color(0.86f, 0.95f, 1f); }
        else if (skin.id == "storm") { darkC = new Color(0.15f, 0.11f, 0.26f); bootC = new Color(1f, 0.86f, 0.3f); }

        for (int sgn = -1; sgn <= 1; sgn += 2)
        {
            var pivot = new GameObject(sgn < 0 ? "LegL" : "LegR").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = new Vector3(0.19f * sgn, 0.80f, 0f);
            AddCapsulePart(pivot, "LegMesh", new Vector3(0f, -0.28f, 0f), new Vector3(0.13f, 0.19f, 0.13f), darkC);
            AddBall(pivot, "Boot", new Vector3(0f, -0.56f, 0.08f), new Vector3(0.32f, 0.24f, 0.46f), bootC);
        }

        AddBall(root, "Hips", new Vector3(0f, 0.92f, 0f), new Vector3(0.72f, 0.4f, 0.56f), bodyC, skin.emissive);
        AddBall(root, "Body", new Vector3(0f, 1.28f, 0f), new Vector3(0.9f, 0.86f, 0.74f), bodyC, skin.emissive);
        AddBall(root, "ShoulderL", new Vector3(-0.4f, 1.52f, 0f), new Vector3(0.4f, 0.34f, 0.4f), bodyC, skin.emissive);
        AddBall(root, "ShoulderR", new Vector3(0.4f, 1.52f, 0f), new Vector3(0.4f, 0.34f, 0.4f), bodyC, skin.emissive);
        AddBall(root, "Belt", new Vector3(0f, 0.86f, 0f), new Vector3(0.78f, 0.14f, 0.62f), teamC, true);

        for (int sgn = -1; sgn <= 1; sgn += 2)
        {
            var pivot = new GameObject(sgn < 0 ? "ArmL" : "ArmR").transform;
            pivot.SetParent(root, false);
            pivot.localPosition = new Vector3(0.46f * sgn, 1.5f, 0f);
            pivot.localRotation = Quaternion.Euler(0f, 0f, -14f * sgn);
            AddCapsulePart(pivot, "ArmMesh", new Vector3(0.04f * sgn, -0.3f, 0f), new Vector3(0.11f, 0.18f, 0.11f), bodyC, skin.emissive);
            AddBall(pivot, "Hand", new Vector3(0.07f * sgn, -0.58f, 0.03f), new Vector3(0.25f, 0.23f, 0.25f), skinC);
        }

        AddBall(root, "Head", new Vector3(0f, 1.98f, 0f), new Vector3(0.92f, 0.84f, 0.88f), skinC);
        AddBall(root, "EarL", new Vector3(-0.45f, 1.96f, 0f), new Vector3(0.17f, 0.21f, 0.15f), new Color(0.88f, 0.72f, 0.57f));
        AddBall(root, "EarR", new Vector3(0.45f, 1.96f, 0f), new Vector3(0.17f, 0.21f, 0.15f), new Color(0.88f, 0.72f, 0.57f));
        AddBall(root, "Nose", new Vector3(0f, 1.91f, 0.45f), new Vector3(0.15f, 0.14f, 0.14f), new Color(0.9f, 0.72f, 0.58f));
        AddBall(root, "Mouth", new Vector3(0f, 1.79f, 0.4f), new Vector3(0.27f, 0.07f, 0.09f), new Color(0.5f, 0.28f, 0.26f));

        AddBall(root, "GoggleRimL", new Vector3(-0.2f, 2.07f, 0.33f), new Vector3(0.4f, 0.36f, 0.14f), new Color(0.08f, 0.1f, 0.15f));
        AddBall(root, "GoggleRimR", new Vector3(0.2f, 2.07f, 0.33f), new Vector3(0.4f, 0.36f, 0.14f), new Color(0.08f, 0.1f, 0.15f));
        AddBall(root, "Visor", new Vector3(-0.2f, 2.07f, 0.39f), new Vector3(0.3f, 0.27f, 0.16f), skin.visor, skin.emissive);
        AddBall(root, "Visor2", new Vector3(0.2f, 2.07f, 0.39f), new Vector3(0.3f, 0.27f, 0.16f), skin.visor, skin.emissive);
        AddBall(root, "Strap", new Vector3(0f, 2.07f, 0.02f), new Vector3(0.96f, 0.14f, 0.9f), new Color(0.07f, 0.09f, 0.14f));
        AddBall(root, "BrowL", new Vector3(-0.2f, 2.29f, 0.33f), new Vector3(0.28f, 0.07f, 0.1f), new Color(0.16f, 0.12f, 0.1f));
        AddBall(root, "BrowR", new Vector3(0.2f, 2.29f, 0.33f), new Vector3(0.28f, 0.07f, 0.1f), new Color(0.16f, 0.12f, 0.1f));

        AddBall(root, "Helmet", new Vector3(0f, 2.36f, -0.03f), new Vector3(1.02f, 0.5f, 0.96f), bodyC, skin.emissive);
        AddBall(root, "HelmetBrim", new Vector3(0f, 2.29f, 0.42f), new Vector3(0.86f, 0.1f, 0.44f), new Color(0.1f, 0.12f, 0.18f));
        AddBall(root, "PadL", new Vector3(-0.54f, 1.64f, 0f), new Vector3(0.5f, 0.38f, 0.48f), new Color(0.72f, 0.76f, 0.84f), skin.emissive);
        AddBall(root, "PadR", new Vector3(0.54f, 1.64f, 0f), new Vector3(0.5f, 0.38f, 0.48f), new Color(0.72f, 0.76f, 0.84f), skin.emissive);
        AddCapsulePart(root, "Gun", new Vector3(0.36f, 1.02f, 0.62f), new Vector3(0.08f, 0.26f, 0.08f), gunC, false, 0f, 90f);
        AddCapsulePart(root, "Gun2", new Vector3(0.52f, 1.02f, 0.62f), new Vector3(0.08f, 0.26f, 0.08f), gunC, false, 0f, 90f);
        AddBall(root, "GunGrip", new Vector3(0.44f, 0.94f, 0.2f), new Vector3(0.28f, 0.2f, 0.34f), new Color(0.16f, 0.12f, 0.1f));

        foreach (var c in root.GetComponentsInChildren<Collider>()) Destroy(c);
    }

    struct GearAnchor
    {
        public float top, headW, earX, earY;
        public float padX, padY, padR;
        public float collarY, collarW, collarD;
        public float beltY, beltW, beltD, beltFrontZ;
        public float chestY, chestZ;
        public float finX, finY, finZ;
        public float capeY, capeZ, capeW, capeH;
    }

    GearAnchor GetGearAnchor(BrawlerDef def)
    {
        GearAnchor a;
        a.top = 2.42f; a.headW = 0.9f; a.earX = 0.5f; a.earY = 1.98f;
        a.padX = 0.56f; a.padY = 1.66f; a.padR = 0.3f;
        a.collarY = 1.56f; a.collarW = 0.86f; a.collarD = 0.74f;
        a.beltY = 0.94f; a.beltW = 0.82f; a.beltD = 0.64f; a.beltFrontZ = 0.41f;
        a.chestY = 1.34f; a.chestZ = 0.4f;
        a.finX = 0.4f; a.finY = 1.65f; a.finZ = -0.36f;
        a.capeY = 1.32f; a.capeZ = -0.46f; a.capeW = 0.72f; a.capeH = 0.78f;

        if (def.key == "tank") { a.top = 2.48f; a.headW = 1.02f; }
        else if (def.key == "beam") { a.top = 2.2f; a.headW = 1.04f; a.earX = 0.58f; a.earY = 1.98f; a.finX = 0.44f; a.finY = 1.7f; a.finZ = -0.5f; a.capeZ = -0.52f; }
        else if (def.key == "vector") { a.top = 2.5f; a.headW = 0.88f; }
        else if (def.key == "bomber") { a.top = 2.5f; a.headW = 0.88f; }
        else if (def.key == "medic") { a.top = 2.48f; a.headW = 0.86f; }
        else if (def.key == "blitz")
        {
            a.top = 2.4f; a.headW = 1.04f; a.earX = 0.5f; a.earY = 1.98f;
            a.padX = 0.5f; a.padY = 1.58f; a.padR = 0.3f;
            a.collarY = 1.52f; a.collarW = 0.84f; a.collarD = 0.62f;
            a.beltY = 0.86f; a.beltW = 0.78f; a.beltD = 0.62f; a.beltFrontZ = 0.33f;
            a.chestY = 1.3f; a.chestZ = 0.39f;
            a.finX = 0.3f; a.finY = 1.48f; a.finZ = -0.34f;
            a.capeY = 1.28f; a.capeZ = -0.4f; a.capeW = 0.7f; a.capeH = 0.72f;
        }
        else if (def.key == "phantom")
        {
            a.top = 2.6f; a.headW = 0.86f; a.earX = 0.5f; a.earY = 2.0f;
            a.padX = 0.52f; a.padY = 1.62f; a.padR = 0.28f;
            a.collarY = 1.52f; a.collarW = 0.8f; a.collarD = 0.66f;
            a.beltY = 0.96f; a.beltW = 0.76f; a.beltD = 0.6f; a.beltFrontZ = 0.38f;
            a.chestY = 1.36f; a.chestZ = 0.4f;
            a.finX = 0.34f; a.finY = 1.55f; a.finZ = -0.3f;
            a.capeY = 1.3f; a.capeZ = -0.4f; a.capeW = 0.68f; a.capeH = 0.78f;
        }
        return a;
    }

    void AddSkinGear(GameObject root, BrawlerDef def, SkinDef skin)
    {
        string id = skin.id;
        if (id == "default") return;
        Transform tr = root.transform;
        GearAnchor an = GetGearAnchor(def);

        if (id == "gold")
        {
            Color gold = new Color(1f, 0.82f, 0.25f);
            Color goldDark = new Color(0.82f, 0.6f, 0.14f);
            AddBall(tr, "GearCrown", new Vector3(0f, an.top, 0f), new Vector3(an.headW, 0.12f, an.headW), gold, true);
            AddCone(tr, "GearCrownSpike", new Vector3(0f, an.top + 0.12f, 0f), new Vector3(0.15f, 0.3f, 0.15f), gold, 0f, 0f, 0f, true);
            for (int k = 0; k < 4; k++)
            {
                float a = k * Mathf.PI * 0.5f + Mathf.PI * 0.25f;
                AddCone(tr, "GearCrownSpike", new Vector3(Mathf.Cos(a) * an.headW * 0.3f, an.top + 0.06f, Mathf.Sin(a) * an.headW * 0.3f),
                    new Vector3(0.11f, 0.22f, 0.11f), gold, 0f, 0f, 0f, true);
            }
            AddBall(tr, "GearPauldron", new Vector3(-an.padX, an.padY, 0f), new Vector3(an.padR, an.padR * 0.72f, an.padR), gold, true);
            AddBall(tr, "GearPauldron", new Vector3(an.padX, an.padY, 0f), new Vector3(an.padR, an.padR * 0.72f, an.padR), gold, true);
            AddBox(tr, "GearCape", new Vector3(0f, an.capeY, an.capeZ), new Vector3(an.capeW, an.capeH, 0.06f), goldDark);
            AddBox(tr, "GearChest", new Vector3(0f, an.chestY, an.chestZ), new Vector3(0.2f, 0.26f, 0.05f), goldDark);
            AddBall(tr, "GearBelt", new Vector3(0f, an.beltY, 0f), new Vector3(an.beltW, 0.13f, an.beltD), gold, true);
        }
        else if (id == "neon")
        {
            Color neon = new Color(0.2f, 0.95f, 1f);
            Color dark = new Color(0.05f, 0.09f, 0.16f);
            AddBall(tr, "GearHeadBand", new Vector3(0f, an.top, 0f), new Vector3(an.headW, 0.12f, an.headW), dark);
            AddBall(tr, "GearEar", new Vector3(-an.earX, an.earY, 0f), new Vector3(0.2f, 0.3f, 0.26f), neon, true);
            AddBall(tr, "GearEar", new Vector3(an.earX, an.earY, 0f), new Vector3(0.2f, 0.3f, 0.26f), neon, true);
            AddBox(tr, "GearStripe", new Vector3(0f, an.chestY, an.chestZ), new Vector3(0.1f, 0.44f, 0.06f), neon, 0f, 0f, 0f, true);
            AddBox(tr, "GearBeltStrip", new Vector3(0f, an.beltY, an.beltFrontZ), new Vector3(0.4f, 0.07f, 0.06f), neon, 0f, 0f, 0f, true);
            AddCone(tr, "GearFin", new Vector3(-an.finX, an.finY, an.finZ), new Vector3(0.16f, 0.68f, 0.12f), neon, -28f, 18f, 0f, true);
            AddCone(tr, "GearFin", new Vector3(an.finX, an.finY, an.finZ), new Vector3(0.16f, 0.68f, 0.12f), neon, -28f, -18f, 0f, true);
            AddBall(tr, "GearPadNeon", new Vector3(-an.padX, an.padY, 0f), new Vector3(an.padR, an.padR * 0.72f, an.padR), neon, true);
            AddBall(tr, "GearPadNeon", new Vector3(an.padX, an.padY, 0f), new Vector3(an.padR, an.padR * 0.72f, an.padR), neon, true);
            AddBox(tr, "GearCollarNeon", new Vector3(0f, an.collarY, 0f), new Vector3(an.collarW, 0.07f, an.collarD), neon, 0f, 0f, 0f, true);
        }
        else if (id == "flame")
        {
            Color fire = new Color(1f, 0.42f, 0.08f);
            Color fireHi = new Color(1f, 0.78f, 0.25f);
            AddCone(tr, "GearFlame", new Vector3(0f, an.top + 0.14f, 0f), new Vector3(0.28f, 0.48f, 0.28f), fire, 0f, 0f, 0f, true);
            AddCone(tr, "GearFlame", new Vector3(-0.22f, an.top + 0.04f, 0.02f), new Vector3(0.18f, 0.34f, 0.18f), fireHi, 0f, 16f, 0f, true);
            AddCone(tr, "GearFlame", new Vector3(0.22f, an.top + 0.04f, 0.02f), new Vector3(0.18f, 0.34f, 0.18f), fireHi, 0f, -16f, 0f, true);
            AddCone(tr, "GearFlame", new Vector3(-an.padX - 0.06f, an.padY + 0.12f, -0.04f), new Vector3(0.14f, 0.36f, 0.14f), fire, 0f, 24f, 0f, true);
            AddCone(tr, "GearFlame", new Vector3(an.padX + 0.06f, an.padY + 0.12f, -0.04f), new Vector3(0.14f, 0.36f, 0.14f), fire, 0f, -24f, 0f, true);
            AddCone(tr, "GearTail", new Vector3(0f, an.finY + 0.1f, an.finZ - 0.1f), new Vector3(0.44f, 0.9f, 0.3f), fire, 20f, 0f, 0f, true);
            AddBox(tr, "GearEmberBelt", new Vector3(0f, an.beltY, an.beltFrontZ), new Vector3(0.4f, 0.07f, 0.06f), fireHi, 0f, 0f, 0f, true);
        }
        else if (id == "ice")
        {
            Color ice = new Color(0.72f, 0.94f, 1f);
            Color iceDeep = new Color(0.45f, 0.75f, 1f);
            AddCone(tr, "GearIce", new Vector3(0f, an.top + 0.14f, 0f), new Vector3(0.24f, 0.5f, 0.24f), ice, 0f, 0f, 0f, true);
            AddCone(tr, "GearIce", new Vector3(-0.24f, an.top + 0.04f, 0f), new Vector3(0.16f, 0.34f, 0.16f), ice, 0f, 20f, 0f, true);
            AddCone(tr, "GearIce", new Vector3(0.24f, an.top + 0.04f, 0f), new Vector3(0.16f, 0.34f, 0.16f), ice, 0f, -20f, 0f, true);
            AddCone(tr, "GearIce", new Vector3(0f, an.top + 0.04f, 0.26f), new Vector3(0.14f, 0.3f, 0.14f), iceDeep, -25f, 0f, 0f, true);
            AddCone(tr, "GearIce", new Vector3(-an.padX - 0.06f, an.padY + 0.12f, 0f), new Vector3(0.14f, 0.36f, 0.14f), iceDeep, 0f, 22f, 0f, true);
            AddCone(tr, "GearIce", new Vector3(an.padX + 0.06f, an.padY + 0.12f, 0f), new Vector3(0.14f, 0.36f, 0.14f), iceDeep, 0f, -22f, 0f, true);
            AddBox(tr, "GearIceCape", new Vector3(0f, an.capeY, an.capeZ), new Vector3(an.capeW, an.capeH, 0.07f), iceDeep);
            AddBall(tr, "GearFur", new Vector3(0f, an.collarY, 0f), new Vector3(an.collarW * 1.02f, 0.24f, an.collarD * 1.02f), new Color(0.94f, 0.97f, 1f));
            AddBall(tr, "GearIceBelt", new Vector3(0f, an.beltY, 0f), new Vector3(an.beltW, 0.13f, an.beltD), iceDeep);
        }
        else if (id == "storm")
        {
            Color storm = new Color(0.3f, 0.22f, 0.55f);
            Color bolt = new Color(1f, 0.88f, 0.25f);
            AddBall(tr, "GearCloud", new Vector3(0f, an.top + 0.06f, 0f), new Vector3(an.headW * 0.9f, 0.22f, an.headW * 0.8f), storm);
            AddBox(tr, "GearBolt", new Vector3(-0.08f, an.top + 0.26f, 0.04f), new Vector3(0.3f, 0.06f, 0.06f), bolt, 0f, 35f, 0f, true);
            AddBox(tr, "GearBolt", new Vector3(0.1f, an.top + 0.18f, 0.04f), new Vector3(0.24f, 0.05f, 0.05f), bolt, 0f, -40f, 0f, true);
            AddBall(tr, "GearPad", new Vector3(-an.padX, an.padY, 0f), new Vector3(an.padR, an.padR * 0.72f, an.padR), storm);
            AddBall(tr, "GearPad", new Vector3(an.padX, an.padY, 0f), new Vector3(an.padR, an.padR * 0.72f, an.padR), storm);
            AddBox(tr, "GearChestBolt", new Vector3(0f, an.chestY, an.chestZ), new Vector3(0.3f, 0.07f, 0.06f), bolt, 0f, 40f, 0f, true);
            AddBox(tr, "GearChestBolt", new Vector3(0f, an.chestY, an.chestZ), new Vector3(0.3f, 0.07f, 0.06f), bolt, 0f, -40f, 0f, true);
            AddBox(tr, "GearCloak", new Vector3(0f, an.capeY, an.capeZ), new Vector3(an.capeW, an.capeH, 0.07f), storm);
            AddBall(tr, "GearBeltBolt", new Vector3(0f, an.beltY, 0f), new Vector3(an.beltW, 0.13f, an.beltD), new Color(0.2f, 0.15f, 0.36f));
        }

        foreach (var c in root.GetComponentsInChildren<Collider>()) Destroy(c);
    }

    GameObject CreateUnitVisual(BrawlerDef def, int team)
    {
        var root = new GameObject("Unit " + def.name);
        SkinDef skin = skins[EquippedSkin(def.key)];
        Color bodyC = BodyColorFor(def);
        Color teamC = team == 0 ? new Color(0.25f, 0.84f, 0.78f) : new Color(1f, 0.29f, 0.36f);
        float sz = def.key == "tank" ? 1.08f : (def.key == "beam" ? 1.04f : (def.key == "blitz" || def.key == "bomber" ? 1.02f : 1f));
        root.transform.localScale = Vector3.one * sz;

        if (def.key == "phantom" && shadowPrefab != null)
        {
            BuildPhantomModel(root, team, skin, bodyC, teamC, EquippedSkin(def.key) == 0);
            AddSkinGear(root, def, skin);
            return root;
        }

        if (def.key == "blitz")
        {
            BuildOldBlitz(root, skin, bodyC, teamC);
        }
        else
        {
            BuildChibi(root, def, skin, bodyC, teamC);
        }

        AddSkinGear(root, def, skin);

        var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "Ring";
        ring.transform.SetParent(root.transform, false);
        ring.transform.localScale = new Vector3(1.2f, 0.02f, 1.2f);
        ring.transform.localPosition = new Vector3(0f, 0.03f, 0f);
        ring.GetComponent<Renderer>().material = Mat(teamC);

        foreach (var c in root.GetComponentsInChildren<Collider>()) Destroy(c);
        return root;
    }

    void StartGame(string key)
    {
        EndMenuRender();
        BeginGameRender();
        if (arenaRoot != null) arenaRoot.gameObject.SetActive(true);
        Cleanup();
        selectedKey = key;
        score[0] = score[1] = 0;
        timeLeft = MATCH_TIME;
        state = GameState.Play;
        paused = false;
        lastTrophyDelta = 0;
        lastPowerGain = 0;
        lastCoinGain = 0;
        lastPassGain = 0;
        feed.Clear();
        centerTimer = 0f;
        gemCountdownTeam = -1;
        gemCountdownVal = 0f;
        gemSpawnTimer = 0.8f;
        zoneProgress[0] = zoneProgress[1] = 0f;
        showdownTime = 0f;
        zoneRadius = 30f;
        showdownPlace = 0;
        if (shotMenu && mode == GameMode.Showdown) showdownTime = 65f;
        if (zoneVisual != null) zoneVisual.SetActive(mode == GameMode.HotZone);

        var pool = new List<string>();
        foreach (var d in defs) if (d.key != key && IsUnlocked(d.key)) pool.Add(d.key);
        if (pool.Count == 0) pool.Add(key);

        if (mode == GameMode.Showdown)
        {
            Vector2[] spots =
            {
                new Vector2(-17f, 17f), new Vector2(17f, -17f), new Vector2(-17f, -17f),
                new Vector2(17f, 17f), new Vector2(7f, 17f), new Vector2(-7f, -17f)
            };
            CreateUnit(key, 0, spots[0], true);
            var allBots = new List<string>();
            foreach (var d in defs) if (d.key != key) allBots.Add(d.key);
            if (allBots.Count == 0) allBots.Add(key);
            for (int i = 1; i < spots.Length; i++)
                CreateUnit(allBots[Random.Range(0, allBots.Count)], i, spots[i], false);
            SpawnCrates();
        }
        else
        {
            Vector2[] blueSpawns = { new Vector2(-17f, 17f), new Vector2(-17f, 13.5f), new Vector2(-13f, 18f) };
            Vector2[] redSpawns = { new Vector2(17f, -17f), new Vector2(17f, -13.5f), new Vector2(13f, -18f) };

            CreateUnit(key, 0, blueSpawns[0], true);
            CreateUnit(pool[Random.Range(0, pool.Count)], 0, blueSpawns[1], false);
            CreateUnit(pool[Random.Range(0, pool.Count)], 0, blueSpawns[2], false);
            for (int i = 0; i < 3; i++)
                CreateUnit(pool[Random.Range(0, pool.Count)], 1, redSpawns[i], false);
        }

        camX = units[0].x;
        camZ = units[0].z;
        UpdateCamera(1f);
        ShowCenter("В БОЙ!", new Color(0.25f, 0.84f, 0.78f), 1.3f);
        if (shotMenu && mode == GameMode.Showdown)
        {
            Unit sp = units[0];
            sp.x = 0f; sp.z = 4f;
            sp.go.transform.position = new Vector3(sp.x, 0f, sp.z);
            camX = sp.x; camZ = sp.z;
            UpdateCamera(1f);
        }
    }

    void ShowCenter(string text, Color color, float seconds)
    {
        centerText = text;
        centerColor = color;
        centerTimer = seconds;
    }

    Unit GetPlayer()
    {
        foreach (var u in units) if (u.isPlayer) return u;
        return null;
    }

    void AddFeed(Unit killer, Unit victim)
    {
        feed.Add(new FeedItem
        {
            text = killer.def.name + " → " + victim.def.name,
            color = killer.team == 0 ? new Color(0.25f, 0.84f, 0.78f) : new Color(1f, 0.29f, 0.36f),
            time = 4f
        });
        if (feed.Count > 5) feed.RemoveAt(0);
    }

    /* ============================================================ update */

    void UpdateTrailer()
    {
        int f = trailerFrame;
        if (f == 0)
        {
                        selectedKey = "phantom";
            for (int k = 0; k < menuModels.Length; k++)
                if (menuModels[k] != null) menuModels[k].SetActive(k == defs.Length - 1);
            coins = 1240;
            gems = 87;
            boxes = 3;
            for (int i = 0; i < defs.Length; i++) trophies[i] = 18 + i * 11;
            menuPanel = 0;
        }
        if (f == 91) menuPanel = 1;
        if (f == 151) { menuPanel = 6; detailIndex = defs.Length - 1; }
        if (f == 216) { menuPanel = 2; shopTab = 1; }
        if (f == 271) menuPanel = 7;
        if (f == 331) menuPanel = 8;
        if (f == 352 && boxes > 0)
        {
            boxes--;
            boxResult = "Скин: Неон";
            PlaySfx(clipSuper);
        }
        if (f == 391) { menuPanel = 0; mode = GameMode.Deathmatch; StartGame("phantom"); }
        if (f == 521) { mode = GameMode.Gems; StartGame("bomber"); }
        if (f == 641) { mode = GameMode.HotZone; StartGame("tank"); }
        if (f == 761)
        {
            mode = GameMode.Deathmatch;
            score[0] = 10;
            score[1] = 6;
            EndGame();
            lastPowerGain = 14;
            lastCoinGain = 8;
            lastPassGain = 25;
        }
        if (f == 831)
        {
            Cleanup();
            state = GameState.Menu;
            menuPanel = 0;
            selectedKey = "phantom";
            for (int k = 0; k < menuModels.Length; k++)
                if (menuModels[k] != null) menuModels[k].SetActive(k == defs.Length - 1);
        }
        trailerFrame++;
    }

    System.Collections.IEnumerator TrailerCapture()
    {
        while (true)
        {
            yield return new WaitForEndOfFrame();
            Texture2D tex = ScreenCapture.CaptureScreenshotAsTexture();
            if (tex != null)
            {
                string path = System.IO.Path.Combine(trailerDir, "f" + trailerFrame.ToString("D5") + ".png");
                System.IO.File.WriteAllBytes(path, tex.EncodeToPNG());
                Destroy(tex);
            }
            if (trailerFrame >= 900) break;
        }
        Time.captureFramerate = 0;
        yield return null;
        yield return null;
        Application.Quit();
    }

    void Update()
    {
        if (trailerMode) UpdateTrailer();
        if (simShowdown)
        {
            simT += Time.unscaledDeltaTime;
            if (state == GameState.Over || simT > 45f)
            {
                Unit pl = GetPlayer();
                string line = "state=" + state + " place=" + showdownPlace + " alive=" + AliveCount()
                    + " units=" + units.Count + " crates=" + crates.Count + " cubes=" + cubePickups.Count
                    + " playerCubes=" + (pl != null ? pl.cubes : -1)
                    + " playerHp=" + (pl != null ? Mathf.RoundToInt(pl.hp) : -1)
                    + " t=" + showdownTime.ToString("F1") + " left=" + timeLeft.ToString("F1");
                try
                {
                    System.IO.File.WriteAllText(
                        System.IO.Path.Combine(Application.dataPath, "..", "showdown_test.txt"), line);
                }
                catch (System.Exception ex) { Debug.LogError("sim write failed: " + ex.Message); }
                Debug.Log("SHOWDOWN_TEST " + line);
                Application.Quit();
            }
        }
        if (waterMat != null)
        {
            Vector2 wo = waterMat.mainTextureOffset;
            wo.x += 0.16f * Time.deltaTime;
            wo.y += 0.06f * Time.deltaTime;
            wo.x -= Mathf.Floor(wo.x);
            wo.y -= Mathf.Floor(wo.y);
            waterMat.mainTextureOffset = wo;
        }

        if (shotMenu && (state == GameState.Menu || state == GameState.Over || state == GameState.Play))
        {
            shotT += Time.deltaTime;
            if (!shotTaken && shotT > 1.2f)
            {
                shotTaken = true;
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(
                    System.IO.Path.Combine(Application.dataPath, ".."), "menu.png"));
            }
            if (shotT > 2.2f)
            {
                Application.Quit();
                return;
            }
        }

        if (autoTest && state == GameState.Play)
        {
            testT += Time.deltaTime;
            testSimY = testT < 1.2f ? -1f : 0f;                         // «W» — вперёд
            testSimX = (testT >= 1.4f && testT < 2.6f) ? -1f : 0f;      // «D» — экранное вправо = мировой -x
            if (testT > 3.0f && !testReported)
            {
                testReported = true;
                Unit pl = GetPlayer();
                string line = "startZ=" + testStartZ.ToString("F2") + " endZ=" + pl.z.ToString("F2")
                    + " dz=" + (pl.z - testStartZ).ToString("F2")
                    + " startX=" + testStartX.ToString("F2") + " endX=" + pl.x.ToString("F2")
                    + " dx=" + (pl.x - testStartX).ToString("F2")
                    + " stuck=" + Collides(pl.x, pl.z, 0.45f);
                try
                {
                    System.IO.File.WriteAllText(
                        System.IO.Path.Combine(Application.dataPath, "..", "autotest.txt"), line);
                }
                catch (System.Exception ex)
                {
                    Debug.LogError("autotest write failed: " + ex.Message);
                }
                Debug.Log("AUTOTEST " + line);
                Application.Quit();
            }
        }

        if (state == GameState.Play && Input.GetKeyDown(KeyCode.Escape)) paused = !paused;
        if (state == GameState.Menu) { UpdateMenuCamera(Time.deltaTime); return; }
        if (state != GameState.Play || paused) return;

        ProcessTouches();

        float dt = Time.deltaTime;
        if (dt > 0.05f) dt = 0.05f;

        if (centerTimer > 0f) centerTimer -= dt;

        for (int i = feed.Count - 1; i >= 0; i--)
        {
            feed[i].time -= dt;
            if (feed[i].time <= 0f) feed.RemoveAt(i);
        }

        timeLeft -= dt;
        if (timeLeft <= 0f) { timeLeft = 0f; EndGame(); return; }

        for (int i = 0; i < units.Count; i++)
        {
            Unit e = units[i];
            if (!e.alive)
            {
                if (mode == GameMode.Showdown) continue;
                e.respawn -= dt;
                if (e.respawn <= 0f) Respawn(e);
                continue;
            }
            if (e.isPlayer && !trailerMode && !simShowdown) UpdatePlayer(e, dt);
            else UpdateBot(e, dt);
            UpdateBuffs(e, dt);
        }

        // покачивание при ходьбе
        for (int i = 0; i < units.Count; i++)
        {
            Unit u = units[i];
            if (!u.alive) continue;
            if (u.moving) u.bobT += dt * 10f; else u.bobT = 0f;
            float bob = u.moving ? Mathf.Abs(Mathf.Sin(u.bobT)) * 0.06f : 0f;
            u.go.transform.position = new Vector3(u.x, bob, u.z);
            float swing = u.moving ? Mathf.Sin(u.bobT) * 26f : 0f;
            if (u.legL != null) u.legL.localRotation = Quaternion.Euler(swing, 0f, 0f);
            if (u.legR != null) u.legR.localRotation = Quaternion.Euler(-swing, 0f, 0f);
            if (u.armL != null) u.armL.localRotation = Quaternion.Euler(-swing, 0f, 8f);
            if (u.armR != null) u.armR.localRotation = Quaternion.Euler(swing, 0f, -8f);
        }

        UpdateParticles(dt);
        UpdateProjectiles(dt);
        if (mode == GameMode.Gems) UpdateGems(dt);
        if (mode == GameMode.HotZone) UpdateHotZone(dt);
        if (mode == GameMode.Showdown) UpdateShowdown(dt);
        UpdateVisibility();
        UpdateEffects(dt);
        UpdateCamera(dt);
    }

    void ProcessTouches()
    {
        touchMoveX = touchMoveY = 0f;
        touchAimDx = touchAimDy = 0f;
        touchAimActive = false;

        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch t = Input.GetTouch(i);
            if (t.phase == TouchPhase.Began)
            {
                if (t.position.x < Screen.width * 0.5f && moveTouchId == -1)
                {
                    moveTouchId = t.fingerId;
                    moveOrigin = t.position;
                }
                else if (t.position.x >= Screen.width * 0.5f && aimTouchId == -1)
                {
                    aimTouchId = t.fingerId;
                    aimOrigin = t.position;
                }
            }
            if (t.fingerId == moveTouchId)
            {
                Vector2 d = t.position - moveOrigin;
                float len = d.magnitude;
                if (len > 4f)
                {
                    d = d / len * Mathf.Min(len, 55f);
                    touchMoveX = d.x / 55f;
                    touchMoveY = d.y / 55f;
                }
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) moveTouchId = -1;
            }
            if (t.fingerId == aimTouchId)
            {
                Vector2 d = t.position - aimOrigin;
                if (d.magnitude > 4f)
                {
                    touchAimActive = true;
                    touchAimDx = d.x;
                    touchAimDy = d.y;
                }
                if (t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled) aimTouchId = -1;
            }
        }
        if (Input.touchCount == 0)
        {
            moveTouchId = -1;
            aimTouchId = -1;
        }
    }

    void UpdatePlayer(Unit e, float dt)
    {
        UpdateAmmo(e, dt);

        float mx = 0f, mz = 0f;
        // камера смотрит вдоль -z, поэтому экранное «право» — это мировой -x
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) mx += 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) mx -= 1f;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) mz -= 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) mz += 1f;
        mx -= touchMoveX;
        mz += touchMoveY;
        mx += testSimX;
        mz += testSimY;

        float l = Mathf.Sqrt(mx * mx + mz * mz);
        e.moving = l > 0.05f;
        if (l > 0.05f)
        {
            MoveEntity(e, mx / l * e.def.speed * dt, mz / l * e.def.speed * dt);
        }

        e.x = Mathf.Clamp(e.x, -ARENA_HALF + 0.5f, ARENA_HALF - 0.5f);
        e.z = Mathf.Clamp(e.z, -ARENA_HALF + 0.5f, ARENA_HALF - 0.5f);
        e.go.transform.position = new Vector3(e.x, 0f, e.z);

        float aimX = e.x, aimZ = e.z - 5f;
        if (touchAimActive)
        {
            // экран: вправо = -x, вверх = -z
            aimX = e.x - touchAimDx * 10f;
            aimZ = e.z + touchAimDy * 10f;
        }
        else
        {
            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            Plane plane = new Plane(Vector3.up, Vector3.zero);
            float dist;
            if (plane.Raycast(ray, out dist))
            {
                Vector3 p = ray.GetPoint(dist);
                aimX = p.x;
                aimZ = p.z;
            }
        }

        e.aim = Mathf.Atan2(aimX - e.x, aimZ - e.z);
        e.go.transform.rotation = Quaternion.Euler(0f, e.aim * Mathf.Rad2Deg, 0f);

        if ((Input.GetMouseButton(0) || Input.GetKey(KeyCode.J) || touchAimActive) && e.ammo >= 1 && e.shootCd <= 0f)
        {
            Fire(e, e.aim);
        }
        if (Input.GetMouseButton(1) || Input.GetKey(KeyCode.Space) || touchSuperUsed)
        {
            UseSuper(e, e.aim);
        }
        touchSuperUsed = false;

        if (Input.GetKeyDown(KeyCode.Q) || touchGadgetUsed)
        {
            UseGadget(e);
        }
        touchGadgetUsed = false;
    }

    bool touchSuperUsed = false;
    bool touchGadgetUsed = false;
    public void OnSuperButton()
    {
        touchSuperUsed = true;
    }

    public void OnGadgetButton()
    {
        touchGadgetUsed = true;
    }

    void UpdateBuffs(Unit e, float dt)
    {
        if (e.gadgetCd > 0f) e.gadgetCd -= dt;
        if (e.shieldT > 0f)
        {
            e.shieldT -= dt;
            if (e.shieldT <= 0f) e.shield = 0f;
        }
    }

    void UseGadget(Unit e)
    {
        if (!e.alive || e.gadgetCharges <= 0 || e.gadgetCd > 0f) return;
        e.gadgetCharges--;
        e.gadgetCd = 2.5f;
        string gt = e.def.gadgetType;
        if (gt == "dash")
        {
            float stepX = Mathf.Sin(e.aim) * 0.45f;
            float stepZ = Mathf.Cos(e.aim) * 0.45f;
            for (int i = 0; i < 10; i++)
            {
                float nx = e.x + stepX, nz = e.z + stepZ;
                if (Collides(nx, nz, 0.45f)) break;
                e.x = nx; e.z = nz;
            }
            SpawnRing(e.x, e.z, new Color(0.31f, 0.56f, 0.87f), 1.5f, 0.3f);
            SpawnBurst(e.x, e.z, new Color(0.31f, 0.56f, 0.87f), 6, 2f);
        }
        else if (gt == "reload")
        {
            e.ammo = e.maxAmmo;
            e.reloadTimer = 0f;
            SpawnBurst(e.x, e.z, new Color(0.21f, 0.79f, 0.55f), 5, 2f);
        }
        else if (gt == "heal")
        {
            e.hp = Mathf.Min(e.maxHp, e.hp + 900f * (e.def.starType == "heal" ? 1.25f : 1f));
            SpawnBurst(e.x, e.z, new Color(0.45f, 0.95f, 0.6f), 8, 2f);
        }
        else
        {
            e.shield = 900f;
            e.shieldT = 3f;
            SpawnRing(e.x, e.z, new Color(0.63f, 0.42f, 1f), 1.6f, 0.4f);
        }
        if (e.isPlayer) ShowCenter(e.def.gadgetName.ToUpper(), new Color(0.8f, 0.92f, 1f), 0.9f);
        PlaySfx(clipGadget);
    }

    void UpdateAmmo(Unit e, float dt)
    {
        if (e.ammo < e.maxAmmo)
        {
            e.reloadTimer -= dt;
            if (e.reloadTimer <= 0f)
            {
                e.ammo++;
                e.reloadTimer = e.ammo < e.maxAmmo ? e.def.shotReload : 0f;
            }
        }
        if (e.shootCd > 0f) e.shootCd -= dt;
        if (e.superCd > 0f) e.superCd -= dt;
    }

    void Fire(Unit e, float angle)
    {
        if (!e.alive || e.ammo < 1 || e.shootCd > 0f) return;
        BrawlerDef d = e.def;
        bool wasFull = e.ammo == e.maxAmmo;
        e.ammo--;
        if (wasFull) e.reloadTimer = d.shotReload;
        e.shootCd = 0.16f;

        for (int i = 0; i < d.shotCount; i++)
        {
            float a = angle;
            if (d.shotCount > 1)
                a += (i - (d.shotCount - 1) / 2f) * (d.shotSpread / (d.shotCount - 1));
            SpawnProjectile(e, a, d.shotDmg * e.power * e.dmgMul, d.shotSpeed, d.shotRange, d.shotRadius, false,
                e.team == 0 ? new Color(0.62f, 0.91f, 1f) : new Color(1f, 0.54f, 0.59f), d.splash);
        }
        SpawnBurst(e.x + Mathf.Sin(angle) * 0.9f, e.z + Mathf.Cos(angle) * 0.9f, e.def.color, 2, 1.5f);
        PlaySfx(clipShot);
    }

    void UseSuper(Unit e, float angle)
    {
        if (!e.alive || e.superCharge < 100f || e.superCd > 0f) return;
        e.superCharge = 0f;
        e.superCd = 0.6f;
        PlaySfx(clipSuper);
        BrawlerDef d = e.def;

        if (d.superType == "nova")
        {
            SpawnRing(e.x, e.z, new Color(1f, 0.82f, 0.4f), d.superRadius, 0.5f);
            for (int i = 0; i < units.Count; i++)
            {
                Unit t = units[i];
                if (!t.alive || t.team == e.team) continue;
                float dx = t.x - e.x, dz = t.z - e.z;
                float dist = Mathf.Sqrt(dx * dx + dz * dz);
                if (dist < d.superRadius)
                {
                    Damage(t, d.superDmg * e.power * e.dmgMul, e);
                    if (dist > 0.01f) MoveEntity(t, dx / dist * 1.4f, dz / dist * 1.4f);
                }
            }
        }
        else if (d.superType == "volley")
        {
            for (int i = 0; i < d.superCount; i++)
            {
                float a = angle + (i - (d.superCount - 1) / 2f) * d.superSpread;
                SpawnProjectile(e, a, d.superDmg * e.power * e.dmgMul, d.superSpeed, d.superRange, d.superRadius, false,
                    new Color(1f, 0.82f, 0.4f), d.splash);
            }
        }
        else if (d.superType == "rail")
        {
            SpawnProjectile(e, angle, d.superDmg * e.power * e.dmgMul, d.superSpeed, d.superRange, d.superRadius, true,
                new Color(1f, 0.82f, 0.4f), d.splash);
        }
        else if (d.superType == "heal")
        {
            float amount = d.superDmg * e.power * (d.starType == "heal" ? 1.25f : 1f);
            for (int i = 0; i < units.Count; i++)
            {
                Unit t = units[i];
                if (!t.alive || t.team != e.team) continue;
                float dx = t.x - e.x, dz = t.z - e.z;
                if (dx * dx + dz * dz <= d.superRadius * d.superRadius)
                    t.hp = Mathf.Min(t.maxHp, t.hp + amount);
            }
            SpawnRing(e.x, e.z, new Color(0.4f, 0.95f, 0.6f), d.superRadius, 0.6f);
            SpawnBurst(e.x, e.z, new Color(0.45f, 0.95f, 0.6f), 10, 3f);
        }
        else if (d.superType == "blink")
        {
            float stepX = Mathf.Sin(angle) * 0.5f, stepZ = Mathf.Cos(angle) * 0.5f;
            for (int i = 0; i < 16; i++)
            {
                float nx = e.x + stepX, nz = e.z + stepZ;
                if (Collides(nx, nz, 0.45f)) break;
                e.x = nx; e.z = nz;
            }
            SpawnRing(e.x, e.z, new Color(0.55f, 0.3f, 0.95f), d.superRadius, 0.45f);
            SpawnBurst(e.x, e.z, new Color(0.6f, 0.35f, 1f), 12, 3.5f);
            for (int i = 0; i < units.Count; i++)
            {
                Unit t = units[i];
                if (!t.alive || t.team == e.team) continue;
                float dx = t.x - e.x, dz = t.z - e.z;
                if (dx * dx + dz * dz <= d.superRadius * d.superRadius)
                    Damage(t, d.superDmg * e.power * e.dmgMul, e);
            }
        }

        if (e.isPlayer) ShowCenter(d.superName.ToUpper(), new Color(1f, 0.82f, 0.4f), 1.0f);
    }

    void SpawnProjectile(Unit owner, float angle, float dmg, float speed, float range, float radius, bool pierce, Color color, float splash = 0f)
    {
        float dx = Mathf.Sin(angle), dz = Mathf.Cos(angle);
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        go.transform.localScale = Vector3.one * (radius * 2f);
        go.transform.position = new Vector3(owner.x + dx * 0.7f, 1.0f, owner.z + dz * 0.7f);
        go.GetComponent<Renderer>().material = Mat(color, true);
        var c = go.GetComponent<Collider>();
        if (c != null) Destroy(c);

        projectiles.Add(new Projectile
        {
            owner = owner, team = owner.team,
            x = owner.x + dx * 0.7f, z = owner.z + dz * 0.7f,
            dx = dx, dz = dz, speed = speed, range = range,
            dmg = dmg, radius = radius, pierce = pierce, go = go, splash = splash
        });
    }

    void UpdateProjectiles(float dt)
    {
        for (int i = projectiles.Count - 1; i >= 0; i--)
        {
            Projectile p = projectiles[i];
            float remaining = p.speed * dt;
            bool dead = false;

            while (remaining > 0.0001f && !dead)
            {
                float step = Mathf.Min(0.28f, remaining);
                remaining -= step;
                p.x += p.dx * step;
                p.z += p.dz * step;
                p.traveled += step;

                if (p.traveled > p.range) { dead = true; break; }
                if (Mathf.Abs(p.x) > ARENA_HALF || Mathf.Abs(p.z) > ARENA_HALF) { dead = true; break; }
                if (PointInWall(p.x, p.z, 0.05f)) { dead = true; break; }

                for (int ci = 0; ci < crates.Count; ci++)
                {
                    Crate cr = crates[ci];
                    float cdx = cr.x - p.x, cdz = cr.z - p.z;
                    float crr = 0.62f + p.radius;
                    if (cdx * cdx + cdz * cdz < crr * crr)
                    {
                        cr.hp -= p.dmg;
                        SpawnBurst(cr.x, cr.z, new Color(0.85f, 0.62f, 0.32f), 4, 2f);
                        PlaySfx(clipHit);
                        if (cr.hp <= 0f) DestroyCrate(ci);
                        if (p.splash > 0f) { Explode(p, p.x, p.z); dead = true; }
                        else if (!p.pierce) dead = true;
                        break;
                    }
                }
                if (dead) break;

                for (int j = 0; j < units.Count; j++)
                {
                    Unit e = units[j];
                    if (!e.alive || e.team == p.team) continue;
                    if (p.pierce && p.hit.Contains(e)) continue;
                    float ex = e.x - p.x, ez = e.z - p.z;
                    float rr = 0.45f + p.radius;
                    if (ex * ex + ez * ez < rr * rr)
                    {
                        if (p.splash > 0f)
                        {
                            Explode(p, p.x, p.z);
                            dead = true;
                            break;
                        }
                        Damage(e, p.dmg, p.owner);
                        if (p.pierce) p.hit.Add(e); else { dead = true; break; }
                    }
                }
            }

            if (!dead) p.go.transform.position = new Vector3(p.x, 1.0f, p.z);
            if (dead)
            {
                if (p.splash > 0f && !p.boomed) Explode(p, p.x, p.z);
                Destroy(p.go);
                projectiles.RemoveAt(i);
            }
        }
    }

    void Explode(Projectile p, float x, float z)
    {
        p.boomed = true;
        float r = p.splash;
        if (p.owner != null && p.owner.def.starType == "splash") r *= 1.35f;
        SpawnRing(x, z, new Color(1f, 0.62f, 0.25f), r, 0.35f);
        SpawnBurst(x, z, new Color(1f, 0.72f, 0.3f), 8, 3f);
        for (int j = 0; j < units.Count; j++)
        {
            Unit e = units[j];
            if (!e.alive || e.team == p.team) continue;
            float dx = e.x - x, dz = e.z - z;
            if (dx * dx + dz * dz <= r * r) Damage(e, p.dmg * 0.75f, p.owner);
        }
        PlaySfx(clipSuper);
    }

    void Damage(Unit target, float dmg, Unit attacker)
    {
        if (!target.alive) return;

        // звёздные силы
        if (target.def.starType == "armor") dmg *= 0.75f;
        if (attacker != null)
        {
            if (attacker.def.starType == "damage") dmg *= 1.2f;
            else if (attacker.def.starType == "far")
            {
                float adx = target.x - attacker.x, adz = target.z - attacker.z;
                if (adx * adx + adz * adz > 81f) dmg *= 1.35f;
            }
        }

        // щит
        if (target.shield > 0f)
        {
            float absorbed = Mathf.Min(target.shield, dmg);
            target.shield -= absorbed;
            dmg -= absorbed;
            if (target.shield <= 0f) target.shieldT = 0f;
            if (dmg <= 0.01f) { PlaySfx(clipHit); return; }
        }

        target.hp -= dmg;
        SpawnBurst(target.x, target.z, new Color(1f, 0.86f, 0.5f), 3, 2f);
        PlaySfx(clipHit);
        if (attacker != null)
            attacker.superCharge = Mathf.Clamp(attacker.superCharge + dmg * 0.04f, 0f, 100f);

        if (target.hp <= 0f) KillUnit(target, attacker);
    }

    void KillUnit(Unit target, Unit attacker)
    {
        if (!target.alive) return;
        target.alive = false;
        target.hp = 0f;
        target.go.SetActive(false);
        target.respawn = 3f;
        Color tc = target.team == 0 ? new Color(0.25f, 0.84f, 0.78f) : new Color(1f, 0.29f, 0.36f);
        SpawnBurst(target.x, target.z, tc, 14, 4f);
        SpawnRing(target.x, target.z, tc, 2.2f, 0.45f);
        PlaySfx(clipDeath);

        if (mode == GameMode.Gems) DropGems(target);

        if (attacker != null)
        {
            AddFeed(attacker, target);
            if (mode == GameMode.Deathmatch) score[attacker.team]++;
        }
        if (target.isPlayer) ShowCenter("ТЫ ВЫБЫЛ", new Color(1f, 0.54f, 0.59f), 1.6f);
        if (mode == GameMode.Showdown && target.isPlayer) EndGame();
        if (mode == GameMode.Deathmatch && (score[0] >= WIN_SCORE || score[1] >= WIN_SCORE)) EndGame();
    }

    void Respawn(Unit e)
    {
        e.alive = true;
        e.hp = e.maxHp;
        e.ammo = e.maxAmmo;
        e.reloadTimer = 0f;
        e.shootCd = 0f;
        e.superCharge = 0f;
        e.superCd = 0f;
        e.gadgetCd = 0f;
        e.shield = 0f;
        e.shieldT = 0f;
        e.path = null;
        e.pathTimer = 0f;
        e.moving = false;
        e.bobT = 0f;
        e.x = e.spawnX + Random.Range(-0.6f, 0.6f);
        e.z = e.spawnZ + Random.Range(-0.6f, 0.6f);
        if (Collides(e.x, e.z, 0.55f)) { e.x = e.spawnX; e.z = e.spawnZ; }
        e.go.SetActive(true);
        e.go.transform.position = new Vector3(e.x, 0f, e.z);
    }

    void UpdateBot(Unit e, float dt)
    {
        UpdateAmmo(e, dt);

        Unit target = null;
        float best = float.MaxValue;
        for (int i = 0; i < units.Count; i++)
        {
            Unit o = units[i];
            if (!o.alive || o.team == e.team) continue;
            if (!CanSee(e, o)) continue;
            float d = Mathf.Sqrt((o.x - e.x) * (o.x - e.x) + (o.z - e.z) * (o.z - e.z));
            bool vis0 = HasLOS(e.x, e.z, o.x, o.z);
            float sc = d + (vis0 ? 0f : 40f);
            if (sc < best) { best = sc; target = o; }
        }
        if (target != null && e.gadgetCharges > 0 && e.gadgetCd <= 0f)
        {
            float tdx = target.x - e.x, tdz = target.z - e.z;
            float td = Mathf.Sqrt(tdx * tdx + tdz * tdz);
            bool tv = HasLOS(e.x, e.z, target.x, target.z);
            if (e.def.gadgetType == "reload" && e.ammo < 1 && tv) UseGadget(e);
            else if ((e.def.gadgetType == "shield" || e.def.gadgetType == "heal") && e.hp < e.maxHp * 0.4f) UseGadget(e);
            else if (e.def.gadgetType == "dash" && td > 5f && td < 9f)
            {
                e.aim = Mathf.Atan2(tdx, tdz);
                e.go.transform.rotation = Quaternion.Euler(0f, e.aim * Mathf.Rad2Deg, 0f);
                UseGadget(e);
            }
        }

        if (mode == GameMode.Showdown)
        {
            float zd = Mathf.Sqrt(e.x * e.x + e.z * e.z);
            if (zd > zoneRadius - 1.5f)
            {
                float ux = zd > 0.01f ? e.x / zd : 0f, uz = zd > 0.01f ? e.z / zd : 0f;
                MoveEntity(e, -ux * e.def.speed * dt, -uz * e.def.speed * dt);
                e.moving = true;
                e.aim = target != null ? Mathf.Atan2(target.x - e.x, target.z - e.z) : Mathf.Atan2(-ux, -uz);
                e.go.transform.rotation = Quaternion.Euler(0f, e.aim * Mathf.Rad2Deg, 0f);
                if (target != null && HasLOS(e.x, e.z, target.x, target.z) && e.ammo >= 1 && e.shootCd <= 0f)
                    Fire(e, e.aim + (e.def.shotCount > 1 ? 0f : Random.Range(-0.05f, 0.05f)));
                return;
            }
        }

        if (mode == GameMode.Gems)
        {
            GemPickup gBest = null;
            float gd = float.MaxValue;
            for (int i = 0; i < gemsOnField.Count; i++)
            {
                float ddx = gemsOnField[i].x - e.x, ddz = gemsOnField[i].z - e.z;
                float dd = ddx * ddx + ddz * ddz;
                if (dd < gd) { gd = dd; gBest = gemsOnField[i]; }
            }
            gd = Mathf.Sqrt(gd);
            bool goGem = gBest != null && (target == null || gd < 6f || TeamGems(e.team) < 10);
            if (goGem)
            {
                float gx = gBest.x - e.x, gz = gBest.z - e.z;
                float gl = Mathf.Sqrt(gx * gx + gz * gz);
                if (gl > 0.001f)
                {
                    MoveEntity(e, gx / gl * e.def.speed * dt, gz / gl * e.def.speed * dt);
                    e.moving = true;
                    e.aim = target != null ? Mathf.Atan2(target.x - e.x, target.z - e.z) : Mathf.Atan2(gx, gz);
                    e.go.transform.rotation = Quaternion.Euler(0f, e.aim * Mathf.Rad2Deg, 0f);
                    if (target != null && HasLOS(e.x, e.z, target.x, target.z) && e.ammo >= 1 && e.shootCd <= 0f)
                        Fire(e, e.aim + (e.def.shotCount > 1 ? 0f : Random.Range(-0.05f, 0.05f)));
                    return;
                }
            }
        }

        if (mode == GameMode.HotZone)
        {
            float zx = ZONE_X - e.x, zz = ZONE_Z - e.z;
            float zd = Mathf.Sqrt(zx * zx + zz * zz);
            if (zd > 1.6f && (target == null || zd > 3.5f))
            {
                MoveEntity(e, zx / zd * e.def.speed * dt, zz / zd * e.def.speed * dt);
                e.moving = true;
                e.aim = target != null ? Mathf.Atan2(target.x - e.x, target.z - e.z) : Mathf.Atan2(zx, zz);
                e.go.transform.rotation = Quaternion.Euler(0f, e.aim * Mathf.Rad2Deg, 0f);
                if (target != null && HasLOS(e.x, e.z, target.x, target.z) && e.ammo >= 1 && e.shootCd <= 0f)
                    Fire(e, e.aim + (e.def.shotCount > 1 ? 0f : Random.Range(-0.05f, 0.05f)));
                return;
            }
        }

        if (target == null) return;

        float dx = target.x - e.x, dz = target.z - e.z;
        float dist = Mathf.Sqrt(dx * dx + dz * dz);
        if (dist < 0.001f) dist = 0.001f;
        float nx = dx / dist, nz = dz / dist;
        float range = e.def.shotRange;
        bool vis = HasLOS(e.x, e.z, target.x, target.z);

        float mx = 0f, mz = 0f;
        float desired = range * 0.72f;
        if (!vis)
        {
            e.pathTimer -= dt;
            if (e.path == null || e.pathTimer <= 0f)
            {
                e.path = FindPath(e.x, e.z, target.x, target.z) ?? new List<Vector2>();
                e.pathTimer = 0.6f;
            }
            if (e.path.Count > 1 && ((e.path[0].x - e.x) * (e.path[0].x - e.x) + (e.path[0].y - e.z) * (e.path[0].y - e.z)) < 0.55f * 0.55f)
                e.path.RemoveAt(0);

            float wx = target.x, wz = target.z;
            if (e.path.Count > 0) { wx = e.path[0].x; wz = e.path[0].y; }
            float pdx = wx - e.x, pdz = wz - e.z;
            float pl = Mathf.Sqrt(pdx * pdx + pdz * pdz);
            if (pl < 0.001f) pl = 0.001f;
            mx = pdx / pl; mz = pdz / pl;
        }
        else
        {
            e.path = null;
            if (dist > desired) { mx = nx; mz = nz; }
            else if (dist < desired * 0.55f) { mx = -nx; mz = -nz; }
            else
            {
                e.strafeTimer -= dt;
                if (e.strafeTimer <= 0f) { e.strafeDir = -e.strafeDir; e.strafeTimer = Random.Range(1f, 2.4f); }
                mx = -nz * e.strafeDir;
                mz = nx * e.strafeDir;
            }
        }

        float spd = e.def.speed;
        e.moving = (mx * mx + mz * mz) > 0.0025f;
        MoveEntity(e, mx * spd * dt, mz * spd * dt);
        e.go.transform.position = new Vector3(e.x, 0f, e.z);

        e.aim = Mathf.Atan2(dx, dz);
        e.go.transform.rotation = Quaternion.Euler(0f, e.aim * Mathf.Rad2Deg, 0f);

        e.botShootTimer -= dt;
        if (vis && dist < range * 0.95f && e.ammo >= 1 && e.shootCd <= 0f && e.botShootTimer <= 0f)
        {
            float jitter = e.def.shotCount > 1 ? 0f : Random.Range(-0.05f, 0.05f);
            Fire(e, e.aim + jitter);
            e.botShootTimer = Random.Range(0.38f, 0.75f);
        }
        if (e.superCharge >= 100f && vis && dist < range + 3f)
        {
            UseSuper(e, e.aim);
        }
    }

    /* ============================================================ gems & bushes */

    bool InBush(Unit u)
    {
        for (int i = 0; i < bushZones.Count; i++)
        {
            BushZone b = bushZones[i];
            if (Mathf.Abs(u.x - b.x) <= b.hw + 0.3f && Mathf.Abs(u.z - b.z) <= b.hd + 0.3f) return true;
        }
        return false;
    }

    bool CanSee(Unit viewer, Unit target)
    {
        if (!InBush(target)) return true;
        float dx = target.x - viewer.x, dz = target.z - viewer.z;
        return dx * dx + dz * dz <= 3.2f * 3.2f;
    }

    int AliveCount()
    {
        int n = 0;
        for (int i = 0; i < units.Count; i++) if (units[i].alive) n++;
        return n;
    }

    bool PointInCrate(float x, float z, float r)
    {
        for (int i = 0; i < crates.Count; i++)
        {
            Crate c = crates[i];
            if (Mathf.Abs(x - c.x) < 0.62f + r && Mathf.Abs(z - c.z) < 0.62f + r) return true;
        }
        return false;
    }

    void SpawnCrates()
    {
        Vector2[] spots =
        {
            new Vector2(6f, 0f), new Vector2(-6f, 0f), new Vector2(0f, 6f), new Vector2(0f, -6f),
            new Vector2(6f, 6f), new Vector2(-6f, 6f), new Vector2(6f, -6f), new Vector2(-6f, -6f),
            new Vector2(4f, 10f), new Vector2(-4f, 10f), new Vector2(4f, -10f), new Vector2(-4f, -10f)
        };
        for (int i = 0; i < spots.Length; i++)
        {
            float x = spots[i].x, z = spots[i].y;
            if (Collides(x, z, 0.9f)) continue;
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Crate";
            go.transform.SetParent(arenaRoot, false);
            go.transform.localScale = new Vector3(1.1f, 1.1f, 1.1f);
            go.transform.position = new Vector3(x, 0.55f, z);
            Material m = Mat(Color.white);
            m.mainTexture = crateTex;
            m.SetFloat("_Glossiness", 0.1f);
            go.GetComponent<Renderer>().material = m;
            var c = go.GetComponent<Collider>();
            if (c != null) Destroy(c);
            crates.Add(new Crate { go = go, x = x, z = z, hp = 900f, maxHp = 900f });
        }
    }

    void SpawnCubePickup(float x, float z)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "PowerCube";
        go.transform.localScale = Vector3.one * 0.5f;
        go.transform.position = new Vector3(x, 0.75f, z);
        go.transform.rotation = Quaternion.Euler(20f, 35f, 15f);
        go.GetComponent<Renderer>().material = Mat(new Color(1f, 0.78f, 0.25f), true);
        var c = go.GetComponent<Collider>();
        if (c != null) Destroy(c);
        cubePickups.Add(new CubePickup { go = go, x = x, z = z });
    }

    void DestroyCrate(int idx)
    {
        Crate cr = crates[idx];
        crates.RemoveAt(idx);
        SpawnBurst(cr.x, cr.z, new Color(0.85f, 0.62f, 0.32f), 10, 3f);
        SpawnRing(cr.x, cr.z, new Color(1f, 0.8f, 0.35f), 1.8f, 0.35f);
        PlaySfx(clipDeath);
        Destroy(cr.go);
        SpawnCubePickup(cr.x + Random.Range(-0.15f, 0.15f), cr.z + Random.Range(-0.15f, 0.15f));
    }

    void UpdateShowdown(float dt)
    {
        showdownTime += dt;
        float k = Mathf.Clamp01((showdownTime - 15f) / 90f);
        zoneRadius = Mathf.Lerp(30f, 3.5f, k);

        // урон вне безопасной зоны
        for (int i = 0; i < units.Count; i++)
        {
            Unit u = units[i];
            if (!u.alive) continue;
            float d = Mathf.Sqrt(u.x * u.x + u.z * u.z);
            if (d > zoneRadius)
            {
                u.hp -= zoneDps * dt;
                if (u.hp <= 0f) KillUnit(u, null);
            }
        }

        // подбор кубов силы
        for (int i = cubePickups.Count - 1; i >= 0; i--)
        {
            CubePickup c = cubePickups[i];
            c.go.transform.Rotate(0f, 120f * dt, 0f);
            c.go.transform.position = new Vector3(c.x, 0.75f + Mathf.Sin(Time.time * 3f + c.x) * 0.12f, c.z);
            bool taken = false;
            for (int j = 0; j < units.Count; j++)
            {
                Unit u = units[j];
                if (!u.alive) continue;
                float dx = u.x - c.x, dz = u.z - c.z;
                if (dx * dx + dz * dz < 1.05f * 1.05f)
                {
                    u.cubes++;
                    u.maxHp = u.baseMaxHp * (1f + 0.1f * u.cubes);
                    u.hp = Mathf.Min(u.maxHp, u.hp + u.baseMaxHp * 0.1f);
                    u.dmgMul = 1f + 0.1f * u.cubes;
                    PlaySfx(clipGem);
                    SpawnRing(u.x, u.z, new Color(1f, 0.82f, 0.35f), 1.4f, 0.3f);
                    taken = true;
                    break;
                }
            }
            if (taken)
            {
                Destroy(c.go);
                cubePickups.RemoveAt(i);
            }
        }

        // конец боя: остался один
        if (AliveCount() <= 1) EndGame();
    }

    int TeamGems(int team)
    {
        int sum = 0;
        for (int i = 0; i < units.Count; i++)
            if (units[i].alive && units[i].team == team) sum += units[i].gems;
        return sum;
    }

    void SpawnGem(float x, float z)
    {
        if (Collides(x, z, 0.4f))
        {
            x = Random.Range(-2f, 2f);
            z = 5.4f;
        }
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = "Gem";
        go.transform.localScale = new Vector3(0.34f, 0.34f, 0.34f);
        go.transform.position = new Vector3(x, 0.55f, z);
        go.transform.rotation = Quaternion.Euler(35f, 45f, 35f);
        go.GetComponent<Renderer>().material = Mat(new Color(0.25f, 0.9f, 0.85f), true);
        var col = go.GetComponent<Collider>();
        if (col != null) Destroy(col);
        gemsOnField.Add(new GemPickup { go = go, x = x, z = z });
    }

    void UpdateGems(float dt)
    {
        gemSpawnTimer -= dt;
        int total = gemsOnField.Count;
        for (int i = 0; i < units.Count; i++) total += units[i].gems;
        if (gemSpawnTimer <= 0f && total < 16)
        {
            float ang = Random.Range(0f, Mathf.PI * 2f);
            SpawnGem(Mathf.Sin(ang) * 4.6f, Mathf.Cos(ang) * 4.6f);
            gemSpawnTimer = 1.1f;
        }
        for (int i = gemsOnField.Count - 1; i >= 0; i--)
        {
            GemPickup g = gemsOnField[i];
            g.go.transform.Rotate(0f, 90f * dt, 0f);
            bool taken = false;
            for (int u = 0; u < units.Count; u++)
            {
                Unit e = units[u];
                if (!e.alive) continue;
                float dx = e.x - g.x, dz = e.z - g.z;
                if (dx * dx + dz * dz < 1.1f * 1.1f)
                {
                    e.gems++;
                    PlaySfx(clipGem);
                    taken = true;
                    break;
                }
            }
            if (taken)
            {
                Destroy(g.go);
                gemsOnField.RemoveAt(i);
            }
        }

        int g0 = TeamGems(0), g1 = TeamGems(1);
        int lead = (g0 >= 10 && g0 > g1) ? 0 : ((g1 >= 10 && g1 > g0) ? 1 : -1);
        if (lead >= 0)
        {
            if (gemCountdownTeam != lead)
            {
                gemCountdownTeam = lead;
                gemCountdownVal = 15f;
                ShowCenter(lead == 0 ? "УДЕРЖИ КРИСТАЛЛЫ!" : "ВРАГ УДЕРЖИВАЕТ КРИСТАЛЛЫ!",
                    lead == 0 ? new Color(0.25f, 0.84f, 0.78f) : new Color(1f, 0.54f, 0.59f), 1.6f);
            }
            gemCountdownVal -= dt;
            if (gemCountdownVal <= 0f) EndGame();
        }
        else
        {
            gemCountdownTeam = -1;
        }
    }

    void UpdateHotZone(float dt)
    {
        int inside0 = 0, inside1 = 0;
        for (int i = 0; i < units.Count; i++)
        {
            Unit u = units[i];
            if (!u.alive) continue;
            float dx = u.x - ZONE_X, dz = u.z - ZONE_Z;
            if (dx * dx + dz * dz <= ZONE_R * ZONE_R)
            {
                if (u.team == 0) inside0++; else inside1++;
            }
        }
        if (inside0 > 0 && inside1 == 0)
            zoneProgress[0] = Mathf.Min(100f, zoneProgress[0] + dt * (100f / 30f));
        else if (inside1 > 0 && inside0 == 0)
            zoneProgress[1] = Mathf.Min(100f, zoneProgress[1] + dt * (100f / 30f));
        if (zoneProgress[0] >= 100f || zoneProgress[1] >= 100f) EndGame();
    }

    void DropGems(Unit u)
    {
        for (int i = 0; i < u.gems; i++)
            SpawnGem(u.x + Random.Range(-1.6f, 1.6f), u.z + Random.Range(-1.6f, 1.6f));
        u.gems = 0;
    }

    void UpdateVisibility()
    {
        Unit pl = GetPlayer();
        for (int i = 0; i < units.Count; i++)
        {
            Unit u = units[i];
            if (!u.alive) { u.hidden = false; continue; }
            float dx = pl != null ? u.x - pl.x : 0f, dz = pl != null ? u.z - pl.z : 0f;
            bool h = u.team != 0 && InBush(u) && pl != null && (dx * dx + dz * dz) > 3.2f * 3.2f;
            u.hidden = h;
            u.go.SetActive(!h);
        }
    }

    void UpdateCamera(float dt)
    {
        Unit p = GetPlayer();
        float tx = p != null ? p.x : 0f;
        float tz = p != null ? p.z : 0f;
        float k = 1f - Mathf.Exp(-6f * dt);
        camX += (tx - camX) * k;
        camZ += (tz - camZ) * k;
        if (cam == null) return;
        cam.transform.position = new Vector3(camX, 13.5f, camZ + 10f);
        cam.transform.LookAt(new Vector3(camX, 0f, camZ - 1f));
    }

    /* ============================================================ effects */

    void SpawnBurst(float x, float z, Color c, int count, float spread)
    {
        for (int i = 0; i < count; i++)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "FxParticle";
            float sz = Random.Range(0.08f, 0.16f);
            go.transform.localScale = Vector3.one * sz;
            go.transform.position = new Vector3(x, 1.0f, z);
            go.GetComponent<Renderer>().material = Mat(c, true);
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            particles.Add(new Particle
            {
                go = go,
                vel = new Vector3(Random.Range(-spread, spread), Random.Range(1.5f, 4.5f), Random.Range(-spread, spread)),
                life = Random.Range(0.25f, 0.5f), maxLife = 0.5f, size = sz
            });
        }
    }

    void UpdateParticles(float dt)
    {
        for (int i = particles.Count - 1; i >= 0; i--)
        {
            Particle p = particles[i];
            p.life -= dt;
            if (p.life <= 0f)
            {
                Destroy(p.go);
                particles.RemoveAt(i);
                continue;
            }
            p.vel.y -= 9f * dt;
            p.go.transform.position += p.vel * dt;
            float k = Mathf.Clamp01(p.life / p.maxLife);
            p.go.transform.localScale = Vector3.one * (p.size * (0.4f + 0.6f * k));
        }
    }

    void SpawnRing(float x, float z, Color color, float maxR, float life)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = "Ring";
        go.transform.position = new Vector3(x, 0.05f, z);
        go.transform.localScale = new Vector3(1.5f, 0.01f, 1.5f);
        go.GetComponent<Renderer>().material = Mat(color, true);
        var c = go.GetComponent<Collider>();
        if (c != null) Destroy(c);
        effects.Add(new Fx { go = go, life = life, maxLife = life, grow = maxR, ring = true });
    }

    void UpdateEffects(float dt)
    {
        for (int i = effects.Count - 1; i >= 0; i--)
        {
            Fx f = effects[i];
            f.life -= dt;
            if (f.life <= 0f)
            {
                Destroy(f.go);
                effects.RemoveAt(i);
                continue;
            }
            float k = 1f - f.life / f.maxLife;
            float s = 1.5f + k * f.grow * 2f;
            f.go.transform.localScale = new Vector3(s, 0.01f, s);
        }
    }

    void EndGame()
    {
        if (state != GameState.Play) return;
        if (mode == GameMode.Gems)
        {
            score[0] = TeamGems(0);
            score[1] = TeamGems(1);
        }
        else if (mode == GameMode.HotZone)
        {
            score[0] = Mathf.RoundToInt(zoneProgress[0]);
            score[1] = Mathf.RoundToInt(zoneProgress[1]);
        }
        else if (mode == GameMode.Showdown)
        {
            int alive = 0;
            bool playerAlive = false;
            for (int i = 0; i < units.Count; i++)
            {
                if (!units[i].alive) continue;
                alive++;
                if (units[i].isPlayer) playerAlive = true;
            }
            showdownPlace = playerAlive ? Mathf.Max(1, alive) : alive + 1;
            score[0] = showdownPlace == 1 ? 2 : 0;
            score[1] = showdownPlace == 1 ? 0 : 2;
        }
        state = GameState.Over;

        int idx = SelectedIndex();
        int before = trophies[idx];
        int delta;
        if (mode == GameMode.Showdown)
            delta = showdownPlace == 1 ? 10 : (showdownPlace == 2 ? 3 : -4);
        else
            delta = score[0] > score[1] ? 8 : (score[0] == score[1] ? 2 : -4);
        int after = Mathf.Max(0, before + delta);
        lastTrophyDelta = after - before;
        lastPowerGain = 0;
        lastCoinGain = 0;
        if (!shotMenu && !trailerMode && !simShowdown)
        {
            int win = score[0] > score[1] ? 1 : (score[0] == score[1] ? 0 : -1);
            lastPowerGain = win > 0 ? 14 : (win == 0 ? 6 : 5);
            lastCoinGain = win > 0 ? 8 : (win == 0 ? 4 : 2);
            lastPassGain = win > 0 ? 25 : (win == 0 ? 12 : 8);
            PlayerPrefs.SetInt("bp_tokens", PassTokens() + lastPassGain);
            string key = defs[idx].key;
            int lvl = LevelOf(key);
            if (lvl < MAX_LEVEL)
            {
                int pp = PowerPointsOf(key) + lastPowerGain;
                int cap = PPCostFor(lvl);
                if (pp > cap) pp = cap;
                PlayerPrefs.SetInt("pp_" + key, pp);
            }
            else
            {
                lastPowerGain = 0;
            }
            coins += lastCoinGain;
            PlayerPrefs.SetInt("coins", coins);
            trophies[idx] = after;
            PlayerPrefs.SetInt("trophy_" + defs[idx].key, after);
            PlayerPrefs.Save();
            lastRewards.Clear();
            CheckTrophyRoad();
            RefreshMenuSkins();
        }
    }

    int LevelOf(string key)
    {
        if (trailerMode) return 4;
        return Mathf.Clamp(PlayerPrefs.GetInt("lvl_" + key, 1), 1, MAX_LEVEL);
    }

    int PowerPointsOf(string key)
    {
        if (trailerMode) return 37;
        return PlayerPrefs.GetInt("pp_" + key, 0);
    }

    float PowerOf(string key)
    {
        return 1f + 0.05f * (LevelOf(key) - 1);
    }

    int PPCostFor(int lvl) { return 15 * lvl; }
    int CoinCostFor(int lvl) { return 10 * lvl; }

    bool TryUpgrade(string key)
    {
        int lvl = LevelOf(key);
        if (lvl >= MAX_LEVEL) return false;
        int needPP = PPCostFor(lvl);
        int needCoins = CoinCostFor(lvl);
        int pp = PowerPointsOf(key);
        if (pp < needPP || coins < needCoins)
        {
            menuToast = "Не хватает очков силы или монет";
            menuToastT = 1.8f;
            return false;
        }
        pp -= needPP;
        coins -= needCoins;
        PlayerPrefs.SetInt("pp_" + key, pp);
        PlayerPrefs.SetInt("coins", coins);
        PlayerPrefs.SetInt("lvl_" + key, lvl + 1);
        PlayerPrefs.Save();
        menuToast = "Уровень " + (lvl + 1) + "!";
        menuToastT = 1.8f;
        return true;
    }

    int TotalTrophies()
    {
        int sum = 0;
        for (int i = 0; i < trophies.Length; i++) sum += trophies[i];
        return sum;
    }

    bool IsRoadClaimed(int idx)
    {
        return (PlayerPrefs.GetInt("road_mask", 0) & (1 << idx)) != 0;
    }

    void CheckTrophyRoad()
    {
        int total = TotalTrophies();
        int mask = PlayerPrefs.GetInt("road_mask", 0);
        lastRewards.Clear();
        bool changed = false;
        for (int i = 0; i < road.Length; i++)
        {
            if ((mask & (1 << i)) != 0) continue;
            if (total < road[i].threshold) continue;
            mask |= (1 << i);
            RoadReward r = road[i];
            if (r.kind == "coins") { coins += r.amount; PlayerPrefs.SetInt("coins", coins); }
            else if (r.kind == "gems") { gems += r.amount; PlayerPrefs.SetInt("gems", gems); }
            else if (r.kind == "box") { boxes += r.amount; PlayerPrefs.SetInt("boxes", boxes); }
            else if (r.kind == "mode") { PlayerPrefs.SetInt("mode_" + r.skinKey, 1); }
            else if (r.kind == "brawler") { PlayerPrefs.SetInt("unlocked_" + r.skinKey, 1); }
            else if (r.kind == "skin") { PlayerPrefs.SetInt("skin_" + r.skinKey, 1); }
            lastRewards.Add(r.label);
            changed = true;
        }
        if (changed)
        {
            PlayerPrefs.SetInt("road_mask", mask);
            PlayerPrefs.Save();
        }
    }

    Color BodyColorFor(BrawlerDef d)
    {
        SkinDef sk = skins[EquippedSkin(d.key)];
        if (sk.body.a > 0.01f) return sk.body;
        return d.color;
    }

    void ApplySkinColor(Renderer r, Color c, bool emis)
    {
        if (r == null) return;
        r.material.color = c;
        if (r.material.HasProperty("_EmissionColor"))
        {
            if (emis)
            {
                r.material.EnableKeyword("_EMISSION");
                r.material.SetColor("_EmissionColor", c * 1.8f);
            }
            else
            {
                r.material.DisableKeyword("_EMISSION");
                r.material.SetColor("_EmissionColor", Color.black);
            }
        }
    }

    void RefreshMenuSkins()
    {
        if (menuStage == null || menuModels == null) return;
        for (int i = 0; i < menuModels.Length; i++)
        {
            GameObject old = menuModels[i];
            if (old == null) continue;
            Vector3 pos = old.transform.localPosition;
            Vector3 scl = old.transform.localScale;
            Quaternion rot = old.transform.localRotation;
            bool active = old.activeSelf;
            GameObject fresh = CreateUnitVisual(defs[i], 0);
            fresh.transform.SetParent(menuStage, false);
            fresh.transform.localPosition = pos;
            fresh.transform.localScale = scl;
            fresh.transform.localRotation = rot;
            fresh.SetActive(active);
            menuModels[i] = fresh;
            Destroy(old);
        }
    }

    Renderer FindRenderer(Transform root, string name)
    {
        Transform t = root.Find(name);
        return t != null ? t.GetComponent<Renderer>() : null;
    }

    /* ============================================================ menu stage */

    int SelectedIndex()
    {
        for (int i = 0; i < defs.Length; i++) if (defs[i].key == selectedKey) return i;
        return 0;
    }

    void SelectBrawler(int idx)
    {
        if (!IsUnlocked(defs[idx].key))
        {
            menuToast = defs[idx].unlockGems > 0 ? ("Открывается за " + defs[idx].unlockGems + " гемов") : ("Открывается на " + defs[idx].unlockTrophies + " кубках");
            menuToastT = 1.8f;
            return;
        }
        selectedKey = defs[idx].key;
        for (int k = 0; k < menuModels.Length; k++)
            if (menuModels[k] != null) menuModels[k].SetActive(k == idx);
    }

    void BuildMenuStage()
    {
        menuStage = new GameObject("MenuStage").transform;
        menuStage.position = new Vector3(0f, 0f, 80f);

        // пол сцены убран: фон меню — картинка Resources/background.png, сцена рендерится в RenderTexture с прозрачностью

        var pod = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        pod.name = "Podium";
        pod.transform.SetParent(menuStage, false);
        pod.transform.localScale = new Vector3(2.6f, 0.10f, 2.6f);
        pod.transform.localPosition = new Vector3(0f, 0.10f, 0f);
        pod.GetComponent<Renderer>().material = Mat(new Color(0.10f, 0.16f, 0.26f));
        var pc = pod.GetComponent<Collider>();
        if (pc != null) Destroy(pc);

        // кольцо-подсветка на подиуме
        var glow = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        glow.name = "PodiumGlow";
        glow.transform.SetParent(menuStage, false);
        glow.transform.localScale = new Vector3(2.0f, 0.004f, 2.0f);
        glow.transform.localPosition = new Vector3(0f, 0.21f, 0f);
        glow.GetComponent<Renderer>().material = Mat(new Color(0.10f, 0.45f, 0.42f), true);
        var gcol = glow.GetComponent<Collider>();
        if (gcol != null) Destroy(gcol);

        menuModels = new GameObject[defs.Length];
        for (int i = 0; i < defs.Length; i++)
        {
            GameObject m = CreateUnitVisual(defs[i], 0);
            m.transform.SetParent(menuStage, false);
            m.transform.localPosition = new Vector3(0f, 0.22f, 0f);
            m.transform.localScale = Vector3.one * 1.15f;
            m.SetActive(i == SelectedIndex());
            menuModels[i] = m;
        }

        // студийный свет для показа бойца на подиуме
        var keyGo = new GameObject("MenuKey");
        var key = keyGo.AddComponent<Light>();
        key.type = LightType.Point;
        key.range = 7.5f;
        key.intensity = 2.3f;
        key.color = new Color(1f, 0.96f, 1f);
        key.shadows = LightShadows.None;
        keyGo.transform.position = new Vector3(2.0f, 3.2f, 78.2f);

        var rimGo = new GameObject("MenuRim");
        var rim = rimGo.AddComponent<Light>();
        rim.type = LightType.Point;
        rim.range = 7.5f;
        rim.intensity = 1.7f;
        rim.color = new Color(0.68f, 0.45f, 1f);
        rim.shadows = LightShadows.None;
        rimGo.transform.position = new Vector3(-2.2f, 2.6f, 81.6f);
    }

    void UpdateMenuCamera(float dt)
    {
        if (arenaRoot != null && arenaRoot.gameObject.activeSelf) arenaRoot.gameObject.SetActive(false);
        if (menuToastT > 0f) menuToastT -= dt;
        if (cam != null)
        {
            float t = Time.time;
            float ang = Mathf.Sin(t * 0.35f) * 0.22f;
            cam.transform.position = new Vector3(Mathf.Sin(ang) * 7.0f, 2.75f, 80f + Mathf.Cos(ang) * 7.0f);
            cam.transform.LookAt(new Vector3(0f, 0.85f, 80f));
        }
        if (sunT != null)
        {
            // держим тень бойца в кадре
            sunT.position = new Vector3(14f, 28f, 90f);
        }
        int sel = SelectedIndex();
        if (menuModels[sel] != null)
            menuModels[sel].transform.Rotate(0f, 28f * dt, 0f);
    }

    /* ============================================================ GUI */

    void EnsureStyles()
    {
        if (styleText != null) return;
        float scale = Screen.height / 800f;
        if (scale < 0.7f) scale = 0.7f;

        styleText = new GUIStyle(GUI.skin.label);
        styleText.fontSize = Mathf.RoundToInt(18 * scale);
        styleText.normal.textColor = Color.white;

        styleTitle = new GUIStyle(GUI.skin.label);
        styleTitle.fontSize = Mathf.RoundToInt(46 * scale);
        styleTitle.fontStyle = FontStyle.Bold;
        styleTitle.alignment = TextAnchor.MiddleCenter;
        styleTitle.normal.textColor = Color.white;

        styleSmall = new GUIStyle(GUI.skin.label);
        styleSmall.fontSize = Mathf.RoundToInt(13 * scale);
        styleSmall.normal.textColor = new Color(0.75f, 0.8f, 0.9f);

        styleBtn = new GUIStyle(GUI.skin.button);
        styleBtn.fontSize = Mathf.RoundToInt(16 * scale);

        styleInvisible = new GUIStyle();
        styleInvisible.normal.background = null;
        styleInvisible.hover.background = null;
        styleInvisible.active.background = null;
        styleInvisible.normal.textColor = Color.clear;
        styleInvisible.hover.textColor = Color.clear;
        styleInvisible.active.textColor = Color.clear;
    }

    void Border(Rect r, Color c, float t)
    {
        Rect2(r.x, r.y, r.width, t, c);
        Rect2(r.x, r.y + r.height - t, r.width, t, c);
        Rect2(r.x, r.y, t, r.height, c);
        Rect2(r.x + r.width - t, r.y, t, r.height, c);
    }

    bool DrawButton(Rect r, string text, Color bg, Color bgHover, Color textColor, float fontSize, bool active = true)
    {
        bool hover = active && r.Contains(Event.current.mousePosition);
        Color c = active ? (hover ? bgHover : bg) : new Color(0.16f, 0.18f, 0.24f, 0.9f);
        Rect2(r.x, r.y, r.width, r.height, c);
        GUIStyle st = new GUIStyle(styleText);
        st.alignment = TextAnchor.MiddleCenter;
        st.fontSize = Mathf.RoundToInt(fontSize);
        st.fontStyle = FontStyle.Bold;
        st.normal.textColor = active ? textColor : new Color(0.55f, 0.58f, 0.65f);
        GUI.Label(r, text, st);
        if (!active) return false;
        return GUI.Button(r, GUIContent.none, styleInvisible);
    }

    void Rect2(float x, float y, float w, float h, Color c)
    {
        Color old = GUI.color;
        GUI.color = c;
        GUI.DrawTexture(new Rect(x, y, w, h), whiteTex);
        GUI.color = old;
    }

    void OnGUI()
    {
        EnsureStyles();
        if (state == GameState.Menu) { DrawMenu(); return; }
        float gs = Screen.height / 800f;
        DrawGameBackdrop(Screen.width, Screen.height, gs);
        if (state == GameState.Over) { DrawEnd(); return; }
        DrawHud();
        if (paused) DrawPause();
    }

    void BeginGameRender()
    {
        if (cam == null) return;
        int w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
        if (gameRT == null || gameRT.width != w || gameRT.height != h)
        {
            if (gameRT != null)
            {
                cam.targetTexture = null;
                gameRT.Release();
                Destroy(gameRT);
            }
            gameRT = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            gameRT.name = "GameRT";
            gameRT.Create();
        }
        cam.targetTexture = gameRT;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
    }

    void DrawGameBackdrop(float w, float h, float s)
    {
        if (menuBg != null)
        {
            float bw = w * 1.3f, bh = h * 1.3f;
            float bx = -(bw - w) * 0.5f - camX * 5f * s;
            float by = -(bh - h) * 0.5f + camZ * 4f * s;
            GUI.DrawTexture(new Rect(bx, by, bw, bh), menuBg, ScaleMode.StretchToFill, true);
        }
        if (gameRT != null)
            GUI.DrawTexture(new Rect(0, 0, w, h), gameRT, ScaleMode.StretchToFill, true);
    }

    void BeginMenuRender()
    {
        if (cam == null) return;
        int w = Mathf.Max(1, Screen.width), h = Mathf.Max(1, Screen.height);
        if (menuRT == null || menuRT.width != w || menuRT.height != h)
        {
            if (menuRT != null)
            {
                cam.targetTexture = null;
                menuRT.Release();
                Destroy(menuRT);
            }
            menuRT = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
            menuRT.name = "MenuRT";
            menuRT.Create();
        }
        cam.targetTexture = menuRT;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0f, 0f, 0f, 0f);
    }

    void EndMenuRender()
    {
        if (cam == null) return;
        cam.targetTexture = null;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.035f, 0.05f, 0.09f, 1f);
    }

    void DrawMenu()
    {
        float w = Screen.width, h = Screen.height;
        float s = h / 800f;
        if (s < 0.6f) s = 0.6f;

        BeginMenuRender();
        if (menuBg != null)
            GUI.DrawTexture(new Rect(0, 0, w, h), menuBg, ScaleMode.StretchToFill, true);
        if (menuRT != null)
            GUI.DrawTexture(new Rect(0, 0, w, h), menuRT, ScaleMode.StretchToFill, true);

        Rect2(0, 0, w, h, new Color(0.02f, 0.03f, 0.06f, 0.12f));

        DrawMenuTopBar(w, h, s);

        Txt(new Rect(0, 12 * s, w, 40 * s), "ARENA RIFT 3D", 24 * s, new Color(1f, 1f, 1f, 0.94f), TextAnchor.MiddleCenter, FontStyle.Bold);

        if (menuPanel == 0) DrawMenuHome(w, h, s);
        else if (menuPanel == 1) DrawBrawlersPanel(w, h, s);
        else if (menuPanel == 2) DrawShopPanel(w, h, s);
        else if (menuPanel == 3) DrawSettingsPanel(w, h, s);
        else if (menuPanel == 4) DrawTrophyRoadPanel(w, h, s);
        else if (menuPanel == 5) DrawModeSelectPanel(w, h, s);
        else if (menuPanel == 6) DrawBrawlerDetail(w, h, s);
        else if (menuPanel == 7) DrawPassPanel(w, h, s);
        else DrawLootboxPanel(w, h, s);
    }

    void DrawMenuTopBar(float w, float h, float s)
    {
        // профиль: аватар, ник, под ним кубки — как в оригинальной BS
        Rect prof = new Rect(18 * s, 14 * s, 176 * s, 66 * s);
        DrawRound(prof, new Color(0.05f, 0.08f, 0.13f, 0.92f), new Color(0.18f, 0.26f, 0.4f, 0.9f), 20);

        Rect lvl = new Rect(prof.x + 10 * s, prof.y + 11 * s, 44 * s, 44 * s);
        DrawRound(lvl, new Color(0.25f, 0.84f, 0.78f, 1f), new Color(0.05f, 0.3f, 0.28f, 1f), 12);
        Txt(lvl, "1", 24 * s, new Color(0.02f, 0.13f, 0.12f), TextAnchor.MiddleCenter, FontStyle.Bold);

        Txt(new Rect(prof.x + 64 * s, prof.y + 6 * s, 220 * s, 24 * s), "ИГРОК", 16 * s, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
        DrawTrophyIcon(prof.x + 64 * s, prof.y + 33 * s, 24 * s, new Color(1f, 0.78f, 0.28f));
        Txt(new Rect(prof.x + 94 * s, prof.y + 30 * s, 190 * s, 30 * s), TotalTrophies().ToString(), 21 * s, new Color(1f, 0.86f, 0.45f), TextAnchor.MiddleLeft, FontStyle.Bold);

        DrawCurrency(w - 210 * s, 14 * s, 96 * s, 44 * s, s, new Color(1f, 0.8f, 0.25f), coins.ToString());
        DrawCurrency(w - 104 * s, 14 * s, 90 * s, 44 * s, s, new Color(0.3f, 0.9f, 0.85f), gems.ToString());

        Rect set = new Rect(w - 104 * s, 64 * s, 90 * s, 30 * s);
        if (RoundButton(set, "НАСТРОЙКИ", new Color(0.07f, 0.1f, 0.17f, 0.9f), new Color(0.14f, 0.2f, 0.3f, 0.95f), new Color(0.2f, 0.28f, 0.42f, 0.9f), 11 * s, new Color(0.8f, 0.86f, 0.96f, 1f)))
            menuPanel = 3;
    }

    void DrawTrophyIcon(float x, float y, float size, Color c)
    {
        // чаша
        Rect2(x + size * 0.20f, y + size * 0.04f, size * 0.60f, size * 0.46f, c);
        // ручки
        Rect2(x + size * 0.06f, y + size * 0.14f, size * 0.14f, size * 0.24f, c);
        Rect2(x + size * 0.80f, y + size * 0.14f, size * 0.14f, size * 0.24f, c);
        // ножка
        Rect2(x + size * 0.42f, y + size * 0.50f, size * 0.16f, size * 0.20f, c);
        // основание
        Rect2(x + size * 0.20f, y + size * 0.70f, size * 0.60f, size * 0.18f, c);
    }

    void DrawCurrency(float x, float y, float bw, float bh, float s, Color icon, string val)
    {
        Rect r = new Rect(x, y, bw, bh);
        DrawRound(r, new Color(0.05f, 0.08f, 0.13f, 0.92f), new Color(0.18f, 0.26f, 0.4f, 0.9f), 14);
        Rect ic = new Rect(x + 7 * s, y + (bh - 24 * s) / 2f, 24 * s, 24 * s);
        DrawRound(ic, icon, Lighten(icon, 0.25f), 8);
        Txt(new Rect(x + 34 * s, y, bw - 38 * s, bh), val, 16 * s, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
    }

    Color Lighten(Color c, float k)
    {
        return new Color(Mathf.Clamp01(c.r + k), Mathf.Clamp01(c.g + k), Mathf.Clamp01(c.b + k), c.a);
    }

    void DrawMenuHome(float w, float h, float s)
    {
        BrawlerDef d = defs[SelectedIndex()];

        // кнопка трофейного пути под профилем
        Rect roadBtn = new Rect(18 * s, 88 * s, 176 * s, 38 * s);
        if (RoundButton(roadBtn, "ТРОФЕЙНЫЙ ПУТЬ", new Color(0.55f, 0.36f, 0.1f, 0.95f), new Color(0.68f, 0.46f, 0.14f, 1f), new Color(0.3f, 0.18f, 0.04f, 1f), 12 * s, new Color(1f, 0.92f, 0.75f)))
            menuPanel = 4;

        Rect passBtn = new Rect(18 * s, 132 * s, 176 * s, 38 * s);
        if (RoundButton(passBtn, PassButtonText(), new Color(0.4f, 0.25f, 0.72f, 0.95f), new Color(0.5f, 0.33f, 0.85f, 1f), new Color(0.2f, 0.12f, 0.38f, 1f), 12 * s, new Color(0.95f, 0.92f, 1f)))
            menuPanel = 7;

        Rect boxBtn = new Rect(18 * s, 176 * s, 176 * s, 38 * s);
        if (RoundButton(boxBtn, boxes > 0 ? ("ЛУТБОКСЫ  ×" + boxes) : "ЛУТБОКСЫ", new Color(0.72f, 0.4f, 0.1f, 0.95f), new Color(0.86f, 0.5f, 0.14f, 1f), new Color(0.35f, 0.18f, 0.04f, 1f), 12 * s, new Color(1f, 0.94f, 0.8f)))
            menuPanel = 8;

        // карточка режима
        float ecw = 430 * s, ech = 60 * s;
        Rect ec = new Rect((w - ecw) / 2f, h - 302 * s, ecw, ech);
        bool ecHover = ec.Contains(Event.current.mousePosition);
        DrawRound(ec, ecHover ? new Color(0.13f, 0.18f, 0.27f, 0.95f) : new Color(0.08f, 0.11f, 0.18f, 0.92f), new Color(0.25f, 0.34f, 0.5f, 1f), 16);
        DrawModeIcon(new Rect(ec.x + 9 * s, ec.y + 10 * s, 40 * s, 40 * s), mode, s);
        Txt(new Rect(ec.x + 58 * s, ec.y + 6 * s, ecw - 160 * s, 24 * s), ModeName(mode), 16 * s, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
        Txt(new Rect(ec.x + 58 * s, ec.y + 31 * s, ecw - 160 * s, 20 * s), ModeMap(mode), 12 * s, new Color(0.7f, 0.78f, 0.92f), TextAnchor.MiddleLeft);
        Txt(new Rect(ec.x + ecw - 112 * s, ec.y, 104 * s, ech), "СМЕНИТЬ >", 12 * s, new Color(0.55f, 0.85f, 0.8f), TextAnchor.MiddleRight, FontStyle.Bold);
        if (GUI.Button(ec, GUIContent.none, styleInvisible))
        {
            PlaySfx(clipClick);
            menuPanel = 5;
        }

        float nw = 470 * s, nh = 40 * s;
        Rect nameR = new Rect((w - nw) / 2f, h - 232 * s, nw, nh);
        DrawRound(nameR, new Color(0.05f, 0.08f, 0.13f, 0.85f), new Color(0.18f, 0.26f, 0.4f, 0.9f), 14);
        Txt(nameR, d.name + "  ·  УР. " + LevelOf(d.key) + "  ·  " + skins[EquippedSkin(d.key)].name.ToUpper() + "  ·  " + trophies[SelectedIndex()] + " КУБКОВ", 14 * s, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);

        float bw = 360 * s, bh = 92 * s;
        Rect play = new Rect((w - bw) / 2f, h - 180 * s, bw, bh);
        DrawRound(new Rect(play.x, play.y + 6 * s, play.width, play.height), new Color(0f, 0f, 0f, 0.35f), new Color(0f, 0f, 0f, 0f), 24);
        bool hover = play.Contains(Event.current.mousePosition);
        DrawRound(play, hover ? new Color(1f, 0.88f, 0.35f, 1f) : new Color(1f, 0.80f, 0.22f, 1f), new Color(0.45f, 0.30f, 0.05f, 1f), 24);
        Rect playIn = new Rect(play.x + 8 * s, play.y + 8 * s, play.width - 16 * s, play.height - 16 * s);
        DrawRound(playIn, hover ? new Color(1f, 0.93f, 0.52f, 1f) : new Color(1f, 0.86f, 0.33f, 1f), new Color(0f, 0f, 0f, 0f), 18);
        Txt(play, "В БОЙ", 34 * s, new Color(0.16f, 0.10f, 0.02f), TextAnchor.MiddleCenter, FontStyle.Bold);
        if (GUI.Button(play, GUIContent.none, styleInvisible)) StartGame(selectedKey);

        float iw = 96 * s, ih = 96 * s;
        Rect brawl = new Rect(20 * s, h - ih - 22 * s, iw, ih);
        if (RoundButton(brawl, "БОЙЦЫ", new Color(0.13f, 0.42f, 0.72f, 1f), new Color(0.2f, 0.52f, 0.86f, 1f), new Color(0.05f, 0.18f, 0.36f, 1f), 14 * s, new Color(0.95f, 0.98f, 1f, 1f)))
            menuPanel = 1;

        Rect shop = new Rect(w - iw - 20 * s, h - ih - 22 * s, iw, ih);
        if (RoundButton(shop, "МАГАЗИН", new Color(0.52f, 0.28f, 0.72f, 1f), new Color(0.62f, 0.36f, 0.84f, 1f), new Color(0.24f, 0.1f, 0.36f, 1f), 13 * s, new Color(0.98f, 0.95f, 1f, 1f)))
            menuPanel = 2;
    }

    void DrawBrawlersPanel(float w, float h, float s)
    {
        float pw = 820 * s, ph = 560 * s;
        Rect p = new Rect((w - pw) / 2f, (h - ph) / 2f, pw, ph);
        DrawRound(p, new Color(0.05f, 0.08f, 0.13f, 0.97f), new Color(0.22f, 0.32f, 0.48f, 1f), 24);
        Txt(new Rect(p.x, p.y + 12 * s, pw, 34 * s), "БОЙЦЫ", 22 * s, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        Txt(new Rect(p.x + 20 * s, p.y + 46 * s, pw - 40 * s, 22 * s), "Нажми на бойца, чтобы открыть подробности", 12 * s, new Color(0.65f, 0.73f, 0.88f), TextAnchor.MiddleCenter);

        Rect close = new Rect(p.x + pw - 48 * s, p.y + 10 * s, 36 * s, 36 * s);
        if (RoundButton(close, "×", new Color(0.18f, 0.22f, 0.3f, 1f), new Color(0.3f, 0.15f, 0.2f, 1f), new Color(0.3f, 0.38f, 0.5f, 0.9f), 20 * s, new Color(0.9f, 0.93f, 1f, 1f)))
            menuPanel = 0;

        float cw = 180 * s, ch = 220 * s, gap = 12 * s;
        int cols = 4;
        float total = cw * cols + gap * (cols - 1);
        float x0 = p.x + (pw - total) / 2f;
        float y0 = p.y + 80 * s;

        for (int i = 0; i < defs.Length; i++)
        {
            BrawlerDef d = defs[i];
            bool sel = d.key == selectedKey;
            int col = i % cols, row = i / cols;
            Rect tile = new Rect(x0 + col * (cw + gap), y0 + row * (ch + gap), cw, ch);
            bool hover = tile.Contains(Event.current.mousePosition);
            DrawRound(tile, sel ? new Color(0.10f, 0.20f, 0.26f, 1f) : new Color(0.07f, 0.10f, 0.16f, 1f),
                sel ? new Color(0.25f, 0.84f, 0.78f, 1f) : (hover ? new Color(0.35f, 0.45f, 0.62f, 0.9f) : new Color(0.16f, 0.22f, 0.34f, 1f)), 16);

            Rect port = new Rect(tile.x + 10 * s, tile.y + 10 * s, cw - 20 * s, 96 * s);
            DrawSkinPortrait(port, d, skins[EquippedSkin(d.key)], s);

            if (!IsUnlocked(d.key))
            {
                DrawRound(port, new Color(0.02f, 0.03f, 0.06f, 0.78f), new Color(0f, 0f, 0f, 0f), 12);
                string req = d.unlockGems > 0 ? (d.unlockGems + " гемов") : (d.unlockTrophies + " кубков");
                Txt(port, "ЗАКРЫТ\n" + req, 12 * s, new Color(0.82f, 0.88f, 1f), TextAnchor.MiddleCenter, FontStyle.Bold);
            }

            Rect badge = new Rect(tile.x + 10 * s, tile.y + 10 * s, 62 * s, 24 * s);
            DrawRound(badge, new Color(0.06f, 0.09f, 0.15f, 0.95f), new Color(0.3f, 0.42f, 0.6f, 1f), 8);
            Txt(badge, "Ур. " + LevelOf(d.key), 11 * s, new Color(1f, 0.86f, 0.45f), TextAnchor.MiddleCenter, FontStyle.Bold);

            if (sel)
            {
                Rect dot = new Rect(tile.x + cw - 34 * s, tile.y + 12 * s, 22 * s, 22 * s);
                DrawRound(dot, new Color(0.25f, 0.84f, 0.78f, 1f), new Color(0.04f, 0.3f, 0.28f, 1f), 11);
            }

            Txt(new Rect(tile.x + 8 * s, tile.y + 112 * s, cw - 16 * s, 22 * s), d.name, 18 * s, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
            Txt(new Rect(tile.x + 8 * s, tile.y + 132 * s, cw - 16 * s, 18 * s), d.role.ToUpper(), 10 * s, new Color(0.6f, 0.68f, 0.82f), TextAnchor.MiddleCenter);

            DrawTrophyIcon(tile.x + cw / 2f - 34 * s, tile.y + 152 * s, 18 * s, new Color(1f, 0.78f, 0.28f));
            Txt(new Rect(tile.x + cw / 2f - 10 * s, tile.y + 148 * s, 60 * s, 26 * s), trophies[i].ToString(), 15 * s, new Color(1f, 0.86f, 0.45f), TextAnchor.MiddleLeft, FontStyle.Bold);

            int lvl = LevelOf(d.key);
            bool maxed = lvl >= MAX_LEVEL;
            Rect barBg = new Rect(tile.x + 14 * s, tile.y + 178 * s, cw - 28 * s, 8 * s);
            DrawRound(barBg, new Color(1f, 1f, 1f, 0.12f), new Color(0f, 0f, 0f, 0f), 4);
            if (!maxed)
            {
                float k = Mathf.Clamp01(PowerPointsOf(d.key) / (float)Mathf.Max(1, PPCostFor(lvl)));
                if (k > 0f) DrawRound(new Rect(barBg.x, barBg.y, barBg.width * k, barBg.height), new Color(0.35f, 0.65f, 1f, 1f), new Color(0f, 0f, 0f, 0f), 4);
            }
            Txt(new Rect(tile.x + 8 * s, tile.y + 190 * s, cw - 16 * s, 20 * s),
                maxed ? "МАКС. УРОВЕНЬ" : "ОП " + PowerPointsOf(d.key) + " / " + PPCostFor(lvl), 11 * s,
                new Color(0.65f, 0.78f, 0.95f), TextAnchor.MiddleCenter, FontStyle.Bold);

            if (GUI.Button(tile, GUIContent.none, styleInvisible))
            {
                PlaySfx(clipClick);
                detailIndex = i;
                menuPanel = 6;
            }
        }
    }

    void DrawBrawlerDetail(float w, float h, float s)
    {
        int i = Mathf.Clamp(detailIndex, 0, defs.Length - 1);
        BrawlerDef d = defs[i];
        float pw = 880 * s, ph = 560 * s;
        Rect p = new Rect((w - pw) / 2f, (h - ph) / 2f, pw, ph);
        DrawRound(p, new Color(0.05f, 0.08f, 0.13f, 0.97f), new Color(0.22f, 0.32f, 0.48f, 1f), 24);

        Rect back = new Rect(p.x + 16 * s, p.y + 12 * s, 108 * s, 36 * s);
        if (RoundButton(back, "< НАЗАД", new Color(0.12f, 0.16f, 0.24f, 1f), new Color(0.18f, 0.24f, 0.34f, 1f), new Color(0.16f, 0.22f, 0.34f, 1f), 12 * s, new Color(0.85f, 0.9f, 1f)))
            menuPanel = 1;

        Txt(new Rect(p.x, p.y + 12 * s, pw, 34 * s), d.name + "  ·  " + d.role.ToUpper(), 22 * s, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);

        Rect close = new Rect(p.x + pw - 48 * s, p.y + 10 * s, 36 * s, 36 * s);
        if (RoundButton(close, "×", new Color(0.18f, 0.22f, 0.3f, 1f), new Color(0.3f, 0.15f, 0.2f, 1f), new Color(0.3f, 0.38f, 0.5f, 0.9f), 20 * s, new Color(0.9f, 0.93f, 1f, 1f)))
            menuPanel = 0;

        Rect port = new Rect(p.x + 24 * s, p.y + 66 * s, 280 * s, 300 * s);
        DrawSkinPortrait(port, d, skins[EquippedSkin(d.key)], s);

        Rect badge = new Rect(p.x + 36 * s, p.y + 78 * s, 80 * s, 32 * s);
        DrawRound(badge, new Color(0.06f, 0.09f, 0.15f, 0.95f), new Color(0.3f, 0.42f, 0.6f, 1f), 9);
        Txt(badge, "Ур. " + LevelOf(d.key), 14 * s, new Color(1f, 0.86f, 0.45f), TextAnchor.MiddleCenter, FontStyle.Bold);

        int lvl = LevelOf(d.key);
        bool maxed = lvl >= MAX_LEVEL;
        int needPP = maxed ? 0 : PPCostFor(lvl);
        int pp = PowerPointsOf(d.key);
        Rect barBg = new Rect(p.x + 24 * s, p.y + 380 * s, 280 * s, 16 * s);
        DrawRound(barBg, new Color(1f, 1f, 1f, 0.12f), new Color(0f, 0f, 0f, 0f), 8);
        if (!maxed)
        {
            float k = Mathf.Clamp01(pp / (float)Mathf.Max(1, needPP));
            if (k > 0f) DrawRound(new Rect(barBg.x, barBg.y, barBg.width * k, barBg.height), new Color(0.35f, 0.65f, 1f, 1f), new Color(0f, 0f, 0f, 0f), 8);
        }
        Txt(new Rect(p.x + 24 * s, p.y + 400 * s, 280 * s, 22 * s), maxed ? "МАКС. УРОВЕНЬ" : "Очки силы " + pp + " / " + needPP, 12 * s, new Color(0.7f, 0.8f, 0.95f), TextAnchor.MiddleCenter, FontStyle.Bold);

        Rect up = new Rect(p.x + 24 * s, p.y + 430 * s, 280 * s, 48 * s);
        bool unlocked = IsUnlocked(d.key);
        if (!unlocked)
        {
            if (d.unlockGems > 0)
            {
                if (RoundButton(up, "ОТКРЫТЬ · " + d.unlockGems + " гемов", new Color(0.25f, 0.84f, 0.78f, 1f), new Color(0.36f, 0.95f, 0.87f, 1f), new Color(0.04f, 0.2f, 0.18f, 1f), 13 * s, new Color(0.02f, 0.13f, 0.12f)))
                    TryUnlockWithGems(i);
            }
            else
            {
                DrawRound(up, new Color(0.16f, 0.18f, 0.24f, 1f), new Color(0.28f, 0.34f, 0.46f, 1f), 10);
                Txt(up, "НУЖНО " + d.unlockTrophies + " КУБКОВ", 12 * s, new Color(0.65f, 0.7f, 0.82f), TextAnchor.MiddleCenter, FontStyle.Bold);
            }
        }
        else if (maxed)
        {
            DrawRound(up, new Color(0.12f, 0.3f, 0.26f, 1f), new Color(0.2f, 0.5f, 0.42f, 1f), 14);
            Txt(up, "МАКС. УРОВЕНЬ", 14 * s, new Color(0.55f, 0.85f, 0.75f), TextAnchor.MiddleCenter, FontStyle.Bold);
        }
        else if (RoundButton(up, "УЛУЧШИТЬ · " + CoinCostFor(lvl) + " монет", new Color(0.75f, 0.5f, 0.15f, 1f), new Color(0.86f, 0.6f, 0.2f, 1f), new Color(0.35f, 0.22f, 0.05f, 1f), 14 * s, new Color(0.1f, 0.06f, 0.01f)))
            TryUpgrade(d.key);

        DrawTrophyIcon(p.x + 24 * s, p.y + 492 * s, 26 * s, new Color(1f, 0.78f, 0.28f));
        Txt(new Rect(p.x + 56 * s, p.y + 488 * s, 200 * s, 30 * s), "Кубки: " + trophies[i], 15 * s, new Color(1f, 0.86f, 0.45f), TextAnchor.MiddleLeft, FontStyle.Bold);

        float rx = p.x + 336 * s, rw = pw - 372 * s;
        float ry = p.y + 66 * s;
        Txt(new Rect(rx, ry, rw, 76 * s), d.desc, 13 * s, new Color(0.8f, 0.86f, 0.96f), TextAnchor.UpperLeft, FontStyle.Normal, true);
        ry += 84 * s;

        float power = PowerOf(d.key);
        Txt(new Rect(rx, ry, rw, 24 * s), "HP: " + Mathf.RoundToInt(d.hp * power) + "   ·   Скорость: " + d.speed.ToString("F1") + "   ·   Урон: " + Mathf.RoundToInt(d.shotDmg * power) + (d.shotCount > 1 ? " × " + d.shotCount : ""), 13 * s, new Color(0.75f, 0.85f, 0.98f), TextAnchor.MiddleLeft);
        ry += 30 * s;
        Txt(new Rect(rx, ry, rw, 24 * s), "Супер: " + d.superName, 13 * s, new Color(1f, 0.82f, 0.4f), TextAnchor.MiddleLeft);
        ry += 28 * s;

        Rect gicon = new Rect(rx, ry, 52 * s, 52 * s);
        DrawGadgetIcon(gicon, d.gadgetType, s);
        Txt(new Rect(rx + 62 * s, ry - 3 * s, rw - 62 * s, 22 * s),
            "Гаджет · Q  ·  " + d.gadgetName, 13 * s, new Color(0.7f, 0.9f, 1f), TextAnchor.MiddleLeft, FontStyle.Bold);
        Txt(new Rect(rx + 62 * s, ry + 20 * s, rw - 62 * s, 32 * s),
            d.gadgetDesc + " · 3 заряда", 11 * s, new Color(0.62f, 0.72f, 0.86f), TextAnchor.UpperLeft, FontStyle.Normal, true);
        ry += 60 * s;

        Rect sicon = new Rect(rx, ry, 52 * s, 52 * s);
        DrawStarIcon(sicon, d.starType, s);
        Txt(new Rect(rx + 62 * s, ry - 3 * s, rw - 62 * s, 22 * s),
            "Звезда  ·  " + d.starName, 13 * s, new Color(1f, 0.86f, 0.5f), TextAnchor.MiddleLeft, FontStyle.Bold);
        Txt(new Rect(rx + 62 * s, ry + 20 * s, rw - 62 * s, 32 * s),
            d.starDesc, 11 * s, new Color(0.62f, 0.72f, 0.86f), TextAnchor.UpperLeft, FontStyle.Normal, true);
        ry += 64 * s;

        if (unlocked)
        {
            Rect skb = new Rect(rx, ry, rw, 44 * s);
            if (RoundButton(skb, "Скин: " + skins[EquippedSkin(d.key)].name, new Color(0.16f, 0.22f, 0.36f, 1f), new Color(0.22f, 0.3f, 0.48f, 1f), new Color(0.22f, 0.28f, 0.42f, 1f), 14 * s, new Color(0.9f, 0.93f, 1f)))
                EquipSkin(d.key, NextOwnedSkin(d.key, EquippedSkin(d.key)));
            ry += 56 * s;

            bool sel = d.key == selectedKey;
            Rect pick = new Rect(rx, ry, rw, 52 * s);
            if (sel)
            {
                DrawRound(pick, new Color(0.12f, 0.34f, 0.3f, 1f), new Color(0.2f, 0.5f, 0.42f, 1f), 14);
                Txt(pick, "ВЫБРАН", 15 * s, new Color(0.55f, 0.85f, 0.75f), TextAnchor.MiddleCenter, FontStyle.Bold);
            }
            else if (RoundButton(pick, "ВЫБРАТЬ", new Color(0.25f, 0.84f, 0.78f, 1f), new Color(0.36f, 0.95f, 0.87f, 1f), new Color(0.04f, 0.2f, 0.18f, 1f), 15 * s, new Color(0.02f, 0.13f, 0.12f)))
            {
                SelectBrawler(i);
                menuPanel = 0;
            }
        }
        else
        {
            Rect req = new Rect(rx, ry, rw, 52 * s);
            DrawRound(req, new Color(0.1f, 0.12f, 0.18f, 1f), new Color(0.24f, 0.3f, 0.42f, 1f), 14);
            string txt = d.unlockGems > 0
                ? ("Цена: " + d.unlockGems + " гемов")
                : ("Открывается на трофейном пути за " + d.unlockTrophies + " кубков");
            Txt(req, txt, 13 * s, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        if (menuToastT > 0f)
            Txt(new Rect(p.x, p.y + ph - 32 * s, pw, 24 * s), menuToast, 13 * s, new Color(1f, 0.86f, 0.45f), TextAnchor.MiddleCenter, FontStyle.Bold);
    }

    void DrawTrophyRoadPanel(float w, float h, float s)
    {
        float pw = 840 * s, ph = 470 * s;
        Rect p = new Rect((w - pw) / 2f, (h - ph) / 2f, pw, ph);
        DrawRound(p, new Color(0.05f, 0.08f, 0.13f, 0.97f), new Color(0.22f, 0.32f, 0.48f, 1f), 24);

        Txt(new Rect(p.x, p.y + 12 * s, pw, 34 * s), "ТРОФЕЙНЫЙ ПУТЬ", 22 * s, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        Txt(new Rect(p.x + 20 * s, p.y + 46 * s, pw - 40 * s, 24 * s),
            "Кубков: " + TotalTrophies() + "  ·  " + NextRoadText(), 14 * s, new Color(1f, 0.84f, 0.4f), TextAnchor.MiddleCenter, FontStyle.Bold);

        Rect close = new Rect(p.x + pw - 48 * s, p.y + 10 * s, 36 * s, 36 * s);
        if (RoundButton(close, "×", new Color(0.18f, 0.22f, 0.3f, 1f), new Color(0.3f, 0.15f, 0.2f, 1f), new Color(0.3f, 0.38f, 0.5f, 0.9f), 20 * s, new Color(0.9f, 0.93f, 1f, 1f)))
            menuPanel = 0;

        Rect view = new Rect(p.x + 16 * s, p.y + 82 * s, pw - 32 * s, ph - 104 * s);
        float gap = 150 * s;
        float contentW = gap * road.Length + 80 * s;
        float rowH = view.height;
        roadScroll = GUI.BeginScrollView(view, roadScroll, new Rect(0, 0, contentW, rowH), false, false);

        float cy = rowH * 0.42f;
        float x0 = 50 * s;
        float x1 = x0 + (road.Length - 1) * gap;

        Rect2(x0, cy - 3 * s, x1 - x0, 6 * s, new Color(0.13f, 0.18f, 0.28f, 1f));

        float px = x0;
        for (int i = 0; i < road.Length; i++)
            if (TotalTrophies() >= road[i].threshold) px = x0 + i * gap;
        if (px > x0) Rect2(x0, cy - 3 * s, px - x0, 6 * s, new Color(1f, 0.72f, 0.2f, 1f));

        int total = TotalTrophies();
        for (int i = 0; i < road.Length; i++)
        {
            RoadReward r = road[i];
            float x = x0 + i * gap;
            bool claimed = IsRoadClaimed(i);
            bool reached = total >= r.threshold;

            Txt(new Rect(x - 60 * s, cy - 76 * s, 120 * s, 30 * s), r.threshold.ToString(), 18 * s,
                reached ? new Color(1f, 0.86f, 0.4f) : new Color(0.55f, 0.62f, 0.78f), TextAnchor.MiddleCenter, FontStyle.Bold);

            float d = 62 * s;
            Rect node = new Rect(x - d / 2f, cy - d / 2f, d, d);
            Color fill = claimed ? new Color(0.16f, 0.42f, 0.34f, 1f) : (reached ? new Color(0.42f, 0.3f, 0.08f, 1f) : new Color(0.1f, 0.13f, 0.2f, 1f));
            Color border = claimed ? new Color(0.35f, 0.85f, 0.6f, 1f) : (reached ? new Color(1f, 0.78f, 0.28f, 1f) : new Color(0.24f, 0.3f, 0.44f, 1f));
            DrawRound(node, fill, border, Mathf.RoundToInt(d / 2f));

            float isz = 30 * s;
            Rect ir = new Rect(x - isz / 2f, cy - isz / 2f, isz, isz);
            if (r.kind == "coins")
            {
                DrawRound(ir, new Color(1f, 0.8f, 0.25f, 1f), new Color(0.5f, 0.34f, 0.06f, 1f), 8);
            }
            else if (r.kind == "gems")
            {
                DrawRound(ir, new Color(0.3f, 0.9f, 0.85f, 1f), new Color(0.08f, 0.4f, 0.38f, 1f), 8);
            }
            else if (r.kind == "brawler")
            {
                BrawlerDef bd = GetDef(r.skinKey);
                DrawRound(ir, bd.color, new Color(0.05f, 0.07f, 0.12f, 1f), 8);
                Txt(ir, bd.name.Substring(0, 1), 16 * s, new Color(0.02f, 0.05f, 0.08f), TextAnchor.MiddleCenter, FontStyle.Bold);
            }
            else if (r.kind == "box")
            {
                DrawRound(ir, new Color(1f, 0.62f, 0.2f, 1f), new Color(0.4f, 0.2f, 0.05f, 1f), 8);
                Txt(ir, "Л", 15 * s, new Color(0.12f, 0.06f, 0.02f), TextAnchor.MiddleCenter, FontStyle.Bold);
            }
            else if (r.kind == "mode")
            {
                Color mc = r.skinKey == "gems" ? new Color(0.25f, 0.9f, 0.85f) : new Color(1f, 0.55f, 0.2f);
                DrawRound(ir, mc, new Color(0.08f, 0.1f, 0.16f, 1f), 8);
                Txt(ir, r.skinKey == "gems" ? "К" : "Г", 15 * s, new Color(0.03f, 0.06f, 0.1f), TextAnchor.MiddleCenter, FontStyle.Bold);
            }
            else
            {
                DrawRound(ir, new Color(1f, 0.78f, 0.2f, 1f), new Color(0.5f, 0.34f, 0.06f, 1f), 8);
                string sk = r.skinKey.Replace("gold_", "");
                string nm = "Б";
                foreach (var dd in defs) if (dd.key == sk) nm = dd.name.Substring(0, 1);
                Txt(ir, nm, 16 * s, new Color(0.16f, 0.1f, 0.02f), TextAnchor.MiddleCenter, FontStyle.Bold);
            }

            Txt(new Rect(x - 70 * s, cy + 42 * s, 140 * s, 40 * s), r.label, 12 * s,
                claimed ? new Color(0.7f, 0.9f, 0.82f) : new Color(0.75f, 0.82f, 0.94f), TextAnchor.UpperCenter, FontStyle.Bold, true);

            Txt(new Rect(x - 70 * s, cy + 84 * s, 140 * s, 22 * s),
                claimed ? "ПОЛУЧЕНО" : ("НУЖНО " + r.threshold),
                11 * s, claimed ? new Color(0.4f, 0.85f, 0.65f) : new Color(0.55f, 0.62f, 0.78f), TextAnchor.MiddleCenter, FontStyle.Bold);
        }

        GUI.EndScrollView();
    }

    string NextRoadText()
    {
        for (int i = 0; i < road.Length; i++)
            if (!IsRoadClaimed(i)) return "следующая награда за " + road[i].threshold;
        return "всё пройдено";
    }

    void DrawShopPanel(float w, float h, float s)
    {
        float pw = 820 * s, ph = 580 * s;
        Rect p = new Rect((w - pw) / 2f, (h - ph) / 2f, pw, ph);
        DrawRound(p, new Color(0.05f, 0.08f, 0.13f, 0.97f), new Color(0.22f, 0.32f, 0.48f, 1f), 24);
        Txt(new Rect(p.x, p.y + 12 * s, pw, 34 * s), "МАГАЗИН", 22 * s, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);

        DrawCurrency(p.x + 16 * s, p.y + 14 * s, 100 * s, 34 * s, s, new Color(1f, 0.8f, 0.25f), coins.ToString());
        DrawCurrency(p.x + 122 * s, p.y + 14 * s, 90 * s, 34 * s, s, new Color(0.3f, 0.9f, 0.85f), gems.ToString());

        Rect close = new Rect(p.x + pw - 48 * s, p.y + 10 * s, 36 * s, 36 * s);
        if (RoundButton(close, "×", new Color(0.18f, 0.22f, 0.3f, 1f), new Color(0.3f, 0.15f, 0.2f, 1f), new Color(0.3f, 0.38f, 0.5f, 0.9f), 20 * s, new Color(0.9f, 0.93f, 1f, 1f)))
            menuPanel = 0;

        Rect t1 = new Rect(p.x + 24 * s, p.y + 56 * s, 176 * s, 38 * s);
        Rect t2 = new Rect(p.x + 208 * s, p.y + 56 * s, 130 * s, 38 * s);
        if (RoundButton(t1, "ЕЖЕДНЕВНЫЕ",
            shopTab == 0 ? new Color(0.25f, 0.84f, 0.78f, 1f) : new Color(0.12f, 0.16f, 0.24f, 1f),
            shopTab == 0 ? new Color(0.32f, 0.92f, 0.86f, 1f) : new Color(0.18f, 0.24f, 0.34f, 1f),
            new Color(0.16f, 0.22f, 0.34f, 1f), 13 * s,
            shopTab == 0 ? new Color(0.02f, 0.13f, 0.12f) : new Color(0.85f, 0.9f, 1f)))
            shopTab = 0;
        if (RoundButton(t2, "СКИНЫ",
            shopTab == 1 ? new Color(0.25f, 0.84f, 0.78f, 1f) : new Color(0.12f, 0.16f, 0.24f, 1f),
            shopTab == 1 ? new Color(0.32f, 0.92f, 0.86f, 1f) : new Color(0.18f, 0.24f, 0.34f, 1f),
            new Color(0.16f, 0.22f, 0.34f, 1f), 13 * s,
            shopTab == 1 ? new Color(0.02f, 0.13f, 0.12f) : new Color(0.85f, 0.9f, 1f)))
            shopTab = 1;

        Rect t3 = new Rect(p.x + 346 * s, p.y + 56 * s, 130 * s, 38 * s);
        if (RoundButton(t3, "БОЙЦЫ",
            shopTab == 2 ? new Color(0.25f, 0.84f, 0.78f, 1f) : new Color(0.12f, 0.16f, 0.24f, 1f),
            shopTab == 2 ? new Color(0.32f, 0.92f, 0.86f, 1f) : new Color(0.18f, 0.24f, 0.34f, 1f),
            new Color(0.16f, 0.22f, 0.34f, 1f), 13 * s,
            shopTab == 2 ? new Color(0.02f, 0.13f, 0.12f) : new Color(0.85f, 0.9f, 1f)))
            shopTab = 2;

        if (shopTab == 0) DrawShopDaily(p, s);
        else if (shopTab == 1) DrawShopSkins(p, s);
        else DrawShopBrawlers(p, s);

        if (menuToastT > 0f)
            Txt(new Rect(p.x, p.y + ph - 42 * s, pw, 24 * s), menuToast, 13 * s, new Color(1f, 0.6f, 0.55f), TextAnchor.MiddleCenter, FontStyle.Bold);
    }

    void DrawShopBrawlers(Rect p, float s)
    {
        int n = defs.Length;
        float rowH = 58 * s, gap = 4 * s;
        float totalH = n * rowH + (n - 1) * gap;
        float y0 = p.y + 104 * s + Mathf.Max(0f, (p.height - 104 * s - 46 * s - totalH) / 2f);

        for (int i = 0; i < n; i++)
        {
            BrawlerDef d = defs[i];
            Rect row = new Rect(p.x + 26 * s, y0 + i * (rowH + gap), p.width - 52 * s, rowH);
            DrawRound(row, new Color(0.07f, 0.10f, 0.16f, 1f), new Color(0.16f, 0.22f, 0.34f, 1f), 14);

            Rect port = new Rect(row.x + 8 * s, row.y + 7 * s, 44 * s, 44 * s);
            DrawSkinPortrait(port, d, skins[EquippedSkin(d.key)], s);

            Txt(new Rect(row.x + 62 * s, row.y + 6 * s, row.width - 250 * s, 24 * s), d.name, 16 * s, Color.white, TextAnchor.MiddleLeft, FontStyle.Bold);
            Txt(new Rect(row.x + 62 * s, row.y + 28 * s, row.width - 250 * s, 20 * s), d.role.ToUpper(), 11 * s, new Color(0.6f, 0.68f, 0.82f), TextAnchor.MiddleLeft);

            Rect act = new Rect(row.x + row.width - 190 * s, row.y + 9 * s, 178 * s, 40 * s);
            bool unlocked = IsUnlocked(d.key);
            if (unlocked)
            {
                bool sel = d.key == selectedKey;
                DrawRound(act, sel ? new Color(0.12f, 0.34f, 0.3f, 1f) : new Color(0.14f, 0.2f, 0.3f, 1f), new Color(0.2f, 0.5f, 0.42f, 1f), 12);
                Txt(act, sel ? "ВЫБРАН" : "ОТКРЫТ", 13 * s, sel ? new Color(0.55f, 0.85f, 0.75f) : new Color(0.75f, 0.86f, 0.95f), TextAnchor.MiddleCenter, FontStyle.Bold);
            }
            else if (d.unlockGems > 0)
            {
                if (RoundButton(act, "КУПИТЬ · " + d.unlockGems + " гемов", new Color(0.25f, 0.84f, 0.78f, 1f), new Color(0.36f, 0.95f, 0.87f, 1f), new Color(0.04f, 0.2f, 0.18f, 1f), 12 * s, new Color(0.02f, 0.13f, 0.12f)))
                {
                    TryUnlockWithGems(i);
                }
            }
            else
            {
                DrawRound(act, new Color(0.16f, 0.18f, 0.24f, 1f), new Color(0.28f, 0.34f, 0.46f, 1f), 12);
                Txt(act, "ТРОФ. ПУТЬ · " + d.unlockTrophies, 12 * s, new Color(0.65f, 0.7f, 0.82f), TextAnchor.MiddleCenter, FontStyle.Bold);
            }
        }
    }

    void RectRot(float cx, float cy, float w, float h, float ang, Color c)
    {
        Matrix4x4 old = GUI.matrix;
        GUIUtility.RotateAroundPivot(ang, new Vector2(cx, cy));
        Rect2(cx - w / 2f, cy - h / 2f, w, h, c);
        GUI.matrix = old;
    }

    void DrawPhantomPortrait(Rect r, BrawlerDef def, SkinDef sk, float s)
    {
        Color body = sk.body.a > 0.01f ? sk.body : def.color;
        Color hairDark = new Color(body.r * 0.55f, body.g * 0.55f, body.b * 0.55f + 0.06f);
        Color hairHi = body;
        Color white = new Color(0.93f, 0.94f, 0.98f);
        float cx = r.x + r.width / 2f, w = r.width, h = r.height;

        DrawRound(r, new Color(0.07f, 0.09f, 0.15f, 1f), new Color(0.2f, 0.27f, 0.4f, 1f), 12);
        if (sk.emissive)
            DrawRound(new Rect(cx - w * 0.3f, r.y + h * 0.15f, w * 0.6f, h * 0.7f), new Color(body.r, body.g, body.b, 0.22f), new Color(0f, 0f, 0f, 0f), 26);

        float ty = r.y + h * 0.3f;
        RectRot(cx - w * 0.26f, ty, w * 0.16f, h * 0.34f, 32f, hairHi);
        RectRot(cx - w * 0.1f, ty - h * 0.04f, w * 0.17f, h * 0.4f, 14f, hairDark);
        RectRot(cx + w * 0.05f, ty - h * 0.04f, w * 0.17f, h * 0.4f, -12f, hairHi);
        RectRot(cx + w * 0.24f, ty, w * 0.16f, h * 0.34f, -32f, hairDark);

        float hd = w * 0.42f;
        DrawRound(new Rect(cx - hd / 2f, r.y + h * 0.22f, hd, hd), new Color(0.94f, 0.78f, 0.63f), new Color(1f, 1f, 1f, 0.08f), Mathf.RoundToInt(hd * 0.5f));

        DrawRound(new Rect(cx - hd * 0.5f, r.y + h * 0.15f, hd, hd * 0.3f), new Color(0.14f, 0.1f, 0.22f), new Color(0.3f, 0.2f, 0.45f, 1f), Mathf.RoundToInt(hd * 0.12f));
        Color lens = new Color(0.55f, 0.3f, 0.95f, 1f);
        DrawRound(new Rect(cx - hd * 0.4f, r.y + h * 0.17f, hd * 0.38f, hd * 0.2f), lens, new Color(0, 0, 0, 0), 6);
        DrawRound(new Rect(cx + hd * 0.02f, r.y + h * 0.17f, hd * 0.38f, hd * 0.2f), lens, new Color(0, 0, 0, 0), 6);
        RectRot(cx + hd * 0.21f, r.y + h * 0.24f, hd * 0.2f, hd * 0.05f, 45f, white);
        RectRot(cx + hd * 0.21f, r.y + h * 0.24f, hd * 0.2f, hd * 0.05f, -45f, white);

        DrawRound(new Rect(cx - hd * 0.34f, r.y + h * 0.36f, hd * 0.26f, hd * 0.24f), white, new Color(0, 0, 0, 0), 6);
        DrawRound(new Rect(cx + hd * 0.08f, r.y + h * 0.36f, hd * 0.26f, hd * 0.24f), white, new Color(0, 0, 0, 0), 6);
        DrawRound(new Rect(cx - hd * 0.26f, r.y + h * 0.39f, hd * 0.12f, hd * 0.15f), sk.visor, new Color(0, 0, 0, 0), 3);
        DrawRound(new Rect(cx + hd * 0.16f, r.y + h * 0.39f, hd * 0.12f, hd * 0.15f), sk.visor, new Color(0, 0, 0, 0), 3);
        RectRot(cx - hd * 0.2f, r.y + h * 0.34f, hd * 0.26f, hd * 0.05f, -16f, hairDark);
        RectRot(cx + hd * 0.2f, r.y + h * 0.34f, hd * 0.26f, hd * 0.05f, 16f, hairDark);
        RectRot(cx, r.y + h * 0.5f, hd * 0.22f, hd * 0.04f, 0f, new Color(0.45f, 0.26f, 0.25f));

        float sw = w * 0.6f, sh = h * 0.34f;
        DrawRound(new Rect(cx - sw / 2f, r.y + h * 0.56f, sw, sh), body, new Color(0.16f, 0.1f, 0.28f, 1f), Mathf.RoundToInt(sw * 0.18f));
        DrawRound(new Rect(cx - sw * 0.1f, r.y + h * 0.62f, sw * 0.2f, sw * 0.24f), white, new Color(0, 0, 0, 0), 6);
        RectRot(cx + sw * 0.22f, r.y + h * 0.68f, sw * 0.2f, sw * 0.05f, 45f, white);
        RectRot(cx + sw * 0.22f, r.y + h * 0.68f, sw * 0.2f, sw * 0.05f, -45f, white);

        DrawRound(new Rect(cx - w * 0.3f, r.y + h * 0.9f, w * 0.6f, h * 0.05f), new Color(body.r * 0.5f, body.g * 0.5f, body.b * 0.5f, 1f), new Color(0, 0, 0, 0), 20);
    }

    void DrawGadgetIcon(Rect r, string type, float s)
    {
        DrawRound(r, new Color(0.10f, 0.14f, 0.24f, 1f), new Color(0.45f, 0.62f, 0.95f, 1f), 12);
        float cx = r.x + r.width / 2f, cy = r.y + r.height / 2f, u = r.width;
        Color c = new Color(0.65f, 0.85f, 1f);
        if (type == "dash")
        {
            Rect2(cx - u * 0.30f, cy - u * 0.06f, u * 0.44f, u * 0.12f, c);
            RectRot(cx + u * 0.12f, cy - u * 0.14f, u * 0.34f, u * 0.11f, -42f, c);
            RectRot(cx + u * 0.12f, cy + u * 0.14f, u * 0.34f, u * 0.11f, 42f, c);
            Rect2(cx - u * 0.30f, cy + u * 0.22f, u * 0.5f, u * 0.07f, new Color(c.r, c.g, c.b, 0.5f));
        }
        else if (type == "reload")
        {
            for (int i = 0; i < 3; i++)
                DrawRound(new Rect(cx - u * 0.29f + i * u * 0.2f, cy - u * 0.28f, u * 0.15f, u * 0.56f),
                    new Color(1f, 0.8f, 0.35f), new Color(0.4f, 0.25f, 0.05f, 1f), 6);
        }
        else if (type == "shield")
        {
            DrawRound(new Rect(cx - u * 0.26f, cy - u * 0.3f, u * 0.52f, u * 0.4f),
                new Color(0.45f, 0.8f, 1f), new Color(0.1f, 0.3f, 0.5f, 1f), 8);
            RectRot(cx, cy + u * 0.14f, u * 0.38f, u * 0.38f, 45f, new Color(0.45f, 0.8f, 1f));
            Rect2(cx - u * 0.12f, cy - u * 0.16f, u * 0.24f, u * 0.08f, new Color(1f, 1f, 1f, 0.85f));
        }
        else
        {
            DrawRound(new Rect(cx - u * 0.3f, cy - u * 0.1f, u * 0.6f, u * 0.2f),
                new Color(0.45f, 0.95f, 0.6f), new Color(0.08f, 0.3f, 0.15f, 1f), 8);
            DrawRound(new Rect(cx - u * 0.1f, cy - u * 0.3f, u * 0.2f, u * 0.6f),
                new Color(0.45f, 0.95f, 0.6f), new Color(0.08f, 0.3f, 0.15f, 1f), 8);
        }
    }

    void DrawStarIcon(Rect r, string type, float s)
    {
        DrawRound(r, new Color(0.16f, 0.13f, 0.08f, 1f), new Color(1f, 0.82f, 0.35f, 1f), 12);
        float cx = r.x + r.width / 2f, cy = r.y + r.height / 2f, u = r.width;
        Color c = new Color(1f, 0.86f, 0.4f);
        Color dark = new Color(0.42f, 0.27f, 0.05f, 1f);
        if (type == "armor")
        {
            DrawRound(new Rect(cx - u * 0.25f, cy - u * 0.3f, u * 0.5f, u * 0.38f), c, dark, 8);
            RectRot(cx, cy + u * 0.12f, u * 0.36f, u * 0.36f, 45f, c);
            RectRot(cx, cy - u * 0.04f, u * 0.18f, u * 0.18f, 45f, dark);
        }
        else if (type == "damage")
        {
            RectRot(cx, cy, u * 0.44f, u * 0.44f, 0f, c);
            RectRot(cx, cy, u * 0.44f, u * 0.44f, 45f, c);
            Rect2(cx - u * 0.09f, cy - u * 0.09f, u * 0.18f, u * 0.18f, dark);
        }
        else if (type == "far")
        {
            Rect2(cx - u * 0.3f, cy - u * 0.06f, u * 0.6f, u * 0.12f, c);
            Rect2(cx - u * 0.06f, cy - u * 0.3f, u * 0.12f, u * 0.6f, c);
            Rect2(cx - u * 0.11f, cy - u * 0.11f, u * 0.22f, u * 0.22f, dark);
        }
        else if (type == "splash")
        {
            Rect2(cx - u * 0.14f, cy - u * 0.14f, u * 0.28f, u * 0.28f, c);
            for (int i = 0; i < 6; i++)
            {
                float a = i * 60f * Mathf.Deg2Rad;
                RectRot(cx + Mathf.Sin(a) * u * 0.28f, cy - Mathf.Cos(a) * u * 0.28f, u * 0.12f, u * 0.22f, -i * 60f, c);
            }
            Rect2(cx - u * 0.06f, cy - u * 0.06f, u * 0.12f, u * 0.12f, dark);
        }
        else
        {
            DrawRound(new Rect(cx - u * 0.3f, cy - u * 0.1f, u * 0.6f, u * 0.2f), c, dark, 8);
            DrawRound(new Rect(cx - u * 0.1f, cy - u * 0.3f, u * 0.2f, u * 0.6f), c, dark, 8);
            RectRot(cx + u * 0.24f, cy + u * 0.22f, u * 0.2f, u * 0.2f, 45f, c);
        }
    }

    void DrawSkinPortrait(Rect r, BrawlerDef def, SkinDef sk, float s)
    {
        if (def.key == "phantom")
        {
            DrawPhantomPortrait(r, def, sk, s);
            return;
        }
        Color body = sk.body.a > 0.01f ? sk.body : def.color;
        DrawRound(r, new Color(0.09f, 0.12f, 0.2f, 1f), new Color(0.2f, 0.27f, 0.4f, 1f), 12);
        float cx = r.x + r.width / 2f;

        if (sk.emissive)
        {
            float ax = r.width * 0.46f, ay = r.height * 0.52f;
            DrawRound(new Rect(cx - ax / 2f, r.y + r.height * 0.30f, ax, ay), new Color(body.r, body.g, body.b, 0.28f), new Color(0f, 0f, 0f, 0f), 26);
        }

        Rect glow = new Rect(cx - r.width * 0.28f, r.y + r.height * 0.74f, r.width * 0.56f, r.height * 0.1f);
        DrawRound(glow, new Color(body.r * 0.55f, body.g * 0.55f, body.b * 0.55f, 1f), new Color(0f, 0f, 0f, 0f), 20);

        float bw = r.width * 0.34f, bh = r.height * 0.4f;
        DrawRound(new Rect(cx - bw / 2f, r.y + r.height * 0.36f, bw, bh), body, new Color(1f, 1f, 1f, 0.12f), Mathf.RoundToInt(bw * 0.5f));

        Color hairDark = new Color(body.r * 0.5f, body.g * 0.5f, body.b * 0.5f + 0.06f);
        float ty = r.y + r.height * 0.3f;
        RectRot(cx - r.width * 0.26f, ty, r.width * 0.16f, r.height * 0.32f, 30f, body);
        RectRot(cx - r.width * 0.1f, ty - r.height * 0.04f, r.width * 0.17f, r.height * 0.38f, 12f, hairDark);
        RectRot(cx + r.width * 0.05f, ty - r.height * 0.04f, r.width * 0.17f, r.height * 0.38f, -12f, body);
        RectRot(cx + r.width * 0.24f, ty, r.width * 0.16f, r.height * 0.32f, -30f, hairDark);

        float hd = r.width * 0.42f;
        DrawRound(new Rect(cx - hd / 2f, r.y + r.height * 0.22f, hd, hd), new Color(0.94f, 0.78f, 0.63f), new Color(1f, 1f, 1f, 0.08f), Mathf.RoundToInt(hd * 0.5f));

        DrawRound(new Rect(cx - hd * 0.34f, r.y + r.height * 0.34f, hd * 0.26f, hd * 0.26f), new Color(0.97f, 0.97f, 1f), new Color(0, 0, 0, 0), 6);
        DrawRound(new Rect(cx + hd * 0.08f, r.y + r.height * 0.34f, hd * 0.26f, hd * 0.26f), new Color(0.97f, 0.97f, 1f), new Color(0, 0, 0, 0), 6);
        DrawRound(new Rect(cx - hd * 0.26f, r.y + r.height * 0.38f, hd * 0.12f, hd * 0.16f), sk.visor, new Color(0, 0, 0, 0), 3);
        DrawRound(new Rect(cx + hd * 0.16f, r.y + r.height * 0.38f, hd * 0.12f, hd * 0.16f), sk.visor, new Color(0, 0, 0, 0), 3);
        RectRot(cx - hd * 0.2f, r.y + r.height * 0.32f, hd * 0.26f, hd * 0.05f, -14f, hairDark);
        RectRot(cx + hd * 0.2f, r.y + r.height * 0.32f, hd * 0.26f, hd * 0.05f, 14f, hairDark);
        RectRot(cx, r.y + r.height * 0.5f, hd * 0.2f, hd * 0.04f, 0f, new Color(0.45f, 0.26f, 0.25f));
    }

    void DrawShopDaily(Rect p, float s)
    {
        System.DateTime now = System.DateTime.Now;
        System.TimeSpan left = now.Date.AddDays(1) - now;
        Txt(new Rect(p.x + 20 * s, p.y + 100 * s, p.width - 40 * s, 22 * s),
            "Ежедневные предложения · обновится через " + left.ToString(@"hh\:mm"), 13 * s, new Color(0.7f, 0.78f, 0.94f), TextAnchor.MiddleCenter);

        int day = (int)(now.Date - new System.DateTime(2025, 1, 1)).TotalDays;
        int n = skins.Length - 2;
        int start = ((day % n) + n) % n;
        float cw = 174 * s, ch = 296 * s, gap = 12 * s;
        int shown = Mathf.Min(4, n);
        float total = cw * shown + gap * (shown - 1);
        float x0 = p.x + (p.width - total) / 2f;
        float y0 = p.y + 132 * s;

        for (int i = 0; i < shown; i++)
        {
            int k = 2 + ((start + i) % n);
            SkinDef sk = skins[k];
            Rect card = new Rect(x0 + i * (cw + gap), y0, cw, ch);
            bool owned = SkinOwned(selectedKey, k);
            DrawRound(card, new Color(0.07f, 0.10f, 0.16f, 1f), new Color(0.16f, 0.22f, 0.34f, 1f), 14);

            Rect port = new Rect(card.x + 10 * s, card.y + 10 * s, cw - 20 * s, 140 * s);
            DrawSkinPortrait(port, defs[SelectedIndex()], sk, s);

            Rect badge = new Rect(card.x + 14 * s, card.y + 14 * s, 56 * s, 24 * s);
            DrawRound(badge, new Color(0.85f, 0.25f, 0.25f, 1f), new Color(0.5f, 0.1f, 0.1f, 1f), 8);
            Txt(badge, "-20%", 12 * s, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);

            Txt(new Rect(card.x + 8 * s, card.y + 158 * s, cw - 16 * s, 24 * s), sk.name, 15 * s, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);

            bool forGems = sk.priceGems > 0;
            int basePrice = forGems ? sk.priceGems : sk.priceCoins;
            int price = Mathf.Max(1, Mathf.RoundToInt(basePrice * 0.8f));
            string unit = forGems ? " гемов" : " монет";
            Color curColor = forGems ? new Color(0.3f, 0.9f, 0.85f) : new Color(1f, 0.82f, 0.3f);

            Txt(new Rect(card.x + 8 * s, card.y + 184 * s, cw - 16 * s, 20 * s), basePrice + unit, 11 * s, new Color(0.5f, 0.56f, 0.7f), TextAnchor.MiddleCenter);
            Txt(new Rect(card.x + 8 * s, card.y + 204 * s, cw - 16 * s, 26 * s), price + unit, 17 * s, curColor, TextAnchor.MiddleCenter, FontStyle.Bold);

            Rect buy = new Rect(card.x + 12 * s, card.y + ch - 52 * s, cw - 24 * s, 40 * s);
            if (owned)
            {
                DrawRound(buy, new Color(0.12f, 0.34f, 0.3f, 1f), new Color(0.2f, 0.5f, 0.42f, 1f), 12);
                Txt(buy, "КУПЛЕНО", 13 * s, new Color(0.55f, 0.85f, 0.75f), TextAnchor.MiddleCenter, FontStyle.Bold);
            }
            else if (RoundButton(buy, "КУПИТЬ", new Color(0.75f, 0.5f, 0.15f, 1f), new Color(0.86f, 0.6f, 0.2f, 1f), new Color(0.35f, 0.22f, 0.05f, 1f), 13 * s, new Color(0.1f, 0.06f, 0.01f)))
            {
                TryBuySkin(k, price, forGems);
            }
        }
    }

    void DrawShopSkins(Rect p, float s)
    {
        int chipN = defs.Length;
        float chipW = (p.width - 52 * s - (chipN - 1) * 8 * s) / chipN;
        for (int i = 0; i < defs.Length; i++)
        {
            Rect chip = new Rect(p.x + 26 * s + i * (chipW + 8 * s), p.y + 102 * s, chipW, 34 * s);
            bool sel = defs[i].key == selectedKey;
            if (RoundButton(chip, defs[i].name,
                sel ? new Color(0.25f, 0.84f, 0.78f, 1f) : new Color(0.12f, 0.16f, 0.24f, 1f),
                sel ? new Color(0.32f, 0.92f, 0.86f, 1f) : new Color(0.18f, 0.24f, 0.34f, 1f),
                new Color(0.16f, 0.22f, 0.34f, 1f), 13 * s,
                sel ? new Color(0.02f, 0.13f, 0.12f) : new Color(0.85f, 0.9f, 1f)))
                SelectBrawler(i);
        }

        int count = skins.Length - 1;
        float cw = 148 * s, ch = 248 * s, gap = 7 * s;
        float total = cw * count + gap * (count - 1);
        float x0 = p.x + (p.width - total) / 2f;
        float y0 = p.y + 150 * s;

        for (int k = 1; k < skins.Length; k++)
        {
            SkinDef sk = skins[k];
            Rect card = new Rect(x0 + (k - 1) * (cw + gap), y0, cw, ch);
            bool owned = SkinOwned(selectedKey, k);
            bool equipped = EquippedSkin(selectedKey) == k;
            DrawRound(card, equipped ? new Color(0.10f, 0.20f, 0.26f, 1f) : new Color(0.07f, 0.10f, 0.16f, 1f),
                equipped ? new Color(0.25f, 0.84f, 0.78f, 1f) : new Color(0.16f, 0.22f, 0.34f, 1f), 14);

            Rect port = new Rect(card.x + 10 * s, card.y + 10 * s, cw - 20 * s, 104 * s);
            DrawSkinPortrait(port, defs[SelectedIndex()], sk, s);

            Txt(new Rect(card.x + 4 * s, card.y + 120 * s, cw - 8 * s, 22 * s), sk.name, 14 * s, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);

            string priceText;
            Color pc;
            if (k == 1) { priceText = "Трофейный путь"; pc = new Color(1f, 0.82f, 0.4f); }
            else if (sk.priceGems > 0) { priceText = sk.priceGems + " гемов"; pc = new Color(0.3f, 0.9f, 0.85f); }
            else { priceText = sk.priceCoins + " монет"; pc = new Color(1f, 0.82f, 0.3f); }
            Txt(new Rect(card.x + 4 * s, card.y + 142 * s, cw - 8 * s, 20 * s), owned ? "Куплено" : priceText, 11 * s, owned ? new Color(0.5f, 0.8f, 0.68f) : pc, TextAnchor.MiddleCenter);

            Rect btn = new Rect(card.x + 8 * s, card.y + ch - 52 * s, cw - 16 * s, 38 * s);
            if (equipped)
            {
                DrawRound(btn, new Color(0.12f, 0.34f, 0.3f, 1f), new Color(0.2f, 0.5f, 0.42f, 1f), 12);
                Txt(btn, "ВЫБРАНО", 12 * s, new Color(0.55f, 0.85f, 0.75f), TextAnchor.MiddleCenter, FontStyle.Bold);
            }
            else if (owned)
            {
                if (RoundButton(btn, "ВЫБРАТЬ", new Color(0.25f, 0.84f, 0.78f, 1f), new Color(0.36f, 0.95f, 0.87f, 1f), new Color(0.04f, 0.2f, 0.18f, 1f), 12 * s, new Color(0.02f, 0.13f, 0.12f)))
                    EquipSkin(selectedKey, k);
            }
            else if (k == 1)
            {
                if (RoundButton(btn, "ТРОФ. ПУТЬ", new Color(0.16f, 0.18f, 0.24f, 1f), new Color(0.2f, 0.22f, 0.3f, 1f), new Color(0.28f, 0.34f, 0.46f, 1f), 12 * s, new Color(0.65f, 0.7f, 0.82f)))
                {
                    menuToast = "Награда трофейного пути";
                    menuToastT = 1.8f;
                }
            }
            else
            {
                if (RoundButton(btn, "КУПИТЬ", new Color(0.75f, 0.5f, 0.15f, 1f), new Color(0.86f, 0.6f, 0.2f, 1f), new Color(0.35f, 0.22f, 0.05f, 1f), 12 * s, new Color(0.1f, 0.06f, 0.01f)))
                {
                    if (sk.priceGems > 0) TryBuySkin(k, sk.priceGems, true);
                    else TryBuySkin(k, sk.priceCoins, false);
                }
            }
        }
    }

    bool TryBuySkin(int idx, int price, bool withGems)
    {
        if (SkinOwned(selectedKey, idx)) { EquipSkin(selectedKey, idx); return true; }
        if (withGems)
        {
            if (gems < price) { menuToast = "Не хватает гемов"; menuToastT = 1.8f; return false; }
            gems -= price;
            PlayerPrefs.SetInt("gems", gems);
        }
        else
        {
            if (coins < price) { menuToast = "Не хватает монет"; menuToastT = 1.8f; return false; }
            coins -= price;
            PlayerPrefs.SetInt("coins", coins);
        }
        PlayerPrefs.SetInt("shop_skins", PlayerPrefs.GetInt("shop_skins", 0) | (1 << (idx - 2)));
        PlayerPrefs.Save();
        EquipSkin(selectedKey, idx);
        return true;
    }

    void DrawSettingsPanel(float w, float h, float s)
    {
        float pw = 520 * s, ph = 320 * s;
        Rect p = new Rect((w - pw) / 2f, (h - ph) / 2f, pw, ph);
        DrawRound(p, new Color(0.05f, 0.08f, 0.13f, 0.97f), new Color(0.22f, 0.32f, 0.48f, 1f), 22);
        Txt(new Rect(p.x, p.y + 14 * s, pw, 34 * s), "НАСТРОЙКИ", 22 * s, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);

        Rect close = new Rect(p.x + pw - 48 * s, p.y + 10 * s, 36 * s, 36 * s);
        if (RoundButton(close, "×", new Color(0.18f, 0.22f, 0.3f, 1f), new Color(0.3f, 0.15f, 0.2f, 1f), new Color(0.3f, 0.38f, 0.5f, 0.9f), 20 * s, new Color(0.9f, 0.93f, 1f, 1f)))
            menuPanel = 0;

        bool musicOn = PlayerPrefs.GetInt("music", 1) == 1;
        bool sfxOn = PlayerPrefs.GetInt("sfx", 1) == 1;

        Rect mb = new Rect(p.x + 40 * s, p.y + 86 * s, pw - 80 * s, 52 * s);
        if (RoundButton(mb, "МУЗЫКА: " + (musicOn ? "ВКЛ" : "ВЫКЛ"),
            musicOn ? new Color(0.25f, 0.84f, 0.78f, 1f) : new Color(0.18f, 0.2f, 0.28f, 1f),
            musicOn ? new Color(0.36f, 0.95f, 0.87f, 1f) : new Color(0.24f, 0.27f, 0.36f, 1f),
            new Color(0.04f, 0.2f, 0.18f, 1f), 17 * s, new Color(0.92f, 0.97f, 1f)))
        {
            musicOn = !musicOn;
            PlayerPrefs.SetInt("music", musicOn ? 1 : 0);
            PlayerPrefs.Save();
            if (musicSource != null) musicSource.mute = !musicOn;
        }

        Rect sb = new Rect(p.x + 40 * s, p.y + 154 * s, pw - 80 * s, 52 * s);
        if (RoundButton(sb, "ЗВУКИ: " + (sfxOn ? "ВКЛ" : "ВЫКЛ"),
            sfxOn ? new Color(0.25f, 0.84f, 0.78f, 1f) : new Color(0.18f, 0.2f, 0.28f, 1f),
            sfxOn ? new Color(0.36f, 0.95f, 0.87f, 1f) : new Color(0.24f, 0.27f, 0.36f, 1f),
            new Color(0.04f, 0.2f, 0.18f, 1f), 17 * s, new Color(0.92f, 0.97f, 1f)))
        {
            sfxOn = !sfxOn;
            PlayerPrefs.SetInt("sfx", sfxOn ? 1 : 0);
            PlayerPrefs.Save();
        }

        Rect back = new Rect(p.x + (pw - 180 * s) / 2f, p.y + ph - 70 * s, 180 * s, 46 * s);
        if (RoundButton(back, "НАЗАД", new Color(0.25f, 0.84f, 0.78f, 1f), new Color(0.36f, 0.95f, 0.87f, 1f), new Color(0.04f, 0.2f, 0.18f, 1f), 16 * s, new Color(0.02f, 0.13f, 0.12f)))
            menuPanel = 0;
    }

    int ModeRequiredTrophies(GameMode m)
    {
        if (m == GameMode.Gems) return 25;
        if (m == GameMode.HotZone) return 60;
        return 0;
    }

    bool IsModeUnlocked(GameMode m)
    {
        int need = ModeRequiredTrophies(m);
        if (need <= 0) return true;
        string id = m == GameMode.Gems ? "gems" : "hotzone";
        if (PlayerPrefs.GetInt("mode_" + id, 0) == 1) return true;
        if (TotalTrophies() >= need)
        {
            PlayerPrefs.SetInt("mode_" + id, 1);
            PlayerPrefs.Save();
            return true;
        }
        return false;
    }

    string ModeName(GameMode m)
    {
        if (m == GameMode.Gems) return "КРИСТАЛЛЫ";
        if (m == GameMode.HotZone) return "ГОРЯЧАЯ ЗОНА";
        if (m == GameMode.Showdown) return "СТОЛКНОВЕНИЕ";
        return "БОЙ ДО 10";
    }

    string ModeMap(GameMode m)
    {
        if (m == GameMode.Gems) return "Кристальный центр";
        if (m == GameMode.HotZone) return "Пылающий круг";
        if (m == GameMode.Showdown) return "Ночная арена";
        return "Арена";
    }

    string ModeDesc(GameMode m)
    {
        if (m == GameMode.Gems) return "Собирай кристаллы и удержи 10 штук 15 секунд.";
        if (m == GameMode.HotZone) return "Стой в зоне и набери 100% захвата, пока враг не сделал то же.";
        if (m == GameMode.Showdown) return "Все против всех: ломай ящики, собирай кубы силы и останься последним. Зона сжимается!";
        return "Командный бой: кто первым наберёт 10 убийств.";
    }

    void DrawModeIcon(Rect r, GameMode m, float s)
    {
        Color c = m == GameMode.Gems ? new Color(0.25f, 0.9f, 0.85f)
            : (m == GameMode.HotZone ? new Color(1f, 0.55f, 0.2f) : (m == GameMode.Showdown ? new Color(0.78f, 0.42f, 1f) : new Color(0.45f, 0.75f, 1f)));
        Color bg = new Color(c.r * 0.22f, c.g * 0.22f, c.b * 0.22f, 1f);
        DrawRound(r, bg, c, 10);
        float cx = r.x + r.width / 2f, cy = r.y + r.height / 2f, d = r.width * 0.34f;
        if (m == GameMode.Gems)
        {
            Rect2(cx - d * 0.6f, cy - d * 0.6f, d * 1.2f, d * 1.2f, c);
        }
        else if (m == GameMode.HotZone)
        {
            Rect2(cx - d * 0.9f, cy - d * 0.9f, d * 1.8f, d * 1.8f, c);
            Rect2(cx - d * 0.5f, cy - d * 0.5f, d * 1.0f, d * 1.0f, bg);
        }
        else if (m == GameMode.Showdown)
        {
            RectRot(cx, cy, d * 1.5f, d * 1.5f, 45f, c);
            RectRot(cx, cy, d * 0.55f, d * 0.55f, 45f, bg);
        }
        else
        {
            Rect2(cx - d * 0.9f, cy - d * 0.15f, d * 1.8f, d * 0.3f, c);
            Rect2(cx - d * 0.15f, cy - d * 0.9f, d * 0.3f, d * 1.8f, c);
        }
    }

    void DrawModeSelectPanel(float w, float h, float s)
    {
        float pw = 780 * s, ph = 700 * s;
        Rect p = new Rect((w - pw) / 2f, (h - ph) / 2f, pw, ph);
        DrawRound(p, new Color(0.05f, 0.08f, 0.13f, 0.97f), new Color(0.22f, 0.32f, 0.48f, 1f), 24);
        Txt(new Rect(p.x, p.y + 12 * s, pw, 34 * s), "ВЫБОР РЕЖИМА", 22 * s, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);

        Rect close = new Rect(p.x + pw - 48 * s, p.y + 10 * s, 36 * s, 36 * s);
        if (RoundButton(close, "×", new Color(0.18f, 0.22f, 0.3f, 1f), new Color(0.3f, 0.15f, 0.2f, 1f), new Color(0.3f, 0.38f, 0.5f, 0.9f), 20 * s, new Color(0.9f, 0.93f, 1f, 1f)))
            menuPanel = 0;

        GameMode[] modes = { GameMode.Deathmatch, GameMode.Gems, GameMode.HotZone, GameMode.Showdown };
        for (int i = 0; i < modes.Length; i++)
        {
            GameMode m = modes[i];
            Rect row = new Rect(p.x + 26 * s, p.y + 64 * s + i * 142 * s, pw - 52 * s, 134 * s);
            bool unlockedM = IsModeUnlocked(m);
            bool sel = mode == m;
            bool hover = unlockedM && row.Contains(Event.current.mousePosition);
            DrawRound(row, !unlockedM ? new Color(0.06f, 0.08f, 0.12f, 1f) : (sel ? new Color(0.10f, 0.20f, 0.26f, 1f) : new Color(0.07f, 0.10f, 0.16f, 1f)),
                !unlockedM ? new Color(0.18f, 0.22f, 0.32f, 1f) : (sel ? new Color(0.25f, 0.84f, 0.78f, 1f) : (hover ? new Color(0.35f, 0.45f, 0.62f, 0.9f) : new Color(0.16f, 0.22f, 0.34f, 1f))), 16);

            Rect thumb = new Rect(row.x + 12 * s, row.y + 12 * s, 110 * s, 110 * s);
            DrawRound(thumb, new Color(0.04f, 0.06f, 0.1f, 1f), new Color(0.2f, 0.28f, 0.42f, 1f), 14);
            DrawModeIcon(new Rect(thumb.x + 29 * s, thumb.y + 29 * s, 52 * s, 52 * s), m, s);
            if (!unlockedM)
            {
                DrawRound(new Rect(thumb.x + 16 * s, thumb.y + 42 * s, 78 * s, 26 * s), new Color(0.03f, 0.04f, 0.07f, 0.92f), new Color(0.3f, 0.35f, 0.48f, 1f), 8);
                Txt(new Rect(thumb.x + 16 * s, thumb.y + 42 * s, 78 * s, 26 * s), "ЗАКРЫТО", 10 * s, new Color(0.8f, 0.85f, 0.95f), TextAnchor.MiddleCenter, FontStyle.Bold);
            }

            Txt(new Rect(row.x + 138 * s, row.y + 14 * s, row.width - 300 * s, 30 * s), ModeName(m), 20 * s,
                unlockedM ? Color.white : new Color(0.6f, 0.66f, 0.8f), TextAnchor.MiddleLeft, FontStyle.Bold);
            string mapLine = unlockedM ? ModeMap(m) : ("Откроется на " + ModeRequiredTrophies(m) + " кубках трофейного пути");
            Txt(new Rect(row.x + 138 * s, row.y + 46 * s, row.width - 300 * s, 22 * s), mapLine, 13 * s,
                unlockedM ? new Color(1f, 0.82f, 0.4f) : new Color(0.72f, 0.66f, 0.5f), TextAnchor.MiddleLeft);
            Txt(new Rect(row.x + 138 * s, row.y + 74 * s, row.width - 340 * s, 44 * s), ModeDesc(m), 12 * s,
                unlockedM ? new Color(0.75f, 0.82f, 0.94f) : new Color(0.5f, 0.56f, 0.68f), TextAnchor.UpperLeft, FontStyle.Normal, true);

            Rect btn = new Rect(row.x + row.width - 180 * s, row.y + 46 * s, 164 * s, 46 * s);
            if (!unlockedM)
            {
                DrawRound(btn, new Color(0.1f, 0.12f, 0.18f, 1f), new Color(0.22f, 0.27f, 0.38f, 1f), 14);
                Txt(btn, ModeRequiredTrophies(m) + " КУБКОВ", 13 * s, new Color(0.72f, 0.78f, 0.92f), TextAnchor.MiddleCenter, FontStyle.Bold);
            }
            else if (RoundButton(btn, sel ? "ВЫБРАНО" : "ВЫБРАТЬ",
                sel ? new Color(0.2f, 0.55f, 0.5f, 1f) : new Color(0.25f, 0.84f, 0.78f, 1f),
                sel ? new Color(0.3f, 0.65f, 0.6f, 1f) : new Color(0.36f, 0.95f, 0.87f, 1f),
                new Color(0.04f, 0.2f, 0.18f, 1f), 14 * s, sel ? new Color(0.8f, 0.95f, 0.9f) : new Color(0.02f, 0.13f, 0.12f)))
            {
                mode = m;
                menuPanel = 0;
            }
        }
    }

    void DrawStubPanel(float w, float h, float s, string title, string text)
    {
        float pw = 520 * s, ph = 240 * s;
        Rect p = new Rect((w - pw) / 2f, (h - ph) / 2f, pw, ph);
        DrawRound(p, new Color(0.05f, 0.08f, 0.13f, 0.97f), new Color(0.22f, 0.32f, 0.48f, 1f), 22);
        Txt(new Rect(p.x, p.y + 14 * s, pw, 34 * s), title, 22 * s, Color.white, TextAnchor.MiddleCenter, FontStyle.Bold);
        Txt(new Rect(p.x + 20 * s, p.y + 70 * s, pw - 40 * s, 80 * s), text, 15 * s, new Color(0.75f, 0.82f, 0.94f), TextAnchor.MiddleCenter, FontStyle.Normal, true);
        Rect close = new Rect((w - 180 * s) / 2f, p.y + ph - 70 * s, 180 * s, 46 * s);
        if (RoundButton(close, "НАЗАД", new Color(0.25f, 0.84f, 0.78f, 1f), new Color(0.36f, 0.95f, 0.87f, 1f), new Color(0.04f, 0.2f, 0.18f, 1f), 16 * s, new Color(0.02f, 0.13f, 0.12f)))
            menuPanel = 0;
    }

    Texture2D MakeRoundTex(int radius, Color c)
    {
        int size = Mathf.Max(8, radius * 2 + 4);
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Bilinear;
        t.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[size * size];
        float half = (size - 1) * 0.5f;
        float inner = half - radius;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Abs(x - half) - inner);
                float dy = Mathf.Max(0f, Mathf.Abs(y - half) - inner);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(radius - d + 0.5f);
                px[y * size + x] = new Color(c.r, c.g, c.b, c.a * a);
            }
        }
        t.SetPixels(px);
        t.Apply();
        return t;
    }

    GUIStyle RoundStyle(Color c, int radius)
    {
        string key = c.r.ToString("F3") + "_" + c.g.ToString("F3") + "_" + c.b.ToString("F3") + "_" + c.a.ToString("F3") + "_" + radius;
        GUIStyle st;
        if (roundStyles.TryGetValue(key, out st)) return st;
        st = new GUIStyle();
        st.normal.background = MakeRoundTex(radius, c);
        int b = radius + 1;
        st.border = new RectOffset(b, b, b, b);
        roundStyles[key] = st;
        return st;
    }

    void DrawRound(Rect r, Color fill, Color border, int radius)
    {
        if (border.a > 0f)
        {
            GUI.Box(r, GUIContent.none, RoundStyle(border, radius));
            Rect in2 = new Rect(r.x + 2f, r.y + 2f, r.width - 4f, r.height - 4f);
            GUI.Box(in2, GUIContent.none, RoundStyle(fill, Mathf.Max(2, radius - 2)));
        }
        else
        {
            GUI.Box(r, GUIContent.none, RoundStyle(fill, radius));
        }
    }

    void Txt(Rect r, string text, float size, Color color, TextAnchor anchor = TextAnchor.MiddleCenter, FontStyle fs = FontStyle.Normal, bool wrap = false)
    {
        GUIStyle st = new GUIStyle(styleText);
        st.fontSize = Mathf.RoundToInt(size);
        st.normal.textColor = color;
        st.alignment = anchor;
        st.fontStyle = fs;
        st.wordWrap = wrap;
        GUI.Label(r, text, st);
    }

    bool RoundButton(Rect r, string text, Color fill, Color hover, Color border, float fontSize, Color textColor)
    {
        bool hov = r.Contains(Event.current.mousePosition);
        DrawRound(r, hov ? hover : fill, border, Mathf.Clamp(Mathf.RoundToInt(r.height * 0.28f), 4, 18));
        Txt(r, text, fontSize, textColor, TextAnchor.MiddleCenter, FontStyle.Bold);
        bool clicked = GUI.Button(r, GUIContent.none, styleInvisible);
        if (clicked) PlaySfx(clipClick);
        return clicked;
    }

    void DrawShowdownOverlay(float w, float h, float s)
    {
        Unit pl = GetPlayer();
        if (cam != null)
        {
            int segs = 72;
            bool hasPrev = false;
            Vector2 prev = Vector2.zero;
            for (int k = 0; k <= segs; k++)
            {
                float a = k * Mathf.PI * 2f / segs;
                Vector3 sp = cam.WorldToScreenPoint(new Vector3(Mathf.Cos(a) * zoneRadius, 0.15f, Mathf.Sin(a) * zoneRadius));
                if (sp.z <= 0f) { hasPrev = false; continue; }
                Vector2 cur = new Vector2(sp.x, h - sp.y);
                if (hasPrev)
                {
                    Vector2 d = cur - prev;
                    float len = d.magnitude;
                    if (len > 0.5f)
                        RectRot((cur.x + prev.x) * 0.5f, (cur.y + prev.y) * 0.5f, len + 1.5f, 4f * s,
                            Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg, new Color(0.86f, 0.36f, 1f, 0.9f));
                }
                prev = cur;
                hasPrev = true;
            }
        }
        if (pl != null && pl.alive)
        {
            float d = Mathf.Sqrt(pl.x * pl.x + pl.z * pl.z);
            if (d > zoneRadius)
            {
                float pulse = 0.16f + 0.06f * Mathf.Sin(Time.time * 6f);
                Rect2(0, 0, w, h, new Color(0.45f, 0.1f, 0.8f, pulse));
                GUIStyle ws = new GUIStyle(styleText);
                ws.alignment = TextAnchor.MiddleCenter;
                ws.fontStyle = FontStyle.Bold;
                ws.fontSize = Mathf.RoundToInt(18 * s);
                ws.normal.textColor = new Color(1f, 0.85f, 1f);
                GUI.Label(new Rect(0, 62 * s, w, 28 * s), "ВНЕ ЗОНЫ! " + Mathf.RoundToInt(zoneDps) + " УРОНА/С", ws);
            }
        }
    }

    void DrawHud()
    {
        float w = Screen.width, h = Screen.height;
        float s = h / 800f;
        if (s < 0.7f) s = 0.7f;

        if (vignetteTex != null) GUI.DrawTexture(new Rect(0, 0, w, h), vignetteTex);
        if (mode == GameMode.Showdown) DrawShowdownOverlay(w, h, s);

        // счёт и таймер
        float tw = (mode == GameMode.Deathmatch ? 170 : (mode == GameMode.Showdown ? 330 : 300)) * s, th = 44 * s;
        Rect2((w - tw) / 2f, 12 * s, tw, th, new Color(0.05f, 0.07f, 0.11f, 0.85f));
        GUIStyle scoreStyle = new GUIStyle(styleText);
        scoreStyle.alignment = TextAnchor.MiddleCenter;
        scoreStyle.fontStyle = FontStyle.Bold;
        scoreStyle.fontSize = Mathf.RoundToInt(24 * s);
        string topText;
        if (mode == GameMode.Gems)
        {
            topText = "КРИСТАЛЛЫ  " + TeamGems(0) + " : " + TeamGems(1);
            if (gemCountdownTeam >= 0) topText += "   " + Mathf.CeilToInt(gemCountdownVal) + "с";
            topText += "    " + Mathf.CeilToInt(Mathf.Max(0f, timeLeft));
        }
        else if (mode == GameMode.HotZone)
        {
            topText = "ЗОНА  " + Mathf.RoundToInt(zoneProgress[0]) + "% : " + Mathf.RoundToInt(zoneProgress[1]) + "%"
                + "    " + Mathf.CeilToInt(Mathf.Max(0f, timeLeft));
        }
        else if (mode == GameMode.Showdown)
        {
            topText = "ОСТАЛОСЬ " + AliveCount() + "    " + Mathf.CeilToInt(Mathf.Max(0f, timeLeft)) + "с";
        }
        else
        {
            topText = score[0] + "  :  " + score[1] + "    " + Mathf.CeilToInt(Mathf.Max(0f, timeLeft));
        }
        GUI.Label(new Rect((w - tw) / 2f, 12 * s, tw, th), topText, scoreStyle);

        // здоровье/супер/патроны
        Unit p = GetPlayer();
        if (p != null)
        {
            float extra = mode == GameMode.Showdown ? 24 * s : 0f;
            float bx = 18 * s, by = h - 132 * s - extra, bw = 240 * s;
            Rect2(bx, by, bw + 24 * s, 112 * s + extra, new Color(0.05f, 0.07f, 0.11f, 0.82f));

            Rect2(bx + 12 * s, by + 16 * s, bw, 10 * s, new Color(1, 1, 1, 0.12f));
            float hpK = Mathf.Clamp01(p.hp / p.maxHp);
            Rect2(bx + 12 * s, by + 16 * s, bw * hpK, 10 * s, hpK > 0.35f ? new Color(0.25f, 0.85f, 0.55f) : new Color(0.95f, 0.45f, 0.45f));
            GUI.Label(new Rect(bx + 12 * s, by + 2 * s, bw, 18 * s), "Здоровье " + Mathf.CeilToInt(Mathf.Max(0f, p.hp)) + " / " + Mathf.RoundToInt(p.maxHp), styleSmall);

            Rect2(bx + 12 * s, by + 44 * s, bw, 10 * s, new Color(1, 1, 1, 0.12f));
            Rect2(bx + 12 * s, by + 44 * s, bw * Mathf.Clamp01(p.superCharge / 100f), 10 * s, new Color(1f, 0.76f, 0.3f));

            for (int i = 0; i < p.maxAmmo; i++)
            {
                Rect2(bx + 12 * s + i * 62 * s, by + 72 * s, 54 * s, 9 * s, i < p.ammo ? new Color(0.25f, 0.84f, 0.78f) : new Color(1, 1, 1, 0.12f));
            }

            GUIStyle gs = new GUIStyle(styleSmall);
            gs.alignment = TextAnchor.MiddleLeft;
            gs.fontSize = Mathf.RoundToInt(12 * s);
            gs.normal.textColor = p.gadgetCharges > 0 ? new Color(0.75f, 0.92f, 1f) : new Color(0.5f, 0.55f, 0.65f);
            GUI.Label(new Rect(bx + 12 * s, by + 88 * s, bw, 24 * s),
                "Гаджет (Q): " + p.gadgetCharges + " · " + p.def.gadgetName, gs);
            if (mode == GameMode.Showdown)
            {
                GUIStyle cs2 = new GUIStyle(styleSmall);
                cs2.alignment = TextAnchor.MiddleLeft;
                cs2.fontSize = Mathf.RoundToInt(12 * s);
                cs2.normal.textColor = new Color(1f, 0.84f, 0.4f);
                GUI.Label(new Rect(bx + 12 * s, by + 110 * s, bw, 22 * s), "Кубы силы: " + p.cubes + "  (+10% урона и HP)", cs2);
            }
        }

        // подсказка
        GUIStyle hint = new GUIStyle(styleSmall);
        hint.alignment = TextAnchor.LowerRight;
        GUI.Label(new Rect(w - 360 * s, h - 86 * s, 340 * s, 70 * s),
            "WASD — движение · мышь — прицел\nЛКМ — огонь · ПКМ / Пробел — супер\nQ — гаджет · Esc — пауза", hint);

        // лента убийств
        GUIStyle feedStyle = new GUIStyle(styleSmall);
        feedStyle.alignment = TextAnchor.UpperRight;
        for (int i = 0; i < feed.Count; i++)
        {
            feedStyle.normal.textColor = feed[i].color;
            GUI.Label(new Rect(w - 320 * s, 16 * s + i * 24 * s, 300 * s, 22 * s), feed[i].text, feedStyle);
        }

        // полоски здоровья над бойцами
        if (cam != null)
        {
            foreach (var u in units)
            {
                if (!u.alive || u.hidden) continue;
                Vector3 sp = cam.WorldToScreenPoint(new Vector3(u.x, 2.4f, u.z));
                if (sp.z <= 0f) continue;
                float sx = sp.x, sy = h - sp.y;
                float bw = 62 * s, bh = 8 * s;
                Rect2(sx - bw / 2f, sy - bh / 2f, bw, bh, new Color(0, 0, 0, 0.7f));
                float k = Mathf.Clamp01(u.hp / u.maxHp);
                Rect2(sx - bw / 2f + 1 * s, sy - bh / 2f + 1 * s, (bw - 2 * s) * k, bh - 2 * s,
                    u.team == 0 ? new Color(0.25f, 0.84f, 0.78f) : new Color(1f, 0.29f, 0.36f));
                if (mode == GameMode.Showdown)
                {
                    GUIStyle ns = new GUIStyle(styleSmall);
                    ns.alignment = TextAnchor.MiddleCenter;
                    ns.fontStyle = FontStyle.Bold;
                    ns.fontSize = Mathf.RoundToInt(11 * s);
                    ns.normal.textColor = u.isPlayer ? new Color(0.55f, 1f, 0.8f) : new Color(1f, 1f, 1f, 0.92f);
                    GUI.Label(new Rect(sx - 70 * s, sy - 34 * s, 140 * s, 20 * s), u.isPlayer ? "ВЫ" : u.def.name, ns);
                }
            }
            if (mode == GameMode.Showdown)
            {
                foreach (var cr in crates)
                {
                    if (cr.hp >= cr.maxHp) continue;
                    Vector3 csp = cam.WorldToScreenPoint(new Vector3(cr.x, 1.45f, cr.z));
                    if (csp.z <= 0f) continue;
                    float csx = csp.x, csy = h - csp.y;
                    float cbw = 48 * s, cbh = 6 * s;
                    Rect2(csx - cbw / 2f, csy - cbh / 2f, cbw, cbh, new Color(0, 0, 0, 0.65f));
                    Rect2(csx - cbw / 2f + 1 * s, csy - cbh / 2f + 1 * s, (cbw - 2 * s) * Mathf.Clamp01(cr.hp / cr.maxHp), cbh - 2 * s, new Color(1f, 0.78f, 0.35f));
                }
            }
        }

        // центральное сообщение
        if (centerTimer > 0f && centerText.Length > 0)
        {
            GUIStyle cs = new GUIStyle(styleTitle);
            cs.fontSize = Mathf.RoundToInt(32 * s);
            cs.normal.textColor = centerColor;
            GUI.Label(new Rect(0, h * 0.32f, w, 50 * s), centerText, cs);
        }

        // супер-кнопка для тач-экрана
        if (Input.touchSupported && state == GameState.Play)
        {
            Rect sb = new Rect(w - 120 * s, h - 130 * s, 92 * s, 92 * s);
            Rect2(sb.x, sb.y, sb.width, sb.height, new Color(1f, 0.65f, 0.2f, 0.35f));
            GUIStyle bst = new GUIStyle(styleText);
            bst.alignment = TextAnchor.MiddleCenter;
            GUI.Label(sb, "СУПЕР", bst);
            if (GUI.Button(sb, GUIContent.none, styleBtn))
            {
                Unit pl = GetPlayer();
                if (pl != null && pl.superCharge >= 100f) OnSuperButton();
            }

            Rect gb = new Rect(w - 226 * s, h - 130 * s, 92 * s, 92 * s);
            Rect2(gb.x, gb.y, gb.width, gb.height, new Color(0.45f, 0.75f, 1f, 0.35f));
            GUIStyle gst = new GUIStyle(styleText);
            gst.alignment = TextAnchor.MiddleCenter;
            GUI.Label(gb, "ГАДЖЕТ", gst);
            if (GUI.Button(gb, GUIContent.none, styleBtn))
            {
                Unit pl2 = GetPlayer();
                if (pl2 != null) OnGadgetButton();
            }
        }
    }

    void DrawPause()
    {
        float w = Screen.width, h = Screen.height;
        float s = h / 800f;
        if (s < 0.6f) s = 0.6f;
        Rect2(0, 0, w, h, new Color(0.02f, 0.03f, 0.06f, 0.75f));
        GUIStyle t = new GUIStyle(styleTitle);
        t.fontSize = Mathf.RoundToInt(40 * s);
        GUI.Label(new Rect(0, h * 0.3f, w, 60 * s), "ПАУЗА", t);

        float bw = 260 * s, bh = 54 * s;
        Rect resume = new Rect((w - bw) / 2f, h * 0.3f + 90 * s, bw, bh);
        if (DrawButton(resume, "ПРОДОЛЖИТЬ", new Color(0.25f, 0.84f, 0.78f, 1f), new Color(0.36f, 0.95f, 0.87f, 1f), new Color(0.02f, 0.13f, 0.12f), 18 * s))
            paused = false;

        Rect menu = new Rect((w - bw) / 2f, h * 0.3f + 90 * s + bh + 14 * s, bw, bh);
        if (DrawButton(menu, "В МЕНЮ", new Color(0.12f, 0.15f, 0.22f, 0.95f), new Color(0.2f, 0.24f, 0.33f, 1f), new Color(0.85f, 0.9f, 1f), 18 * s))
        {
            paused = false;
            Cleanup();
            state = GameState.Menu;
        }
    }

    void DrawEnd()
    {
        float w = Screen.width, h = Screen.height;
        float s = h / 800f;
        Rect2(0, 0, w, h, new Color(0.02f, 0.03f, 0.06f, 0.8f));

        bool win = score[0] > score[1];
        bool draw = score[0] == score[1];
        GUIStyle t = new GUIStyle(styleTitle);
        t.normal.textColor = draw ? Color.white : (win ? new Color(0.48f, 0.97f, 0.77f) : new Color(1f, 0.54f, 0.59f));
        GUI.Label(new Rect(0, h * 0.3f, w, 70 * s), draw ? "НИЧЬЯ" : (win ? "ПОБЕДА" : "ПОРАЖЕНИЕ"), t);

        GUIStyle sc = new GUIStyle(styleText);
        sc.alignment = TextAnchor.MiddleCenter;
        string mid = mode == GameMode.Showdown
            ? "МЕСТО: " + showdownPlace + " из " + units.Count + "   ·   кубы силы: " + (GetPlayer() != null ? GetPlayer().cubes : 0)
            : (score[0] + " : " + score[1]);
        GUI.Label(new Rect(0, h * 0.3f + 80 * s, w, 40 * s), mid, sc);

        GUIStyle tr = new GUIStyle(styleText);
        tr.alignment = TextAnchor.MiddleCenter;
        tr.fontSize = Mathf.RoundToInt(20 * s);
        tr.fontStyle = FontStyle.Bold;
        tr.normal.textColor = lastTrophyDelta >= 0 ? new Color(0.48f, 0.97f, 0.77f) : new Color(1f, 0.54f, 0.59f);
        GUI.Label(new Rect(0, h * 0.3f + 116 * s, w, 28 * s),
            (lastTrophyDelta >= 0 ? "+" : "") + lastTrophyDelta + " кубков  ·  всего " + TotalTrophies(), tr);

        float lineY = h * 0.3f + 146 * s;
        float btnY = h * 0.3f + 158 * s;
        if (lastRewards.Count > 0)
        {
            GUIStyle rw = new GUIStyle(styleText);
            rw.alignment = TextAnchor.MiddleCenter;
            rw.fontSize = Mathf.RoundToInt(15 * s);
            rw.normal.textColor = new Color(1f, 0.86f, 0.45f);
            string line = "Трофейный путь: " + string.Join(", ", lastRewards.ToArray());
            GUI.Label(new Rect(0, lineY, w, 26 * s), line, rw);
            lineY += 30 * s;
            btnY += 30 * s;
        }
        if (lastPowerGain > 0 || lastCoinGain > 0)
        {
            GUIStyle rw2 = new GUIStyle(styleText);
            rw2.alignment = TextAnchor.MiddleCenter;
            rw2.fontSize = Mathf.RoundToInt(15 * s);
            rw2.normal.textColor = new Color(0.6f, 0.85f, 1f);
            string line = "Очки силы: +" + lastPowerGain + "  ·  +" + lastCoinGain + " монет"
                + (lastPassGain > 0 ? ("  ·  +" + lastPassGain + " жетонов пасса") : "");
            GUI.Label(new Rect(0, lineY, w, 26 * s), line, rw2);
            btnY += 30 * s;
        }

        float bw = 260 * s, bh = 54 * s;
        Rect again = new Rect((w - bw) / 2f, btnY, bw, bh);
        if (DrawButton(again, "ЕЩЁ РАЗ", new Color(0.25f, 0.84f, 0.78f, 1f), new Color(0.36f, 0.95f, 0.87f, 1f), new Color(0.02f, 0.13f, 0.12f), 18 * s))
            StartGame(selectedKey);

        Rect toMenu = new Rect((w - bw) / 2f, btnY + bh + 14 * s, bw, bh);
        if (DrawButton(toMenu, "В МЕНЮ", new Color(0.12f, 0.15f, 0.22f, 0.95f), new Color(0.2f, 0.24f, 0.33f, 1f), new Color(0.85f, 0.9f, 1f), 18 * s))
        {
            Cleanup();
            state = GameState.Menu;
        }
    }
}
