using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Dresses the BossArena shrine interior with the VARCO props: builds a material and prefab per model,
// puts a prefab under each matching PH_* pivot (removing its Temp stand-in), adds the ruin pieces,
// then rebakes the NavMesh. Safe to re-run; it replaces whatever it placed before.
public static class ShrineDressing
{
    private const string ArenaScenePath = "Assets/Scenes/BossArena.unity";
    private const string Root = "Assets/@Map/Shrine/VARCO/";
    private const string DressedName = "VARCO";

    private enum Fit { Height, Width }
    private enum Hang { None, TopAtPivot, CenterAt }

    private class Rule
    {
        public string Prefix;
        public string Model;
        public Fit Fit;
        public float Size;
        public bool Collider = true;
        public Hang Hang;
        public float HangValue;
    }

    // The VARCO models face +Z, the same way the stand-ins faced, so each prefab drops straight onto its pivot.
    private static readonly Rule[] Rules =
    {
        new Rule { Prefix = "PH_MainDeityStatue", Model = "Antique_Gilded_Buddha", Fit = Fit.Height, Size = 4.4f },
        new Rule { Prefix = "PH_GuardianStatue", Model = "Stone_Temple_Guardian", Fit = Fit.Height, Size = 3.6f },
        // No flat painting came with the set, so the PH_ShamanPainting stand-ins stay as they are.
        new Rule { Prefix = "PH_WeaponRack", Model = "Traditional_Korean_Implements", Fit = Fit.Height, Size = 2.6f },
        new Rule { Prefix = "PH_OfferingTable", Model = "Low_Wooden_Table", Fit = Fit.Width, Size = 2.4f },
        new Rule { Prefix = "PH_IncenseBurner", Model = "Ancient_Bronze_Censer", Fit = Fit.Height, Size = 1.2f },
        new Rule { Prefix = "PH_Brazier", Model = "Rusty_Fire_Pit", Fit = Fit.Width, Size = 1.3f },
        new Rule { Prefix = "PH_StoneLantern", Model = "Japanese_Stone_Lantern", Fit = Fit.Height, Size = 2.3f },
        new Rule { Prefix = "PH_CandleStand", Model = "Twisted_Brass_Candlestick", Fit = Fit.Height, Size = 1.4f },
        new Rule { Prefix = "PH_Dongjaseok", Model = "Mossy_Stone_Buddha", Fit = Fit.Height, Size = 1.5f },
        new Rule { Prefix = "PH_Drum", Model = "Torn_Red_Drum", Fit = Fit.Height, Size = 2.1f },
        new Rule { Prefix = "PH_Bell", Model = "Verdigris_Temple_Bell", Fit = Fit.Height, Size = 3.1f },
        new Rule { Prefix = "PH_HangingLantern", Model = "Worn_Red_Lantern", Fit = Fit.Height, Size = 1.2f, Collider = false, Hang = Hang.CenterAt, HangValue = 5.2f },
        new Rule { Prefix = "PH_ObangsaekBanner", Model = "Tattered_Red_Banner", Fit = Fit.Height, Size = 3.2f, Collider = false, Hang = Hang.TopAtPivot },
    };

    // Extra wreckage that has no stand-in: position, yaw, model, fit and an optional tilt for things lying down.
    private struct Ruin
    {
        public string Name;
        public string Model;
        public Vector3 Position;
        public Vector3 Euler;
        public Fit Fit;
        public float Size;

        public Ruin(string name, string model, Vector3 position, Vector3 euler, Fit fit, float size)
        {
            Name = name;
            Model = model;
            Position = position;
            Euler = euler;
            Fit = fit;
            Size = size;
        }
    }

    private static readonly Ruin[] Ruins =
    {
        // Kept to the side aisles, the dais and the entrance corners so the fighting circle stays clear.
        new Ruin("VC_FallenPillar", "Distressed_Red_Log", new Vector3(-10.6f, 0f, 0.5f), new Vector3(0f, 12f, 0f), Fit.Width, 2.6f),
        new Ruin("VC_BrokenBeam", "Traditional_Painted_Beam", new Vector3(-11f, 0f, -12.4f), new Vector3(0f, -25f, 0f), Fit.Width, 1.8f),
        new Ruin("VC_RoofTiles_1", "Broken_Roof_Tiles", new Vector3(-10.6f, 0f, 11.8f), new Vector3(0f, 40f, 0f), Fit.Width, 2.2f),
        new Ruin("VC_RoofTiles_2", "Broken_Roof_Tiles", new Vector3(11.2f, 0f, -13.5f), new Vector3(0f, 200f, 0f), Fit.Width, 2.6f),
        new Ruin("VC_RoofTiles_3", "Broken_Roof_Tiles", new Vector3(-7.6f, 0f, -16.8f), new Vector3(0f, 110f, 0f), Fit.Width, 1.8f),
        new Ruin("VC_BuddhaFragments", "Wooden_Buddha_Fragments", new Vector3(-3.3f, 0.75f, 15.4f), new Vector3(0f, 160f, 0f), Fit.Width, 1.8f),
        new Ruin("VC_Lectern", "Ancient_Wooden_Lectern", new Vector3(3.1f, 0.75f, 15.5f), new Vector3(0f, 200f, 0f), Fit.Height, 1.2f),
        new Ruin("VC_PaintedCabinet_L", "Aged_Chinese_Scroll", new Vector3(-8.4f, 0.75f, 18.7f), new Vector3(0f, 180f, 0f), Fit.Height, 1.8f),
        new Ruin("VC_PaintedCabinet_R", "Aged_Chinese_Scroll", new Vector3(8.4f, 0.75f, 18.7f), new Vector3(0f, 180f, 0f), Fit.Height, 1.8f),
        new Ruin("VC_FallenScreen_1", "Damaged_Wooden_Screen", new Vector3(6.8f, 0f, -16.9f), new Vector3(0f, 200f, 0f), Fit.Width, 2.6f),
        new Ruin("VC_FallenScreen_2", "Damaged_Wooden_Screen", new Vector3(11f, 0f, 0f), new Vector3(0f, 100f, 0f), Fit.Width, 2.6f),
    };

    // Small set dressing modelled in Blender (Assets/@Map/Shrine/Custom). Candles and planks sit on whatever
    // surface is below their x/z; cobwebs are placed at an exact height. Lit candles get a small light.
    private struct Detail
    {
        public string Model;
        public Vector3 Position;
        public float Yaw;
        public bool OnSurface;
        public bool Lit;
        public Vector3 Tilt;

        public Detail(string model, Vector3 position, float yaw, bool onSurface, bool lit = false, Vector3 tilt = default)
        {
            Model = model;
            Position = position;
            Yaw = yaw;
            OnSurface = onSurface;
            Lit = lit;
            Tilt = tilt;
        }
    }

    private const float BeamUnderside = 7.33f;
    private const float CeilingCorner = 8.5f;

    private static readonly Detail[] Details =
    {
        new Detail("SM_CandleCluster_B", new Vector3(-0.8f, 0f, 12.2f), 20f, true, true),
        new Detail("SM_CandleCluster_A", new Vector3(0.8f, 0f, 12.15f), 140f, true, true),
        new Detail("SM_CandleCluster_C", new Vector3(-5.6f, 0f, 15f), 60f, true, true),
        new Detail("SM_CandleCluster_A", new Vector3(5.8f, 0f, 15.1f), 250f, true, true),
        new Detail("SM_CandleCluster_B", new Vector3(-11.8f, 0f, -3f), 0f, true),
        new Detail("SM_CandleCluster_A", new Vector3(11.9f, 0f, 4f), 90f, true),
        new Detail("SM_CandleCluster_B", new Vector3(-11.8f, 0f, 8.2f), 200f, true),
        new Detail("SM_CandleCluster_C", new Vector3(-11.2f, 0f, -17.4f), 300f, true),
        new Detail("SM_CandleCluster_A", new Vector3(11.4f, 0f, -17.2f), 30f, true),
        new Detail("SM_CandleCluster_B", new Vector3(-9.9f, 0f, 2.4f), 120f, true),
        new Detail("SM_BrokenPlanks_A", new Vector3(-9.6f, 0f, -2.6f), 35f, true),
        new Detail("SM_BrokenPlanks_B", new Vector3(9.6f, 0f, -18.2f), 160f, true),
        // Corner webs fan out along -X and -Z, so the yaw picks the ceiling corner they fill.
        new Detail("SM_Cobweb_Corner", new Vector3(13.9f, CeilingCorner, 19.9f), 0f, false),
        new Detail("SM_Cobweb_Corner", new Vector3(13.9f, CeilingCorner, -19.9f), 90f, false),
        new Detail("SM_Cobweb_Corner", new Vector3(-13.9f, CeilingCorner, -19.9f), 180f, false),
        new Detail("SM_Cobweb_Corner", new Vector3(-13.9f, CeilingCorner, 19.9f), 270f, false),
        // Hanging webs are turned upright and drape below a beam.
        new Detail("SM_Cobweb_Hang", new Vector3(-6.5f, BeamUnderside, 15f), 0f, false, false, new Vector3(-90f, 0f, 0f)),
        new Detail("SM_Cobweb_Hang", new Vector3(6.8f, BeamUnderside, -15f), 180f, false, false, new Vector3(-90f, 0f, 0f)),
        new Detail("SM_Cobweb_Hang", new Vector3(9f, BeamUnderside - 0.05f, 6.3f), 90f, false, false, new Vector3(-90f, 0f, 0f)),
        new Detail("SM_Cobweb_Hang", new Vector3(-9f, BeamUnderside - 0.05f, -8.7f), 270f, false, false, new Vector3(-90f, 0f, 0f)),
    };

    // The webs are modelled about 1 m across; scaled up so they read from the floor.
    private static readonly Dictionary<string, float> DetailScale = new Dictionary<string, float>
    {
        { "SM_Cobweb_Corner", 2.2f },
        { "SM_Cobweb_Hang", 1.6f },
    };

    private const int ScatteredTalismans = 18;

    [MenuItem("ProjectJ/Shrine/Dress Interior With VARCO Props")]
    public static void Dress()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != ArenaScenePath)
        {
            scene = EditorSceneManager.OpenScene(ArenaScenePath, OpenSceneMode.Single);
        }

        GameObject interior = GameObject.Find("ShrineInterior");
        Transform placeholders = interior.transform.Find("Placeholders");
        Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>();

        // Collect pivots first: removing Temp children while walking the hierarchy would leave dead entries.
        List<Transform> pivots = new List<Transform>();
        foreach (Transform t in placeholders.GetComponentsInChildren<Transform>(true))
        {
            // Stand-in parts can also carry a PH_ name (e.g. PH_StoneLantern_1_Stone); only real pivots count.
            if (t.name.StartsWith("PH_") && t.parent.name != "Temp")
            {
                pivots.Add(t);
            }
        }

        foreach (Transform pivot in pivots)
        {
            Rule rule = System.Array.Find(Rules, r => pivot.name.StartsWith(r.Prefix));
            if (rule == null)
            {
                continue;
            }

            Clear(pivot);
            Transform temp = pivot.Find("Temp");
            if (temp != null)
            {
                Object.DestroyImmediate(temp.gameObject);
            }

            GameObject instance = Place(pivot, Prefab(rule.Model, prefabs), rule.Fit, rule.Size, rule.Collider);
            if (rule.Hang == Hang.TopAtPivot)
            {
                instance.transform.position += Vector3.down * WorldBounds(instance).size.y;
            }
            else if (rule.Hang == Hang.CenterAt)
            {
                Bounds b = WorldBounds(instance);
                instance.transform.position += Vector3.up * (rule.HangValue - b.center.y);
                AddCord(pivot, b.size.y * 0.5f + rule.HangValue, pivot.position.y);
            }
        }

        Transform ruins = placeholders.Find("Ruins");
        if (ruins != null)
        {
            Object.DestroyImmediate(ruins.gameObject);
        }
        ruins = new GameObject("Ruins").transform;
        ruins.SetParent(placeholders, false);
        foreach (Ruin ruin in Ruins)
        {
            Transform pivot = new GameObject(ruin.Name).transform;
            pivot.SetParent(ruins, false);
            pivot.SetPositionAndRotation(ruin.Position, Quaternion.Euler(ruin.Euler));
            Place(pivot, Prefab(ruin.Model, prefabs), ruin.Fit, ruin.Size, true);
        }

        AddBrazierFires(pivots);
        PlaceDetails(placeholders);
        MarkStatic(interior.transform);

        NavMeshSurface surface = interior.GetComponent<NavMeshSurface>();
        if (surface != null)
        {
            surface.BuildNavMesh();
            string navPath = "Assets/Scenes/BossArena/NavMesh-BossArena.asset";
            AssetDatabase.DeleteAsset(navPath);
            AssetDatabase.CreateAsset(surface.navMeshData, navPath);
        }

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[ShrineDressing] Interior dressed with VARCO props.");
    }

    // The fire-pit model is an empty bowl; drop the village's fire and smoke particles into it.
    private static void AddBrazierFires(List<Transform> pivots)
    {
        GameObject fire = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/@Map/Shrine/Custom/Prefabs/PF_BrazierFire.prefab");
        foreach (Transform pivot in pivots)
        {
            if (!pivot.name.StartsWith("PH_Brazier"))
            {
                continue;
            }

            Bounds b = WorldBounds(pivot.Find(DressedName).gameObject);
            GameObject fx = (GameObject)PrefabUtility.InstantiatePrefab(fire, pivot.gameObject.scene);
            fx.name = "Fire";
            fx.transform.SetParent(pivot.Find(DressedName), true);
            fx.transform.SetPositionAndRotation(new Vector3(b.center.x, b.max.y - 0.08f, b.center.z), Quaternion.identity);
            fx.transform.localScale = Vector3.one * 1.25f / pivot.Find(DressedName).lossyScale.x;
        }
    }

    private static void PlaceDetails(Transform placeholders)
    {
        Transform old = placeholders.Find("Details");
        if (old != null)
        {
            Object.DestroyImmediate(old.gameObject);
        }
        Transform root = new GameObject("Details").transform;
        root.SetParent(placeholders, false);
        Physics.SyncTransforms();

        foreach (Detail d in Details)
        {
            GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/@Map/Shrine/Custom/Models/" + d.Model + ".fbx");
            GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(model, root.gameObject.scene);
            go.transform.SetParent(root, false);
            Vector3 p = d.Position;
            if (d.OnSurface)
            {
                p.y = SurfaceY(p.x, p.z);
            }
            go.transform.SetPositionAndRotation(p, Quaternion.Euler(0f, d.Yaw, 0f) * Quaternion.Euler(d.Tilt));
            if (DetailScale.TryGetValue(d.Model, out float scale))
            {
                go.transform.localScale = Vector3.one * scale;
            }
            if (d.Model.StartsWith("SM_Cobweb"))
            {
                // Faint transparent strands: a shadow would only add a shadow-pass draw.
                foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
                {
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }

            if (d.Lit)
            {
                GameObject light = new GameObject("CandleLight");
                light.transform.SetParent(go.transform, false);
                light.transform.position = p + Vector3.up * (WorldBounds(go).size.y + 0.15f);
                Light l = light.AddComponent<Light>();
                l.type = LightType.Point;
                l.color = new Color(1f, 0.62f, 0.35f);
                l.intensity = 1.2f;
                l.range = 3.5f;
                SerializedObject so = new SerializedObject(light.AddComponent<LightFlicker>());
                so.FindProperty("noiseAmount").floatValue = 0.4f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        // Talismans torn down and scattered over the aisles, the dais front and the entrance.
        GameObject bujeok = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/@Map/Village/Models/SM_Bujeok.fbx");
        System.Random rng = new System.Random(4);
        Rect[] areas = { new Rect(-13.5f, -18f, 3.5f, 32f), new Rect(10f, -18f, 3.5f, 32f), new Rect(-6f, 12.6f, 12f, 1.2f), new Rect(-5f, -19.5f, 10f, 2.5f) };
        for (int i = 0; i < ScatteredTalismans; i++)
        {
            Rect a = areas[i % areas.Length];
            float x = a.x + (float)rng.NextDouble() * a.width;
            float z = a.y + (float)rng.NextDouble() * a.height;
            GameObject t = (GameObject)PrefabUtility.InstantiatePrefab(bujeok, root.gameObject.scene);
            t.transform.SetParent(root, false);
            t.transform.SetPositionAndRotation(new Vector3(x, SurfaceY(x, z) + 0.012f, z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f) * Quaternion.Euler(90f, 0f, 0f));
            t.transform.localScale = Vector3.one * 2.4f;
        }
    }

    // Static batching for the set: everything under root that renders a mesh and never moves.
    // Particles and anything that follows a target are left dynamic.
    public static void MarkStatic(Transform root)
    {
        foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            GameObject go = r.gameObject;
            if (go.GetComponentInParent<ParticleSystem>(true) != null || go.GetComponentInParent<FollowTarget>(true) != null)
            {
                continue;
            }
            StaticEditorFlags flags = GameObjectUtility.GetStaticEditorFlags(go);
            GameObjectUtility.SetStaticEditorFlags(go, flags | StaticEditorFlags.BatchingStatic);
        }
    }

    private static float SurfaceY(float x, float z)
    {
        return Physics.Raycast(new Vector3(x, 6f, z), Vector3.down, out RaycastHit hit, 10f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : 0f;
    }

    private static void Clear(Transform pivot)
    {
        for (int i = pivot.childCount - 1; i >= 0; i--)
        {
            Transform child = pivot.GetChild(i);
            if (child.name == DressedName || child.name == "Cord")
            {
                Object.DestroyImmediate(child.gameObject);
            }
        }
    }

    private static GameObject Place(Transform pivot, GameObject prefab, Fit fit, float size, bool collider)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pivot.gameObject.scene);
        go.name = DressedName;
        go.transform.SetParent(pivot, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;

        // Prefab bounds are measured at scale 1 with the pivot at the bottom center.
        Bounds b = LocalBounds(prefab);
        float current = fit == Fit.Height ? b.size.y : Mathf.Max(b.size.x, b.size.z);
        go.transform.localScale = Vector3.one * (size / Mathf.Max(current, 0.001f));

        if (collider)
        {
            BoxCollider box = go.AddComponent<BoxCollider>();
            box.center = b.center;
            box.size = b.size;
        }
        return go;
    }

    private static void AddCord(Transform pivot, float bottomY, float topY)
    {
        GameObject cord = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.DestroyImmediate(cord.GetComponent<Collider>());
        cord.name = "Cord";
        cord.transform.SetParent(pivot, false);
        float length = Mathf.Max(0.05f, topY - bottomY);
        cord.transform.position = new Vector3(pivot.position.x, bottomY + length * 0.5f, pivot.position.z);
        cord.transform.localScale = new Vector3(0.02f, length * 0.5f, 0.02f);
        cord.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/@Map/Village/Materials/M_FadedBlack.mat");
    }

    // One material and one prefab per model. The prefab root sits at the model's bottom center.
    private static GameObject Prefab(string model, Dictionary<string, GameObject> cache)
    {
        if (cache.TryGetValue(model, out GameObject cached))
        {
            return cached;
        }

        foreach (string dir in new[] { Root + "Materials", Root + "Prefabs" })
        {
            if (!AssetDatabase.IsValidFolder(dir))
            {
                AssetDatabase.CreateFolder(Root.TrimEnd('/'), dir.Substring(Root.Length));
            }
        }

        string texDir = Root + "Textures/" + model + "/";
        SetNormalMap(texDir + "normal.png");
        string matPath = Root + "Materials/M_VC_" + model + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (mat == null)
        {
            mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(mat, matPath);
        }
        mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "base_color.png"));
        mat.SetColor("_BaseColor", Color.white);
        mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texDir + "normal.png"));
        mat.SetFloat("_BumpScale", 1f);
        mat.EnableKeyword("_NORMALMAP");
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Smoothness", 0.18f);
        EditorUtility.SetDirty(mat);

        GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "Models/VC_" + model + ".fbx");
        GameObject root = new GameObject("PF_VC_" + model);
        GameObject mesh = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        mesh.transform.SetParent(root.transform, false);
        foreach (Renderer r in mesh.GetComponentsInChildren<Renderer>())
        {
            r.sharedMaterials = new[] { mat };
        }
        Bounds b = WorldBounds(mesh);
        mesh.transform.localPosition = new Vector3(-b.center.x, -b.min.y, -b.center.z);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, Root + "Prefabs/PF_VC_" + model + ".prefab");
        Object.DestroyImmediate(root);
        cache[model] = prefab;
        return prefab;
    }

    private static void SetNormalMap(string path)
    {
        TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null && importer.textureType != TextureImporterType.NormalMap)
        {
            importer.textureType = TextureImporterType.NormalMap;
            importer.SaveAndReimport();
        }
    }

    private static Bounds WorldBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        Bounds b = renderers[0].bounds;
        foreach (Renderer r in renderers)
        {
            b.Encapsulate(r.bounds);
        }
        return b;
    }

    private static Bounds LocalBounds(GameObject prefab)
    {
        bool any = false;
        Bounds b = new Bounds();
        foreach (MeshFilter mf in prefab.GetComponentsInChildren<MeshFilter>())
        {
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) != 0 ? 1f : -1f, (i & 2) != 0 ? 1f : -1f, (i & 4) != 0 ? 1f : -1f));
                Vector3 p = prefab.transform.InverseTransformPoint(mf.transform.TransformPoint(corner));
                if (!any) { b = new Bounds(p, Vector3.zero); any = true; }
                else b.Encapsulate(p);
            }
        }
        return b;
    }
}
