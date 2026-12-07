// Fly Guard: a fruit fly watches security-camera clips and whacks people who fight.
//
// The fly's decisions are real: they were computed by the flyvis fly-brain model in notebook 07
// and exported by unity/export_demo_clips.py. This script only plays them back.
//
// How to use: put this file in any Unity 3D project and press Play. There is nothing to set up in
// the editor, because the whole scene (room, desk, monitors, fly) is built from code when the game starts.
//
// Controls: SPACE = "I think this is a fight" (play against the fly), R = restart, ESC = quit.

using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

// ---- the small text files written by export_demo_clips.py ----
[System.Serializable]
public class FlyGuardManifest
{
    public string[] clips;        // folder names of the clips
    public float fps;             // pictures per second
    public string guard;          // which guard from notebook 07 made the decisions
    public float guard_accuracy;  // its accuracy over all clips in notebook 07
}

[System.Serializable]
public class FlyGuardVerdict
{
    public string clip;              // clip name
    public bool is_fight;            // the true answer
    public float fight_probability;  // what the fly guard said (0..1)
    public int n_frames;             // number of pictures
    public float[] motion_trace;     // activity of the fly's motion cells over the clip (0..1)
}

public class FlyGuardGame : MonoBehaviour
{
    // Unity calls this once when Play starts, in any scene. It creates the game object that runs everything.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void StartGame()
    {
        new GameObject("Fly Guard Game").AddComponent<FlyGuardGame>();
    }

    // ---- settings ----
    const float FightThreshold = 0.5f;  // the fly whacks when its fight probability is at least this
    const int LoopsPerClip = 2;         // each 2-second clip is shown twice so people can follow

    // ---- scene objects ----
    Material cameraScreen, eyeScreen, lampMaterial;
    Light lampLight;
    Transform world, fly, leftWing, rightWing, swatter, head;  // "world" holds everything this script creates
    Camera gameCamera;
    Vector3 flyHome, cameraHome, monitorCenter;

    // ---- data ----
    string dataFolder;
    FlyGuardManifest manifest;
    FlyGuardVerdict verdict;
    readonly List<Texture2D> cameraFrames = new List<Texture2D>();
    readonly List<Texture2D> eyeFrames = new List<Texture2D>();

    // ---- game state ----
    string problem = "";        // shown on screen if the data is missing
    string banner = "";         // big text in the middle (verdict, WHACK, ...)
    Color bannerColor = Color.white;
    string detail = "";         // smaller text under the banner
    int clipNumber;             // which clip is playing (1-based)
    float motionLevel;          // current height of the motion-cell meter (0..1)
    float shownProbability = -1f;  // the fly's probability, shown once the clip was watched
    bool watching, finished, alarm, flying;
    bool humanSaysFight;
    float shake;                // camera shake strength
    int flyRight, humanRight, fightsStopped, fightsMissed, innocentWhacked, calmLeftAlone, clipsDone;

    // ---- self-test: if the environment variable FLYGUARD_SHOTS names a folder, the game saves a
    // screenshot there every few seconds and then quits. Used to check the game without a person watching.
    string shotFolder;
    float nextShot = 1.5f;
    int shotCount;

    void Start()
    {
        dataFolder = Path.Combine(Application.streamingAssetsPath, "FlyGuardDemo");
        shotFolder = System.Environment.GetEnvironmentVariable("FLYGUARD_SHOTS");
        BuildScene();
        string manifestFile = Path.Combine(dataFolder, "manifest.json");
        if (!File.Exists(manifestFile))
        {
            problem = "No game data found.\nRun  python unity/export_demo_clips.py  in the project folder.\nIt writes the clips to Assets/StreamingAssets/FlyGuardDemo.";
            return;
        }
        manifest = JsonUtility.FromJson<FlyGuardManifest>(File.ReadAllText(manifestFile));
        StartCoroutine(RunShift());
    }

    // ------------------------------------------------------------------ scene

    Material MakeMaterial(Color color, bool unlit)
    {
        bool usesRenderPipeline = GraphicsSettings.currentRenderPipeline != null;  // URP or HDRP project?
        string[] names = unlit
            ? new[] { usesRenderPipeline ? "Universal Render Pipeline/Unlit" : "Sprites/Default", "Sprites/Default", "Unlit/Texture" }
            : new[] { usesRenderPipeline ? "Universal Render Pipeline/Lit" : "Standard", "Standard", "Sprites/Default" };
        Shader shader = null;
        foreach (string name in names)
        {
            shader = Shader.Find(name);
            if (shader != null) break;
        }
        // Prefer the saved materials from Assets/FlyGuard/Resources (menu: Fly Guard > Create Materials).
        // They keep the shaders inside a built game. If they are missing, use the shader found above.
        Material saved = Resources.Load<Material>(unlit ? "FlyGuardUnlit" : "FlyGuardLit");
        Material material = saved != null ? new Material(saved) : new Material(shader);
        if (material.HasProperty("_Color") || material.HasProperty("_BaseColor")) material.color = color;
        return material;
    }

    Transform Part(PrimitiveType type, string name, Transform parent, Vector3 position, Vector3 size, Color color, bool unlit = false)
    {
        GameObject part = GameObject.CreatePrimitive(type);
        part.name = name;
        Collider collider = part.GetComponent<Collider>();
        if (collider != null) Destroy(collider);  // nothing needs to bump into anything
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;
        part.transform.localScale = size;
        part.GetComponent<Renderer>().material = MakeMaterial(color, unlit);
        return part.transform;
    }

    void BuildScene()
    {
        world = new GameObject("Fly Guard World").transform;
        Transform room = new GameObject("Guard Room").transform;
        room.SetParent(world, false);

        // camera
        gameCamera = Camera.main;
        if (gameCamera == null)
        {
            gameCamera = new GameObject("Game Camera").AddComponent<Camera>();
            gameCamera.gameObject.tag = "MainCamera";
        }
        cameraHome = new Vector3(0f, 2.1f, -4.9f);
        gameCamera.transform.position = cameraHome;
        gameCamera.transform.rotation = Quaternion.Euler(6f, 0f, 0f);
        gameCamera.fieldOfView = 50f;
        gameCamera.clearFlags = CameraClearFlags.SolidColor;
        gameCamera.backgroundColor = new Color(0.05f, 0.06f, 0.08f);

        // lights
        Light roomLight = new GameObject("Room Light").AddComponent<Light>();
        roomLight.transform.SetParent(world, false);
        roomLight.type = LightType.Point;
        roomLight.transform.position = new Vector3(0f, 3.6f, -2.2f);
        roomLight.range = 14f;
        roomLight.intensity = 1.6f;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.32f, 0.34f, 0.38f);

        // room
        Part(PrimitiveType.Cube, "Floor", room, new Vector3(0f, -0.05f, 0f), new Vector3(12f, 0.1f, 10f), new Color(0.20f, 0.21f, 0.24f));
        Part(PrimitiveType.Cube, "Back Wall", room, new Vector3(0f, 2.5f, 1.6f), new Vector3(12f, 5f, 0.1f), new Color(0.27f, 0.31f, 0.36f));
        Part(PrimitiveType.Cube, "Desk", room, new Vector3(0f, 0.9f, -0.4f), new Vector3(5.2f, 0.12f, 1.6f), new Color(0.42f, 0.29f, 0.18f));
        Part(PrimitiveType.Cube, "Desk Leg L", room, new Vector3(-2.4f, 0.45f, -0.4f), new Vector3(0.12f, 0.9f, 1.4f), new Color(0.3f, 0.2f, 0.12f));
        Part(PrimitiveType.Cube, "Desk Leg R", room, new Vector3(2.4f, 0.45f, -0.4f), new Vector3(0.12f, 0.9f, 1.4f), new Color(0.3f, 0.2f, 0.12f));

        // big monitor: the security camera
        monitorCenter = new Vector3(-1.25f, 2.25f, 0.9f);
        Part(PrimitiveType.Cube, "Monitor Frame", room, monitorCenter + new Vector3(0f, 0f, 0.08f), new Vector3(3.05f, 2.3f, 0.12f), new Color(0.06f, 0.06f, 0.07f));
        Part(PrimitiveType.Cube, "Monitor Stand", room, new Vector3(monitorCenter.x, 1.05f, 0.95f), new Vector3(0.3f, 0.25f, 0.2f), new Color(0.06f, 0.06f, 0.07f));
        Transform screen = Part(PrimitiveType.Quad, "Camera Screen", room, monitorCenter, new Vector3(2.85f, 2.14f, 1f), Color.white, true);
        cameraScreen = screen.GetComponent<Renderer>().material;

        // small monitor: what the fly's eye receives
        Vector3 eyeCenter = new Vector3(1.2f, 1.95f, 0.9f);
        Part(PrimitiveType.Cube, "Eye Monitor Frame", room, eyeCenter + new Vector3(0f, 0f, 0.08f), new Vector3(1.55f, 1.55f, 0.12f), new Color(0.06f, 0.06f, 0.07f));
        Part(PrimitiveType.Cube, "Eye Monitor Stand", room, new Vector3(eyeCenter.x, 1.07f, 0.95f), new Vector3(0.25f, 0.3f, 0.2f), new Color(0.06f, 0.06f, 0.07f));
        Transform eyeQuad = Part(PrimitiveType.Quad, "Fly Eye Screen", room, eyeCenter, new Vector3(1.4f, 1.4f, 1f), Color.white, true);
        eyeScreen = eyeQuad.GetComponent<Renderer>().material;

        // alarm lamp
        Transform lamp = Part(PrimitiveType.Sphere, "Alarm Lamp", room, new Vector3(1.2f, 3.3f, 1.3f), new Vector3(0.35f, 0.35f, 0.35f), new Color(0.25f, 0.05f, 0.05f), true);
        lampMaterial = lamp.GetComponent<Renderer>().material;
        lampLight = new GameObject("Alarm Light").AddComponent<Light>();
        lampLight.transform.SetParent(world, false);
        lampLight.type = LightType.Point;
        lampLight.transform.position = new Vector3(1.2f, 3.0f, 0.6f);
        lampLight.color = Color.red;
        lampLight.range = 9f;
        lampLight.intensity = 0f;

        BuildFly();
    }

    void BuildFly()
    {
        Color bodyColor = new Color(0.13f, 0.13f, 0.15f);
        fly = new GameObject("Fly Guard").transform;
        fly.SetParent(world, false);
        flyHome = new Vector3(0.35f, 1.36f, -0.7f);
        fly.position = flyHome;
        fly.rotation = Quaternion.Euler(0f, -32f, 0f);  // turned towards the big monitor
        fly.localScale = Vector3.one * 2f;  // a big fly is easier to see

        Part(PrimitiveType.Sphere, "Abdomen", fly, new Vector3(0f, 0f, -0.2f), new Vector3(0.3f, 0.26f, 0.42f), bodyColor);
        Part(PrimitiveType.Sphere, "Thorax", fly, new Vector3(0f, 0.03f, 0.06f), new Vector3(0.27f, 0.25f, 0.27f), new Color(0.2f, 0.2f, 0.22f));
        head = Part(PrimitiveType.Sphere, "Head", fly, new Vector3(0f, 0.06f, 0.25f), new Vector3(0.21f, 0.19f, 0.18f), bodyColor);
        Part(PrimitiveType.Sphere, "Left Eye", head, new Vector3(-0.42f, 0.12f, 0.2f), new Vector3(0.6f, 0.7f, 0.6f), new Color(0.75f, 0.1f, 0.08f));
        Part(PrimitiveType.Sphere, "Right Eye", head, new Vector3(0.42f, 0.12f, 0.2f), new Vector3(0.6f, 0.7f, 0.6f), new Color(0.75f, 0.1f, 0.08f));

        // guard cap
        Color capBlue = new Color(0.1f, 0.2f, 0.55f);
        Part(PrimitiveType.Cylinder, "Cap", head, new Vector3(0f, 0.52f, -0.05f), new Vector3(0.85f, 0.14f, 0.85f), capBlue);
        Part(PrimitiveType.Cube, "Cap Brim", head, new Vector3(0f, 0.42f, 0.42f), new Vector3(0.7f, 0.06f, 0.4f), capBlue);
        Part(PrimitiveType.Sphere, "Cap Badge", head, new Vector3(0f, 0.55f, 0.4f), new Vector3(0.16f, 0.16f, 0.06f), new Color(0.95f, 0.8f, 0.2f));

        // wings (each wing hangs on an empty "hinge" so it can flap)
        Color wingColor = new Color(0.78f, 0.86f, 0.92f);
        leftWing = new GameObject("Left Wing Hinge").transform;
        leftWing.SetParent(fly, false);
        leftWing.localPosition = new Vector3(-0.08f, 0.14f, 0.02f);
        Part(PrimitiveType.Sphere, "Left Wing", leftWing, new Vector3(-0.13f, 0f, -0.26f), new Vector3(0.2f, 0.012f, 0.56f), wingColor).localRotation = Quaternion.Euler(0f, 22f, 0f);
        rightWing = new GameObject("Right Wing Hinge").transform;
        rightWing.SetParent(fly, false);
        rightWing.localPosition = new Vector3(0.08f, 0.14f, 0.02f);
        Part(PrimitiveType.Sphere, "Right Wing", rightWing, new Vector3(0.13f, 0f, -0.26f), new Vector3(0.2f, 0.012f, 0.56f), wingColor).localRotation = Quaternion.Euler(0f, -22f, 0f);

        // legs
        for (int i = 0; i < 3; i++)
        {
            float z = -0.08f + 0.1f * i;
            Part(PrimitiveType.Cylinder, "Leg L" + i, fly, new Vector3(-0.15f, -0.1f, z), new Vector3(0.02f, 0.09f, 0.02f), bodyColor).localRotation = Quaternion.Euler(0f, 0f, -35f);
            Part(PrimitiveType.Cylinder, "Leg R" + i, fly, new Vector3(0.15f, -0.1f, z), new Vector3(0.02f, 0.09f, 0.02f), bodyColor).localRotation = Quaternion.Euler(0f, 0f, 35f);
        }

        // the swatter (a rolled-up newspaper), hinged at the fly's side
        swatter = new GameObject("Swatter Hinge").transform;
        swatter.SetParent(fly, false);
        swatter.localPosition = new Vector3(0.2f, 0.02f, 0.12f);
        Part(PrimitiveType.Cylinder, "Newspaper", swatter, new Vector3(0f, 0.22f, 0f), new Vector3(0.07f, 0.22f, 0.07f), new Color(0.92f, 0.9f, 0.82f));
        swatter.localRotation = Quaternion.Euler(20f, 0f, -25f);
    }

    // ------------------------------------------------------------------ data

    IEnumerator LoadClip(string clipName)
    {
        foreach (Texture2D old in cameraFrames) Destroy(old);  // free the previous clip's pictures
        foreach (Texture2D old in eyeFrames) Destroy(old);
        cameraFrames.Clear();
        eyeFrames.Clear();
        string folder = Path.Combine(dataFolder, clipName);
        verdict = JsonUtility.FromJson<FlyGuardVerdict>(File.ReadAllText(Path.Combine(folder, "verdict.json")));
        for (int i = 0; i < verdict.n_frames; i++)
        {
            cameraFrames.Add(LoadPicture(Path.Combine(folder, "cam_" + i.ToString("000") + ".jpg")));
            eyeFrames.Add(LoadPicture(Path.Combine(folder, "eye_" + i.ToString("000") + ".jpg")));
            if (i % 10 == 9) yield return null;  // spread the loading over a few frames
        }
    }

    Texture2D LoadPicture(string file)
    {
        Texture2D picture = new Texture2D(2, 2, TextureFormat.RGB24, false);
        picture.LoadImage(File.ReadAllBytes(file));  // resizes the texture to the picture's size
        picture.wrapMode = TextureWrapMode.Clamp;
        return picture;
    }

    // ------------------------------------------------------------------ game loop

    IEnumerator RunShift()
    {
        float frameTime = 1f / Mathf.Max(1f, manifest.fps);
        for (int c = 0; c < manifest.clips.Length; c++)
        {
            clipNumber = c + 1;
            banner = "";
            detail = "";
            shownProbability = -1f;
            humanSaysFight = false;
            yield return StartCoroutine(LoadClip(manifest.clips[c]));

            // the fly watches the clip
            watching = true;
            for (int loop = 0; loop < LoopsPerClip; loop++)
            {
                for (int i = 0; i < cameraFrames.Count; i++)
                {
                    cameraScreen.mainTexture = cameraFrames[i];
                    eyeScreen.mainTexture = eyeFrames[i];
                    if (verdict.motion_trace != null && i < verdict.motion_trace.Length)
                    {
                        motionLevel = Mathf.Lerp(motionLevel, verdict.motion_trace[i], 0.5f);
                    }
                    yield return new WaitForSeconds(frameTime);
                }
            }
            watching = false;

            // the fly decides
            bool flySaysFight = verdict.fight_probability >= FightThreshold;
            shownProbability = verdict.fight_probability;
            banner = flySaysFight ? "FLY SAYS: FIGHT!" : "Fly says: all calm";
            bannerColor = flySaysFight ? new Color(1f, 0.35f, 0.3f) : new Color(0.6f, 0.95f, 0.6f);
            yield return new WaitForSeconds(0.9f);
            if (flySaysFight) yield return StartCoroutine(Whack());

            // was the fly right? was the human right?
            clipsDone++;
            if (flySaysFight == verdict.is_fight) flyRight++;
            if (humanSaysFight == verdict.is_fight) humanRight++;
            if (flySaysFight && verdict.is_fight) { fightsStopped++; detail = "Correct. It really was a fight."; }
            if (flySaysFight && !verdict.is_fight) { innocentWhacked++; detail = "Oops. Nobody was fighting. Innocent people whacked."; }
            if (!flySaysFight && verdict.is_fight) { fightsMissed++; detail = "Missed it. That was a fight."; }
            if (!flySaysFight && !verdict.is_fight) { calmLeftAlone++; detail = "Correct. Nothing was going on."; }
            yield return new WaitForSeconds(2.2f);
        }
        banner = "SHIFT OVER";
        bannerColor = Color.white;
        detail = "Press R to start again";
        finished = true;
    }

    IEnumerator Whack()
    {
        alarm = true;
        flying = true;
        Vector3 target = monitorCenter + new Vector3(0.3f, -0.15f, -0.75f);
        Quaternion homeRotation = fly.rotation;
        Quaternion attackRotation = Quaternion.LookRotation(monitorCenter - target + new Vector3(0f, 0f, 0.6f));

        // fly to the monitor
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.55f)
        {
            float smooth = Mathf.SmoothStep(0f, 1f, t);
            fly.position = Vector3.Lerp(flyHome, target, smooth) + Vector3.up * Mathf.Sin(smooth * Mathf.PI) * 0.45f;
            fly.rotation = Quaternion.Slerp(homeRotation, attackRotation, smooth);
            yield return null;
        }

        // swing the newspaper
        Quaternion swatterRest = swatter.localRotation;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.12f)
        {
            swatter.localRotation = Quaternion.Slerp(swatterRest, Quaternion.Euler(95f, 0f, -10f), t);
            yield return null;
        }
        banner = "WHACK!";
        bannerColor = new Color(1f, 0.85f, 0.2f);
        shake = 0.18f;
        if (cameraScreen.HasProperty("_Color") || cameraScreen.HasProperty("_BaseColor")) cameraScreen.color = new Color(1f, 0.45f, 0.45f);
        yield return new WaitForSeconds(0.35f);
        if (cameraScreen.HasProperty("_Color") || cameraScreen.HasProperty("_BaseColor")) cameraScreen.color = Color.white;
        swatter.localRotation = swatterRest;

        // fly back to the desk
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.6f)
        {
            float smooth = Mathf.SmoothStep(0f, 1f, t);
            fly.position = Vector3.Lerp(target, flyHome, smooth) + Vector3.up * Mathf.Sin(smooth * Mathf.PI) * 0.35f;
            fly.rotation = Quaternion.Slerp(attackRotation, homeRotation, smooth);
            yield return null;
        }
        fly.position = flyHome;
        fly.rotation = homeRotation;
        flying = false;
        alarm = false;
    }

    void Restart()
    {
        Destroy(world.gameObject);  // remove the room, the lights and the fly
        Destroy(gameObject);        // remove this game object
        new GameObject("Fly Guard Game").AddComponent<FlyGuardGame>();  // and start a fresh one
    }

    void Update()
    {
        if (world == null) return;  // nothing to animate before the scene exists

        if (!string.IsNullOrEmpty(shotFolder) && Time.time >= nextShot)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(shotFolder, "shot_" + shotCount.ToString("00") + ".png"));
            shotCount++;
            nextShot = Time.time + 1.7f;
            if (shotCount > 16) Application.Quit();
        }

        // wings: fast flapping in the air, a slow twitch on the desk
        float flap = flying ? Mathf.Sin(Time.time * 90f) * 55f : Mathf.Sin(Time.time * 3f) * 4f;
        if (leftWing != null) leftWing.localRotation = Quaternion.Euler(0f, 0f, -flap);
        if (rightWing != null) rightWing.localRotation = Quaternion.Euler(0f, 0f, flap);

        // on the desk the fly bobs a little and its head follows the action
        if (!flying && fly != null)
        {
            fly.position = flyHome + Vector3.up * Mathf.Sin(Time.time * 2.2f) * 0.012f;
            head.localRotation = Quaternion.Euler(0f, Mathf.Sin(Time.time * 1.3f) * 10f * (watching ? 1f + motionLevel * 2f : 0.3f), 0f);
        }

        // alarm lamp
        float pulse = alarm ? 0.5f + 0.5f * Mathf.Sin(Time.time * 18f) : 0f;
        lampLight.intensity = pulse * 4f;
        if (lampMaterial.HasProperty("_Color") || lampMaterial.HasProperty("_BaseColor")) lampMaterial.color = Color.Lerp(new Color(0.25f, 0.05f, 0.05f), new Color(1f, 0.15f, 0.1f), pulse);

        // camera shake after a whack
        shake = Mathf.MoveTowards(shake, 0f, Time.deltaTime * 0.6f);
        gameCamera.transform.position = cameraHome + (Vector3)(Random.insideUnitCircle * shake);
    }

    // ------------------------------------------------------------------ on-screen text

    GUIStyle Style(int size, Color color, TextAnchor anchor, bool bold = false)
    {
        GUIStyle style = new GUIStyle(GUI.skin.label);
        style.fontSize = size;
        style.normal.textColor = color;
        style.alignment = anchor;
        style.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
        style.wordWrap = true;
        return style;
    }

    void Bar(Rect area, float value, Color color)
    {
        GUI.color = new Color(0f, 0f, 0f, 0.55f);
        GUI.DrawTexture(area, Texture2D.whiteTexture);
        GUI.color = color;
        GUI.DrawTexture(new Rect(area.x + 2, area.y + 2, (area.width - 4) * Mathf.Clamp01(value), area.height - 4), Texture2D.whiteTexture);
        GUI.color = Color.white;
    }

    void OnGUI()
    {
        // keys (read here so it works with both of Unity's input systems)
        Event e = Event.current;
        if (e.type == EventType.KeyDown)
        {
            if (e.keyCode == KeyCode.Space && watching) humanSaysFight = true;
            if (e.keyCode == KeyCode.R && finished) Restart();
            if (e.keyCode == KeyCode.Escape) Application.Quit();
        }

        // draw everything as if the screen were 1280 x 720, then scale to the real size
        float scale = Screen.height / 720f;
        GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1f));
        float width = Screen.width / scale;

        if (problem != "")
        {
            GUI.Label(new Rect(40, 200, width - 80, 300), problem, Style(26, Color.white, TextAnchor.MiddleCenter));
            return;
        }
        if (manifest == null) return;

        // title
        GUI.Label(new Rect(20, 12, 600, 40), "FLY GUARD", Style(30, Color.white, TextAnchor.UpperLeft, true));
        GUI.Label(new Rect(20, 50, 700, 30), "A model of a fruit fly's visual system watches the cameras.", Style(15, new Color(0.8f, 0.85f, 0.9f), TextAnchor.UpperLeft));
        GUI.Label(new Rect(20, 72, 700, 30), "Clip " + clipNumber + " of " + manifest.clips.Length, Style(15, new Color(0.8f, 0.85f, 0.9f), TextAnchor.UpperLeft));

        // fly brain panel (right side)
        float x = width - 330;
        GUI.Label(new Rect(x, 14, 310, 28), "FLY BRAIN", Style(20, Color.white, TextAnchor.UpperLeft, true));
        GUI.Label(new Rect(x, 44, 310, 22), "Motion cells (T4, T5)", Style(14, new Color(0.8f, 0.85f, 0.9f), TextAnchor.UpperLeft));
        Bar(new Rect(x, 66, 310, 20), motionLevel, new Color(0.35f, 0.8f, 0.45f));
        GUI.Label(new Rect(x, 94, 310, 22), "Fight probability", Style(14, new Color(0.8f, 0.85f, 0.9f), TextAnchor.UpperLeft));
        Bar(new Rect(x, 116, 310, 20), Mathf.Max(0f, shownProbability), new Color(0.95f, 0.35f, 0.3f));
        string probabilityText = shownProbability < 0f ? "watching..." : Mathf.RoundToInt(shownProbability * 100f) + "%";
        GUI.Label(new Rect(x, 138, 310, 22), probabilityText, Style(14, Color.white, TextAnchor.UpperLeft));

        // scoreboard
        GUI.Label(new Rect(x, 178, 310, 26), "SCOREBOARD", Style(18, Color.white, TextAnchor.UpperLeft, true));
        string board = "Fights stopped: " + fightsStopped + "\nFights missed: " + fightsMissed + "\nInnocent people whacked: " + innocentWhacked +
                       "\nCalm clips left alone: " + calmLeftAlone + "\n\nFly right: " + flyRight + " of " + clipsDone + "\nYou right: " + humanRight + " of " + clipsDone;
        GUI.Label(new Rect(x, 206, 310, 200), board, Style(15, new Color(0.9f, 0.92f, 0.95f), TextAnchor.UpperLeft));

        // banner and detail
        if (banner != "")
        {
            GUI.Label(new Rect(0, 500, width, 70), banner, Style(52, bannerColor, TextAnchor.MiddleCenter, true));
        }
        if (detail != "")
        {
            GUI.Label(new Rect(0, 568, width, 40), detail, Style(22, Color.white, TextAnchor.MiddleCenter));
        }

        // help line
        string help = watching
            ? (humanSaysFight ? "You said: FIGHT" : "Press SPACE if YOU think this is a fight")
            : "The fly's decisions come from the flyvis fly-brain model. Its overall accuracy on " + "security clips: " + Mathf.RoundToInt(manifest.guard_accuracy * 100f) + "%";
        GUI.Label(new Rect(0, 672, width, 30), help, Style(16, new Color(0.85f, 0.88f, 0.92f), TextAnchor.MiddleCenter));
    }
}
