using System.Collections.Generic;
using UnityEngine;

public class View : MonoBehaviour
{
    City city; Camera cam; Light sun; Texture2D logo, hammer;
    GUIStyle ok, no;
    int screen, tab, slot, del = -1, speed = 1;
    bool open, phone, building, blocked, multi, has;
    Tile tool; Vector2Int anchor, end;
    float timer, wait, yaw = 90, pitch = 50, dist = 24;
    Vector3 look = new Vector3(14, 0, 22);
    Vector2 last, pinch;
    GameObject grid, ghost;
    readonly List<Rect> hot = new List<Rect>();
    class Agent { public Transform t; public int a, b; public float s; public bool car; }
    readonly List<Agent> agents = new List<Agent>();
    static readonly Color[] Paints = { new Color(.75f,.1f,.1f), new Color(.9f,.9f,.92f), new Color(.1f,.2f,.45f), new Color(.12f,.12f,.13f), new Color(.85f,.65f,.1f), new Color(.1f,.45f,.3f) };
    static readonly Color[] Skin = { new Color(.36f,.22f,.15f), new Color(.6f,.42f,.3f), new Color(.85f,.66f,.52f) };
    static readonly string[] Tabs = { "Roads", "Zones", "Utilities", "Services", "Parks" };
    static readonly Tile[][] Items = { new[] { Tile.Road, Tile.Empty }, new[] { Tile.Home, Tile.Shop, Tile.Industry }, new[] { Tile.Power, Tile.Pump }, new[] { Tile.School, Tile.Clinic, Tile.Police, Tile.Fire }, new[] { Tile.Park } };

    float S => Mathf.Min(Screen.width, Screen.height) / 420f;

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
        RenderSettings.fog = false;
        city.Demo();
    }

    static readonly string[] Times = { "Sunset", "Noon", "Night" };
    static readonly Color[] SunLight = { new Color(1, .74f, .48f), new Color(1, .96f, .88f), new Color(.45f, .55f, .85f) };
    static readonly Color[] SunGlow = { new Color(1, .6f, .25f), new Color(1, .95f, .8f), new Color(.25f, .3f, .45f) };
    static readonly Color[] Horizon = { new Color(.98f, .66f, .45f), new Color(.72f, .83f, .95f), new Color(.09f, .11f, .21f) };
    static readonly Color[] Zenith = { new Color(.2f, .33f, .62f), new Color(.2f, .45f, .85f), new Color(.01f, .02f, .07f) };
    static readonly Color[] Ambient = { new Color(.55f, .5f, .64f), new Color(.6f, .66f, .78f), new Color(.17f, .21f, .36f) };
    int time; bool styled;

    void Mood()
    {
        sun.transform.rotation = Quaternion.Euler(time == 0 ? 18 : time == 1 ? 52 : 35, -131, 0);
        sun.color = SunLight[time];
        sun.intensity = time == 2 ? .35f : 1.35f;
        RenderSettings.ambientLight = Ambient[time];
        Shader.SetGlobalFloat("_Day", time == 0 ? .8f : time == 1 ? 1 : .25f);
        Shader.SetGlobalVector("_SunDir", -sun.transform.forward);
        Shader.SetGlobalColor("_SunColor", SunGlow[time]);
        Shader.SetGlobalColor("_Horizon", Horizon[time]);
        Shader.SetGlobalColor("_Zenith", Zenith[time]);
    }

    static Texture2D Round(Color c)
    {
        var t = new Texture2D(32, 32) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 32; y++)
            for (int x = 0; x < 32; x++)
            {
                float d = new Vector2(Mathf.Max(8 - x, x - 23, 0), Mathf.Max(8 - y, y - 23, 0)).magnitude;
                var p = c; p.a *= Mathf.Clamp01(8.5f - d);
                t.SetPixel(x, y, p);
            }
        t.Apply();
        return t;
    }

    void Update()
    {
        if (!grid) MakeGrid();
        if (screen == 3)
        {
            timer += Time.deltaTime * speed;
            if (timer > 2) { timer = 0; city.Tick(); }
        }
        Mood();
        bool show = screen != 3;
        if (screen == 3) Controls(); else yaw += Time.deltaTime * 3;
        grid.SetActive(screen == 3 && building);
        Life(Time.deltaTime * speed);
        var target = show ? new Vector3(24, 2, 24) : look;
        cam.transform.position = target + Quaternion.Euler(show ? 14 : pitch, yaw, 0) * Vector3.back * (show ? 34 : dist);
        cam.transform.LookAt(target);
    }

    void Pan(Vector2 d)
    {
        d *= dist / Screen.height;
        look -= Quaternion.Euler(0, yaw, 0) * new Vector3(d.x, 0, d.y);
        look.x = Mathf.Clamp(look.x, 0, City.N);
        look.z = Mathf.Clamp(look.z, 0, City.N);
    }

    void Controls()
    {
        if (Input.touchCount >= 2)
        {
            Touch a = Input.GetTouch(0), b = Input.GetTouch(1);
            var now = b.position - a.position;
            if (multi && b.phase != TouchPhase.Began)
            {
                dist *= pinch.magnitude / Mathf.Max(1, now.magnitude);
                yaw += Vector2.SignedAngle(pinch, now);
                Pan((a.deltaPosition + b.deltaPosition) / 2);
            }
            pinch = now; multi = true;
        }
        else if (!Input.GetMouseButton(0)) multi = false;
        else if (!multi && !phone && !open)
        {
            Vector2 p = Input.mousePosition;
            bool down = Input.GetMouseButtonDown(0);
            if (down) { blocked = OverUI(p); last = p; }
            if (!blocked)
            {
                if (!building) Pan(p - last);
                else
                {
                    var ray = cam.ScreenPointToRay(p);
                    if (new Plane(Vector3.up, 0).Raycast(ray, out float d))
                    {
                        var w = ray.GetPoint(d);
                        var cell = new Vector2Int(Mathf.Clamp(Mathf.RoundToInt(w.x), 0, City.N - 1), Mathf.Clamp(Mathf.RoundToInt(w.z), 0, City.N - 1));
                        if (down && tool != Tile.Road) has = false;
                        if (!has) { anchor = cell; has = true; end = cell; Ghost(); }
                        else if (end != cell) { end = cell; Ghost(); }
                    }
                }
            }
            last = p;
        }
        dist = Mathf.Clamp(dist * (1 - Input.mouseScrollDelta.y * .1f), 5, 80);
    }

    bool OverUI(Vector2 p)
    {
        var q = new Vector2(p.x, Screen.height - p.y) / S;
        foreach (var r in hot) if (r.Contains(q)) return true;
        return false;
    }

    IEnumerable<Vector2Int> Cells()
    {
        if (!has) yield break;
        int x0 = Mathf.Min(anchor.x, end.x), x1 = Mathf.Max(anchor.x, end.x), y0 = Mathf.Min(anchor.y, end.y), y1 = Mathf.Max(anchor.y, end.y);
        if (tool == Tile.Road)
        {
            for (int x = x0; x <= x1; x++) yield return new Vector2Int(x, anchor.y);
            for (int y = y0; y <= y1; y++) if (y != anchor.y) yield return new Vector2Int(end.x, y);
        }
        else if (tool <= Tile.Industry)
        {
            for (int x = x0; x <= x1; x++)
                for (int y = y0; y <= y1; y++) yield return new Vector2Int(x, y);
        }
        else yield return end;
    }

    void Ghost()
    {
        if (ghost) Destroy(ghost);
        ghost = new GameObject();
        foreach (var c in Cells()) city.Box(ghost.transform, new Color(.1f, .85f, 1), c.x, .09f, c.y, .9f, .04f, .9f);
    }

    void Confirm()
    {
        foreach (var c in Cells()) city.Place(c.x, c.y, tool);
        if (tool == Tile.Road) anchor = end; else has = false;
        Ghost();
    }

    void Stop() { building = has = false; Ghost(); }

    void MakeGrid()
    {
        grid = new GameObject();
        var c = new Color(.8f, .9f, .85f);
        for (int k = 0; k <= City.N; k++)
        {
            city.Box(grid.transform, c, k - .5f, .025f, City.N / 2f - .5f, .02f, .005f, City.N);
            city.Box(grid.transform, c, City.N / 2f - .5f, .025f, k - .5f, City.N, .005f, .02f);
        }
    }

    static Vector3 Pos(int i) => new Vector3(i % City.N, .01f, i / City.N);

    int Next(int at, int from)
    {
        var list = new List<int>();
        foreach (var n in City.Near(at)) if (city.map[n] == Tile.Road && n != from) list.Add(n);
        if (list.Count > 0) return list[Random.Range(0, list.Count)];
        return from >= 0 && city.map[from] == Tile.Road ? from : -1;
    }

    void Spawn(List<int> roads, bool car)
    {
        int a = roads[Random.Range(0, roads.Count)], b = Next(a, -1);
        if (b < 0) return;
        var root = new GameObject().transform;
        var paint = Paints[Random.Range(0, Paints.Length)];
        if (car)
        {
            city.Box(root, paint, 0, .07f, 0, .17f, .08f, .36f);
            city.Box(root, new Color(.08f, .1f, .15f), 0, .135f, -.02f, .15f, .06f, .18f);
        }
        else
        {
            city.Box(root, new Color(.15f, .17f, .25f), 0, .04f, 0, .035f, .07f, .03f);
            city.Box(root, paint, 0, .11f, 0, .055f, .07f, .035f);
            city.Box(root, Skin[Random.Range(0, Skin.Length)], 0, .17f, 0, .04f, .04f, .04f);
        }
        agents.Add(new Agent { t = root, a = a, b = b, car = car });
    }

    void Life(float dt)
    {
        wait -= Time.deltaTime;
        if (wait < 0)
        {
            wait = .2f;
            var roads = new List<int>();
            for (int i = 0; i < City.N * City.N; i++) if (city.map[i] == Tile.Road) roads.Add(i);
            int cars = 0;
            foreach (var g in agents) if (g.car) cars++;
            if (roads.Count > 1)
            {
                if (cars < Mathf.Min(45, roads.Count / 8 + city.pop / 10)) Spawn(roads, true);
                if (agents.Count - cars < Mathf.Min(70, roads.Count / 10 + city.pop / 4)) Spawn(roads, false);
            }
        }
        var load = new Dictionary<int, int>();
        int jam = 0, moving = 0;
        for (int i = agents.Count - 1; i >= 0; i--)
        {
            var g = agents[i];
            g.s += dt * (g.car ? 1.8f : .35f);
            if (g.s >= 1) { int n = Next(g.b, g.a); g.a = g.b; g.b = n; g.s = 0; }
            if (g.b < 0 || city.map[g.a] != Tile.Road || city.map[g.b] != Tile.Road) { Destroy(g.t.gameObject); agents.RemoveAt(i); continue; }
            if (g.car) { moving++; load.TryGetValue(g.a, out int c); load[g.a] = c + 1; if (c > 1) jam++; }
            Vector3 p = Pos(g.a), q = Pos(g.b);
            g.t.SetPositionAndRotation(Vector3.Lerp(p, q, g.s) + Vector3.Cross(q - p, Vector3.up) * (g.car ? .2f : .43f), Quaternion.LookRotation(q - p));
        }
        city.congestion = moving == 0 ? 0 : jam / (float)moving;
    }

    static Texture2D Hammer()
    {
        var t = new Texture2D(64, 64);
        for (int y = 0; y < 64; y++)
            for (int x = 0; x < 64; x++)
            {
                float u = (x - y) * .707f, v = (x + y - 64) * .707f;
                t.SetPixel(x, y, Mathf.Abs(v - 14) < 9 && Mathf.Abs(u) < 20 ? new Color(.85f, .88f, .93f) : Mathf.Abs(u) < 5 && v > -28 && v < 14 ? new Color(.85f, .58f, .28f) : Color.clear);
            }
        t.Apply();
        return t;
    }

    bool Btn(float x, float y, float w, float h, string text, GUIStyle style = null)
    {
        var r = new Rect(x, y, w, h);
        hot.Add(r);
        return GUI.Button(r, text, style ?? GUI.skin.button);
    }

    void Play() { screen = 3; open = phone = false; Stop(); look = new Vector3(14, 0, 22); }

    string Label(Tile t) => t == Tile.Empty ? "Bulldoze" : t == Tile.Home ? "Homes" : t == Tile.Shop ? "Shops" : t == Tile.Pump ? "Water" : t.ToString();

    void OnGUI()
    {
        float s = S, w = Screen.width / s, h = Screen.height / s;
        GUI.matrix = Matrix4x4.Scale(new Vector3(s, s, 1));
        if (!styled)
        {
            styled = true;
            var b = GUI.skin.button;
            b.normal.background = b.hover.background = Round(new Color(.06f, .09f, .14f, .88f));
            b.active.background = Round(new Color(.08f, .55f, .95f, .95f));
            b.normal.textColor = b.hover.textColor = Color.white;
            b.fontStyle = FontStyle.Bold;
            GUI.skin.box.normal.background = Round(new Color(.04f, .06f, .1f, .84f));
            GUI.skin.box.normal.textColor = GUI.skin.label.normal.textColor = Color.white;
            GUI.skin.box.alignment = GUI.skin.label.alignment = TextAnchor.MiddleCenter;
            b.border = GUI.skin.box.border = new RectOffset(10, 10, 10, 10);
            ok = new GUIStyle(b); ok.normal.background = ok.hover.background = Round(new Color(.12f, .66f, .3f));
            no = new GUIStyle(b); no.normal.background = no.hover.background = Round(new Color(.8f, .2f, .2f));
            hammer = Hammer();
        }
        hot.Clear();
        if (screen == 0)
        {
            float sz = h - 100;
            GUI.DrawTexture(new Rect((w - sz) / 2, 10, sz, sz), logo);
            if (Btn(w / 2 - 100, h - 76, 200, 54, "PLAY", ok)) { screen = 1; del = -1; }
        }
        else if (screen == 1)
        {
            GUI.Box(new Rect(w / 2 - 160, 30, 320, 40), "Saved cities");
            for (int k = 0; k < 3; k++)
            {
                bool used = City.Has(k);
                if (Btn(w / 2 - 160, 84 + k * 68, 250, 58, "Slot " + (k + 1) + (used ? ": continue" : ": new city"))) { slot = k; if (used) { city.Load(k); Play(); } else screen = 2; }
                if (used && Btn(w / 2 + 96, 84 + k * 68, 64, 58, del == k ? "Sure?" : "Delete", no)) { if (del == k) { City.Delete(k); del = -1; } else del = k; }
            }
            if (Btn(w / 2 - 60, h - 70, 120, 44, "Back")) screen = 0;
        }
        else if (screen == 2)
        {
            GUI.Box(new Rect(w / 2 - 160, 30, 320, 40), "Choose a map");
            for (int k = 0; k < City.Maps.Length; k++)
                if (Btn(w / 2 - 160, 84 + k * 64, 320, 56, City.Maps[k])) { city.Create(slot, k); Play(); }
        }
        else if (screen == 4) { if (Btn(8, 8, 90, 40, "Back")) screen = 3; }
        else Hud(w, h);
    }

    void Hud(float w, float h)
    {
        GUI.Box(new Rect(w / 2 - 180, 6, 360, 32), $"R{city.money:N0}      Population {city.pop:N0}      Week {city.week}");
        if (Btn(8, 6, 76, 40, "PHONE")) { phone = !phone; open = false; }
        if (Btn(w - 78, 6, 70, 32, Times[time])) time = (time + 1) % 3;
        if (Btn(w - 78, 44, 70, 32, "Tilt")) pitch = pitch > 70 ? 28 : pitch + 22;
        if (Btn(w - 78, 82, 70, 32, "Photo")) { screen = 4; Stop(); }
        if (phone) { Phone(w, h); return; }
        if (building)
        {
            int n = 0;
            foreach (var c in Cells()) n++;
            if (Btn(w / 2 - 70, h - 72, 60, 60, "X", no)) Stop();
            if (Btn(w / 2, h - 72, 60, 60, "OK", ok)) Confirm();
            GUI.Box(new Rect(w / 2 + 70, h - 72, 150, 60), $"{Label(tool)}\nR{n * City.Cost[(int)tool]:N0}");
        }
        if (Btn(10, h - 76, 66, 66, "")) { open = !open; Stop(); }
        GUI.DrawTexture(new Rect(19, h - 67, 48, 48), hammer);
        if (!open) return;
        float left = w / 2 - 240;
        var panel = new Rect(left, h - 178, 480, 172);
        hot.Add(panel);
        GUI.Box(panel, "");
        for (int k = 0; k < Tabs.Length; k++)
            if (Btn(left + k * 96 + 2, h - 174, 92, 34, Tabs[k], k == tab ? ok : null)) tab = k;
        for (int k = 0; k < Items[tab].Length; k++)
        {
            var t = Items[tab][k];
            float x = left + 8 + k * 118;
            if (Btn(x, h - 134, 110, 122, "")) { tool = t; building = true; open = has = false; }
            GUI.color = t == Tile.Empty ? new Color(.85f, .25f, .2f) : City.Tint(t);
            GUI.DrawTexture(new Rect(x + 12, h - 124, 86, 58), Texture2D.whiteTexture);
            GUI.color = new Color(.05f, .08f, .12f, .75f);
            for (int j = 0; j < 4; j++) GUI.DrawTexture(new Rect(x + 20 + j * 18, h - 86 - (j * 17 % 29), 14, 20 + (j * 17 % 29)), Texture2D.whiteTexture);
            GUI.color = Color.white;
            GUI.Label(new Rect(x + 4, h - 60, 102, 44), Label(t) + "\nR" + City.Cost[(int)t]);
        }
    }

    void Phone(float w, float h)
    {
        var r = new Rect(w / 2 - 125, 44, 250, h - 50);
        hot.Add(r);
        GUI.Box(r, "");
        GUI.Label(new Rect(r.x, r.y + 6, r.width, r.height - 150), $"CITY PHONE\n\nPopulation {city.pop:N0}\nJobs {city.jobs:N0}\nHappiness {city.happiness:0}%\nTraffic jams {city.congestion * 100:0}%\nPower {city.powerUse}/{city.powerCap}\nWater {city.waterUse}/{city.waterCap}\nDemand: H {city.needHome}  S {city.needShop}  I {city.needInd}\nTax {city.tax}%");
        float y = r.yMax - 136;
        if (Btn(r.x + 10, y, 72, 36, "Tax -")) city.tax = Mathf.Max(0, city.tax - 1);
        if (Btn(r.x + 89, y, 72, 36, speed == 0 ? "Paused" : speed + "x")) speed = speed == 0 ? 1 : speed == 1 ? 3 : speed == 3 ? 8 : 0;
        if (Btn(r.x + 168, y, 72, 36, "Tax +")) city.tax = Mathf.Min(25, city.tax + 1);
        if (Btn(r.x + 10, y + 43, 230, 36, city.unlimited ? "Unlimited money: ON" : "Unlimited money: OFF")) city.unlimited = !city.unlimited;
        if (Btn(r.x + 10, y + 86, 110, 36, "Save")) city.Save();
        if (Btn(r.x + 130, y + 86, 110, 36, "Menu")) { city.Save(); phone = false; city.Demo(); screen = 0; }
    }
}
