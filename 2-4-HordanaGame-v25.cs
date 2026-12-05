using System.Collections.Generic;
using UnityEngine;

public class HordanaGame : MonoBehaviour {
  enum St { Welcome, Menu, Levels, Settings, Play, Win, Lose, Shop }
  St st = St.Welcome;
  bool paused;
  int page, level, shots, unlocked;
  float sc, ox, oy;
  string uiErr; bool uiErrLogged;
  bool woken; float autoShotT = -1f; Vector3 autoShotV = new Vector3(1.6f, 0.9f, 0f); int forceShots; bool autoShotOn; bool autoAim = true;
  Camera cam;
  GUIStyle numStyle;
  Dictionary<string, Texture2D> tex = new Dictionary<string, Texture2D>();
  Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
  AudioSource music, sfxSrc, voiceSrc;
  bool muteAll, musicOn = true, sfxOn = true, voiceOn = true;

  GameObject world, levelRoot;
  Rigidbody hero;
  Transform heroSprite;
  Vector3 anchor = new Vector3(-7f, 2.2f, 0f);
  bool dragging; public bool launched, armed; public int selW, selH; int coins; float winT; bool splitDone; TrailRenderer trail;
  string HP() { return selH == 0 ? "" : "h" + selH + "_"; }
  float settleT, flightT, endT, shake;
  List<Transform> dots = new List<Transform>();
  Transform bandL, bandR;
  Transform clouds; Transform skyTr;
  List<Rigidbody> bodies = new List<Rigidbody>();

  [RuntimeInitializeOnLoadMethod]
  static void Boot() { new GameObject("HordanaGame").AddComponent<HordanaGame>(); }

  Texture2D T(string n) {
    Texture2D t;
    if (!tex.TryGetValue(n, out t)) { t = Resources.Load<Texture2D>("g/" + n); tex[n] = t; }
    return t;
  }
  AudioClip C(string n) {
    AudioClip c;
    if (!clips.TryGetValue(n, out c)) { c = Resources.Load<AudioClip>("s/" + n); clips[n] = c; }
    return c;
  }
  void Sfx(string n, float v = 1f) { if (muteAll || !sfxOn) return; var c = C(n); if (c != null) sfxSrc.PlayOneShot(c, v); }
  void Voice(string n) { if (muteAll || !voiceOn) return; var c = C(n); if (c != null) { voiceSrc.Stop(); voiceSrc.clip = c; voiceSrc.Play(); } }
  void ApplyAudio() {
    AudioListener.volume = muteAll ? 0f : 1f;
    if (music != null) music.mute = !musicOn;
    PlayerPrefs.SetInt("mute", muteAll ? 1 : 0); PlayerPrefs.SetInt("mus", musicOn ? 1 : 0);
    PlayerPrefs.SetInt("sfx", sfxOn ? 1 : 0); PlayerPrefs.SetInt("voc", voiceOn ? 1 : 0); PlayerPrefs.Save();
  }

  static Sprite Spr(Texture2D t, float ppu) {
    return Sprite.Create(t, new Rect(0, 0, t.width, t.height), new Vector2(0.5f, 0.5f), ppu);
  }

  GameObject Prim(PrimitiveType p, Vector3 pos, Vector3 scale, Color col, Transform parent, bool collider) {
    var g = GameObject.CreatePrimitive(p);
    g.transform.SetParent(parent, false);
    g.transform.position = pos; g.transform.localScale = scale;
    g.GetComponent<Renderer>().material.color = col;
    if (!collider) Destroy(g.GetComponent<Collider>());
    return g;
  }

  void Awake() {
    muteAll = PlayerPrefs.GetInt("mute", 0) == 1; musicOn = PlayerPrefs.GetInt("mus", 1) == 1;
    sfxOn = PlayerPrefs.GetInt("sfx", 1) == 1; voiceOn = PlayerPrefs.GetInt("voc", 1) == 1;
    unlocked = Mathf.Max(1, PlayerPrefs.GetInt("unlocked", 1));
    bool lowfps = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-lowfps") >= 0;
    Application.targetFrameRate = lowfps ? 15 : 30;
    QualitySettings.vSyncCount = 0;
    Time.fixedDeltaTime = 0.02f;
    Time.maximumDeltaTime = 0.04f;
    Physics.defaultSolverIterations = 8;
    Physics.defaultSolverVelocityIterations = 2;
    QualitySettings.antiAliasing = 0;
    QualitySettings.pixelLightCount = 1;
    Screen.sleepTimeout = SleepTimeout.NeverSleep;
#if UNITY_ANDROID && !UNITY_EDITOR
    HideSystemBars();
#endif
    coins = PlayerPrefs.GetInt("coins", 0); selW = PlayerPrefs.GetInt("selW", 0); selH = PlayerPrefs.GetInt("selH", 0);

    cam = Camera.main;
    if (cam == null) { var cg = new GameObject("Cam"); cam = cg.AddComponent<Camera>(); cg.tag = "MainCamera"; cg.AddComponent<AudioListener>(); }
    cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.55f, 0.75f, 0.95f);
    cam.orthographic = false; cam.nearClipPlane = 0.3f; cam.farClipPlane = 120f;
    cam.transform.rotation = Quaternion.Euler(6f, 0f, 0f);
    FitCamera();

    var lg = new GameObject("Sun"); var li = lg.AddComponent<Light>();
    li.type = LightType.Directional; li.intensity = 1.15f; li.color = new Color(1f, 0.96f, 0.88f); li.shadows = LightShadows.None;
    lg.transform.rotation = Quaternion.Euler(48f, -28f, 0f);
    RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
    RenderSettings.ambientLight = new Color(0.55f, 0.58f, 0.70f);

    music = gameObject.AddComponent<AudioSource>(); music.loop = true; music.volume = 0.35f; music.clip = C("music");
    sfxSrc = gameObject.AddComponent<AudioSource>();
    voiceSrc = gameObject.AddComponent<AudioSource>(); voiceSrc.volume = 1f;
    ApplyAudio(); if (music.clip != null) music.Play();

    BuildWorld();
    if (PlayerPrefs.GetInt("seen", 0) == 1) st = St.Menu; else Voice("v_welcome");


    var a0 = System.Environment.GetCommandLineArgs();
    for (int i = 0; i < a0.Length; i++) {
      if (a0[i] == "-screen" && i + 1 < a0.Length) {
        string v = a0[i + 1];
        if (v == "menu") st = St.Menu;
        else if (v == "story") st = St.Welcome;
        else if (v == "levels") st = St.Levels;
        else if (v == "shop") st = St.Shop;
        else if (v == "settings") st = St.Settings;
        else if (v == "play") { st = St.Play; BuildLevel(1); }
        else if (v == "pause") { st = St.Play; BuildLevel(1); paused = true; Time.timeScale = 0f; }
        else if (v == "win") { st = St.Win; BuildLevel(1); }
        else if (v == "lose") { st = St.Lose; BuildLevel(1); }
      }
      if (a0[i] == "-page" && i + 1 < a0.Length) { int p; if (int.TryParse(a0[i + 1], out p)) page = p; }
      if (a0[i] == "-autoshot") { autoShotOn = true; autoShotT = 1.0f; }
      if (a0[i] == "-shots" && i + 1 < a0.Length) { int q; if (int.TryParse(a0[i + 1], out q)) forceShots = q; }
      if (a0[i] == "-shotv" && i + 1 < a0.Length) { var ps = a0[i + 1].Split(','); if (ps.Length == 2) { float fx, fy; if (float.TryParse(ps[0], out fx) && float.TryParse(ps[1], out fy)) { autoShotV = new Vector3(fx, fy, 0f); autoAim = false; } } }
    }

  }

  void FitCamera() {
    float d = 17f; float w = 25f; float hMin = 14f;
    cam.transform.position = new Vector3(0.5f, 4.4f, -d);
    float vh = Mathf.Max(hMin, w / Mathf.Max(0.4f, cam.aspect));
    float fov = 2f * Mathf.Atan(vh * 0.5f / d) * Mathf.Rad2Deg;
    cam.fieldOfView = Mathf.Clamp(fov, 20f, 75f);
    if (skyTr != null) skyTr.localScale = new Vector3(Mathf.Max(9f, cam.aspect * 5.4f), 9f, 1f);
  }

  Color Col(float r, float g, float b) { return new Color(r, g, b); }

  void BuildWorld() {
    world = new GameObject("World");
    var wt = world.transform;
    // sky
    var skyT = T("sky");
    if (skyT != null) {
      var sg = new GameObject("Sky"); sg.transform.SetParent(wt, false);
      var sr = sg.AddComponent<SpriteRenderer>(); sr.sprite = Spr(skyT, 100f);
      sg.transform.position = new Vector3(0, 8f, 45f); sg.transform.localScale = new Vector3(9f, 9f, 1f); skyTr = sg.transform;
      sr.color = new Color(0.95f, 0.97f, 1f);
    }
    // main island: grass top over dirt
    Prim(PrimitiveType.Cube, new Vector3(1f, -0.75f, 0), new Vector3(30f, 1.5f, 6f), Col(0.36f, 0.62f, 0.26f), wt, true);
    Prim(PrimitiveType.Cube, new Vector3(1f, -2.3f, 0), new Vector3(27f, 1.6f, 5.2f), Col(0.50f, 0.34f, 0.20f), wt, false);
    Prim(PrimitiveType.Cube, new Vector3(1f, -3.8f, 0), new Vector3(20f, 1.5f, 4f), Col(0.42f, 0.28f, 0.17f), wt, false);
    Prim(PrimitiveType.Cube, new Vector3(1f, -5.0f, 0), new Vector3(11f, 1.2f, 3f), Col(0.36f, 0.24f, 0.15f), wt, false);
    Prim(PrimitiveType.Cube, new Vector3(1f, -1.4f, 0f), new Vector3(80f, 1.6f, 12f), Col(0.30f, 0.44f, 0.22f), wt, true);
    var wl = Prim(PrimitiveType.Cube, new Vector3(-20f, 8f, 0f), new Vector3(1f, 24f, 12f), Color.clear, wt, true); wl.GetComponent<Renderer>().enabled = false;
    var wr = Prim(PrimitiveType.Cube, new Vector3(22f, 8f, 0f), new Vector3(1f, 24f, 12f), Color.clear, wt, true); wr.GetComponent<Renderer>().enabled = false;
    // trees and rocks (back row)
    float[] tx = { -11f, -4f, 11f, 13f, -13f, 5.5f };
    for (int i = 0; i < tx.Length; i++) {
      float z = 2.2f + (i % 3) * 0.9f;
      Prim(PrimitiveType.Cylinder, new Vector3(tx[i], 0.9f, z), new Vector3(0.35f, 0.9f, 0.35f), Col(0.42f, 0.27f, 0.15f), wt, false);
      var f1 = Prim(PrimitiveType.Sphere, new Vector3(tx[i], 2.3f, z), new Vector3(1.9f, 1.7f, 1.9f), Col(0.22f, 0.55f + 0.05f * (i % 3), 0.28f), wt, false);
      Prim(PrimitiveType.Sphere, new Vector3(tx[i], 3.2f, z), new Vector3(1.3f, 1.2f, 1.3f), Col(0.28f, 0.65f, 0.32f), wt, false);
    }
    for (int i = 0; i < 5; i++) {
      var r = Prim(PrimitiveType.Cube, new Vector3(-12f + i * 6.3f, 0.2f, -2.2f), new Vector3(0.9f, 0.6f, 0.8f), Col(0.58f, 0.58f, 0.62f), wt, false);
      r.transform.rotation = Quaternion.Euler(10f * i, 25f * i, 8f);
    }
    // floating background islands
    for (int i = 0; i < 4; i++) {
      float x = -14f + i * 10f; float y = 6f + (i % 2) * 3f; float z = 14f + i * 2f;
      Prim(PrimitiveType.Cube, new Vector3(x, y, z), new Vector3(6f, 0.8f, 4f), Col(0.40f, 0.68f, 0.30f), wt, false);
      Prim(PrimitiveType.Cube, new Vector3(x, y - 1f, z), new Vector3(4.2f, 1.2f, 3f), Col(0.50f, 0.36f, 0.22f), wt, false);
      Prim(PrimitiveType.Cube, new Vector3(x, y - 2.2f, z), new Vector3(2.2f, 1.2f, 1.8f), Col(0.42f, 0.30f, 0.18f), wt, false);
      Prim(PrimitiveType.Sphere, new Vector3(x + 1f, y + 1.3f, z), new Vector3(1.8f, 1.6f, 1.8f), Col(0.24f, 0.58f, 0.30f), wt, false);
    }
    // clouds
    clouds = new GameObject("Clouds").transform; clouds.SetParent(wt, false);
    for (int i = 0; i < 6; i++) {
      float cx = -22f + i * 9f; float cy = 12f + (i % 3) * 2.2f; float cz = 22f;
      for (int k = 0; k < 3; k++)
        Prim(PrimitiveType.Sphere, new Vector3(cx + k * 1.6f, cy + (k == 1 ? 0.7f : 0f), cz), new Vector3(3.2f, 2.0f + (k == 1 ? 0.6f : 0f), 2f), new Color(1f, 1f, 1f), clouds, false);
    }
    // slingshot
    var sl = new GameObject("Sling").transform; sl.SetParent(wt, false);
    Prim(PrimitiveType.Cylinder, new Vector3(anchor.x, 0.9f, 0), new Vector3(0.35f, 0.9f, 0.35f), Col(0.45f, 0.28f, 0.14f), sl, false);
    var a1 = Prim(PrimitiveType.Cube, new Vector3(anchor.x - 0.35f, 2.0f, 0), new Vector3(0.28f, 1.0f, 0.28f), Col(0.45f, 0.28f, 0.14f), sl, false);
    a1.transform.rotation = Quaternion.Euler(0, 0, 25f);
    var a2 = Prim(PrimitiveType.Cube, new Vector3(anchor.x + 0.35f, 2.0f, 0), new Vector3(0.28f, 1.0f, 0.28f), Col(0.45f, 0.28f, 0.14f), sl, false);
    a2.transform.rotation = Quaternion.Euler(0, 0, -25f);
    bandL = Prim(PrimitiveType.Cube, anchor, new Vector3(0.09f, 0.09f, 0.09f), Col(0.25f, 0.12f, 0.08f), sl, false).transform;
    bandR = Prim(PrimitiveType.Cube, anchor, new Vector3(0.09f, 0.09f, 0.09f), Col(0.25f, 0.12f, 0.08f), sl, false).transform;
    for (int i = 0; i < 10; i++) {
      var d = Prim(PrimitiveType.Sphere, anchor, Vector3.one * 0.16f, new Color(1f, 1f, 1f, 1f), wt, false).transform;
      d.gameObject.SetActive(false); dots.Add(d);
    }
    levelRoot = new GameObject("Level");
  }

  Vector3 LTip { get { return new Vector3(anchor.x - 0.6f, 2.45f, 0.1f); } }
  Vector3 RTip { get { return new Vector3(anchor.x + 0.6f, 2.45f, 0.1f); } }

  void Band(Transform t, Vector3 a, Vector3 b) {
    t.position = (a + b) * 0.5f;
    var d = b - a; t.localScale = new Vector3(0.09f, 0.09f, Mathf.Max(0.01f, d.magnitude));
    if (d.sqrMagnitude > 0.0001f) t.rotation = Quaternion.LookRotation(d);
  }

  // ---------- level building ----------
  void Wipe() {
    foreach (Transform c in levelRoot.transform) Destroy(c.gameObject);
    bodies.Clear(); hero = null;
  }

  Rigidbody Box(float x, float y, float w, float h, int kind) {
    Color col = kind == 0 ? Col(0.78f, 0.55f, 0.28f) : (kind == 1 ? Col(0.62f, 0.64f, 0.70f) : Col(0.55f, 0.82f, 0.95f));
    var g = Prim(PrimitiveType.Cube, new Vector3(x, y, 0), new Vector3(w, h, 0.9f), col, levelRoot.transform, true);
    var rb = g.AddComponent<Rigidbody>();
    rb.mass = w * h * (kind == 1 ? 3.2f : (kind == 2 ? 0.6f : 1.0f)); rb.linearDamping = 0.1f; rb.angularDamping = 0.3f;
    rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationY;
    var b = g.AddComponent<Blk>(); b.owner = this; b.hp = (kind == 1 ? 55f : (kind == 2 ? 14f : 24f));
    b.home = g.transform.position; b.homeRot = g.transform.rotation;
    bodies.Add(rb);
    return rb;
  }

  void AddFoe(float x, float y, int type) {
    // type 0 slime, 1 horned, 2 ogre (hp 2)
    Color col = type == 0 ? Col(0.35f, 0.85f, 0.35f) : (type == 1 ? Col(0.70f, 0.40f, 0.90f) : Col(0.90f, 0.35f, 0.30f));
    float r = type == 2 ? 0.75f : 0.55f;
    var g = Prim(PrimitiveType.Sphere, new Vector3(x, y + r, 0), Vector3.one * r * 2f, col, levelRoot.transform, true);
    var rb = g.AddComponent<Rigidbody>(); rb.mass = type == 2 ? 2.2f : 0.9f; rb.linearDamping = 0.15f; rb.angularDamping = 0.5f;
    rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationY;
    rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
    var e = g.AddComponent<Foe>(); e.owner = this; e.hp = type == 2 ? 2 : 1; e.col = col;
    e.home = g.transform.position; e.homeRot = g.transform.rotation;
    var tr = g.transform;
    foreach (float s in new float[] { -0.28f, 0.28f }) {
      var eye = Prim(PrimitiveType.Sphere, tr.position + new Vector3(s * r * 1.6f, 0.15f * r, -r * 0.8f), Vector3.one * r * 0.55f, Color.white, tr, false);
      eye.transform.position = tr.position + new Vector3(s * r * 1.5f * 0.6f, 0.2f * r, -r * 0.82f);
      var pu = Prim(PrimitiveType.Sphere, eye.transform.position + new Vector3(0, 0, -r * 0.2f), Vector3.one * r * 0.28f, Color.black, tr, false);
      pu.transform.position = eye.transform.position + new Vector3(0, 0, -r * 0.2f);
    }
    if (type == 1) {
      foreach (float s in new float[] { -0.5f, 0.5f }) {
        var h = Prim(PrimitiveType.Cube, tr.position + new Vector3(s * r, r * 0.95f, 0), new Vector3(0.18f, 0.5f, 0.18f), Col(0.95f, 0.9f, 0.8f), tr, false);
        h.transform.rotation = Quaternion.Euler(0, 0, -s * 35f);
      }
    }
    bodies.Add(rb);
  }

  void Tower(float x, int floors, int kind, bool foeTop) {
    float y = 0f;
    for (int i = 0; i < floors; i++) {
      Box(x - 0.8f, y + 0.9f, 0.4f, 1.8f, kind);
      Box(x + 0.8f, y + 0.9f, 0.4f, 1.8f, kind);
      Box(x, y + 1.8f + 0.2f, 2.4f, 0.4f, kind == 1 ? 1 : 0);
      y += 2.2f;
    }
    if (foeTop) AddFoe(x, y, 0);
  }

  void BuildLevel(int n) {
    Wipe();
    level = n; launched = false; armed = false;
    switch (n) {
      case 1:
        shots = 4;
        AddFoe(5f, 0f, 0);
        Box(7.5f, 0.5f, 1f, 1f, 0); Box(7.5f, 1.5f, 1f, 1f, 0); AddFoe(7.5f, 2f, 0);
        break;
      case 2:
        shots = 4;
        Tower(4.5f, 1, 0, true); Tower(8f, 1, 0, true);
        AddFoe(6.2f, 0f, 1);
        break;
      case 3:
        shots = 4;
        for (int i = 0; i < 3; i++) Box(5f + i * 1.05f, 0.5f, 1f, 1f, 0);
        for (int i = 0; i < 2; i++) Box(5.5f + i * 1.05f, 1.5f, 1f, 1f, 0);
        Box(6.05f, 2.5f, 1f, 1f, 0); AddFoe(6.05f, 3f, 1);
        AddFoe(8.6f, 0f, 0); AddFoe(9.8f, 0f, 0);
        break;
      case 4:
        shots = 5;
        Tower(4.5f, 2, 1, true); Tower(8.5f, 2, 0, true);
        Box(6.5f, 0.3f, 0.6f, 0.6f, 1); AddFoe(6.5f, 0.6f, 1);
        break;
      default:
        shots = 5;
        Tower(4.2f, 2, 1, true); Tower(7.2f, 3, 0, false); AddFoe(7.2f, 6.6f, 2);
        Tower(10.2f, 2, 1, true);
        AddFoe(5.7f, 0f, 1); AddFoe(8.7f, 0f, 0);
        break;
    }
    shots += PlayerPrefs.GetInt("extra", 0);
    if (forceShots > 0) shots = forceShots;
    foreach (var b0 in bodies) FreezeBody(b0);
    SpawnHero();
    st = St.Play; paused = false; Time.timeScale = 1f; endT = 0; dragging = false;
  }

  void SpawnHero() {
    if (autoShotOn) autoShotT = 1.0f;
    foreach (var b1 in bodies) FreezeBody(b1);
    woken = false;
    if (hero != null) Destroy(hero.gameObject);
    var g = Prim(PrimitiveType.Sphere, anchor, Vector3.one * 0.85f, Color.white, levelRoot.transform, true);
    g.GetComponent<Renderer>().enabled = false;
    hero = g.AddComponent<Rigidbody>();
    hero.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
    hero.mass = 1.2f; hero.linearDamping = 0.05f; hero.angularDamping = 0.5f; hero.isKinematic = true;
    hero.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationY | RigidbodyConstraints.FreezeRotationZ;
    var hc = g.AddComponent<HeroTag>(); hc.owner = this;
    var spg = new GameObject("HeroSprite"); spg.transform.SetParent(g.transform, false);
    var sr = spg.AddComponent<SpriteRenderer>();
    var tt = T(HP() + "hero_idle");
    if (tt != null) { sr.sprite = Spr(tt, 100f); float s = 1.9f / (tt.height / 100f); spg.transform.localScale = Vector3.one * s / 0.85f; }
    sr.sortingOrder = 5; heroSprite = spg.transform;
    launched = false; flightT = 0; settleT = 0; splitDone = false;
    hero.mass = selW == 1 ? 4f : 1.2f;
    if (selW > 0) {
      var wi = new GameObject("W"); wi.transform.SetParent(g.transform, false); wi.transform.localPosition = new Vector3(0.25f, -0.35f, -0.1f);
      var ws = wi.AddComponent<SpriteRenderer>(); var wt = T("w" + selW); if (wt != null) ws.sprite = Spr(wt, 100f);
      ws.sortingOrder = 6; wi.transform.localScale = Vector3.one * (0.55f / 0.85f);
    }
    var sh = Shader.Find("Sprites/Default");
    trail = g.AddComponent<TrailRenderer>(); trail.time = 0.45f; trail.startWidth = 0.35f; trail.endWidth = 0f; trail.emitting = false;
    Color tc = selW == 2 ? new Color(1f, 0.55f, 0.15f) : (selW == 3 ? new Color(0.4f, 0.9f, 0.5f) : (selH == 1 ? new Color(0.4f, 0.8f, 1f) : (selH == 2 ? new Color(0.8f, 1f, 0.4f) : new Color(1f, 0.9f, 0.5f))));
    if (sh != null) trail.material = new Material(sh);
    trail.startColor = tc; trail.endColor = new Color(tc.r, tc.g, tc.b, 0f);
  }

  void AddCoins(int n) { coins += n; PlayerPrefs.SetInt("coins", coins); PlayerPrefs.Save(); }

  public void Explode(Vector3 p) {
    Burst(p, new Color(1f, 0.6f, 0.2f), 24); Sfx("boom"); shake = 0.4f;
    foreach (var c in Physics.OverlapSphere(p, 3.4f)) {
      var rb = c.attachedRigidbody; if (rb != null) { if (rb.constraints == RigidbodyConstraints.FreezeAll) UnfreezeBody(rb); rb.AddExplosionForce(14f, p, 3.4f, 0.6f, ForceMode.Impulse); }
      var f = c.GetComponent<Foe>(); if (f != null) { f.hp -= 2; if (f.hp <= 0) { FoeDied(f); Destroy(f.gameObject); } }
      var b = c.GetComponent<Blk>(); if (b != null) { b.hp -= 25f; if (b.hp <= 0) { BlockBroke(b); Destroy(b.gameObject); } }
    }
  }

  void DoSplit() {
    splitDone = true;
    for (int i = -1; i <= 1; i += 2) {
      var g = Prim(PrimitiveType.Sphere, hero.position, Vector3.one * 0.6f, Color.white, levelRoot.transform, true);
      g.GetComponent<Renderer>().enabled = false;
      var rb = g.AddComponent<Rigidbody>(); rb.mass = 0.8f; rb.linearDamping = 0.05f;
      rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationY | RigidbodyConstraints.FreezeRotationZ;
      rb.linearVelocity = Quaternion.Euler(0, 0, i * 16f) * hero.linearVelocity;
      var hc = g.AddComponent<HeroTag>(); hc.owner = this;
      var sp = new GameObject("S"); sp.transform.SetParent(g.transform, false);
      var sr = sp.AddComponent<SpriteRenderer>(); var tt = T(HP() + "hero_fly"); if (tt != null) { sr.sprite = Spr(tt, 100f); sp.transform.localScale = Vector3.one * (1.2f / (tt.height / 100f)) / 0.6f; }
      sr.sortingOrder = 5;
      Destroy(g, 7f);
    }
    Burst(hero.position, new Color(0.4f, 0.9f, 0.5f), 10); Sfx("pop");
  }

  // ---------- gameplay ----------
  int FoesLeft() { return FindObjectsByType<Foe>(FindObjectsSortMode.None).Length; }

  public void Burst(Vector3 p, Color c, int n) {
    for (int i = 0; i < n; i++) {
      var g = Prim(PrimitiveType.Cube, p, Vector3.one * Random.Range(0.12f, 0.28f), c, levelRoot.transform, false);
      var rb = g.AddComponent<Rigidbody>(); rb.linearVelocity = new Vector3(Random.Range(-4f, 4f), Random.Range(1f, 6f), Random.Range(-1f, 1f));
      rb.angularVelocity = Random.insideUnitSphere * 8f;
      var f = g.AddComponent<Fade>();
    }
  }

  public void FoeDied(Foe f) {
    if (!armed) return;
    Burst(f.transform.position, f.col, 14); Sfx("pop"); shake = 0.25f; AddCoins(selH == 2 ? 15 : 10);
    if (Random.value < 0.6f) Voice("v_hit");
  }
  public void BlockBroke(Blk b) { Burst(b.transform.position, b.GetComponent<Renderer>().material.color, 8); Sfx("crack", 0.7f); }
  public void Impact(float v) { if (v > 3f) Sfx("hit", Mathf.Clamp01(v / 10f)); if (v > 6f) shake = Mathf.Max(shake, 0.1f); }

  bool OverUiZone(Vector2 p) { return p.y > Screen.height - 190f * sc && p.x > Screen.width - 330f * sc; }

  void Update() {
    float ar = cam.aspect; FitCamera();
    UiTap();
    if (clouds != null) { clouds.position += Vector3.right * 0.25f * Time.unscaledDeltaTime; if (clouds.position.x > 20f) clouds.position = new Vector3(-20f, 0, 0); }
    var cp = cam.transform.position;
    if (shake > 0f) { shake -= Time.unscaledDeltaTime; cam.transform.position = cp + new Vector3(Random.Range(-0.12f, 0.12f), Random.Range(-0.12f, 0.12f), 0f); }
    if (Input.GetKeyDown(KeyCode.Escape)) {
      if (st == St.Play) paused = !paused;
      else if (st == St.Levels || st == St.Settings || st == St.Shop) st = St.Menu;
      Time.timeScale = (st == St.Play && paused) ? 0f : 1f;
    }
    bool show = st == St.Play || st == St.Win || st == St.Lose;
    levelRoot.SetActive(true);
    if (!show) { foreach (var d in dots) d.gameObject.SetActive(false); }
    bandL.gameObject.SetActive(show); bandR.gameObject.SetActive(show);
    if (st != St.Play || paused) return;
    UpdatePlay();
  }

  void UpdatePlay() {
    if (hero == null) return;
    if (!launched) {
      foreach (var b0 in bodies) if (b0 != null) {
        b0.linearVelocity = Vector3.zero; b0.angularVelocity = Vector3.zero;
        var blk0 = b0.GetComponent<Blk>(); if (blk0 != null) { b0.transform.position = blk0.home; b0.transform.rotation = blk0.homeRot; }
        var fo0 = b0.GetComponent<Foe>(); if (fo0 != null) { b0.transform.position = fo0.home; b0.transform.rotation = fo0.homeRot; }
      }
    }
    Vector3 rest = anchor;
    if (!launched) {
      if (autoShotT > 0f) {
        autoShotT -= Time.unscaledDeltaTime;
        if (autoShotT <= 0f && hero != null && shots > 0) {
          if (autoAim) {
            var foes = FindObjectsByType<Foe>(FindObjectsSortMode.None);
            float best = 999f; Vector3 tgt = anchor + new Vector3(6f, 1f, 0f);
            foreach (var f in foes) { float d0 = (f.transform.position - anchor).sqrMagnitude; if (d0 < best) { best = d0; tgt = f.transform.position; } }
            float dx = Mathf.Max(1f, tgt.x - anchor.x);
            float vx = Mathf.Clamp(dx * 1.15f, 6f, 14f);
            float tt = dx / vx;
            float vy = (tgt.y - anchor.y + 0.5f * 9.81f * tt * tt) / tt;
            hero.position = anchor + new Vector3(-0.6f, -0.6f, 0f); hero.transform.position = hero.position;
            Launch(new Vector3(vx, vy, 0f));
            return;
          }
          hero.position = anchor - autoShotV; hero.transform.position = anchor - autoShotV;
          Launch(autoShotV * 6.2f);
          return;
        }
      }
      Vector2 mp = Input.mousePosition;
      if (Input.GetMouseButtonDown(0) && !OverUiZone(mp) && shots > 0) {
        Vector3 w = ScreenToPlane(mp);
        if ((w - hero.position).magnitude < 2.6f) dragging = true;
      }
      if (dragging && Input.GetMouseButton(0)) {
        Vector3 w = ScreenToPlane(mp);
        Vector3 d = w - anchor; d.z = 0;
        if (d.magnitude > 2.4f) d = d.normalized * 2.4f;
        if (d.y < -1.4f) d.y = -1.4f;
        hero.position = anchor + d; hero.transform.position = anchor + d;
        ShowDots(anchor + d, -d * 6.2f);
      }
      if (dragging && Input.GetMouseButtonUp(0)) {
        dragging = false;
        Vector3 d = anchor - hero.position;
        if (d.magnitude > 0.5f) Launch(d * 6.2f); else { hero.position = anchor; hero.transform.position = anchor; HideDots(); }
      }
      if (!dragging) { hero.transform.position = anchor; if (heroSprite != null) { heroSprite.localPosition = new Vector3(0, Mathf.Sin(Time.time * 3f) * 0.08f, 0); heroSprite.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * 2f) * 4f); } }
      Band(bandL, LTip, hero.transform.position + new Vector3(-0.1f, 0.1f, 0.1f));
      Band(bandR, RTip, hero.transform.position + new Vector3(0.1f, 0.1f, 0.1f));
    } else {
      Band(bandL, LTip, RTip); Band(bandR, LTip, RTip);
      bandL.gameObject.SetActive(false); bandR.gameObject.SetActive(false);
      flightT += Time.deltaTime;
      if (heroSprite != null) { heroSprite.localPosition = Vector3.zero; heroSprite.localRotation = Quaternion.identity; }
      if (selW == 3 && !splitDone && flightT > 0.2f && Input.GetMouseButtonDown(0) && hero != null && !hero.isKinematic) DoSplit();
      if (heroSprite != null) {
        var sr = heroSprite.GetComponent<SpriteRenderer>(); var tt = T(HP() + (hero.linearVelocity.y > 0.5f ? "hero_up" : "hero_fly"));
        if (tt != null && sr.sprite != null && sr.sprite.texture != tt) sr.sprite = Spr(tt, 100f);
      }
      // settle detection
      float maxV = 0f;
      foreach (var rb in bodies) { if (rb != null) maxV = Mathf.Max(maxV, rb.linearVelocity.magnitude); }
      if (hero != null) maxV = Mathf.Max(maxV, hero.linearVelocity.magnitude);
      if (maxV < 0.35f) settleT += Time.deltaTime; else settleT = 0f;
      if (hero != null && (hero.position.y < -6f || hero.position.x > 22f)) { hero.gameObject.SetActive(false); }
      if (armed && FoesLeft() == 0 && flightT > 0.6f) {
        endT += Time.deltaTime;
        if (endT > 1.2f) Finish(true);
      } else if ((settleT > 1.2f && flightT > 1.5f) || flightT > 12f) {
        if (shots > 0) { SpawnHero(); } else { endT += Time.deltaTime; Finish(false); }
      }
    }
  }

  Vector3 ScreenToPlane(Vector2 sp) {
    var r = cam.ScreenPointToRay(sp);
    float t = -r.origin.z / r.direction.z;
    return r.origin + r.direction * t;
  }

  void ShowDots(Vector3 start, Vector3 v) {
    for (int i = 0; i < dots.Count; i++) {
      float t = 0.09f * (i + 1) * 1.6f;
      dots[i].position = start + v * t + 0.5f * Physics.gravity * t * t;
      dots[i].gameObject.SetActive(true);
    }
  }
  void HideDots() { foreach (var d in dots) d.gameObject.SetActive(false); }

  void FreezeBody(Rigidbody rb) {
    if (rb == null) return;
    rb.linearVelocity = Vector3.zero; rb.angularVelocity = Vector3.zero;
    rb.useGravity = false;
    rb.constraints = RigidbodyConstraints.FreezeAll;
  }

  void UnfreezeBody(Rigidbody rb) {
    if (rb == null) return;
    rb.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationY;
    rb.useGravity = true;
    rb.WakeUp();
  }

  public void WakeAll() {
    if (woken) return;
    woken = true;
    foreach (var b1 in bodies) UnfreezeBody(b1);
  }

  void Launch(Vector3 v) {
    HideDots(); if (selH == 1) v *= 1.18f; if (trail != null) trail.emitting = true;
    hero.isKinematic = false; hero.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic; hero.linearVelocity = v; launched = true; armed = true; shots--; flightT = 0; settleT = 0; endT = 0;
    hero.angularDamping = 0.5f;
    Sfx("launch");
  }

  void Finish(bool win) {
    if (st != St.Play) return;
    if (win) {
      int stars = shots >= 2 ? 3 : (shots == 1 ? 2 : 1);
      if (PlayerPrefs.GetInt("stars" + level, 0) < stars) PlayerPrefs.SetInt("stars" + level, stars);
      if (level + 1 > unlocked) { unlocked = Mathf.Min(5, level + 1); PlayerPrefs.SetInt("unlocked", unlocked); }
      PlayerPrefs.Save(); AddCoins(stars * (selH == 2 ? 30 : 20)); winT = Time.unscaledTime;
      st = St.Win; Sfx("win"); Voice("v_win");
    } else { st = St.Lose; Sfx("lose"); Voice("v_lose"); }
    foreach (var d in dots) d.gameObject.SetActive(false);
  }

  // ---------- classes ----------
  public class HeroTag : MonoBehaviour {
    public HordanaGame owner;
    bool boomed;
    void OnCollisionEnter(Collision c) { if (owner != null && owner.selW == 2 && !boomed && owner.armed && c.relativeVelocity.magnitude > 3f) { boomed = true; owner.Explode(transform.position); } if (owner != null) owner.Impact(c.relativeVelocity.magnitude); var rb = GetComponent<Rigidbody>(); if (rb != null) rb.linearDamping = 1.2f; }
  }
  public class Foe : MonoBehaviour {
    public HordanaGame owner; public int hp = 1; public Color col;
    public Vector3 home; public Quaternion homeRot = Quaternion.identity; public bool damaged;
    void OnCollisionEnter(Collision c) {
      if (owner == null) return;
      if (c.collider.GetComponent<HeroTag>() != null) owner.WakeAll();
      if (!owner.armed) return;
      float v = c.relativeVelocity.magnitude;
      bool byHero = c.collider.GetComponent<HeroTag>() != null;
      if (owner != null) owner.Impact(v);
      if ((byHero && v > 2.2f) || v > 5.5f) { damaged = true; hp--; if (hp <= 0) { owner.FoeDied(this); Destroy(gameObject); } }
    }
    void Update() {
      if (transform.position.y > home.y - 1.0f && transform.position.y > -3.5f) return;
      if (owner == null) { Destroy(gameObject); return; }
      if (!owner.armed) {
        transform.position = home; transform.rotation = homeRot;
        var rb0 = GetComponent<Rigidbody>();
        if (rb0 != null) { rb0.linearVelocity = Vector3.zero; rb0.angularVelocity = Vector3.zero; }
      } else { owner.FoeDied(this); Destroy(gameObject); }
    }
  }
  public class Blk : MonoBehaviour {
    public HordanaGame owner; public float hp = 20f;
    public Vector3 home; public Quaternion homeRot = Quaternion.identity;
    void OnCollisionEnter(Collision c) {
      if (owner == null) return;
      if (c.collider.GetComponent<HeroTag>() != null) owner.WakeAll();
      if (!owner.armed) return;
      float v = c.relativeVelocity.magnitude; if (owner != null) owner.Impact(v);
      if (v > 3f) hp -= v * (c.collider.GetComponent<HeroTag>() != null ? (owner.selW == 1 ? 4.5f : 2.2f) : 1f);
      if (hp <= 0) { owner.BlockBroke(this); Destroy(gameObject); }
    }
    void Update() { if (transform.position.y < -6f) Destroy(gameObject); }
  }
  public class Fade : MonoBehaviour {
    float t;
    void Update() { t += Time.deltaTime; transform.localScale *= (1f - 1.6f * Time.deltaTime); if (t > 1f) Destroy(gameObject); }
  }

  // ---------- UI ----------
  Rect Rc(float cx, float cy, float w, float h) { return new Rect(ox + (cx - w * 0.5f) * sc, oy + (cy - h * 0.5f) * sc, w * sc, h * sc); }

  void Lab(string name, float cx, float cy, float maxW, float maxH) {
    var t = T("a_" + name); if (t == null) return;
    float s = Mathf.Min(maxW / t.width, maxH / t.height);
    GUI.DrawTexture(Rc(cx, cy, t.width * s, t.height * s), t);
  }

  void Slice(Texture2D t, Rect r) {
    float h = r.height; float cw = 24f * (h / 64f); cw = Mathf.Min(cw, r.width * 0.5f);
    float u = 24f / t.width;
    GUI.DrawTextureWithTexCoords(new Rect(r.x, r.y, cw, h), t, new Rect(0, 0, u, 1));
    GUI.DrawTextureWithTexCoords(new Rect(r.x + cw, r.y, r.width - 2 * cw, h), t, new Rect(u, 0, 1 - 2 * u, 1));
    GUI.DrawTextureWithTexCoords(new Rect(r.xMax - cw, r.y, cw, h), t, new Rect(1 - u, 0, u, 1));
  }

  void Btn(string skin, string label, float cx, float cy, float w, float h, System.Action act) {
    float pu = 1f + 0.025f * Mathf.Sin(Time.unscaledTime * 3.2f + cx * 0.01f);
    var r = Rc(cx, cy, w * pu, h * pu);
    var t = T(skin);
    if (t != null) Slice(t, r);
    else { var oc = GUI.color; GUI.color = new Color(0.16f, 0.42f, 0.30f, 0.95f); GUI.DrawTexture(r, Texture2D.whiteTexture); GUI.color = oc; }
    if (label != null) Lab(label, cx, cy - 4, w * 0.8f, h * 0.62f);
    if (Event.current != null && Event.current.type == EventType.Repaint) { uiRects.Add(r); uiActs.Add(act); }
  }

  void Num(float cx, float cy, string s, int size, Color c) {
    if (string.IsNullOrEmpty(s)) return;
    float gw = size * 0.70f, sp = size * 0.30f, sw2 = size * 0.56f;
    float total = 0f;
    for (int i = 0; i < s.Length; i++) total += (s[i] == ' ' ? sp : (s[i] == '/' ? sw2 : gw));
    float x = cx - total * 0.5f;
    var oc = GUI.color; GUI.color = c;
    for (int i = 0; i < s.Length; i++) {
      char ch = s[i];
      if (ch == ' ') { x += sp; continue; }
      if (ch == '/') { var st2 = T("dslash"); if (st2 != null) GUI.DrawTexture(Rc(x + sw2 * 0.5f, cy, sw2, size), st2); x += sw2; continue; }
      var t = T("d" + ch);
      if (t != null) GUI.DrawTexture(Rc(x + gw * 0.5f, cy, gw, size), t);
      x += gw;
    }
    GUI.color = oc;
  }

  void Dim(float a) {
    var old = GUI.color; GUI.color = new Color(0.04f, 0.06f, 0.14f, a);
    GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture); GUI.color = old;
  }

  void Panel(float cx, float cy, float w, float h) {
    var old = GUI.color;
    GUI.color = new Color(0.06f, 0.10f, 0.22f, 0.92f); GUI.DrawTexture(Rc(cx, cy, w, h), Texture2D.whiteTexture);
    GUI.color = new Color(0.98f, 0.80f, 0.30f, 1f);
    var r = Rc(cx, cy, w, h);
    GUI.DrawTexture(new Rect(r.x, r.y, r.width, 5 * sc), Texture2D.whiteTexture);
    GUI.DrawTexture(new Rect(r.x, r.yMax - 5 * sc, r.width, 5 * sc), Texture2D.whiteTexture);
    GUI.color = old;
  }

  void Stars(float cx, float cy, int n, float size, bool pop = false) {
    for (int i = 0; i < 3; i++) {
      var t = T(i < n ? "star" : "star_off"); if (t == null) continue;
      float k = 1f;
      if (pop) { float u = Mathf.Clamp01((Time.unscaledTime - winT - 0.25f - i * 0.3f) * 3f); k = u <= 0f ? 0f : (1f + 2.7f * Mathf.Pow(u - 1f, 3f) + 1.7f * Mathf.Pow(u - 1f, 2f)); }
      GUI.DrawTexture(Rc(cx + (i - 1) * size * 1.15f, cy, size * k, size * 0.94f * k), t);
    }
  }

  void Toggle(string label, bool on, float cy, System.Action<bool> set) {
    Lab(label, 1180, cy, 520, 90);
    var t = T(on ? "chk_on" : "chk_off");
    var r = Rc(640, cy, 100, 100);
    if (t != null) GUI.DrawTexture(r, t);
    Hit(960, cy, 900, 110, () => { set(!on); ApplyAudio(); });
  }

  List<Rect> uiRects = new List<Rect>();
  List<System.Action> uiActs = new List<System.Action>();

  void Hit(float cx, float cy, float w, float h, System.Action act) {
    if (Event.current != null && Event.current.type == EventType.Repaint) {
      uiRects.Add(Rc(cx, cy, w, h)); uiActs.Add(act);
    }
  }

  void UiTap() {
    if (!Input.GetMouseButtonUp(0)) return;
    Vector2 mp = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
    for (int i = uiRects.Count - 1; i >= 0; i--) {
      if (i < uiActs.Count && uiRects[i].Contains(mp)) {
        var a = uiActs[i]; Sfx("click"); if (a != null) a(); return;
      }
    }
    if (st == St.Welcome) StoryNext();
  }

  void ComputeLayout() {
    float sw = Mathf.Max(1f, Screen.width), sh = Mathf.Max(1f, Screen.height);
    float ux = 0f, uy = 0f, uw = sw, uh = sh;
    var sa = Screen.safeArea;
    if (sa.width > 32f && sa.height > 32f && sa.width <= sw + 1f && sa.height <= sh + 1f) {
      ux = sa.x; uy = sh - (sa.y + sa.height); uw = sa.width; uh = sa.height;
    }
    int inset = 0;
    try { var e = System.Environment.GetEnvironmentVariable("HORDANA_INSET"); if (!string.IsNullOrEmpty(e)) int.TryParse(e, out inset); } catch {}
    if (inset > 0) { uh -= inset; if (uh < sh * 0.5f) uh = sh * 0.5f; }
    float mx = uw * 0.04f, my = uh * 0.04f;
    ux += mx; uy += my; uw -= 2f * mx; uh -= 2f * my;
    if (uw < 64f) { ux = 0f; uw = sw; }
    if (uh < 64f) { uy = 0f; uh = sh; }
    sc = Mathf.Min(uw / 1920f, uh / 1080f);
    if (sc <= 0.00001f) sc = 0.0001f;
    ox = ux + (uw - 1920f * sc) * 0.5f;
    oy = uy + (uh - 1080f * sc) * 0.5f;
  }

#if UNITY_ANDROID && !UNITY_EDITOR
  void HideSystemBars() {
    try {
      using (var up = new AndroidJavaClass("com.unity3d.player.UnityPlayer")) {
        var act = up.GetStatic<AndroidJavaObject>("currentActivity");
        var win = act.Call<AndroidJavaObject>("getWindow");
        var decor = win.Call<AndroidJavaObject>("getDecorView");
        decor.Call("setSystemUiVisibility", 5894);
      }
    } catch (System.Exception e) { Debug.LogWarning("immersive: " + e.Message); }
  }
#endif

  void OnGUI() {
    ComputeLayout();
    if (Event.current != null && Event.current.type == EventType.Repaint) { uiRects.Clear(); uiActs.Clear(); }
    try {
      if (st == St.Welcome) DrawWelcome();
      else if (st == St.Menu) DrawMenu();
      else if (st == St.Levels) DrawLevels();
      else if (st == St.Settings) DrawSettings();
      else if (st == St.Shop) DrawShop();
      else DrawPlay();
    } catch (System.Exception e) {
      uiErr = e.GetType().Name + ": " + e.Message;
      if (!uiErrLogged) { uiErrLogged = true; Debug.LogError("UI error: " + e); }
      var oc = GUI.color; GUI.color = new Color(0.95f, 0.10f, 0.10f, 1f);
      GUI.DrawTexture(new Rect(0f, 0f, Screen.width, 10f), Texture2D.whiteTexture);
      GUI.color = oc;
    }
  }

  void StoryNext() {
    if (page == 0) { page = 1; Voice("v_story0"); return; }
    page++;
    if (page > 4) { PlayerPrefs.SetInt("seen", 1); PlayerPrefs.Save(); st = St.Menu; Sfx("win"); }
    else Voice("v_story" + (page - 1));
  }

  void DrawWelcome() {
    Dim(0.62f);
    Panel(960, 520, 1680, 560);
    if (page == 0) {
      Lab("title", 960, 350, 1300, 220);
      Lab("welcome", 960, 600, 1200, 160);
    } else {
      Lab("story" + (page - 1), 960, 500, 1520, 180);
      Num(330, 400, page + " / 4", 44, new Color(1, 1, 1, 0.7f));
    }
    Btn("btn_blue", "skip", 1760, 120, 280, 104, () => { PlayerPrefs.SetInt("seen", 1); PlayerPrefs.Save(); st = St.Menu; });
    Btn("btn_green", page == 0 || page < 4 ? "cont" : "play", 960, 900, 620, 140, StoryNext);
  }

  void CoinHud(float cx, float cy) {
    var ct = T("coin"); if (ct != null) GUI.DrawTexture(Rc(cx - 70, cy, 80, 80), ct);
    Num(cx + 20, cy, coins.ToString(), 64, new Color(1f, 0.9f, 0.4f));
  }

  void DrawMenu() {
    Dim(0.30f);
    Lab("title", 960, 200, 1300, 240);
    var t = T(HP() + "hero_idle");
    float bob = Mathf.Sin(Time.unscaledTime * 2.5f) * 12f;
    if (t != null) { float h = 560; float w = t.width * h / t.height; GUI.DrawTexture(Rc(430, 640 + bob, w, h), t); }
    CoinHud(1700, 70);
    Btn("btn_green", "play", 1250, 440, 640, 130, () => { int n = Mathf.Min(unlocked, 5); BuildLevel(n); });
    Btn("btn_blue", "levels", 1250, 600, 640, 130, () => { st = St.Levels; });
    Btn("btn_red", "shop", 1250, 760, 640, 130, () => { st = St.Shop; });
    Btn("btn_yellow", "settings", 1250, 900, 640, 130, () => { st = St.Settings; });
  }

  // shop: weapons (ids 0-3), heroes (0-2), extra shot
  int[] wPrice = { 0, 150, 300, 300 };
  int[] hPrice = { 0, 200, 350 };
  bool Own(string k, int i, int[] price) { return price[i] == 0 || PlayerPrefs.GetInt(k + i, 0) == 1; }

  void Card(float cx, float cy, string icon, string name, string sub, int price, bool owned, bool chosen, System.Action buy, System.Action pick) {
    var old = GUI.color;
    GUI.color = chosen ? new Color(0.20f, 0.45f, 0.30f, 0.95f) : new Color(0.10f, 0.16f, 0.32f, 0.95f);
    GUI.DrawTexture(Rc(cx, cy, 400, 330), Texture2D.whiteTexture);
    GUI.color = chosen ? new Color(0.4f, 1f, 0.6f) : new Color(0.98f, 0.80f, 0.30f);
    var r = Rc(cx, cy, 400, 330);
    GUI.DrawTexture(new Rect(r.x, r.y, r.width, 4 * sc), Texture2D.whiteTexture); GUI.DrawTexture(new Rect(r.x, r.yMax - 4 * sc, r.width, 4 * sc), Texture2D.whiteTexture);
    GUI.color = old;
    var it = T(icon); if (it != null) { float h = 150; float w = it.width * h / it.height; GUI.DrawTexture(Rc(cx, cy - 75, w, h), it); }
    Lab(name, cx, cy + 40, 340, 50);
    if (sub != null) Lab(sub, cx, cy + 85, 340, 40);
    if (chosen) Lab("chosen", cx, cy + 135, 200, 44);
    else if (owned) Lab("owned", cx, cy + 135, 200, 44);
    else { var ct = T("coin"); if (ct != null) GUI.DrawTexture(Rc(cx - 55, cy + 135, 44, 44), ct); Num(cx + 20, cy + 133, price.ToString(), 40, coins >= price ? new Color(1f, 0.9f, 0.4f) : new Color(1f, 0.45f, 0.4f)); }
    Hit(cx, cy, 400, 330, () => {
      if (owned) { pick(); Sfx("click"); }
      else if (coins >= price) { AddCoins(-price); buy(); pick(); Sfx("win"); }
      else Sfx("lose");
    });
  }

  void DrawShop() {
    Dim(0.55f);
    Lab("shop", 960, 90, 500, 110);
    CoinHud(1650, 90);
    Lab("weapons", 1750, 210, 260, 50);
    for (int i = 0; i < 4; i++) {
      int k = i;
      Card(300 + i * 440, 400, "w" + i, "w" + i, i == 3 ? "tapsplit" : null, wPrice[i], Own("ow", i, wPrice), selW == i,
        () => PlayerPrefs.SetInt("ow" + k, 1), () => { selW = k; PlayerPrefs.SetInt("selW", k); PlayerPrefs.Save(); });
    }
    Lab("heroes", 1750, 600, 260, 50);
    for (int i = 0; i < 3; i++) {
      int k = i;
      Card(300 + i * 440, 790, (i == 0 ? "" : "h" + i + "_") + "hero_idle", "hn" + i, "ab" + i, hPrice[i], Own("oh", i, hPrice), selH == i,
        () => PlayerPrefs.SetInt("oh" + k, 1), () => { selH = k; PlayerPrefs.SetInt("selH", k); PlayerPrefs.Save(); });
    }
    bool has = PlayerPrefs.GetInt("extra", 0) == 1;
    Card(1620, 790, "star", "extra", null, 250, has, false, () => PlayerPrefs.SetInt("extra", 1), () => { });
    Btn("btn_blue", "back", 960, 980, 380, 90, () => { st = St.Menu; });
  }

  void DrawLevels() {
    Dim(0.45f);
    Panel(960, 520, 1500, 700);
    Lab("level", 960, 260, 560, 120);
    for (int i = 1; i <= 5; i++) {
      float cx = 360f + (i - 1) * 300f; float cy = 520f;
      bool open = i <= unlocked;
      var old = GUI.color; if (!open) GUI.color = new Color(0.45f, 0.45f, 0.5f, 1f);
      var sq = T("sq_blue"); if (sq != null) GUI.DrawTexture(Rc(cx, cy, 230, 230), sq);
      GUI.color = old;
      Num(cx, cy - 10, i.ToString(), 120, Color.white);
      if (open) Stars(cx, cy + 150, PlayerPrefs.GetInt("stars" + i, 0), 70);
      int li = i;
      if (open) Hit(cx, cy, 230, 230, () => { BuildLevel(li); });
    }
    Btn("btn_red", "back", 960, 800, 460, 120, () => { st = St.Menu; });
  }

  void DrawSettings() {
    Dim(0.45f);
    Panel(960, 520, 1500, 780);
    Lab("settings", 960, 230, 600, 120);
    Toggle("mute", muteAll, 380, v => muteAll = v);
    Toggle("music", musicOn, 510, v => musicOn = v);
    Toggle("sfx", sfxOn, 640, v => sfxOn = v);
    Toggle("voice", voiceOn, 770, v => voiceOn = v);
    Btn("btn_red", "back", 960, 930, 460, 110, () => { st = St.Menu; });
  }

  void DrawPlay() {
    // HUD
    var pb = T("sq_blue");
    var pr = Rc(1770, 100, 120, 120);
    if (pb != null) GUI.DrawTexture(pr, pb);
    var old = GUI.color; GUI.color = Color.white;
    GUI.DrawTexture(Rc(1745, 100, 22, 60), Texture2D.whiteTexture); GUI.DrawTexture(Rc(1795, 100, 22, 60), Texture2D.whiteTexture);
    GUI.color = old;
    if (st == St.Play && !paused) Hit(1770, 100, 150, 150, () => { paused = true; Time.timeScale = 0f; });
    Lab("level", 1480, 100, 240, 70); Num(1380, 100, level.ToString(), 70, Color.white);
    CoinHud(960, 100);
    Lab("shots", 260, 100, 240, 70); Num(110, 100, shots.ToString(), 70, new Color(1f, 0.9f, 0.5f));
    if (st == St.Play && !launched && shots == 4 && level == 1) Lab("hint", 960, 925, 1100, 90);

    if (paused && st == St.Play) {
      Dim(0.55f); Panel(960, 540, 900, 800);
      Lab("pause", 960, 240, 520, 120);
      Btn("btn_green", "resume", 960, 460, 640, 130, () => { paused = false; Time.timeScale = 1f; });
      Btn("btn_yellow", "retry", 960, 620, 640, 130, () => { Time.timeScale = 1f; paused = false; BuildLevel(level); });
      Btn("btn_blue", "menu", 960, 780, 640, 130, () => { Time.timeScale = 1f; paused = false; st = St.Menu; Wipe(); });
      var ck = T(muteAll ? "chk_off" : "chk_on");
      if (ck != null) GUI.DrawTexture(Rc(1210, 350, 84, 84), ck);
      Hit(1210, 350, 130, 130, () => { muteAll = !muteAll; ApplyAudio(); });
      Lab("mute", 1040, 350, 200, 60);
    }
    if (st == St.Win) {
      Dim(0.55f); Panel(960, 540, 1100, 760);
      Lab("win", 960, 270, 900, 150);
      Stars(960, 450, PlayerPrefs.GetInt("stars" + level, 1), 150, true);
      if (level < 5) Btn("btn_green", "next", 960, 620, 700, 130, () => { BuildLevel(level + 1); });
      Btn("btn_yellow", "retry", 960, 770, 700, 130, () => { BuildLevel(level); });
      Btn("btn_blue", "menu", 960, 920, 460, 100, () => { st = St.Menu; Wipe(); });
    }
    if (st == St.Lose) {
      Dim(0.55f); Panel(960, 540, 1100, 700);
      Lab("lose", 960, 300, 950, 150);
      Btn("btn_green", "retry", 960, 520, 700, 140, () => { BuildLevel(level); });
      Btn("btn_blue", "menu", 960, 700, 700, 130, () => { st = St.Menu; Wipe(); });
    }
  }
}
