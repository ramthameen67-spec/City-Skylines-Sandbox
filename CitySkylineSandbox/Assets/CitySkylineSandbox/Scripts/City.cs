using System.Collections.Generic;
using UnityEngine;

public enum Tile { Empty, Water, Road, Home, Shop, Industry, Power, Pump, Park, School, Clinic, Police, Fire }

public class City : MonoBehaviour
{
    public const int N = 48;
    public static readonly int[] Cost = { 5, 0, 20, 10, 10, 10, 3000, 1500, 200, 1200, 1500, 1000, 1000 };
    static readonly float[] Upkeep = { 0, 0, .1f, 0, 0, 0, 12, 6, .5f, 6, 8, 5, 5 };
    static Color C(float r, float g, float b) => new Color(r, g, b);
    static readonly Color Grass = C(.38f, .6f, .3f);
    static readonly Color[] Paint = { Grass, C(.2f,.45f,.75f), C(.22f,.22f,.25f), C(.25f,.75f,.35f), C(.2f,.55f,.95f), C(.95f,.7f,.15f),
        C(.5f,.35f,.3f), C(.2f,.7f,.75f), C(.25f,.5f,.2f), C(.8f,.45f,.2f), C(.92f,.92f,.92f), C(.2f,.25f,.6f), C(.8f,.15f,.1f) };

    public Tile[] map = new Tile[N * N];
    int[] level = new int[N * N];
    bool[] river = new bool[N * N];
    GameObject[] view = new GameObject[N * N];
    readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();
    Mesh cube, ball; Shader shader;

    public float money, tax, happiness, congestion;
    public int seed, week, pop, jobs, powerUse, powerCap, waterUse, waterCap, needHome, needShop, needInd;
    int shopJobs, indJobs;
    public int slot, mapType;
    public static readonly string[] Maps = { "Bay City", "River Valley", "Twin Rivers", "Green Plains" };
    static string Key(int k) => k == 0 ? "city" : "city" + k;
    public static bool Has(int k) => PlayerPrefs.HasKey(Key(k));
    public static void Delete(int k) => PlayerPrefs.DeleteKey(Key(k));
    public static Color Tint(Tile t) => Paint[(int)t];
    public void Load(int k) { slot = k; Load(); }
    public void Create(int k, int m) { slot = k; mapType = m; unlimited = false; New(Random.Range(1, 9999)); Save(); }
    public bool unlimited, demo;

    [System.Serializable] class Data { public int seed, week, mapType; public float money, tax; public bool unlimited; public Tile[] map; public int[] level; }

    [RuntimeInitializeOnLoadMethod]
    static void Boot() { new GameObject("City", typeof(City), typeof(View)); }

    void Awake()
    {
        cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        ball = Sphere();
        shader = Resources.Load<Shader>("City");
        Box(transform, Paint[1], N / 2, -.2f, N / 2, 700, .1f, 700, 2);
        Load();
    }

    public void Load()
    {
        var json = PlayerPrefs.GetString(Key(slot), "");
        if (json == "") { unlimited = false; New(Random.Range(1, 9999)); return; }
        var d = JsonUtility.FromJson<Data>(json);
        mapType = d.mapType; New(d.seed);
        week = d.week; money = d.money; tax = d.tax; unlimited = d.unlimited; map = d.map; level = d.level;
        for (int i = 0; i < N * N; i++) Draw(i);
    }

    public void New(int s)
    {
        if (backdrop) Destroy(backdrop); demo = false; seed = s; World(); week = pop = jobs = shopJobs = indJobs = powerUse = waterUse = 0; money = 50000; tax = 10; happiness = 70;
        for (int i = 0; i < N * N; i++)
        {
            river[i] = Bay(i % N, i / N) < 0;
            map[i] = river[i] ? Tile.Water : Tile.Empty;
            level[i] = 0;
            Draw(i);
        }
    }

    public void Save()
    {
        PlayerPrefs.SetString(Key(slot), JsonUtility.ToJson(new Data { mapType = mapType, seed = seed, week = week, money = money, tax = tax, unlimited = unlimited, map = map, level = level }));
        PlayerPrefs.Save();
    }
    void OnApplicationPause(bool paused) { if (paused && !demo) Save(); }
    void OnApplicationQuit() { if (!demo) Save(); }

    public void Place(int x, int z, Tile t)
    {
        if (x < 0 || z < 0 || x >= N || z >= N) return;
        int i = z * N + x;
        bool clear = t == Tile.Empty;
        if (clear ? map[i] == Tile.Empty || map[i] == Tile.Water : !(map[i] == Tile.Empty || (map[i] == Tile.Water && t == Tile.Road))) return;
        int price = Cost[(int)t] * (river[i] && t == Tile.Road ? 5 : 1);
        if (!unlimited && money < price) return;
        if (!unlimited) money -= price;
        map[i] = clear && river[i] ? Tile.Water : t;
        level[i] = 0;
        Draw(i);
        foreach (var n in Near(i)) if (map[n] == Tile.Road) Draw(n);
    }

    public static IEnumerable<int> Near(int i)
    {
        if (i % N > 0) yield return i - 1;
        if (i % N < N - 1) yield return i + 1;
        if (i >= N) yield return i - N;
        if (i < N * N - N) yield return i + N;
    }
    public int RoadBeside(int i) { foreach (var n in Near(i)) if (map[n] == Tile.Road) return n; return -1; }
    public bool Built(int i, Tile t) => map[i] == t && level[i] > 0;

    public void Tick()
    {
        week++;
        var cover = new int[N * N];
        float upkeep = 0; powerCap = waterCap = 0;
        for (int i = 0; i < N * N; i++)
        {
            var t = map[i];
            upkeep += Upkeep[(int)t];
            if (t == Tile.Power) powerCap += 500;
            if (t == Tile.Pump) waterCap += 500;
            if (t < Tile.Park) continue;
            for (int dz = -7; dz <= 7; dz++)
                for (int dx = -7; dx <= 7; dx++)
                {
                    int x = i % N + dx, z = i / N + dz;
                    if (x >= 0 && z >= 0 && x < N && z < N) cover[z * N + x] |= 1 << (int)t;
                }
        }
        needHome = (int)(jobs - pop * .6f + happiness - 20 - (tax - 10) * 5);
        needShop = (int)(pop * .3f - shopJobs + 10 - (tax - 10) * 5);
        needInd = (int)(pop * .4f - indJobs + 14 - (tax - 10) * 5);
        powerUse = waterUse = pop = shopJobs = indJobs = 0;
        float score = 0; int built = 0;
        for (int i = 0; i < N * N; i++)
        {
            var t = map[i];
            if (t < Tile.Home || t > Tile.Industry) continue;
            int need = t == Tile.Home ? needHome : t == Tile.Shop ? needShop : needInd;
            int old = level[i], services = 0;
            powerUse += old * 5; waterUse += old * 5;
            bool ok = RoadBeside(i) >= 0 && (unlimited || powerUse < powerCap && waterUse < waterCap);
            for (int m = cover[i]; m > 0; m >>= 1) services += m & 1;
            if (ok && need > 0 && (old == 0 ? Random.value < .2f : old < 3 && services >= old * 2 && Random.value < .03f)) level[i]++;
            else if (!ok && old > 0 && Random.value < .05f) level[i]--;
            if (level[i] != old) Draw(i);
            if (level[i] == 0) continue;
            built++;
            score += 55 + services * 8 - (ok ? 0 : 35);
            if (t == Tile.Shop) shopJobs += level[i] * 6;
            else if (t == Tile.Industry) indJobs += level[i] * 8;
            else
            {
                pop += level[i] * 8;
                foreach (var n in Near(i)) if (map[n] == Tile.Industry) { score -= 10; break; }
            }
        }
        jobs = shopJobs + indJobs;
        happiness = built == 0 ? 70 : Mathf.Clamp(score / built - (tax - 10) * 3 - congestion * 30, 0, 100);
        money += (pop + jobs) * tax * .02f - (unlimited ? 0 : upkeep);
        if (week % 20 == 0 && !demo) Save();
    }

    Material Mat(Color c, float glow)
    {
        var key = new Color(c.r, c.g, c.b, glow);
        if (!mats.TryGetValue(key, out var m))
        {
            m = new Material(shader) { color = c, enableInstancing = true };
            m.SetFloat("_Glow", glow);
            mats[key] = m;
        }
        return m;
    }

    public GameObject Box(Transform parent, Color c, float x, float y, float z, float w, float h, float d, float glow = 0)
    {
        var g = new GameObject();
        g.transform.SetParent(parent, false);
        g.transform.localPosition = new Vector3(x, y, z);
        g.transform.localScale = new Vector3(w, h, d);
        g.AddComponent<MeshFilter>().sharedMesh = cube;
        var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = Mat(c, glow);
        if (h < .25f) mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        return g;
    }

    static Mesh Sphere()
    {
        int a = 9, b = 6;
        var v = new Vector3[(a + 1) * (b + 1)];
        var t = new List<int>();
        for (int y = 0; y <= b; y++)
            for (int x = 0; x <= a; x++)
            {
                float u = x * Mathf.PI * 2 / a, w = y * Mathf.PI / b;
                int i = y * (a + 1) + x;
                v[i] = new Vector3(Mathf.Sin(w) * Mathf.Cos(u), Mathf.Cos(w), Mathf.Sin(w) * Mathf.Sin(u)) * .5f;
                if (x < a && y < b) t.AddRange(new[] { i, i + 1, i + a + 1, i + 1, i + a + 2, i + a + 1 });
            }
        var m = new Mesh { vertices = v, triangles = t.ToArray() };
        m.RecalculateNormals();
        return m;
    }

    void Tree(Transform p, float x, float z, float y = 0)
    {
        float s = Random.Range(.7f, 1.3f);
        Box(p, C(.3f, .2f, .13f), x, y + .12f * s, z, .05f, .24f * s, .05f);
        var leaf = Color.Lerp(C(.12f, .29f, .11f), C(.38f, .46f, .15f), Random.Range(0, 4) / 3f);
        Box(p, leaf, x, y + .36f * s, z, .37f * s, .34f * s, .37f * s).GetComponent<MeshFilter>().sharedMesh = ball;
        Box(p, leaf, x + .09f * s, y + .48f * s, z - .05f, .25f * s, .27f * s, .25f * s).GetComponent<MeshFilter>().sharedMesh = ball;
    }

    float Line(float x, float z, float at, float amp) => Mathf.Abs(x - N * at - Mathf.Sin(z * .15f + seed) * amp);
    float Bay(float x, float z) => mapType == 0 ? Line(x, z, .55f, 3) - 4.5f : mapType == 1 ? Line(x, z, .5f, 7) - 2 : mapType == 2 ? Mathf.Min(Line(x, z, .27f, 3), Line(x, z, .73f, 3)) - 1.7f : 99;

    float Height(float x, float z)
    {
        float d = Mathf.Max(-x, x - N, -z, z - N, 0);
        if (Bay(x, z) < .5f + d * .04f) return -.6f;
        float n = Mathf.PerlinNoise(x * .03f + 40, z * .03f + 40) + .35f * Mathf.PerlinNoise(x * .11f, z * .11f);
        return Mathf.Pow(Mathf.Clamp01((d - 12) / 80), 1.6f) * n * n * 26;
    }

    GameObject land;
    void World()
    {
        if (land) Destroy(land);
        land = new GameObject();
        const int K = 112;
        var v = new List<Vector3>();
        var t = new List<int>();
        for (int j = 0; j <= K; j++)
            for (int i = 0; i <= K; i++)
            {
                float x = -200.5f + i * 4, z = -200.5f + j * 4;
                v.Add(new Vector3(x, Height(x, z), z));
                if (i == K || j == K || x >= -.5f && x < N - .5f && z >= -.5f && z < N - .5f) continue;
                int a = j * (K + 1) + i, b = a + K + 1;
                t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
            }
        var m = new Mesh { vertices = v.ToArray(), triangles = t.ToArray() };
        m.RecalculateNormals();
        land.AddComponent<MeshFilter>().sharedMesh = m;
        land.AddComponent<MeshRenderer>().sharedMaterial = Mat(Grass, 3);
        for (int k = 0; k < 700; k++)
        {
            float x = Random.Range(-28f, N + 28f), z = Random.Range(-28f, N + 28f);
            if (x > -1 && x < N && z > -1 && z < N || Bay(x, z) < 2.5f) continue;
            Tree(land.transform, x, z, Height(x, z));
        }
    }

    public void Demo()
    {
        mapType = 0; New(seed);
        demo = unlimited = true;
        for (int i = 0; i < N * N; i++)
        {
            int x = i % N, z = i / N;
            if (river[i]) { if (z % 18 == 7) map[i] = Tile.Road; continue; }
            if (x < 3 || z < 3 || x > 44 || z > 44) continue;
            var q = new Vector2(x, z);
            float core = Mathf.Max(1 - Vector2.Distance(q, new Vector2(11, 24)) / 20, .9f - Vector2.Distance(q, new Vector2(40, 30)) / 20);
            level[i] = core > .55f ? 3 : core > .2f ? 2 : 1;
            map[i] = x % 3 == 1 || z % 6 == 1 ? Tile.Road : (x / 3 + z / 6) % 7 == 0 ? Tile.Park : x > 38 && z < 12 ? Tile.Industry : (x * 5 + z * 3) % 7 < 2 ? Tile.Shop : Tile.Home;
        }
        for (int i = 0; i < N * N; i++) Draw(i);
        Backdrop();
    }

    GameObject backdrop;
    void Backdrop()
    {
        var root = (backdrop = new GameObject()).transform;
        var rng = new System.Random(seed);
        for (int k = 0; k < 1100; k++)
        {
            float x = rng.Next(-45, 93), z = rng.Next(-45, 93);
            if (x > -2 && x < N + 1 && z > -2 && z < N + 1 || Bay(x, z) < 4 || Height(x, z) > 3) continue;
            float h = .4f + Mathf.Pow((float)rng.NextDouble(), 4) * (Vector2.Distance(new Vector2(x, z), new Vector2(24, 24)) > 44 ? 6 : .6f);
            Box(root, Walls[k % Walls.Length], x, Height(x, z) + h / 2, z, .8f, h, .8f, 1);
        }
        for (int k = 0; k < 16; k++)
        {
            float z = rng.Next(-25, 70), x = N * .55f + Mathf.Sin(z * .15f + seed) * 3 + rng.Next(-2, 3);
            Box(root, Color.white, x, -.03f, z, .25f, .12f, .8f);
            Box(root, Color.white, x, .08f, z, .16f, .12f, .3f);
        }
    }

    static readonly Color[] Walls = { C(.5f,.65f,.8f), C(.9f,.87f,.82f), C(.8f,.67f,.5f), C(.65f,.4f,.3f), C(.3f,.4f,.52f) };

    void Draw(int i)
    {
        if (view[i]) Destroy(view[i]);
        var p = (view[i] = new GameObject()).transform;
        p.SetParent(transform);
        p.localPosition = new Vector3(i % N, 0, i / N);
        var t = map[i]; var c = Paint[(int)t];
        if (t == Tile.Water) { Box(p, c, 0, -.12f, 0, 1, .1f, 1, 2); return; }
        if (t == Tile.Road)
        {
            if (river[i]) { Box(p, Paint[1], 0, -.12f, 0, 1, .1f, 1, 2); Box(p, Color.gray, 0, -.05f, 0, .2f, .12f, .2f); }
            else Box(p, Color.gray, 0, -.05f, 0, 1, .1f, 1);
            Box(p, c, 0, 0, 0, 1, .02f, 1);
            if (river[i] && i % N % 5 == 2) for (int k = -1; k <= 1; k += 2) Box(p, Color.white, 0, .7f, k * .46f, .08f, 1.6f, .08f);
            bool ew = i % N > 0 && map[i - 1] == Tile.Road || i % N < N - 1 && map[i + 1] == Tile.Road;
            Box(p, C(.95f, .85f, .4f), 0, .012f, 0, ew ? .5f : .04f, .004f, ew ? .04f : .5f);
            return;
        }
        Box(p, t == Tile.Shop || t == Tile.Industry || t >= Tile.Power && t != Tile.Park ? Color.gray : t == Tile.Empty && Bay(i % N, i / N) < 1.2f ? C(.76f, .68f, .48f) : Grass, 0, -.05f, 0, 1, .1f, 1);
        if (t == Tile.Empty)
        {
            float wood = Mathf.PerlinNoise(i % N * .13f + seed % 89, i / N * .13f);
            if (Bay(i % N, i / N) > 1.2f)
                for (int k = wood > .62f ? 3 : wood > .5f || Random.value < .05f ? 1 : 0; k > 0; k--) Tree(p, Random.Range(-.4f, .4f), Random.Range(-.4f, .4f));
        }
        else if (t <= Tile.Industry)
        {
            int l = level[i], r = i * 31 % 10;
            if (l == 0) { Box(p, c, 0, .01f, 0, .85f, .02f, .85f); return; }
            var wall = Walls[(i * 13 + i / 7) % Walls.Length];
            if (t == Tile.Industry) { Box(p, wall, 0, .2f, 0, .9f, .4f, .7f, 1); Box(p, Color.gray, .28f, .6f, .2f, .12f, .6f, .12f); }
            else if (l == 1) { Box(p, wall, 0, .18f, 0, .6f, .36f, .5f, 1); Box(p, C(.62f, .25f, .18f), 0, .41f, 0, .68f, .1f, .58f); Tree(p, .36f, .36f); }
            else
            {
                Box(p, Color.gray, 0, .05f, 0, .9f, .1f, .9f);
                for (int k = 0; k < (l == 2 ? 4 : 2); k++)
                {
                    float h = .5f + (i * 37 + k * 101) % 17 * .065f;
                    Box(p, Walls[(i + k * 3) % Walls.Length], k % 2 == 0 ? -.22f : .22f, h / 2, k < 2 ? -.22f : .22f, .34f, h, .34f, 1);
                }
                if (l == 3)
                {
                    float h = 2.4f + i * 53 % 31 * .13f;
                    Box(p, wall, .04f, h / 2, .2f, .46f, h, .4f, 1);
                    Box(p, wall, .04f, h + .2f, .2f, .3f, .4f, .26f, 1);
                    if (r > 5) Box(p, Color.white, .04f, h + .8f, .2f, .03f, .8f, .03f);
                }
            }
        }
        else if (t == Tile.Park) { Tree(p, -.25f, -.2f); Tree(p, .22f, .05f); Tree(p, -.1f, .28f); }
        else
        {
            Box(p, c, 0, .3f, 0, .85f, .6f, .85f);
            if (t == Tile.Power) { Box(p, Color.gray, -.2f, .9f, 0, .18f, .8f, .18f); Box(p, Color.gray, .2f, .9f, 0, .18f, .8f, .18f); }
            else if (t == Tile.Clinic) { Box(p, Color.red, 0, .63f, 0, .5f, .06f, .15f); Box(p, Color.red, 0, .63f, 0, .15f, .06f, .5f); }
            else Box(p, Color.white, 0, .68f, 0, .3f, .16f, .3f);
        }
    }
}
