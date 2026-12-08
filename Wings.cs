using TheForest.Utils;

namespace Wingsuit;

// The suit's wings: cloth stretched from each wrist down to the hip and knee, and a tail between the legs. Rebuilt
// every frame from the flyer's bones, so they follow the arms; the trailing edges flutter with speed.
public class WingMesh
{
    const int Cols = 5, Rows = 4, TailCols = 3, TailRows = 3;
    const int SideVerts = Cols * Rows, TailVerts = TailCols * TailRows, Face = SideVerts * 2 + TailVerts;
    GameObject _go;
    Mesh _mesh;
    readonly Vector3[] _v = new Vector3[Face * 2];
    readonly Vector3[] _a = new Vector3[Cols], _b = new Vector3[Cols];
    float _seed = Random.value * 10;

    public void Build(Flyer f)
    {
        var o = Mathf.SmoothStep(0, 1, f.Open);
        if (o <= 0.01f || !f.Hips)
        {
            if (_go) _go.SetActive(false);
            return;
        }
        if (!_go) Make();
        if (!_go.activeSelf) _go.SetActive(true);
        var k = Mathf.Clamp01(f.Speed / 45f);
        var amp = (0.012f + 0.035f * k + 0.03f * f.Flare) * o;
        var t = Time.time * (18 + 22 * k) + _seed;
        Side(f, true, o, amp, t, 0);
        Side(f, false, o, amp, t, SideVerts);
        Tail(f, o, amp, t, SideVerts * 2);
        // The back faces: the same points, wound the other way.
        System.Array.Copy(_v, 0, _v, Face, Face);
        _mesh.vertices = _v;
        _mesh.RecalculateNormals();
        _mesh.RecalculateBounds();
    }

    static Vector3 Lerp(Transform a, Transform b, float k) => Vector3.Lerp(a.position, b.position, k);

    void Side(Flyer f, bool left, float o, float amp, float t, int at)
    {
        var arm = left ? f.LArm : f.RArm;
        var fore = left ? f.LFore : f.RFore;
        var hand = left ? f.LHand : f.RHand;
        var up = left ? f.LUp : f.RUp;
        var leg = left ? f.LLeg : f.RLeg;
        // Leading edge along the arm, from the armpit to the wrist.
        _a[0] = Vector3.Lerp(f.Spine.position, arm.position, 0.55f);
        _a[1] = arm.position;
        _a[2] = Lerp(arm, fore, 0.5f);
        _a[3] = fore.position;
        _a[4] = hand.position;
        // Trailing edge from the hip down toward the knee; folded, it lies along the arm.
        for (var i = 0; i < Cols; i++)
        {
            var to = Vector3.Lerp(Lerp(up, leg, 0.05f), Lerp(up, leg, 0.85f), i / (Cols - 1f));
            _b[i] = Vector3.Lerp(_a[i] + (to - _a[i]) * 0.08f, to, o);
        }
        var n = Vector3.Cross(_a[Cols - 1] - _a[0], _b[0] - _a[0]).normalized;
        if (Vector3.Dot(n, Vector3.up) < 0) n = -n;
        for (var j = 0; j < Rows; j++)
        {
            var v = j / (Rows - 1f);
            for (var i = 0; i < Cols; i++)
            {
                var u = i / (Cols - 1f);
                var p = Vector3.Lerp(_a[i], _b[i], v);
                // The air fills the cloth, and shakes its loose edge.
                p += n * (Mathf.Sin(Mathf.PI * v) * Mathf.Sin(Mathf.PI * Mathf.Clamp01(u * 1.1f)) * 0.07f * o);
                p += n * (Mathf.Sin(t + i * 1.3f + (left ? 0 : 2)) * amp * v * v);
                _v[at + j * Cols + i] = p;
            }
        }
    }

    void Tail(Flyer f, float o, float amp, float t, int at)
    {
        var lf = f.LFoot ? f.LFoot : f.LLeg;
        var rf = f.RFoot ? f.RFoot : f.RLeg;
        Span<Vector3> l = stackalloc Vector3[TailCols] { Lerp(f.LUp, f.LLeg, 0.3f), f.LLeg.position, Vector3.Lerp(f.LLeg.position, lf.position, 0.85f) };
        Span<Vector3> r = stackalloc Vector3[TailCols] { Lerp(f.RUp, f.RLeg, 0.3f), f.RLeg.position, Vector3.Lerp(f.RLeg.position, rf.position, 0.85f) };
        var mid = (l[0] + r[0]) * 0.5f;
        var n = Vector3.Cross(r[0] - l[0], l[2] - l[0]).normalized;
        if (Vector3.Dot(n, Vector3.up) < 0) n = -n;
        for (var j = 0; j < TailRows; j++)
        {
            var v = j / (TailRows - 1f);
            for (var i = 0; i < TailCols; i++)
            {
                var u = i / (TailCols - 1f);
                var p = Vector3.Lerp(l[i], r[i], v);
                // Folded, the tail closes up to a strip between the knees.
                var c = (l[i] + r[i]) * 0.5f;
                p = Vector3.Lerp(c + (p - c) * 0.15f, p, o);
                p += n * (Mathf.Sin(Mathf.PI * v) * 0.04f * o + Mathf.Sin(t * 1.2f + j * 2.1f) * amp * u * u * 0.7f);
                _v[at + j * TailCols + i] = p;
            }
        }
        _ = mid;
    }

    void Make()
    {
        _go = new GameObject("WingsuitWings");
        Object.DontDestroyOnLoad(_go);
        _mesh = new Mesh { name = "WingsuitWings" };
        _mesh.MarkDynamic();
        _mesh.vertices = _v;
        var tris = new List<int>();
        void Grid(int start, int cols, int rows, bool flip)
        {
            for (var j = 0; j < rows - 1; j++)
                for (var i = 0; i < cols - 1; i++)
                {
                    int a = start + j * cols + i, b = a + 1, c = a + cols, d = c + 1;
                    if (!flip) tris.AddRange(new[] { a, c, b, b, c, d });
                    else tris.AddRange(new[] { a, b, c, b, d, c });
                }
        }
        for (var face = 0; face < 2; face++)
        {
            var off = face * Face;
            Grid(off, Cols, Rows, face == 1);
            Grid(off + SideVerts, Cols, Rows, face == 0);
            Grid(off + SideVerts * 2, TailCols, TailRows, face == 1);
        }
        _mesh.triangles = tris.ToArray();
        var uv = new Vector2[_v.Length];
        for (var i = 0; i < uv.Length; i++) uv[i] = new Vector2(i % Cols / (float)Cols, i / Cols % Rows / (float)Rows);
        _mesh.uv = uv;
        _go.AddComponent<MeshFilter>().sharedMesh = _mesh;
        var r = _go.AddComponent<MeshRenderer>();
        r.sharedMaterial = Wings.Material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.TwoSided;
    }

    public void Destroy()
    {
        if (_go) Object.Destroy(_go);
        if (_mesh) Object.Destroy(_mesh);
        _go = null;
        _mesh = null;
    }
}

public static class Wings
{
    static Material _mat;
    public static Color Tint = new(0.55f, 0.09f, 0.06f);

    // The tarp's cloth, dyed dark red.
    public static Material Material
    {
        get
        {
            if (_mat) return _mat;
            Material src = null;
            foreach (var m in Resources.FindObjectsOfTypeAll<Material>())
            {
                if (!m || !m.shader) continue;
                var n = m.name;
                if (n.StartsWith("Tarp", StringComparison.OrdinalIgnoreCase) && m.shader.name.Contains("Lit")) { src = m; break; }
            }
            src ??= Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(m => m && m.shader && m.shader.name == "HDRP/Lit");
            _mat = src ? new Material(src) : new Material(Shader.Find("HDRP/Lit"));
            _mat.name = "WingsuitCloth";
            _mat.hideFlags = HideFlags.HideAndDontSave;
            Dye();
            Core.Log("wing cloth from " + (src ? src.name + " (" + src.shader.name + ")" : "plain lit"));
            return _mat;
        }
    }

    public static void Dye()
    {
        if (!_mat) return;
        if (_mat.HasProperty("_BaseColor")) _mat.SetColor("_BaseColor", Tint);
        if (_mat.HasProperty("_Color")) _mat.SetColor("_Color", Tint);
        _mat.doubleSidedGI = true;
    }

    // Wings of flyers whose arms are not driven by the game's hand IK (rare) are built here instead.
    public static void Late()
    {
        foreach (var f in Flyers.Visible())
            if (!f.Ik) { f.Wings ??= new WingMesh(); f.Wings.Build(f); }
    }

    public static void Clear()
    {
        if (_mat) Object.Destroy(_mat);
        _mat = null;
    }
}
