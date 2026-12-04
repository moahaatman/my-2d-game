#!/usr/bin/env bash
# Catch2D: small Unity 6.3 LTS 2D game (catch yellow, avoid red; A/D or arrows; R restarts).
# Rebuilds everything on a fresh Ubuntu 24.04 box with a desktop. Run: bash setup.sh
# Unity Hub login (Unity ID) and Editor Terms acceptance are manual steps in the GUI.
set -e
# 1. Unity Hub from the official apt repo
sudo apt-get update
sudo apt-get install -y wget gnupg ca-certificates
wget -qO - https://hub.unity3d.com/linux/keys/public | gpg --dearmor | sudo tee /usr/share/keyrings/Unity_Technologies_ApS.gpg >/dev/null
echo "deb [signed-by=/usr/share/keyrings/Unity_Technologies_ApS.gpg] https://hub.unity3d.com/linux/repos/deb stable main" | sudo tee /etc/apt/sources.list.d/unityhub.list
sudo apt-get update && sudo apt-get install -y unityhub
# 2. In Unity Hub: sign in, then Installs > Install Editor > Unity 6.3 LTS (6000.3.30f1), no modules. ~8GB, ~4 min.
# 3. Recreate the project
U=~/Unity/Hub/Editor/6000.3.30f1/Editor/Unity
$U -batchmode -nographics -quit -createProject ~/Catch2D -logFile /tmp/create.log
mkdir -p ~/Catch2D/Assets/Editor
cat > ~/Catch2D/Assets/Game.cs <<'XX'
using UnityEngine;
public class Game : MonoBehaviour {
  static Sprite spr; Transform player; int score; int lives = 3; float t; float spawn = 0.8f; bool over;
  class Item : MonoBehaviour { public float v; public bool bad; }
  [RuntimeInitializeOnLoadMethod] static void Boot() { new GameObject("Game").AddComponent<Game>(); }
  GameObject Make(string n, Color c, Vector2 pos, Vector2 size) {
    var g = new GameObject(n); var r = g.AddComponent<SpriteRenderer>(); r.sprite = spr; r.color = c;
    g.transform.position = pos; g.transform.localScale = size; return g; }
  void Start() {
    var tex = new Texture2D(1, 1); tex.SetPixel(0, 0, Color.white); tex.Apply();
    spr = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1);
    var cam = Camera.main; cam.orthographic = true; cam.orthographicSize = 5; cam.backgroundColor = new Color(0.1f, 0.1f, 0.2f);
    player = Make("Player", Color.cyan, new Vector2(0, -4), new Vector2(1.6f, 0.4f)).transform;
  }
  void Update() {
    if (over) { if (Input.GetKeyDown(KeyCode.R)) UnityEngine.SceneManagement.SceneManager.LoadScene(0); return; }
    float x = Input.GetAxisRaw("Horizontal");
    player.position = new Vector2(Mathf.Clamp(player.position.x + x * 9 * Time.deltaTime, -8, 8), -4);
    t += Time.deltaTime;
    if (t > spawn) { t = 0; spawn = Mathf.Max(0.3f, spawn - 0.01f);
      bool bad = Random.value < 0.25f;
      var g = Make("Item", bad ? Color.red : Color.yellow, new Vector2(Random.Range(-8f, 8f), 6), Vector2.one * 0.5f);
      var it = g.AddComponent<Item>(); it.bad = bad; it.v = Random.Range(3f, 6f) + score * 0.05f; }
    foreach (var it in FindObjectsByType<Item>(FindObjectsSortMode.None)) {
      it.transform.position += Vector3.down * it.v * Time.deltaTime;
      var d = it.transform.position - player.position;
      if (Mathf.Abs(d.x) < 1f && Mathf.Abs(d.y) < 0.4f) { if (it.bad) lives--; else score++; Destroy(it.gameObject); }
      else if (it.transform.position.y < -6) { if (!it.bad) lives--; Destroy(it.gameObject); }
    }
    if (lives <= 0) over = true;
  }
  void OnGUI() {
    GUI.skin.label.fontSize = 28; GUI.Label(new Rect(10, 10, 500, 40), "Score: " + score + "   Lives: " + lives);
    GUI.Label(new Rect(10, 50, 700, 40), "Left/Right or A/D: catch yellow, avoid red");
    if (over) GUI.Label(new Rect(Screen.width / 2 - 200, Screen.height / 2, 500, 50), "GAME OVER - press R");
  }
}
XX
cat > ~/Catch2D/Assets/Editor/Setup.cs <<'XX'
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.SceneManagement;
public static class Setup {
  public static void Run() {
    EditorSettings.defaultBehaviorMode = EditorBehaviorMode.Mode2D;
    var s = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
    var c = Camera.main; c.orthographic = true; c.orthographicSize = 5;
    EditorSceneManager.SaveScene(s, "Assets/Main.unity");
    EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene("Assets/Main.unity", true) };
  }
}
XX
$U -batchmode -nographics -quit -projectPath ~/Catch2D -executeMethod Setup.Run -logFile /tmp/setup.log
# 4. Open the project (Hub > Projects > Add, or: $U -projectPath ~/Catch2D), press Play in the Game view.
