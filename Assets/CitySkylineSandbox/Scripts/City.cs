using System.Collections.Generic;
using UnityEngine;

public enum Tile { Empty, Water, Road, Home, Shop, Industry, Power, Pump, Park, School, Clinic, Police, Fire }

public class City : MonoBehaviour
{
    public const int N = 48;
    static readonly int[] Cost = { 5, 0, 20, 10, 10, 10, 3000, 1500, 200, 1200, 1500, 1000, 1000 };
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
    Mesh cube; Shader shader;

    public float money, tax, happiness, congestion;
    public int seed, week, pop, jobs, powerUse, powerCap, waterUse, waterCap, needHome, needShop, needInd;
    int shopJobs, indJobs;
    public bool unlimited, demo;

    [System.Serializable] class Data { public int seed, week; public float money, tax; public bool unlimited; public Tile[] map; public int[] level; }

    [RuntimeInitializeOnLoadMethod]
    static void Boot() { new GameObject("City", typeof(City), typeof(View)); }

    void Awake()
    {
        cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
        shader = Resources.Load<Shader>("City");
        Box(transform, Grass, N / 2, -.3f, N / 2, 700, .1f, 700);
        foreach (var z in new[] { -175, N + 174 }) Box(transform, Paint[1], N * .55f, -.2f, z, 10, .1f, 350, 2);
        var json = PlayerPrefs.GetString("city", "");
        if (json == "") { New(Random.Range(1, 9999)); return; }
        var d = JsonUtility.FromJson<Data>(json);
        New(d.seed);
        week = d.week; money = d.money; tax = d.tax; unlimited = d.unlimited; map = d.map; level = d.level;
        for (int i = 0; i < N * N; i++) Draw(i);
    }

    public void New(int s)
    {
        if (backdrop) Destroy(backdrop); demo = false; seed = s; week = pop = jobs = shopJobs = indJobs = powerUse = waterUse = 0; money = 50000; tax = 10; happiness = 70;
        for (int i = 0; i < N * N; i++)
        {
            river[i] = Mathf.Abs(i % N - N * .55f - Mathf.Sin(i / N * .15f + s) * 3) < 4.5f;
            map[i] = river[i] ? Tile.Water : Tile.Empty;
            level[i] = 0;
            Draw(i);
        }
    }

    public void Save()
    {
        PlayerPrefs.SetString("city", JsonUtility.ToJson(new Data { seed = seed, week = week, money = money, tax = tax, unlimited = unlimited, map = map, level = level }));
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

    void Tree(Transform p, float x, float z)
    {
        Box(p, C(.4f, .26f, .15f), x, .1f, z, .07f, .2f, .07f);
        Box(p, C(.15f, .42f, .18f), x, .32f, z, .26f, .3f, .26f);
    }

    public void Demo()
    {
        New(seed);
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
            if (x > -2 && x < N + 1 && z > -2 && z < N + 1 || Mathf.Abs(x - N * .55f) < 9) continue;
            float h = .4f + Mathf.Pow((float)rng.NextDouble(), 4) * (Vector2.Distance(new Vector2(x, z), new Vector2(24, 24)) > 44 ? 6 : .6f);
            Box(root, Walls[k % Walls.Length], x, h / 2 - .25f, z, .8f, h, .8f, 1);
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
        Box(p, t == Tile.Shop || t == Tile.Industry || t >= Tile.Power && t != Tile.Park ? Color.gray : Grass, 0, -.05f, 0, 1, .1f, 1);
        if (t == Tile.Empty) { if ((i * 7919 + seed) % 5 == 0) Tree(p, 0, 0); }
        else if (t <= Tile.Industry)
        {
            int l = level[i], r = i * 31 % 10;
            if (l == 0) { Box(p, c, 0, .01f, 0, .85f, .02f, .85f); return; }
            var wall = Walls[(i * 13 + i / 7) % Walls.Length];
            if (t == Tile.Industry) { Box(p, wall, 0, .2f, 0, .9f, .4f, .7f, 1); Box(p, Color.gray, .28f, .6f, .2f, .12f, .6f, .12f); }
            else if (l == 1) { Box(p, wall, 0, .18f, 0, .6f, .36f, .5f, 1); Box(p, C(.62f, .25f, .18f), 0, .41f, 0, .68f, .1f, .58f); }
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
