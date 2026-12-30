using System.Collections.Generic;
using UnityEngine;

public class View : MonoBehaviour
{
    static readonly string[] Names = { "Move", "Road", "Homes", "Shops", "Industry", "Power", "Water", "Park", "School", "Clinic", "Police", "Fire", "Bulldoze" };
    static readonly Tile[] Tools = { Tile.Road, Tile.Road, Tile.Home, Tile.Shop, Tile.Industry, Tile.Power, Tile.Pump, Tile.Park, Tile.School, Tile.Clinic, Tile.Police, Tile.Fire, Tile.Empty };
    static readonly Color[] CarColors = { Color.red, Color.white, Color.yellow, Color.cyan };
    class Car { public Transform t; public List<int> path; public float s; }
    readonly List<Car> cars = new List<Car>();
    City city; Camera cam;
    int tool; float speed = 1, timer, wait, clock = 15, yaw = 90, dist = 30;
    Vector3 look = new Vector3(20, 0, 20);
    Vector2 last, pinch; bool multi, confirm, started, photo; float pitch = 50; Light sun; Texture2D logo;

    float Scale => Mathf.Min(Screen.width, Screen.height) / 420f;

    void Start()
    {
        city = GetComponent<City>();
        cam = Camera.main;
        if (!cam) cam = new GameObject("Camera").AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.farClipPlane = 600;
        cam.fieldOfView = 45;
        cam.allowHDR = true;
        cam.gameObject.AddComponent<Grade>();
        Application.targetFrameRate = 60;
        var old = GameObject.Find("Directional Light");
        if (old) Destroy(old);
        sun = new GameObject("Sun").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.shadows = LightShadows.Soft;
        sun.color = new Color(1, .8f, .58f);
        sun.transform.rotation = Quaternion.Euler(16, -131, 0);
        RenderSettings.skybox = new Material(Resources.Load<Shader>("Sky"));
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 40;
        RenderSettings.fogEndDistance = 240;
        QualitySettings.shadows = ShadowQuality.All;
        QualitySettings.shadowDistance = 120;
        QualitySettings.shadowCascades = 2;
        QualitySettings.shadowResolution = ShadowResolution.High;
        QualitySettings.antiAliasing = 2;
        logo = Resources.Load<Texture2D>("logo");
    }

    void Update()
    {
        float dt = Time.deltaTime * speed;
        timer += dt; clock += dt;
        if (timer > 2) { timer = 0; city.Tick(); }
        float day = Mathf.Clamp(.65f + Mathf.Sin(clock * Mathf.PI / 40), .25f, 1);
        Shader.SetGlobalFloat("_Day", day);
        Shader.SetGlobalVector("_SunDir", -sun.transform.forward);
        sun.intensity = 1.5f * day;
        RenderSettings.ambientLight = new Color(.45f, .48f, .64f) * day;
        RenderSettings.fogColor = new Color(.93f, .72f, .58f) * day;
        bool show = photo || !started;
        if (show) yaw += Time.deltaTime * 3;
        else Controls();
        Traffic(dt);
        var target = show ? new Vector3(24, 2, 24) : look;
        cam.transform.position = target + Quaternion.Euler(show ? 12 : pitch, yaw, 0) * Vector3.back * (show ? 38 : dist);
        cam.transform.LookAt(target);
    }

    static float Axis(KeyCode plus, KeyCode minus) => (Input.GetKey(plus) ? 1 : 0) - (Input.GetKey(minus) ? 1 : 0);

    void Controls()
    {
        if (Input.touchCount >= 2)
        {
            var a = Input.GetTouch(0); var b = Input.GetTouch(1);
            var now = b.position - a.position;
            if (multi && b.phase != TouchPhase.Began)
            {
                dist *= pinch.magnitude / Mathf.Max(1, now.magnitude);
                yaw += Vector2.SignedAngle(pinch, now);
                pitch = Mathf.Clamp(pitch - (a.deltaPosition.y + b.deltaPosition.y) * .1f, 12, 80);
            }
            pinch = now; multi = true;
        }
        else if (!Input.GetMouseButton(0)) multi = false;
        else if (!multi) Pointer();
        dist = Mathf.Clamp(dist * (1 - Input.mouseScrollDelta.y * .1f), 5, 80);
        yaw += Axis(KeyCode.E, KeyCode.Q) * 60 * Time.deltaTime;
        pitch = Mathf.Clamp(pitch + Axis(KeyCode.R, KeyCode.F) * 40 * Time.deltaTime, 12, 80);
        look += Quaternion.Euler(0, yaw, 0) * new Vector3(Axis(KeyCode.D, KeyCode.A), 0, Axis(KeyCode.W, KeyCode.S)) * dist * Time.deltaTime;
    }

    void Pointer()
    {
        Vector2 p = Input.mousePosition;
        bool down = Input.GetMouseButtonDown(0);
        float y = (Screen.height - p.y) / Scale;
        if (y < 66 || y > Screen.height / Scale - 84) { last = p; return; }
        confirm = false;
        if (tool == 0)
        {
            if (!down) { var d = (p - last) * dist / Screen.height; look -= Quaternion.Euler(0, yaw, 0) * new Vector3(d.x, 0, d.y); }
        }
        else if (down || Tools[tool] <= Tile.Industry)
        {
            int n = down ? 1 : 1 + (int)(Vector2.Distance(last, p) / 8);
            for (int k = 1; k <= n; k++)
            {
                var ray = cam.ScreenPointToRay(down ? p : Vector2.Lerp(last, p, k / (float)n));
                if (!new Plane(Vector3.up, 0).Raycast(ray, out float hit)) continue;
                var w = ray.GetPoint(hit);
                city.Place(Mathf.RoundToInt(w.x), Mathf.RoundToInt(w.z), Tools[tool]);
            }
        }
        last = p;
    }

    static Vector3 Pos(int i) => new Vector3(i % City.N, .07f, i / City.N);

    void Traffic(float dt)
    {
        wait -= dt;
        if (wait < 0 && cars.Count < Mathf.Min(80, city.pop / 8)) { wait = .3f; Spawn(); }
        var load = new Dictionary<int, int>();
        int jammed = 0;
        for (int i = cars.Count - 1; i >= 0; i--)
        {
            var c = cars[i];
            int k = (int)c.s;
            if (k >= c.path.Count - 1 || city.map[c.path[k + 1]] != Tile.Road) { Destroy(c.t.gameObject); cars.RemoveAt(i); continue; }
            load.TryGetValue(c.path[k], out int n); load[c.path[k]] = n + 1;
            if (n > 1) jammed++;
            c.s += dt * 2 / (1 + n * .5f);
            Vector3 a = Pos(c.path[k]), b = Pos(c.path[k + 1]);
            c.t.position = Vector3.Lerp(a, b, c.s - k) + Vector3.Cross(b - a, Vector3.up) * .2f;
            c.t.rotation = Quaternion.LookRotation(b - a);
        }
        city.congestion = cars.Count == 0 ? 0 : jammed / (float)cars.Count;
    }

    void Spawn()
    {
        var from = new List<int>(); var to = new List<int>();
        for (int i = 0; i < City.N * City.N; i++)
        {
            int r = city.RoadBeside(i);
            if (r < 0) continue;
            if (city.Built(i, Tile.Home)) from.Add(r);
            else if (city.Built(i, Tile.Shop) || city.Built(i, Tile.Industry)) to.Add(r);
        }
        if (from.Count == 0 || to.Count == 0) return;
        int start = from[Random.Range(0, from.Count)], goal = to[Random.Range(0, to.Count)];
        var came = new Dictionary<int, int> { { goal, goal } };
        var q = new Queue<int>(); q.Enqueue(goal);
        while (q.Count > 0 && !came.ContainsKey(start))
        {
            int a = q.Dequeue();
            foreach (var b in City.Near(a)) if (city.map[b] == Tile.Road && !came.ContainsKey(b)) { came[b] = a; q.Enqueue(b); }
        }
        if (start == goal || !came.ContainsKey(start)) return;
        var path = new List<int> { start };
        while (path[path.Count - 1] != goal) path.Add(came[path[path.Count - 1]]);
        if (Random.value < .5f) path.Reverse();
        var car = city.Box(transform, CarColors[Random.Range(0, CarColors.Length)], 0, -5, 0, .16f, .12f, .3f).transform;
        cars.Add(new Car { t = car, path = path });
    }

    void OnGUI()
    {
        float s = Scale, w = Screen.width / s, h = Screen.height / s;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        if (!started)
        {
            float sz = h - 100;
            if (logo) GUI.DrawTexture(new Rect((w - sz) / 2, 10, sz, sz), logo);
            if (GUI.Button(new Rect(w / 2 - 170, h - 76, 160, 54), "Play")) started = true;
            if (GUI.Button(new Rect(w / 2 + 10, h - 76, 160, 54), "Demo city")) { city.Demo(); started = photo = true; }
            return;
        }
        if (photo) { if (GUI.Button(new Rect(8, 8, 90, 40), "Back")) photo = false; return; }
        GUI.Box(new Rect(0, 0, w, 64), $"Week {city.week}   R{city.money:N0}   Pop {city.pop}   Jobs {city.jobs}   Happy {city.happiness:0}%\nPower {city.powerUse}/{city.powerCap}   Water {city.waterUse}/{city.waterCap}   Demand: homes {city.needHome}, shops {city.needShop}, industry {city.needInd}");
        GUILayout.BeginArea(new Rect(4, 38, w - 8, 26));
        GUILayout.BeginHorizontal();
        if (GUILayout.Button(speed == 0 ? "Paused" : speed + "x")) speed = speed == 0 ? 1 : speed == 1 ? 3 : speed == 3 ? 8 : 0;
        if (GUILayout.Button("Tax -")) city.tax = Mathf.Max(0, city.tax - 1);
        GUILayout.Label(city.tax + "%");
        if (GUILayout.Button("Tax +")) city.tax = Mathf.Min(25, city.tax + 1);
        city.unlimited = GUILayout.Toggle(city.unlimited, "Unlimited money");
        if (GUILayout.Button("Save")) { city.demo = false; city.Save(); }
        if (GUILayout.Button("Photo")) photo = true;
        if (GUILayout.Button(confirm ? "Tap again to wipe" : "New map")) { if (confirm) city.New(Random.Range(1, 9999)); confirm = !confirm; }
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
        tool = GUI.SelectionGrid(new Rect(0, h - 82, w, 82), tool, Names, 7);
    }
}
