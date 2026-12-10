using Endnight.Rendering;
using HarmonyLib;
using Sons.Crafting;
using Sons.Inventory;
using Sons.Items.Core;
using SonsSdk;
using TheForest.Utils;

namespace Wingsuit;

// The suit: carried in the backpack (not worn), crafted from cloth, duct tape and rope (a tarp cannot go on the crafting mat). On the backpack mat it is
// the wetsuit's spot copied beside it, dyed the wings' dark red.
public static class Suit
{
    public const int Id = 7490;
    public const int Wetsuit = 499, Cloth = 415, Tape = 419, Rope = 403, Club = 477;
    const string Renderable = "WingsuitRenderable", ResultName = "WingsuitResultRenderable";

    public static Vector3 MatOffset = new(-0.42f, 0, 0.1f);
    // The club's spot holds its model rolled on its side; the folded suit is turned back to lie flat.
    static readonly Vector3 ResultTurn = new(0, 0, 90);
    static readonly List<UnityEngine.Events.UnityEventBase> Pinned = new();
    static int _amount = -1;
    static float _nextCount;

    // Checked a few times a second at most: the inventory is not scanned every frame.
    public static bool Owned
    {
        get
        {
            if (Time.time >= _nextCount || _amount < 0)
            {
                _nextCount = Time.time + 0.5f;
                _amount = LocalPlayer.Inventory ? LocalPlayer.Inventory.AmountOf(Id) : 0;
            }
            return _amount > 0;
        }
    }

    public static void Recount() => _amount = -1;

    public static void Register()
    {
        if (!ItemDatabaseManager._instance || ItemTools.IsItemRegistered(Id)) return;
        var en = Lang.English;
        var item = ItemTools.CreateAndRegisterItem(Id, "Wingsuit", 1, Assets.Tex("wingsuit"), en[Lang.Desc]);
        item._uiData._outlineIcon = item._uiData._icon;
        item._uiData._titlePlural = en[Lang.Title];
        item._type &= ~(Sons.Items.Core.Types.CraftingMaterial | Sons.Items.Core.Types.Droppable);
        // (A server shows no names.)
        if (!Core.Ds) Name();
    }

    static void Name()
    {
        var ui = ItemDatabaseManager.ItemById(Id)?._uiData;
        if (ui == null) return;
        var title = Lang.T(Lang.Title);
        var text = Lang.T(Lang.Desc);
        ui._title = ui._titlePlural = title;
        ui._description = text;
        foreach (var (key, value) in new[] { ("", title), ("_PLURAL", title), ("_DESC", text) }) LocalizationTools.ItemsTable.AddEntry($"I_{Id}{key}", value);
    }

    public static void Init()
    {
        Register();
        Name();
        Recount();
        Group();
        Recipe();
    }

    // The wetsuit's place on the mat, copied: its model streams in like the wetsuit's, and is dyed when it does.
    static void Group()
    {
        if (ItemTools.GetInventoryLayoutItemGroup(Id)) return;
        if (ItemTools.GetInventoryLayoutItemGroup(Wetsuit) is not { } wet) { Core.Log("wetsuit spot not found"); return; }
        var g = Clone(wet.gameObject, c =>
        {
            c.transform.localPosition += MatOffset;
            var layout = c.GetComponent<InventoryLayoutItemGroup>();
            layout._itemId = Id;
            layout._itemData = ItemDatabaseManager.ItemById(Id);
            layout._startDisabled = false;
            foreach (var r in c.GetComponentsInChildren<ItemRenderable>(true))
            {
                r._itemId = Id;
                r.name = Renderable;
                Pinned.Add(r.__onRenderableLoaded_k__BackingField ??= new UnityEngine.Events.UnityEvent<Transform>());
                Pinned.Add(r.__onRenderableUnloaded_k__BackingField ??= new UnityEngine.Events.UnityEvent());
            }
        });
        g.name = Id + "LayoutGroup";
        g.SetActive(true);
    }

    // The crafting mat shows the result where the club's would be, but streams in the wetsuit's model (dyed on arrival).
    static void Recipe()
    {
        var recipes = GameState.CraftingSystem._recipeDatabase._recipes.ToArray();
        if (!recipes.Any(r => r._resultingItems.Count > 0 && r._resultingItems[0].Id == Id))
            new ItemTools.RecipeBuilder().AddIngredient(Cloth, Fits(Cloth, 5)).AddIngredient(Tape, Fits(Tape, 2)).AddIngredient(Rope, Fits(Rope, 2))
                .AddResult(Id).Animation(ItemTools.CraftAnimations.CraftedClub).BuildAndAdd();
        Result();
    }

    // No more of an ingredient than its spot on the crafting mat can hold (more could never be laid out).
    static int Fits(int item, int want)
    {
        try
        {
            var spot = ItemTools.GetIngredientLayoutItemGroup(item);
            // (Only a spot that shows one model per item has a limit: a rope coil stands for any number.)
            var room = spot && spot._isOneToOneCollection && spot._layoutItems != null ? spot._layoutItems.Count : 0;
            if (room > 0 && room < want) { Core.Log($"crafting mat holds {room} of item {item}"); return room; }
        }
        catch (Exception e) { Core.Err(e); }
        return want;
    }

    static void Result()
    {
        if (ItemTools.GetCraftingResultLayoutItemGroup(Id)) return;
        if (ItemTools.GetCraftingResultLayoutItemGroup(Club) is not { } club) return;
        var model = ItemTools.GetInventoryLayoutItemGroup(Wetsuit)?.GetComponentsInChildren<ItemRenderable>(true).FirstOrDefault()?._baseRenderable;
        if (model == null) { Core.Log("wetsuit model not found"); return; }
        var g = Clone(club.gameObject, c =>
        {
            c.GetComponent<CraftingResultLayoutItemGroup>()._itemId = Id;
            foreach (var tag in c.GetComponentsInChildren<ItemLocatorTag>(true))
            {
                tag._itemId = Id;
                tag._name = "Wingsuit";
            }
            foreach (var r in c.GetComponentsInChildren<ItemRenderable>(true))
            {
                r._itemId = Id;
                r.name = ResultName;
                r._hasVariations = r._useVariations = r._useAnimated = false;
                r._baseRenderable = model;
                r.transform.localRotation *= Quaternion.Euler(ResultTurn);
                Pinned.Add(r.__onRenderableLoaded_k__BackingField ??= new UnityEngine.Events.UnityEvent<Transform>());
                Pinned.Add(r.__onRenderableUnloaded_k__BackingField ??= new UnityEngine.Events.UnityEvent());
            }
        });
        g.name = "WingsuitResultLayoutGroup";
        g.SetActive(true);
    }

    // One of our spots' models arrived (cached on the renderable; on the backpack mat it sits beside it, not under it):
    // the wetsuit is dyed and its flippers hidden.
    [HarmonyPatch(typeof(ItemRenderable), nameof(ItemRenderable.OnLoadDone))]
    static class Loaded
    {
        static void Postfix(ItemRenderable __instance)
        {
            try
            {
                var n = __instance.name;
                if (n != Renderable && n != ResultName || __instance._cachedLoadedObject is not { } model) return;
                foreach (var r in model.GetComponentsInChildren<Renderer>(true))
                {
                    if (!r.name.Contains("Flipper")) { Dye(r); continue; }
                    r.forceRenderingOff = true;
                    if (r.GetComponent<Collider>() is { } col) col.enabled = false;
                }
            }
            catch (Exception e) { Core.Err(e); }
        }
    }

    static Material _dyed;

    static void Dye(Renderer r)
    {
        var mats = r.sharedMaterials;
        for (var i = 0; i < mats.Length; i++)
        {
            if (!mats[i]) continue;
            if (!_dyed)
            {
                _dyed = new Material(mats[i]) { name = "WingsuitDyed", hideFlags = HideFlags.HideAndDontSave };
                if (_dyed.HasProperty("_BaseColor")) _dyed.SetColor("_BaseColor", Color.white);
                // The backpack's sheen shader reads only the albedo map: the wetsuit's black one becomes the wings' red
                // cloth, while its normal and mask maps keep the folds and seams.
                foreach (var map in new[] { "_BaseColorMap", "_MainTex" })
                    if (_dyed.HasProperty(map)) _dyed.SetTexture(map, ClothTex());
            }
            mats[i] = _dyed;
        }
        r.sharedMaterials = mats;
    }


    static Texture2D _cloth;

    // A small cloth-red texture with a faint weave, made once.
    static Texture2D ClothTex()
    {
        if (_cloth) return _cloth;
        const int n = 64;
        _cloth = new Texture2D(n, n, TextureFormat.RGBA32, true) { name = "WingsuitCloth", wrapMode = TextureWrapMode.Repeat, hideFlags = HideFlags.HideAndDontSave };
        var px = new Color[n * n];
        for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                var weave = 0.85f * ((x + y) % 4 < 2 ? 1.04f : 0.96f) * (0.94f + 0.12f * Mathf.PerlinNoise(x * 0.11f, y * 0.11f));
                var c = Wings.Tint * weave;
                c.a = 1;
                px[y * n + x] = c;
            }
        _cloth.SetPixels(px);
        _cloth.Apply(true, true);
        return _cloth;
    }

    static GameObject Clone(GameObject source, Action<GameObject> setup)
    {
        var active = source.activeSelf;
        source.SetActive(false);
        var copy = Object.Instantiate(source, source.transform.parent);
        source.SetActive(active);
        setup(copy);
        copy.SetActive(active);
        return copy;
    }

    public static void Give()
    {
        var inv = LocalPlayer.Inventory;
        if (inv && inv.AmountOf(Id) < 1) inv.AddItem(Id, 1, true, false, null);
        Recount();
    }
}

// Pictures shipped inside the dll.
public static class Assets
{
    static readonly Dictionary<string, Texture2D> _tex = new();

    public static Texture2D Tex(string name)
    {
        if (_tex.TryGetValue(name, out var t) && t) return t;
        try
        {
            using var s = typeof(Assets).Assembly.GetManifestResourceStream($"Wingsuit.Assets.{name}.png");
            if (s == null) return null;
            using var ms = new MemoryStream();
            s.CopyTo(ms);
            t = new Texture2D(2, 2, TextureFormat.RGBA32, true) { name = "Wingsuit" + name, wrapMode = TextureWrapMode.Clamp };
            if (!ImageConversion.LoadImage(t, ms.ToArray(), false)) return null;
            t.hideFlags = HideFlags.HideAndDontSave;
            _tex[name] = t;
            return t;
        }
        catch (Exception e) { Core.Err(e); return null; }
    }
}
