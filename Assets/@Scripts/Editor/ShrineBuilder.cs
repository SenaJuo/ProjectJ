using System.Collections.Generic;
using System.Text.RegularExpressions;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Builds the hilltop shrine at the north end of AbandonedVillage (terrain cut, stairs, collapsed shrine)
// and the BossArena scene its doorway leads into: the shrine's interior hall, dressed with PH_* placeholder props.
// Re-running a menu item rebuilds what it made.
public static class ShrineBuilder
{
    private const string VillageScenePath = "Assets/Scenes/AbandonedVillage.unity";
    private const string ArenaScenePath = "Assets/Scenes/BossArena.unity";
    private const string VillageMatDir = "Assets/@Map/Village/Materials/";
    private const string VillageModelDir = "Assets/@Map/Village/Models/";
    private const string ShrineDir = "Assets/@Map/Shrine/";
    private const string HillRootName = "ShrineHill";
    private const string NorthTerrainName = "Terrain_VillageNorth";

    // Stairs: two flights of 24 steps (0.25 rise, 0.3 tread) with a landing between, up to a plateau at y=12.
    private const float Rise = 0.25f;
    private const float Tread = 0.3f;
    private const int StepsPerFlight = 24;
    private const float StairHalfWidth = 2f;
    private const float Flight1Z = 33.5f;
    private const float LandingLength = 2.5f;
    private const float FlightRun = StepsPerFlight * Tread;
    private const float FlightRise = StepsPerFlight * Rise;
    private const float Flight2Z = Flight1Z + FlightRun + LandingLength;
    private const float PlateauZ = Flight2Z + FlightRun;
    private const float PlateauY = FlightRise * 2f;

    // Shrine: stone platform with a 3-bay gabled hall; the center front bay has collapsed.
    private const float PlatformFrontZ = 58.5f;
    private const float PlatformStepsZ = PlatformFrontZ - 4 * Tread;
    private const float FloorY = PlateauY + 1f;
    private const float HallFrontZ = 60f;
    private const float HallBackZ = 66f;
    private const float HallCenterZ = (HallFrontZ + HallBackZ) * 0.5f;
    private const float HallHalfWidth = 5f;
    private const float PillarTopY = FloorY + 3f;
    private const float PillarRadius = 0.17f;

    private static Terrain villageTerrain;
    private static Terrain northTerrain;

    // ------------------------------------------------------------------ village

    [MenuItem("ProjectJ/Shrine/Build Village Shrine")]
    public static void BuildVillageShrine()
    {
        Scene scene = SceneManager.GetActiveScene();
        if (scene.path != VillageScenePath)
        {
            Debug.LogError("[ShrineBuilder] Open " + VillageScenePath + " first.");
            return;
        }

        EnsureFolders();
        string meshDir = ShrineDir + "Meshes/Village/";

        GameObject village = GameObject.Find("Village");
        villageTerrain = GameObject.Find("Terrain_Village").GetComponent<Terrain>();
        northTerrain = EnsureNorthTerrain(villageTerrain);
        ShapeTerrains();

        Transform old = village.transform.Find(HillRootName);
        if (old != null)
        {
            Object.DestroyImmediate(old.gameObject);
        }

        GameObject root = new GameObject(HillRootName);
        root.transform.SetParent(village.transform, false);

        BuildStairs(root.transform, meshDir);
        BuildPlateau(root.transform, meshDir);
        BuildShrine(root.transform, meshDir);
        BuildLanterns(root.transform, meshDir);

        GameObject boundary = new GameObject("NorthBoundary");
        boundary.transform.SetParent(root.transform, false);
        boundary.transform.position = new Vector3(0f, 20f, 72.5f);
        boundary.AddComponent<BoxCollider>().size = new Vector3(140f, 50f, 1f);
        ShrineDressing.MarkStatic(root.transform);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[ShrineBuilder] Village shrine built.");
    }

    private static Terrain EnsureNorthTerrain(Terrain village)
    {
        GameObject existing = GameObject.Find(NorthTerrainName);
        if (existing != null)
        {
            return existing.GetComponent<Terrain>();
        }

        TerrainData src = village.terrainData;
        TerrainData data = new TerrainData();
        data.heightmapResolution = src.heightmapResolution;
        data.alphamapResolution = src.alphamapResolution;
        data.baseMapResolution = src.baseMapResolution;
        data.size = src.size;
        data.terrainLayers = src.terrainLayers;

        string path = ShrineDir + "Terrain/TD_VillageNorth.asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(data, path);

        GameObject go = Terrain.CreateTerrainGameObject(data);
        go.name = NorthTerrainName;
        go.transform.SetParent(village.transform.parent, true);
        go.transform.position = village.transform.position + new Vector3(0f, 0f, src.size.z);

        Terrain terrain = go.GetComponent<Terrain>();
        terrain.materialTemplate = village.materialTemplate;
        terrain.heightmapPixelError = village.heightmapPixelError;
        terrain.basemapDistance = village.basemapDistance;
        terrain.drawInstanced = village.drawInstanced;
        terrain.groupingID = village.groupingID;
        terrain.allowAutoConnect = true;
        village.allowAutoConnect = true;
        return terrain;
    }

    private static void ShapeTerrains()
    {
        // Always shape from the untouched heightmap so re-running gives the same result.
        string backupPath = ShrineDir + "Terrain/TD_Village_BeforeShrine.asset";
        if (AssetDatabase.LoadAssetAtPath<TerrainData>(backupPath) == null)
        {
            AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(villageTerrain.terrainData), backupPath);
        }
        TerrainData original = AssetDatabase.LoadAssetAtPath<TerrainData>(backupPath);

        TerrainData vd = villageTerrain.terrainData;
        TerrainData nd = northTerrain.terrainData;
        int res = vd.heightmapResolution;
        Vector3 size = vd.size;
        Vector3 vp = villageTerrain.transform.position;
        Vector3 np = northTerrain.transform.position;

        float[,] src = original.GetHeights(0, 0, res, res);
        float[,] vh = new float[res, res];
        float[,] nh = new float[res, res];
        for (int z = 0; z < res; z++)
        {
            for (int x = 0; x < res; x++)
            {
                float u = x / (float)(res - 1);
                float v = z / (float)(res - 1);
                float wx = vp.x + u * size.x;

                float wz = vp.z + v * size.z;
                float h = vp.y + src[z, x] * size.y;
                vh[z, x] = Mathf.Clamp01((ShapeHeight(wx, wz, h) - vp.y) / size.y);

                // North tile continues the village's original edge row, then climbs into a ridge.
                float nz = np.z + v * size.z;
                float edge = vp.y + src[res - 1, x] * size.y;
                float mountain = MountainHeight(wx, nz, edge, np.z);
                nh[z, x] = Mathf.Clamp01((ShapeHeight(wx, nz, mountain) - np.y) / size.y);
            }
        }
        vd.SetHeights(0, 0, vh);
        nd.SetHeights(0, 0, nh);

        PaintTerrain(original, vd, vp, size, false);
        PaintTerrain(null, nd, np, size, true);
        EditorUtility.SetDirty(vd);
        EditorUtility.SetDirty(nd);
    }

    private static float MountainHeight(float x, float z, float edge, float edgeZ)
    {
        float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((z - edgeZ) / 30f));
        float ridge = 23f + 7f * Mathf.PerlinNoise(x * 0.025f + 11f, z * 0.025f + 3f)
                    + 3f * Mathf.PerlinNoise(x * 0.09f + 5f, z * 0.09f + 9f);
        return Mathf.Lerp(edge, ridge, t);
    }

    private static float StairProfile(float z)
    {
        if (z <= Flight1Z) return 0f;
        if (z <= Flight1Z + FlightRun) return (z - Flight1Z) / Tread * Rise;
        if (z <= Flight2Z) return FlightRise;
        if (z <= PlateauZ) return FlightRise + (z - Flight2Z) / Tread * Rise;
        return PlateauY;
    }

    private static float StairMask(float x, float z)
    {
        float mx = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Mathf.Abs(x) - 3.2f) / 5f));
        float low = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(Flight1Z - 0.5f, Flight1Z + 0.5f, z));
        float high = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(PlateauZ, PlateauZ + 5f, z));
        return mx * low * high;
    }

    private static float RectMask(float x, float z, float x0, float x1, float z0, float z1, float falloff)
    {
        float dx = Mathf.Max(x0 - x, 0f, x - x1);
        float dz = Mathf.Max(z0 - z, 0f, z - z1);
        return 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(Mathf.Sqrt(dx * dx + dz * dz) / falloff));
    }

    private static float PlateauMask(float x, float z)
    {
        return RectMask(x, z, -13f, 13f, PlateauZ - 0.5f, 71f, 7f);
    }

    private static float ShapeHeight(float x, float z, float h)
    {
        // Plateau first, then the stair corridor on top so the hill never pokes through the steps.
        h = Mathf.Lerp(h, PlateauY - 0.02f, PlateauMask(x, z));
        h = Mathf.Lerp(h, StairProfile(z) - 0.15f, StairMask(x, z));
        return h;
    }

    private static void PaintTerrain(TerrainData original, TerrainData data, Vector3 pos, Vector3 size, bool north)
    {
        TerrainLayer[] layers = data.terrainLayers;
        int grass = -1, mud = -1, gravel = -1;
        for (int i = 0; i < layers.Length; i++)
        {
            string n = layers[i] != null ? layers[i].name : "";
            if (n.Contains("DeadGrass")) grass = i;
            else if (n.Contains("Mud")) mud = i;
            else if (n.Contains("Gravel")) gravel = i;
        }
        if (grass < 0 || mud < 0 || gravel < 0)
        {
            return;
        }

        int res = data.alphamapResolution;
        float[,,] a = original != null ? original.GetAlphamaps(0, 0, res, res) : new float[res, res, layers.Length];
        float[] w = new float[layers.Length];
        for (int z = 0; z < res; z++)
        {
            for (int x = 0; x < res; x++)
            {
                float wx = pos.x + (x + 0.5f) / res * size.x;
                float wz = pos.z + (z + 0.5f) / res * size.z;

                for (int l = 0; l < w.Length; l++) w[l] = a[z, x, l];
                if (north)
                {
                    float n = Mathf.PerlinNoise(wx * 0.08f, wz * 0.08f);
                    for (int l = 0; l < w.Length; l++) w[l] = 0f;
                    w[grass] = 1f - 0.45f * n;
                    w[mud] = 0.45f * n;
                }

                float mudMask = Mathf.Max(PlateauMask(wx, wz) * 0.55f, StairMask(wx, wz) * 0.8f);
                float gravelMask = RectMask(wx, wz, -7.5f, 7.5f, PlateauZ, 70f, 3f);
                Blend(w, mud, mudMask, 1f, gravel, 0f);
                Blend(w, gravel, gravelMask, 0.7f, mud, 0.3f);

                float sum = 0f;
                for (int l = 0; l < w.Length; l++) sum += w[l];
                for (int l = 0; l < w.Length; l++) a[z, x, l] = sum > 0f ? w[l] / sum : (l == grass ? 1f : 0f);
            }
        }
        data.SetAlphamaps(0, 0, a);
    }

    private static void Blend(float[] w, int a, float mask, float aWeight, int b, float bWeight)
    {
        for (int l = 0; l < w.Length; l++)
        {
            float target = l == a ? aWeight : l == b ? bWeight : 0f;
            w[l] = Mathf.Lerp(w[l], target, mask);
        }
    }

    private static float GroundY(float x, float z)
    {
        Terrain t = z >= northTerrain.transform.position.z ? northTerrain : villageTerrain;
        return t.SampleHeight(new Vector3(x, 0f, z)) + t.transform.position.y;
    }

    private static void BuildStairs(Transform root, string meshDir)
    {
        Transform group = Group(root, "Stairs", new Vector3(0f, 0f, 42f));
        MeshBuilder steps = new MeshBuilder(group.position, 1f);
        MeshBuilder walls = new MeshBuilder(group.position, 1f);
        System.Random rng = new System.Random(7);

        float angle = Mathf.Atan2(Rise, Tread) * Mathf.Rad2Deg;
        float hyp = Mathf.Sqrt(FlightRun * FlightRun + FlightRise * FlightRise);
        Quaternion slope = Quaternion.Euler(-angle, 0f, 0f);
        Vector3 slopeUp = slope * Vector3.up;

        for (int f = 0; f < 2; f++)
        {
            float z0 = f == 0 ? Flight1Z : Flight2Z;
            float y0 = f * FlightRise;
            for (int k = 1; k <= StepsPerFlight; k++)
            {
                float top = y0 + k * Rise + Jitter(rng, 0.012f);
                float zc = z0 + (k - 0.5f) * Tread;
                steps.Box(TRS(new Vector3(Jitter(rng, 0.02f), top - 1.5f, zc), Quaternion.Euler(0f, Jitter(rng, 0.6f), 0f)),
                    new Vector3(StairHalfWidth * 2f, 3f, Tread + 0.01f));
            }

            // Stair line runs through the middle of each riser; ramps and cheek walls follow it.
            float midZ = z0 + FlightRun * 0.5f;
            float lineY = y0 + Rise * 0.5f + FlightRise * 0.5f;
            foreach (float side in new[] { -1f, 1f })
            {
                float x = side * (StairHalfWidth + 0.25f);
                walls.Box(TRS(new Vector3(x, lineY, midZ) - slopeUp * 0.2f, slope), new Vector3(0.5f, 1.6f, hyp + 0.6f));
                walls.Box(T(x, y0 + 0.45f, z0 - 0.15f), new Vector3(0.62f, 0.9f, 0.62f));
                walls.Box(T(x, y0 + FlightRise + 0.45f, z0 + FlightRun + 0.15f), new Vector3(0.62f, 0.9f, 0.62f));
            }
            Ramp(group, "Ramp_Flight" + (f + 1), new Vector3(0f, lineY, midZ), slope, StairHalfWidth * 2f, hyp + 0.3f);
        }

        float landingZ = Flight1Z + FlightRun + LandingLength * 0.5f;
        steps.Box(T(0f, FlightRise - 1.5f, landingZ), new Vector3(StairHalfWidth * 2f + 1f, 3f, LandingLength));
        Ramp(group, "Collider_Landing", new Vector3(0f, FlightRise, landingZ), Quaternion.identity, StairHalfWidth * 2f + 1f, LandingLength);

        Part(group, meshDir, "Stairs_Steps", steps, Mat("M_Granite"), false);
        Part(group, meshDir, "Stairs_CheekWalls", walls, Mat("M_Stone"), true);
    }

    private static void BuildPlateau(Transform root, string meshDir)
    {
        Transform group = Group(root, "Courtyard", new Vector3(0f, PlateauY, 60f));
        MeshBuilder path = new MeshBuilder(group.position, 1f);
        MeshBuilder red = new MeshBuilder(group.position, 1f);
        MeshBuilder gateStone = new MeshBuilder(group.position, 1f);
        System.Random rng = new System.Random(11);

        // Flagstone path from the stair head to the platform steps.
        for (float z = PlateauZ + 0.05f; z < PlatformStepsZ - 0.1f;)
        {
            float depth = Mathf.Min(R(rng, 0.6f, 0.9f), PlatformStepsZ - z);
            for (float x = -1.2f; x < 1.19f;)
            {
                float w = R(rng, 0.6f, 1.1f);
                if (x + w > 1.2f - 0.35f) w = 1.2f - x;
                path.Box(TRS(new Vector3(x + w * 0.5f, PlateauY + Jitter(rng, 0.015f), z + depth * 0.5f), Quaternion.Euler(0f, Jitter(rng, 2f), 0f)),
                    new Vector3(w - 0.04f, 0.12f, depth - 0.04f));
                x += w;
            }
            z += depth;
        }

        const float gateZ = 52.3f;
        RedGate(red, gateStone, TRS(new Vector3(0f, GroundY(0f, gateZ), gateZ), Quaternion.Euler(0f, 0f, 2.5f)), true);

        Part(group, meshDir, "Courtyard_Path", path, Mat("M_Stone"), true);
        Part(group, meshDir, "Courtyard_Gate_Red", red, Mat("M_FadedRed"), true);
        Part(group, meshDir, "Courtyard_Gate_Stone", gateStone, Mat("M_Granite"), true);

        // Old stone wall around the yard, with gaps and toppled sections.
        Transform walls = Group(group, "Wall", group.position);
        PlaceWall(walls, new Vector3(-11f, 0f, 52.6f), new Vector3(-3.2f, 0f, 52.6f), rng);
        PlaceWall(walls, new Vector3(3.2f, 0f, 52.6f), new Vector3(11f, 0f, 52.6f), rng);
        PlaceWall(walls, new Vector3(-11f, 0f, 52.6f), new Vector3(-11f, 0f, 69.5f), rng);
        PlaceWall(walls, new Vector3(11f, 0f, 52.6f), new Vector3(11f, 0f, 69.5f), rng);
        PlaceWall(walls, new Vector3(-11f, 0f, 69.5f), new Vector3(11f, 0f, 69.5f), rng);

        Transform trees = Group(group, "Trees", group.position);
        Vector2[] treeSpots =
        {
            new Vector2(-8.5f, 55.5f), new Vector2(8.8f, 55f), new Vector2(-8.8f, 67.5f), new Vector2(9.2f, 67f),
            new Vector2(-16f, 60f), new Vector2(17f, 63f), new Vector2(-15f, 47f), new Vector2(15.5f, 45.5f),
            new Vector2(-5f, 71.5f), new Vector2(6.5f, 71.8f),
        };
        for (int i = 0; i < treeSpots.Length; i++)
        {
            Vector2 s = treeSpots[i];
            GameObject tree = Instance(trees, i % 2 == 0 ? "SM_Tree_Dead_A" : "SM_Tree_Dead_B",
                new Vector3(s.x, GroundY(s.x, s.y) - 0.1f, s.y), new Vector3(0f, R(rng, 0f, 360f), 0f), R(rng, 0.9f, 1.25f));
            CapsuleCollider trunk = tree.AddComponent<CapsuleCollider>();
            trunk.center = new Vector3(0f, 2f, 0f);
            trunk.radius = 0.3f;
            trunk.height = 4f;
        }
    }

    private static void PlaceWall(Transform parent, Vector3 a, Vector3 b, System.Random rng)
    {
        const float segmentLength = 2.1f;
        Vector3 dir = (b - a).normalized;
        float length = Vector3.Distance(a, b);
        int count = Mathf.Max(1, Mathf.RoundToInt(length / segmentLength));
        float yaw = Quaternion.LookRotation(dir).eulerAngles.y - 90f;
        for (int i = 0; i < count; i++)
        {
            double roll = rng.NextDouble();
            if (roll < 0.12)
            {
                continue;
            }

            Vector3 p = a + dir * ((i + 0.5f) * length / count);
            p.y = GroundY(p.x, p.z) - 0.05f;
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            bool fallen = roll < 0.2;
            if (fallen)
            {
                rot *= Quaternion.Euler((rng.NextDouble() < 0.5 ? -1f : 1f) * 82f, 0f, 0f);
                p.y += 0.3f;
            }
            else
            {
                rot *= Quaternion.Euler(Jitter(rng, 2f), 0f, Jitter(rng, 1.5f));
            }

            GameObject seg = Instance(parent, "SM_Wall_StoneTile", p, rot.eulerAngles, 1f);
            seg.transform.localScale = new Vector3(length / count / segmentLength, 1f, 1f);
            AddFittedBoxCollider(seg);
        }
    }

    private static void BuildShrine(Transform root, string meshDir)
    {
        Vector3 origin = new Vector3(0f, FloorY, HallCenterZ);
        Transform group = Group(root, "Shrine", origin);
        MeshBuilder stone = new MeshBuilder(origin, 1f);
        MeshBuilder steps = new MeshBuilder(origin, 1f);
        MeshBuilder pillars = new MeshBuilder(origin, 1f);
        MeshBuilder wood = new MeshBuilder(origin, 1f);
        MeshBuilder paper = new MeshBuilder(origin, 1f);
        MeshBuilder plaster = new MeshBuilder(origin, 1f);
        MeshBuilder roofTiles = new MeshBuilder(origin, 1f);
        MeshBuilder roofWood = new MeshBuilder(origin, 1f);
        MeshBuilder debris = new MeshBuilder(origin, 1f);
        MeshBuilder bone = new MeshBuilder(origin, 1f);
        System.Random rng = new System.Random(23);

        // Platform with coping stones and front steps.
        stone.Box(T(0f, FloorY - 1.075f, HallCenterZ), new Vector3(13f, 1.85f, 9f));
        stone.Box(T(0f, FloorY - 0.075f, HallCenterZ), new Vector3(13.3f, 0.15f, 9.3f));
        for (int k = 1; k <= 4; k++)
        {
            steps.Box(T(0f, PlateauY + k * Rise - 0.75f, PlatformStepsZ + (k - 0.5f) * Tread), new Vector3(3f, 1.5f, Tread + 0.01f));
        }
        float angle = Mathf.Atan2(Rise, Tread) * Mathf.Rad2Deg;
        Quaternion slope = Quaternion.Euler(-angle, 0f, 0f);
        Vector3 stepsMid = new Vector3(0f, PlateauY + Rise * 0.5f + 0.5f, PlatformStepsZ + 0.6f);
        float stepsHyp = Mathf.Sqrt(1.2f * 1.2f + 1f);
        foreach (float side in new[] { -1f, 1f })
        {
            stone.Box(TRS(stepsMid + new Vector3(side * 1.65f, 0f, 0f) - (slope * Vector3.up) * 0.15f, slope), new Vector3(0.3f, 0.9f, stepsHyp + 0.2f));
        }
        Ramp(group, "Ramp_PlatformSteps", stepsMid, slope, 3f, stepsHyp + 0.3f);

        // Pillars on base stones. The right-hand pillar of the doorway has been knocked askew.
        float[] xs = { -HallHalfWidth, -HallHalfWidth / 3f, HallHalfWidth / 3f, HallHalfWidth };
        List<Vector3> pillarSpots = new List<Vector3>();
        foreach (float x in xs)
        {
            pillarSpots.Add(new Vector3(x, 0f, HallFrontZ));
            pillarSpots.Add(new Vector3(x, 0f, HallBackZ));
        }
        pillarSpots.Add(new Vector3(-HallHalfWidth, 0f, HallCenterZ));
        pillarSpots.Add(new Vector3(HallHalfWidth, 0f, HallCenterZ));
        foreach (Vector3 p in pillarSpots)
        {
            stone.Box(T(p.x, FloorY + 0.09f, p.z), new Vector3(0.55f, 0.18f, 0.55f));
            bool leaning = Mathf.Approximately(p.x, xs[2]) && Mathf.Approximately(p.z, HallFrontZ);
            Quaternion tilt = leaning ? Quaternion.Euler(-4f, 0f, -6f) : Quaternion.identity;
            pillars.Cylinder(TRS(new Vector3(p.x, FloorY + 0.18f, p.z), tilt), PillarRadius, PillarTopY - FloorY - 0.18f, 12, true);
        }

        // Beams. The front beam over the doorway has dropped (added with the debris below).
        float beamY = PillarTopY - 0.12f;
        Vector3 beamSize = new Vector3(0.26f, 0.35f, 0.26f);
        float sideSpan = HallHalfWidth + 0.3f - xs[2];
        wood.Box(T(-(xs[2] + sideSpan * 0.5f), beamY, HallFrontZ), new Vector3(sideSpan, beamSize.y, beamSize.z));
        wood.Box(T(xs[2] + sideSpan * 0.5f, beamY, HallFrontZ), new Vector3(sideSpan, beamSize.y, beamSize.z));
        wood.Box(T(0f, beamY, HallBackZ), new Vector3(HallHalfWidth * 2f + 0.6f, beamSize.y, beamSize.z));
        foreach (float side in new[] { -1f, 1f })
        {
            wood.Box(T(side * HallHalfWidth, beamY, HallCenterZ), new Vector3(beamSize.x, beamSize.y, HallBackZ - HallFrontZ + 0.6f));
        }

        // Side and back walls: plaster infill framed by sill, middle and top rails.
        foreach (float side in new[] { -1f, 1f })
        {
            WallBay(plaster, wood, new Vector3(side * HallHalfWidth, 0f, HallFrontZ), new Vector3(side * HallHalfWidth, 0f, HallCenterZ));
            WallBay(plaster, wood, new Vector3(side * HallHalfWidth, 0f, HallCenterZ), new Vector3(side * HallHalfWidth, 0f, HallBackZ));
        }
        for (int i = 0; i < 3; i++)
        {
            WallBay(plaster, wood, new Vector3(xs[i], 0f, HallBackZ), new Vector3(xs[i + 1], 0f, HallBackZ));
        }

        // Front side bays keep their lattice doors.
        for (int bay = 0; bay < 3; bay += 2)
        {
            float x0 = xs[bay] + PillarRadius, x1 = xs[bay + 1] - PillarRadius;
            float len = x1 - x0, cx = (x0 + x1) * 0.5f;
            wood.Box(T(cx, FloorY + 0.11f, HallFrontZ), new Vector3(len, 0.22f, 0.24f));
            wood.Box(T(cx, FloorY + 2.35f, HallFrontZ), new Vector3(len, 0.1f, 0.2f));
            plaster.Box(T(cx, FloorY + 2.55f, HallFrontZ), new Vector3(len, 0.3f, 0.14f));
            float doorW = len * 0.5f;
            for (int d = 0; d < 2; d++)
            {
                bool askew = bay == 2 && d == 1;
                Matrix4x4 m = TRS(new Vector3(x0 + doorW * (d + 0.5f), FloorY + 0.22f, HallFrontZ), askew ? Quaternion.Euler(0f, 8f, 3f) : Quaternion.identity);
                DoorPanel(wood, paper, m, doorW - 0.01f, 2.08f);
            }
        }

        // ---- The collapsed entrance (center bay) ----
        float cx0 = xs[1] + PillarRadius;
        wood.Box(T(cx0 + 0.06f, FloorY + 1.15f, HallFrontZ), new Vector3(0.12f, 2.3f, 0.16f));
        wood.Box(T(cx0 + 0.6f, FloorY + 0.11f, HallFrontZ), new Vector3(1.2f, 0.22f, 0.24f));
        wood.Box(TRS(new Vector3(0.95f, FloorY + 0.07f, 59.05f), Quaternion.Euler(0f, 32f, 0f)), new Vector3(0.9f, 0.14f, 0.2f));

        // One door fell flat across the threshold, the other leans against the tilted pillar,
        // and the lintel dropped across the opening, leaving a gap on the left to squeeze through.
        // The flat door must not overhang the platform edge or it becomes a ledge over the steps.
        DoorPanel(wood, paper, TRS(new Vector3(0.1f, FloorY + 0.04f, 60.7f), Quaternion.Euler(-90f, 8f, 0f)), 1.45f, 2.05f);
        DoorPanel(wood, paper, TRS(new Vector3(1.05f, FloorY, 59.25f), Quaternion.Euler(16f, -62f, 5f)), 1.45f, 2.05f);
        Vector3 lintelA = new Vector3(-1.6f, beamY, HallFrontZ);
        Vector3 lintelB = new Vector3(1.35f, FloorY + 0.6f, 59.45f);
        wood.Box(TRS((lintelA + lintelB) * 0.5f, Quaternion.LookRotation(lintelB - lintelA)), new Vector3(0.26f, 0.35f, Vector3.Distance(lintelA, lintelB) + 0.15f));

        // Fallen roof tiles and two broken roof sections.
        for (int i = 0; i < 55; i++)
        {
            float x = Jitter(rng, 2.8f);
            float z = R(rng, 57f, 60f);
            debris.Box(TRS(new Vector3(x, SurfaceY(x, z) + 0.03f, z), Quaternion.Euler(Jitter(rng, 12f), R(rng, 0f, 360f), Jitter(rng, 12f))),
                new Vector3(0.28f, 0.045f, 0.33f));
        }
        for (int i = 0; i < 16; i++)
        {
            Vector3 p = new Vector3(-2.3f + Jitter(rng, 0.45f), FloorY + 0.03f + i * 0.035f, 59.2f + Jitter(rng, 0.35f));
            debris.Box(TRS(p, Quaternion.Euler(Jitter(rng, 20f), R(rng, 0f, 360f), Jitter(rng, 20f))), new Vector3(0.28f, 0.045f, 0.33f));
        }
        RoofChunk(debris, roofWood, TRS(new Vector3(-2.75f, FloorY + 0.45f, 59.3f), Quaternion.Euler(32f, 12f, -8f)));
        RoofChunk(debris, roofWood, TRS(new Vector3(2.4f, PlateauY + 0.25f, 57.6f), Quaternion.Euler(-18f, -25f, 10f)));

        // Roof, with the front eave sagging over the broken doorway.
        BuildGableRoof(roofTiles, roofWood, plaster);
        wood.Box(T(0f, PillarTopY + 0.1f, 63.25f), new Vector3(HallHalfWidth * 2f - 0.3f, 0.1f, 5.3f));

        // Interior: floorboards and an ancestral altar with a memorial tablet.
        wood.Box(T(0f, FloorY + 0.025f, HallCenterZ), new Vector3(HallHalfWidth * 2f - 0.4f, 0.05f, HallBackZ - HallFrontZ - 0.4f));
        wood.Box(T(0f, FloorY + 0.85f, 65.3f), new Vector3(2.2f, 0.08f, 0.7f));
        foreach (Vector2 leg in new[] { new Vector2(-1f, 65.05f), new Vector2(1f, 65.05f), new Vector2(-1f, 65.55f), new Vector2(1f, 65.55f) })
        {
            wood.Box(T(leg.x, FloorY + 0.43f, leg.y), new Vector3(0.08f, 0.8f, 0.08f));
        }
        bone.Box(T(0f, FloorY + 1.2f, 65.35f), new Vector3(0.22f, 0.62f, 0.06f));
        bone.Box(T(0f, FloorY + 0.93f, 65.35f), new Vector3(0.36f, 0.08f, 0.16f));

        Part(group, meshDir, "Shrine_Platform", stone, Mat("M_Granite"), true);
        Part(group, meshDir, "Shrine_Steps", steps, Mat("M_Granite"), false);
        Part(group, meshDir, "Shrine_Pillars", pillars, Mat("M_FadedRed"), true);
        Part(group, meshDir, "Shrine_Wood", wood, Mat("M_DarkWood"), true);
        Part(group, meshDir, "Shrine_Paper", paper, Mat("M_HanjiPaper"), true);
        Part(group, meshDir, "Shrine_Plaster", plaster, Mat("M_Plaster"), true);
        Part(group, meshDir, "Shrine_RoofTiles", roofTiles, Mat("M_Giwa"), false);
        Part(group, meshDir, "Shrine_RoofWood", roofWood, Mat("M_DarkWood"), false);
        Part(group, meshDir, "Shrine_FallenTiles", debris, Mat("M_Giwa"), false);
        Part(group, meshDir, "Shrine_Tablet", bone, Mat("M_BoneWhite"), false);

        // Props from the village kit.
        Transform props = Group(group, "Props", origin);
        Instance(props, "SM_Geumjul", new Vector3(-0.25f, FloorY, 59.55f), new Vector3(0f, 0f, -12f), 0.85f);
        Instance(props, "SM_Rubble", new Vector3(-3.6f, FloorY - 0.02f, 59f), new Vector3(0f, 40f, 0f), 0.4f);
        Vector3[] talismans =
        {
            new Vector3(-HallHalfWidth, 14.6f, HallFrontZ - 0.18f), new Vector3(xs[1], 14.7f, HallFrontZ - 0.18f), new Vector3(HallHalfWidth, 14.5f, HallFrontZ - 0.18f),
            new Vector3(-3.9f, 14.3f, HallFrontZ - 0.05f), new Vector3(-2.7f, 14f, HallFrontZ - 0.05f), new Vector3(2.9f, 14.4f, HallFrontZ - 0.05f), new Vector3(4.1f, 14.1f, HallFrontZ - 0.05f),
        };
        foreach (Vector3 p in talismans)
        {
            Instance(props, "SM_Bujeok", p, new Vector3(0f, 0f, Jitter(rng, 8f)), 2.4f);
        }
        Instance(props, "SM_Bujeok", new Vector3(0.05f, FloorY + 0.085f, 59.7f), new Vector3(90f, 20f, 0f), 2.4f);
        Instance(props, "SM_Bujeok", new Vector3(-0.2f, FloorY + 0.085f, 59.15f), new Vector3(90f, -35f, 0f), 2.4f);

        // Dark interior with a faint red glow, and the trigger that leads to the arena.
        AddLight(group, "Interior_RedGlow", new Vector3(0f, FloorY + 1.6f, 64.2f), new Color(1f, 0.12f, 0.06f), 3.5f, 6f, true, 0.35f);

        GameObject portal = new GameObject("ShrinePortal");
        portal.transform.SetParent(group, false);
        portal.transform.position = new Vector3(0f, FloorY + 1.3f, 61.5f);
        BoxCollider trigger = portal.AddComponent<BoxCollider>();
        trigger.isTrigger = true;
        trigger.size = new Vector3(3.2f, 2.6f, 1.8f);
        portal.AddComponent<ShrinePortal>();
    }

    private static float SurfaceY(float x, float z)
    {
        if (z >= PlatformFrontZ - 0.15f) return FloorY;
        if (z >= PlatformStepsZ && Mathf.Abs(x) < 1.5f) return PlateauY + Mathf.Min(4, Mathf.CeilToInt((z - PlatformStepsZ) / Tread)) * Rise;
        if (Mathf.Abs(x) < 1.2f) return PlateauY + 0.06f;
        return PlateauY;
    }

    private static void WallBay(MeshBuilder plaster, MeshBuilder wood, Vector3 a, Vector3 b)
    {
        Vector3 dir = (b - a).normalized;
        Vector3 p0 = a + dir * PillarRadius, p1 = b - dir * PillarRadius;
        float len = Vector3.Distance(p0, p1);
        Vector3 c = (p0 + p1) * 0.5f;
        Quaternion rot = Quaternion.LookRotation(Vector3.Cross(dir, Vector3.up));
        Matrix4x4 m = TRS(new Vector3(c.x, FloorY, c.z), rot);
        plaster.Box(m * T(0f, 1.475f, 0f), new Vector3(len, 2.45f, 0.14f));
        wood.Box(m * T(0f, 0.125f, 0f), new Vector3(len, 0.25f, 0.2f));
        wood.Box(m * T(0f, 1.375f, 0f), new Vector3(len, 0.15f, 0.19f));
        wood.Box(m * T(0f, 2.625f, 0f), new Vector3(len, 0.15f, 0.19f));
        wood.Box(m * T(0f, 1.475f, 0f), new Vector3(0.1f, 2.45f, 0.19f));
    }

    // Lattice door panel: x centered, y from 0 to h, paper in the z=0 plane.
    private static void DoorPanel(MeshBuilder wood, MeshBuilder paper, Matrix4x4 m, float w, float h)
    {
        const float stile = 0.07f;
        const float panelH = 0.34f;
        paper.Box(m * T(0f, h * 0.5f, 0f), new Vector3(w - 0.06f, h - 0.06f, 0.02f));
        wood.Box(m * T(-w * 0.5f + stile * 0.5f, h * 0.5f, 0f), new Vector3(stile, h, 0.07f));
        wood.Box(m * T(w * 0.5f - stile * 0.5f, h * 0.5f, 0f), new Vector3(stile, h, 0.07f));
        wood.Box(m * T(0f, h - stile * 0.5f, 0f), new Vector3(w, stile, 0.07f));
        wood.Box(m * T(0f, panelH * 0.5f, 0f), new Vector3(w, panelH, 0.06f));
        wood.Box(m * T(0f, panelH + 0.035f, 0f), new Vector3(w, 0.07f, 0.07f));

        float bottom = panelH + 0.07f, top = h - stile, inner = w - 2f * stile;
        int bars = Mathf.Max(3, Mathf.RoundToInt(inner / 0.085f));
        for (int i = 1; i < bars; i++)
        {
            wood.Box(m * T(-inner * 0.5f + inner * i / bars, (bottom + top) * 0.5f, 0f), new Vector3(0.022f, top - bottom, 0.04f));
        }
        foreach (float f in new[] { 0.12f, 0.5f, 0.88f })
        {
            float y = Mathf.Lerp(bottom, top, f);
            for (int b = -1; b <= 1; b++)
            {
                wood.Box(m * T(0f, y + b * 0.05f, 0f), new Vector3(inner, 0.022f, 0.04f));
            }
        }
    }

    private static void RoofChunk(MeshBuilder tiles, MeshBuilder wood, Matrix4x4 m)
    {
        tiles.Box(m * T(0f, 0.05f, 0f), new Vector3(1.3f, 0.1f, 1f));
        wood.Box(m * T(0f, -0.05f, 0f), new Vector3(1.25f, 0.1f, 0.95f));
    }

    private static float RoofProfile(float t)
    {
        return 0.6f * (2f * t - t * t) + 0.4f * t;
    }

    private static void BuildGableRoof(MeshBuilder tiles, MeshBuilder under, MeshBuilder plaster)
    {
        const float ridgeY = PillarTopY + 2.4f;
        const float halfDepth = 4.3f;
        const float drop = 2.5f;
        const float halfLen = HallHalfWidth + 0.9f;
        const float thick = 0.22f;
        const int nx = 28, nt = 12;
        Vector3 down = Vector3.down * thick;

        System.Func<float, float, int, float> roofY = (x, t, s) =>
        {
            float y = ridgeY - drop * RoofProfile(t) + 0.28f * Mathf.Pow(Mathf.Abs(x) / halfLen, 4f) * t * t;
            if (s < 0)
            {
                y -= 0.75f * Mathf.Exp(-(x * x) / (1.5f * 1.5f)) * t * t;
            }
            return y;
        };

        for (int s = -1; s <= 1; s += 2)
        {
            Vector3[,] top = new Vector3[nx + 1, nt + 1];
            float[] arc = new float[nt + 1];
            for (int j = 0; j <= nt; j++)
            {
                float t = j / (float)nt;
                for (int i = 0; i <= nx; i++)
                {
                    float x = Mathf.Lerp(-halfLen, halfLen, i / (float)nx);
                    top[i, j] = new Vector3(x, roofY(x, t, s), HallCenterZ + s * halfDepth * t);
                }
                if (j > 0) arc[j] = arc[j - 1] + Vector3.Distance(top[nx / 2, j], top[nx / 2, j - 1]);
            }

            for (int i = 0; i < nx; i++)
            {
                for (int j = 0; j < nt; j++)
                {
                    Vector2 a = new Vector2(top[i, j].x, arc[j]), b = new Vector2(top[i + 1, j].x, arc[j]);
                    Vector2 c = new Vector2(top[i + 1, j].x, arc[j + 1]), d = new Vector2(top[i, j].x, arc[j + 1]);
                    tiles.Quad(top[i, j], top[i + 1, j], top[i + 1, j + 1], top[i, j + 1], a, b, c, d, Vector3.up);
                    under.Quad(top[i, j] + down, top[i + 1, j] + down, top[i + 1, j + 1] + down, top[i, j + 1] + down, a, b, c, d, Vector3.down);
                }
                Vector2 e0 = new Vector2(top[i, nt].x, 0f), e1 = new Vector2(top[i + 1, nt].x, 0f);
                under.Quad(top[i, nt], top[i + 1, nt], top[i + 1, nt] + down, top[i, nt] + down,
                    e0, e1, e1 + Vector2.down * thick, e0 + Vector2.down * thick, new Vector3(0f, 0f, s));
            }

            for (int j = 0; j < nt; j++)
            {
                foreach (int e in new[] { 0, nx })
                {
                    float sx = e == 0 ? -1f : 1f;
                    Vector2 u0 = new Vector2(arc[j], 0f), u1 = new Vector2(arc[j + 1], 0f);
                    under.Quad(top[e, j], top[e, j + 1], top[e, j + 1] + down, top[e, j] + down,
                        u0, u1, u1 + Vector2.down * thick, u0 + Vector2.down * thick, new Vector3(sx, 0f, 0f));

                    // Barge boards hanging below the gable edge, visible from both sides.
                    Vector3 board = Vector3.down * 0.42f;
                    foreach (float face in new[] { 1f, -1f })
                    {
                        Vector3 o = new Vector3(sx * 0.03f * face, 0f, 0f);
                        under.Quad(top[e, j] + o, top[e, j + 1] + o, top[e, j + 1] + o + board, top[e, j] + o + board,
                            u0, u1, u1 + Vector2.down * 0.42f, u0 + Vector2.down * 0.42f, new Vector3(sx * face, 0f, 0f));
                    }
                }
            }

            // Gable infill between the side beam and the roof underside.
            float tWall = (HallCenterZ - HallFrontZ) / halfDepth;
            float yBottom = PillarTopY + 0.05f;
            foreach (float sx in new[] { -1f, 1f })
            {
                float x = sx * HallHalfWidth;
                for (int j = 0; j < nt; j++)
                {
                    float t0 = tWall * j / nt, t1 = tWall * (j + 1) / nt;
                    float y0 = roofY(x, t0, s) - thick, y1 = roofY(x, t1, s) - thick;
                    if (y0 <= yBottom || y1 <= yBottom) continue;
                    float z0 = HallCenterZ + s * halfDepth * t0, z1 = HallCenterZ + s * halfDepth * t1;
                    foreach (float face in new[] { 1f, -1f })
                    {
                        float fx = x + sx * 0.05f * face;
                        plaster.Quad(new Vector3(fx, yBottom, z0), new Vector3(fx, y0, z0), new Vector3(fx, y1, z1), new Vector3(fx, yBottom, z1),
                            new Vector2(z0, yBottom), new Vector2(z0, y0), new Vector2(z1, y1), new Vector2(z1, yBottom), new Vector3(sx * face, 0f, 0f));
                    }
                }
            }
        }

        // Ridge: tile stack over a lime-plaster band, with upturned ends.
        tiles.Box(T(0f, ridgeY + 0.18f, HallCenterZ), new Vector3(halfLen * 2f + 0.3f, 0.42f, 0.5f));
        plaster.Box(T(0f, ridgeY + 0.02f, HallCenterZ), new Vector3(halfLen * 2f + 0.2f, 0.18f, 0.62f));
        foreach (float sx in new[] { -1f, 1f })
        {
            tiles.Box(TRS(new Vector3(sx * (halfLen + 0.1f), ridgeY + 0.38f, HallCenterZ), Quaternion.Euler(0f, 0f, -sx * 18f)), new Vector3(0.45f, 0.5f, 0.55f));
        }
    }

    private static void BuildLanterns(Transform root, string meshDir)
    {
        Transform group = Group(root, "Lanterns", new Vector3(0f, 6f, 45f));
        MeshBuilder stone = new MeshBuilder(group.position, 1f);
        MeshBuilder glow = new MeshBuilder(group.position, 1f);
        Color warm = new Color(1f, 0.62f, 0.32f);

        Vector2[] lit = { new Vector2(-3f, 32.6f), new Vector2(3f, 32.6f), new Vector2(-3.35f, 42f), new Vector2(3.35f, 42f), new Vector2(-2.3f, 55.4f) };
        for (int i = 0; i < lit.Length; i++)
        {
            Vector3 p = new Vector3(lit[i].x, GroundY(lit[i].x, lit[i].y) - 0.05f, lit[i].y);
            Vector3 lightPos = Lantern(stone, glow, TRS(p, Quaternion.identity), true);
            AddLight(group, "LanternLight_" + i, lightPos, warm, 3f, 7f, true, 0.25f);
        }

        // The other courtyard lantern is dead and leaning.
        Vector3 dead = new Vector3(2.3f, GroundY(2.3f, 55.4f) - 0.1f, 55.4f);
        Lantern(stone, glow, TRS(dead, Quaternion.Euler(4f, 20f, -11f)), false);

        Part(group, meshDir, "Lanterns_Stone", stone, Mat("M_Stone"), true);
        Part(group, meshDir, "Lanterns_Glow", glow, Mat("M_LampGlow_Sodium"), false);
    }

    // ------------------------------------------------------------------ shrine interior (boss arena)

    // Interior hall, 28 x 40 m with the floor at y=0. The player enters at -z; the altar dais is at +z.
    private const float InHalfWidth = 14f;
    private const float InHalfDepth = 20f;
    private const float InCeilingY = 8.6f;
    private const float InBeamY = 7f;
    private const float InPillarX = 9f;
    private static readonly float[] InPillarZ = { -15f, -7.5f, 0f, 7.5f, 15f };
    private const float DaisFrontZ = 13.4f;
    private const float DaisY = 0.75f;

    [MenuItem("ProjectJ/Shrine/Build Boss Arena (Shrine Interior)")]
    public static void BuildArenaScene()
    {
        Scene village = SceneManager.GetActiveScene();
        if (village.path != VillageScenePath)
        {
            Debug.LogError("[ShrineBuilder] Open " + VillageScenePath + " first: the arena copies its player rig.");
            return;
        }

        AssetDatabase.DeleteAsset(ShrineDir + "Meshes/Arena");
        EnsureFolders();
        Scene arena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
        CopyRigInto(arena);
        SceneManager.SetActiveScene(arena);
        try
        {
            BuildInterior(ShrineDir + "Meshes/Arena/");
            EditorSceneManager.SaveScene(arena, ArenaScenePath);
        }
        finally
        {
            SceneManager.SetActiveScene(village);
            EditorSceneManager.CloseScene(arena, true);
        }

        // Environment lighting (ambient probe) only updates on a bake, and a bake covers every loaded scene,
        // so bake the arena on its own and then return to the village.
        EditorSceneManager.SaveScene(village);
        arena = EditorSceneManager.OpenScene(ArenaScenePath, OpenSceneMode.Single);
        string settingsPath = "Assets/Scenes/BossArena/LS_BossArena.lighting";
        LightingSettings lighting = AssetDatabase.LoadAssetAtPath<LightingSettings>(settingsPath);
        if (lighting == null)
        {
            lighting = new LightingSettings { bakedGI = false, realtimeGI = false };
            AssetDatabase.CreateAsset(lighting, settingsPath);
        }
        Lightmapping.lightingSettings = lighting;
        Lightmapping.Bake();
        EditorSceneManager.SaveScene(arena);
        EditorSceneManager.OpenScene(VillageScenePath, OpenSceneMode.Single);

        List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        if (!scenes.Exists(s => s.path == ArenaScenePath))
        {
            scenes.Add(new EditorBuildSettingsScene(ArenaScenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
        AssetDatabase.SaveAssets();
        Debug.Log("[ShrineBuilder] Arena scene built: " + ArenaScenePath);
    }

    private static void CopyRigInto(Scene arena)
    {
        // Duplicate together so references between them (camera follow target etc.) are remapped to the copies.
        List<Object> originals = new List<Object>();
        foreach (string name in new[] { "PlayerArmature", "MainCamera", "PlayerFollowCamera", "UI_EventSystem", "GameManager", "GroundMist" })
        {
            GameObject go = GameObject.Find(name);
            if (go != null) originals.Add(go);
        }
        Selection.objects = originals.ToArray();
        Unsupported.DuplicateGameObjectsUsingPasteboard();

        foreach (GameObject copy in Selection.gameObjects)
        {
            copy.name = Regex.Replace(copy.name, @"\s*\(\d+\)$", "");
            copy.transform.SetParent(null, true);
            SceneManager.MoveGameObjectToScene(copy, arena);

            switch (copy.name)
            {
                case "PlayerArmature":
                    copy.transform.SetPositionAndRotation(new Vector3(0f, 0.02f, -14f), Quaternion.identity);
                    break;
                case "MainCamera":
                case "PlayerFollowCamera":
                    copy.transform.SetPositionAndRotation(new Vector3(0f, 2.4f, -17.5f), Quaternion.identity);
                    break;
                case "GroundMist":
                    copy.transform.position = new Vector3(0f, 0.4f, 0f);
                    ParticleSystem ps = copy.GetComponent<ParticleSystem>();
                    ParticleSystem.ShapeModule shape = ps.shape;
                    shape.scale = new Vector3(24f, 0.5f, 34f);
                    ParticleSystem.MainModule main = ps.main;
                    Color c = main.startColor.color;
                    main.startColor = new Color(1f, 0.8f, 0.75f, c.a * 0.6f);
                    // The village emitter covers a much larger area; thin it out so the altar stays visible.
                    ParticleSystem.EmissionModule emission = ps.emission;
                    emission.rateOverTimeMultiplier *= 0.25f;
                    break;
            }
        }
        Selection.objects = new Object[0];
    }

    private static void BuildInterior(string meshDir)
    {
        Transform interior = new GameObject("ShrineInterior").transform;
        BuildHall(Group(interior, "Hall", Vector3.zero), meshDir);
        BuildPlaceholders(Group(interior, "Placeholders", Vector3.zero), meshDir);
        ShrineDressing.MarkStatic(interior);

        Transform lighting = Group(interior, "Lighting", Vector3.zero);
        AddLight(lighting, "Altar_RedBacklight", new Vector3(0f, DaisY + 1.2f, 19.3f), new Color(1f, 0.1f, 0.05f), 5f, 9f, true, 0.2f);
        Light statueSpot = AddLight(lighting, "Altar_StatueSpot", new Vector3(0f, InCeilingY - 0.4f, 13f), new Color(1f, 0.75f, 0.5f), 8f, 14f, false, 0f);
        statueSpot.type = LightType.Spot;
        statueSpot.spotAngle = 38f;
        statueSpot.shadows = LightShadows.Soft;
        statueSpot.transform.rotation = Quaternion.LookRotation(new Vector3(0f, DaisY + 2.5f, 18.2f) - statueSpot.transform.position);
        foreach (float x in new[] { -3f, 3f })
        {
            AddLight(lighting, "Door_Moonlight", new Vector3(x, 3f, -19.2f), new Color(0.5f, 0.6f, 0.9f), 1.5f, 6f, false, 0f);
        }

        GameObject bossSpawn = new GameObject("BossSpawnPoint");
        bossSpawn.transform.SetParent(interior, false);
        bossSpawn.transform.SetPositionAndRotation(new Vector3(0f, 0f, 4f), Quaternion.Euler(0f, 180f, 0f));
        GameObject playerSpawn = new GameObject("PlayerSpawnPoint");
        playerSpawn.transform.SetParent(interior, false);
        playerSpawn.transform.position = new Vector3(0f, 0.02f, -14f);

        GameObject volume = new GameObject("PostProcess_Global");
        Volume v = volume.AddComponent<Volume>();
        v.isGlobal = true;
        v.sharedProfile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/@Map/Village/PP_VillageNight.asset");

        RenderSettings.skybox = null;
        RenderSettings.sun = null;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.06f, 0.04f, 0.035f);
        RenderSettings.fogDensity = 0.025f;
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.45f, 0.33f, 0.27f);
        RenderSettings.ambientEquatorColor = new Color(0.3f, 0.2f, 0.16f);
        RenderSettings.ambientGroundColor = new Color(0.12f, 0.08f, 0.06f);
        // No sky indoors: keep the default reflection cube from washing the floor out grey-blue.
        RenderSettings.reflectionIntensity = 0.35f;

        // Walkable area for a boss later; placeholder colliders are carved out as obstacles.
        NavMeshSurface surface = interior.gameObject.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.BuildNavMesh();
        string navDir = "Assets/Scenes/BossArena";
        if (!AssetDatabase.IsValidFolder(navDir))
        {
            AssetDatabase.CreateFolder("Assets/Scenes", "BossArena");
        }
        string navPath = navDir + "/NavMesh-BossArena.asset";
        AssetDatabase.DeleteAsset(navPath);
        AssetDatabase.CreateAsset(surface.navMeshData, navPath);
    }

    private static void BuildHall(Transform hall, string meshDir)
    {
        MeshBuilder floorWood = new MeshBuilder(Vector3.zero, 1.5f);
        MeshBuilder floorStone = new MeshBuilder(Vector3.zero, 1f);
        MeshBuilder walls = new MeshBuilder(Vector3.zero, 2f);
        MeshBuilder timber = new MeshBuilder(Vector3.zero, 1f);
        MeshBuilder paper = new MeshBuilder(Vector3.zero, 1f);
        MeshBuilder pillars = new MeshBuilder(Vector3.zero, 1f);
        MeshBuilder paint = new MeshBuilder(Vector3.zero, 1f);
        MeshBuilder ceiling = new MeshBuilder(Vector3.zero, 1f);
        MeshBuilder dais = new MeshBuilder(Vector3.zero, 1f);
        MeshBuilder daisSteps = new MeshBuilder(Vector3.zero, 1f);
        MeshBuilder ink = new MeshBuilder(Vector3.zero, 1f);
        const float w = InHalfWidth, d = InHalfDepth;

        // Board floor framed by a stone border.
        floorWood.Box(T(0f, -0.15f, 0f), new Vector3(2f * w - 2f, 0.3f, 2f * d - 2f));
        floorStone.Box(T(0f, -0.15f, -d + 0.5f), new Vector3(2f * w, 0.3f, 1f));
        floorStone.Box(T(0f, -0.15f, d - 0.5f), new Vector3(2f * w, 0.3f, 1f));
        floorStone.Box(T(-w + 0.5f, -0.15f, 0f), new Vector3(1f, 0.3f, 2f * d - 2f));
        floorStone.Box(T(w - 0.5f, -0.15f, 0f), new Vector3(1f, 0.3f, 2f * d - 2f));

        // Plaster walls up to the ceiling.
        walls.Box(T(0f, InCeilingY * 0.5f, d + 0.2f), new Vector3(2f * w + 0.8f, InCeilingY, 0.4f));
        walls.Box(T(0f, InCeilingY * 0.5f, -d - 0.2f), new Vector3(2f * w + 0.8f, InCeilingY, 0.4f));
        walls.Box(T(-w - 0.2f, InCeilingY * 0.5f, 0f), new Vector3(0.4f, InCeilingY, 2f * d));
        walls.Box(T(w + 0.2f, InCeilingY * 0.5f, 0f), new Vector3(0.4f, InCeilingY, 2f * d));

        // Timber frame on the inner faces: posts about every 4 m and four rails. Lattice windows in the
        // side walls and outer front bays, tall doors in the middle of the entrance wall, plain back wall.
        Vector3[,] wallRuns =
        {
            { new Vector3(-w, 0f, d), new Vector3(w, 0f, d) },
            { new Vector3(w, 0f, -d), new Vector3(-w, 0f, -d) },
            { new Vector3(-w, 0f, -d), new Vector3(-w, 0f, d) },
            { new Vector3(w, 0f, d), new Vector3(w, 0f, -d) },
        };
        for (int r = 0; r < 4; r++)
        {
            Vector3 a = wallRuns[r, 0], b = wallRuns[r, 1];
            Vector3 along = (b - a).normalized;
            Vector3 inward = Vector3.Cross(Vector3.up, along);
            Quaternion rot = Quaternion.LookRotation(inward);
            float len = Vector3.Distance(a, b);
            int bays = Mathf.RoundToInt(len / 4f);
            float bay = len / bays;
            for (int i = 0; i <= bays; i++)
            {
                timber.Box(TRS(a + along * (i * bay) + inward * 0.1f + Vector3.up * (InBeamY * 0.5f), rot), new Vector3(0.3f, InBeamY, 0.3f));
            }
            Vector3 mid = (a + b) * 0.5f + inward * 0.06f;
            if (r == 1)
            {
                // Entrance wall: the low rails stop short of the doors in the middle three bays.
                foreach (float sx in new[] { -1f, 1f })
                {
                    Vector3 m = new Vector3(sx * (w + 6f) * 0.5f, 0f, mid.z);
                    timber.Box(TRS(m + Vector3.up * 0.15f, rot), new Vector3(w - 6f, 0.3f, 0.12f));
                    timber.Box(TRS(m + Vector3.up * 2.7f, rot), new Vector3(w - 6f, 0.2f, 0.12f));
                }
            }
            else
            {
                timber.Box(TRS(mid + Vector3.up * 0.15f, rot), new Vector3(len, 0.3f, 0.12f));
                timber.Box(TRS(mid + Vector3.up * 2.7f, rot), new Vector3(len, 0.2f, 0.12f));
            }
            timber.Box(TRS(mid + Vector3.up * 5f, rot), new Vector3(len, 0.2f, 0.12f));
            timber.Box(TRS(mid + Vector3.up * (InBeamY - 0.2f), rot), new Vector3(len, 0.4f, 0.16f));

            if (r == 0)
            {
                continue;
            }
            for (int i = 0; i < bays; i++)
            {
                Vector3 c = a + along * ((i + 0.5f) * bay) + inward * 0.05f;
                bool door = r == 1 && Mathf.Abs(c.x) < 5f;
                if (door)
                {
                    float doorW = (bay - 0.3f) * 0.5f - 0.02f;
                    for (int k = 0; k < 2; k++)
                    {
                        DoorPanel(timber, paper, TRS(c + along * ((k - 0.5f) * (doorW + 0.02f)) + Vector3.up * 0.3f, rot), doorW, 3.8f);
                    }
                }
                else
                {
                    DoorPanel(timber, paper, TRS(c + Vector3.up * 2.85f, rot), bay - 0.6f, 2f);
                }
            }
        }

        // Two rows of red pillars on stone bases, with capitals.
        foreach (float x in new[] { -InPillarX, InPillarX })
        {
            foreach (float z in InPillarZ)
            {
                floorStone.Box(T(x, 0.15f, z), new Vector3(1f, 0.3f, 1f));
                pillars.Cylinder(T(x, 0.3f, z), 0.35f, InBeamY - 0.3f, 16, false);
                timber.Box(T(x, InBeamY + 0.175f, z), new Vector3(0.9f, 0.35f, 0.9f));
            }
        }

        // Beams with painted bands, struts up to a coffered ceiling.
        float strutBottom = InBeamY + 0.95f;
        foreach (float z in InPillarZ)
        {
            timber.Box(T(0f, InBeamY + 0.65f, z), new Vector3(2f * w, 0.6f, 0.45f));
            paint.Box(T(0f, InBeamY + 0.62f, z), new Vector3(2f * w - 0.02f, 0.2f, 0.47f));
            foreach (float x in new[] { -11.5f, -4.5f, 0f, 4.5f, 11.5f })
            {
                timber.Box(T(x, (strutBottom + InCeilingY) * 0.5f, z), new Vector3(0.3f, InCeilingY - strutBottom, 0.3f));
            }
        }
        foreach (float x in new[] { -InPillarX, InPillarX })
        {
            timber.Box(T(x, InBeamY + 0.6f, 0f), new Vector3(0.45f, 0.5f, 2f * d));
            paint.Box(T(x, InBeamY + 0.6f, 0f), new Vector3(0.47f, 0.16f, 2f * d - 0.02f));
        }
        ceiling.Box(T(0f, InCeilingY + 0.05f, 0f), new Vector3(2f * w, 0.1f, 2f * d));
        for (float z = -d; z <= d + 0.01f; z += 2f)
        {
            timber.Box(T(0f, InCeilingY - 0.09f, z), new Vector3(2f * w, 0.18f, 0.12f));
        }
        for (float x = -w; x <= w + 0.01f; x += 2f)
        {
            timber.Box(T(x, InCeilingY - 0.09f, 0f), new Vector3(0.12f, 0.18f, 2f * d));
        }

        // Altar dais across the back, reached by two steps along its whole front.
        // Treads are deep enough that the three risers stay under the controller's 45 degree slope limit.
        const float daisTread = 0.45f;
        daisSteps.Box(T(0f, Rise - 0.5f, DaisFrontZ + daisTread * 0.5f), new Vector3(14f, 1f, daisTread));
        daisSteps.Box(T(0f, 2f * Rise - 0.5f, DaisFrontZ + daisTread * 1.5f), new Vector3(14f, 1f, daisTread));
        float daisStart = DaisFrontZ + 2f * daisTread;
        dais.Box(T(0f, DaisY - 0.5f, (daisStart + d) * 0.5f), new Vector3(14f, 1f, d - daisStart));
        timber.Box(T(0f, DaisY - 0.04f, daisStart + 0.02f), new Vector3(14.1f, 0.08f, 0.1f));
        float angle = Mathf.Atan2(Rise, daisTread);
        Ramp(hall, "Ramp_Dais", new Vector3(0f, Rise * 1.5f, DaisFrontZ + daisTread), Quaternion.Euler(-angle * Mathf.Rad2Deg, 0f, 0f), 14f,
            2f * daisTread / Mathf.Cos(angle) + 0.3f);

        // Ritual circle painted in cinnabar ink at the center of the hall.
        ink.Annulus(T(0f, 0.01f, 0f), 5.9f, 6.05f, 96);
        ink.Annulus(T(0f, 0.01f, 0f), 2.95f, 3.05f, 64);
        ink.Annulus(T(0f, 0.01f, 0f), 8.35f, 8.45f, 128);
        int[] trigrams = { 7, 6, 5, 4, 3, 2, 1, 0 };
        for (int k = 0; k < 8; k++)
        {
            float a = (k * 45f + 22.5f) * Mathf.Deg2Rad;
            Vector3 radial = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
            Vector3 tangent = new Vector3(radial.z, 0f, -radial.x);
            ink.RectXZ(radial * 4.5f + Vector3.up * 0.01f, radial, tangent, 1.35f, 0.04f);

            float b = k * 45f * Mathf.Deg2Rad;
            radial = new Vector3(Mathf.Sin(b), 0f, Mathf.Cos(b));
            tangent = new Vector3(radial.z, 0f, -radial.x);
            for (int bar = 0; bar < 3; bar++)
            {
                Vector3 c = radial * (6.6f + bar * 0.32f) + Vector3.up * 0.01f;
                if (((trigrams[k] >> (2 - bar)) & 1) == 1)
                {
                    ink.RectXZ(c, tangent, radial, 0.7f, 0.06f);
                }
                else
                {
                    ink.RectXZ(c + tangent * 0.41f, tangent, radial, 0.29f, 0.06f);
                    ink.RectXZ(c - tangent * 0.41f, tangent, radial, 0.29f, 0.06f);
                }
            }
        }

        Material blue = ShrineMaterial("M_PH_Blue", "Universal Render Pipeline/Lit", m => m.SetColor("_BaseColor", new Color(0.12f, 0.24f, 0.4f)));
        Part(hall, meshDir, "Interior_FloorWood", floorWood, Mat("M_Wood"), true);
        Part(hall, meshDir, "Interior_FloorStone", floorStone, Mat("M_Granite"), true);
        Part(hall, meshDir, "Interior_Walls", walls, Mat("M_Plaster"), true);
        Part(hall, meshDir, "Interior_Timber", timber, Mat("M_DarkWood"), false);
        Part(hall, meshDir, "Interior_Paper", paper, Mat("M_HanjiPaper"), false);
        Part(hall, meshDir, "Interior_Pillars", pillars, Mat("M_FadedRed"), true);
        Part(hall, meshDir, "Interior_PaintBands", paint, blue, false);
        Part(hall, meshDir, "Interior_Ceiling", ceiling, Mat("M_Wood"), false);
        Part(hall, meshDir, "Interior_Dais", dais, Mat("M_Granite"), true);
        Part(hall, meshDir, "Interior_DaisSteps", daisSteps, Mat("M_Granite"), false);
        Part(hall, meshDir, "Interior_InkCircle", ink, Mat("M_CinnabarInk"), false);
    }

    // Every placeholder is a PH_* pivot (on the floor, or at the hang point for hanging items) with a Temp child
    // holding stand-in shapes. To swap in a real asset: put it under the pivot and delete Temp.
    private static void BuildPlaceholders(Transform root, string meshDir)
    {
        const string lit = "Universal Render Pipeline/Lit";
        const string unlit = "Universal Render Pipeline/Unlit";
        Material gold = ShrineMaterial("M_PH_Gold", lit, m =>
        {
            m.SetColor("_BaseColor", new Color(0.72f, 0.52f, 0.2f));
            m.SetFloat("_Metallic", 0.3f);
            m.SetFloat("_Smoothness", 0.55f);
        });
        Material blue = ShrineMaterial("M_PH_Blue", lit, m => m.SetColor("_BaseColor", new Color(0.12f, 0.24f, 0.4f)));
        Material canvas = ShrineMaterial("M_PH_Painting", lit, m => m.SetColor("_BaseColor", new Color(0.55f, 0.4f, 0.28f)));
        Material lanternRed = ShrineMaterial("M_PH_LanternRed", unlit, m => m.SetColor("_BaseColor", new Color(1.8f, 0.35f, 0.15f)));
        Material flame = ShrineMaterial("M_PH_Flame", unlit, m => m.SetColor("_BaseColor", new Color(3f, 1.4f, 0.5f)));
        Material stone = Mat("M_Stone"), granite = Mat("M_Granite"), wood = Mat("M_DarkWood"), red = Mat("M_FadedRed");
        Material bronze = Mat("M_RustMetal"), white = Mat("M_HanjiPaper"), black = Mat("M_FadedBlack"), yellow = Mat("M_TalismanYellow");
        Material straw = Mat("M_Straw");
        Color warm = new Color(1f, 0.62f, 0.35f);

        Transform altar = Group(root, "Altar", Vector3.zero);
        Transform statues = Group(root, "Statues", Vector3.zero);
        Transform ritual = Group(root, "RitualObjects", Vector3.zero);
        Transform hanging = Group(root, "Hanging", Vector3.zero);

        // Main deity: seated gilded figure with a halo, facing the entrance.
        Transform t = Placeholder(altar, "PH_MainDeityStatue", new Vector3(0f, DaisY, 18.2f), 180f);
        Prim(t, PrimitiveType.Cylinder, new Vector3(0f, 0.4f, 0f), new Vector3(3.2f, 0.4f, 3.2f), granite);
        Prim(t, PrimitiveType.Cylinder, new Vector3(0f, 0.95f, 0f), new Vector3(2.6f, 0.15f, 2.6f), gold);
        Prim(t, PrimitiveType.Capsule, new Vector3(0f, 2.3f, 0f), new Vector3(2.2f, 1.25f, 1.6f), gold);
        Prim(t, PrimitiveType.Cube, new Vector3(0f, 1.35f, 0.55f), new Vector3(2.4f, 0.6f, 1f), gold);
        Prim(t, PrimitiveType.Sphere, new Vector3(0f, 4f, 0.05f), new Vector3(0.95f, 1.05f, 0.95f), gold);
        Prim(t, PrimitiveType.Cylinder, new Vector3(0f, 3.7f, -0.75f), new Vector3(3.4f, 0.04f, 3.4f), gold, new Vector3(90f, 0f, 0f));
        AddFittedBoxCollider(t.gameObject);

        // Guardian statues flanking the deity, turned slightly toward the center.
        foreach (float side in new[] { -1f, 1f })
        {
            t = Placeholder(altar, side < 0 ? "PH_GuardianStatue_L" : "PH_GuardianStatue_R", new Vector3(side * 4.6f, DaisY, 17.2f), 180f + side * 20f);
            Prim(t, PrimitiveType.Cube, new Vector3(0f, 0.25f, 0f), new Vector3(1.3f, 0.5f, 1.3f), granite);
            Prim(t, PrimitiveType.Capsule, new Vector3(0f, 1.8f, 0f), new Vector3(0.95f, 1.3f, 0.75f), stone);
            Prim(t, PrimitiveType.Sphere, new Vector3(0f, 3.4f, 0f), new Vector3(0.6f, 0.65f, 0.6f), stone);
            Prim(t, PrimitiveType.Cylinder, new Vector3(0.55f, 2f, 0.25f), new Vector3(0.07f, 1.7f, 0.07f), wood);
            Prim(t, PrimitiveType.Cube, new Vector3(0.55f, 3.75f, 0.25f), new Vector3(0.05f, 0.6f, 0.25f), bronze);
            AddFittedBoxCollider(t.gameObject);
        }

        // Shaman paintings on the back wall: a large one above the deity and four in the side aisles.
        t = Placeholder(altar, "PH_ShamanPainting_Main", new Vector3(0f, 4.6f, InHalfDepth - 0.2f), 180f);
        Prim(t, PrimitiveType.Cube, new Vector3(0f, 1.8f, 0f), new Vector3(4.6f, 3.6f, 0.12f), wood);
        Prim(t, PrimitiveType.Cube, new Vector3(0f, 1.8f, 0.05f), new Vector3(4.2f, 3.2f, 0.04f), canvas);
        float[] paintingX = { -11.5f, -8.5f, 8.5f, 11.5f };
        for (int i = 0; i < paintingX.Length; i++)
        {
            t = Placeholder(altar, "PH_ShamanPainting_" + (i + 1), new Vector3(paintingX[i], 1.4f, InHalfDepth - 0.2f), 180f);
            Prim(t, PrimitiveType.Cube, new Vector3(0f, 1.6f, 0f), new Vector3(2.2f, 3.2f, 0.1f), wood);
            Prim(t, PrimitiveType.Cube, new Vector3(0f, 1.6f, 0.05f), new Vector3(1.9f, 2.9f, 0.03f), canvas);
        }

        // Weapon racks with a trident and a crescent blade at each end of the dais.
        foreach (float side in new[] { -1f, 1f })
        {
            t = Placeholder(altar, side < 0 ? "PH_WeaponRack_L" : "PH_WeaponRack_R", new Vector3(side * 6.3f, DaisY, 16.4f), 180f);
            Prim(t, PrimitiveType.Cube, new Vector3(0f, 0.1f, 0f), new Vector3(1.4f, 0.2f, 0.5f), wood);
            Prim(t, PrimitiveType.Cube, new Vector3(0f, 1.5f, -0.15f), new Vector3(1.4f, 0.1f, 0.1f), wood);
            Prim(t, PrimitiveType.Cylinder, new Vector3(-0.35f, 1.2f, 0f), new Vector3(0.05f, 1.1f, 0.05f), wood);
            for (int p = -1; p <= 1; p++)
            {
                Prim(t, PrimitiveType.Cube, new Vector3(-0.35f + p * 0.12f, 2.45f, 0f), new Vector3(0.03f, 0.35f, 0.03f), bronze);
            }
            Prim(t, PrimitiveType.Cube, new Vector3(-0.35f, 2.27f, 0f), new Vector3(0.3f, 0.04f, 0.03f), bronze);
            Prim(t, PrimitiveType.Cylinder, new Vector3(0.35f, 1.2f, 0f), new Vector3(0.05f, 1.1f, 0.05f), wood);
            Prim(t, PrimitiveType.Cube, new Vector3(0.45f, 2.45f, 0f), new Vector3(0.22f, 0.55f, 0.02f), bronze, new Vector3(0f, 0f, -12f));
            AddFittedBoxCollider(t.gameObject);
        }

        // Offering table with candles, fruit and rice cakes.
        t = Placeholder(altar, "PH_OfferingTable", new Vector3(0f, 0f, 12.2f), 180f);
        Prim(t, PrimitiveType.Cube, new Vector3(0f, 0.9f, 0f), new Vector3(4.2f, 0.12f, 1.2f), wood);
        foreach (Vector2 leg in new[] { new Vector2(-1.95f, -0.5f), new Vector2(1.95f, -0.5f), new Vector2(-1.95f, 0.5f), new Vector2(1.95f, 0.5f) })
        {
            Prim(t, PrimitiveType.Cube, new Vector3(leg.x, 0.42f, leg.y), new Vector3(0.12f, 0.84f, 0.12f), wood);
        }
        foreach (float x in new[] { -1.7f, 1.7f })
        {
            Prim(t, PrimitiveType.Cylinder, new Vector3(x, 1.16f, 0f), new Vector3(0.12f, 0.2f, 0.12f), white);
            Prim(t, PrimitiveType.Sphere, new Vector3(x, 1.42f, 0f), new Vector3(0.08f, 0.14f, 0.08f), flame);
        }
        foreach (float x in new[] { -0.85f, 0.85f })
        {
            Prim(t, PrimitiveType.Cylinder, new Vector3(x, 0.99f, 0f), new Vector3(0.5f, 0.03f, 0.5f), bronze);
            Prim(t, PrimitiveType.Sphere, new Vector3(x - 0.1f, 1.12f, 0.05f), Vector3.one * 0.22f, red);
            Prim(t, PrimitiveType.Sphere, new Vector3(x + 0.1f, 1.12f, -0.05f), Vector3.one * 0.22f, yellow);
            Prim(t, PrimitiveType.Sphere, new Vector3(x, 1.3f, 0f), Vector3.one * 0.2f, red);
        }
        for (int i = 0; i < 4; i++)
        {
            Prim(t, PrimitiveType.Cube, new Vector3(0f, 1.01f + i * 0.1f, 0f), new Vector3(0.55f - i * 0.08f, 0.1f, 0.55f - i * 0.08f), i % 2 == 0 ? white : yellow);
        }
        AddFittedBoxCollider(t.gameObject);
        foreach (float x in new[] { -1.7f, 1.7f })
        {
            AddLight(t.parent, "CandleLight", new Vector3(x, 1.5f, 12.2f), warm, 1.2f, 3.5f, true, 0.4f);
        }

        // Bronze incense burner in front of the table.
        t = Placeholder(ritual, "PH_IncenseBurner", new Vector3(0f, 0f, 10.6f), 180f);
        Prim(t, PrimitiveType.Cylinder, new Vector3(0f, 0.85f, 0f), new Vector3(1f, 0.25f, 1f), bronze);
        for (int i = 0; i < 3; i++)
        {
            float a = i * 120f * Mathf.Deg2Rad;
            Prim(t, PrimitiveType.Cylinder, new Vector3(Mathf.Sin(a) * 0.35f, 0.35f, Mathf.Cos(a) * 0.35f), new Vector3(0.08f, 0.35f, 0.08f), bronze);
        }
        foreach (float x in new[] { -0.55f, 0.55f })
        {
            Prim(t, PrimitiveType.Cube, new Vector3(x, 1.15f, 0f), new Vector3(0.08f, 0.25f, 0.2f), bronze);
        }
        for (int i = -1; i <= 1; i++)
        {
            Prim(t, PrimitiveType.Cylinder, new Vector3(i * 0.12f, 1.35f, 0f), new Vector3(0.02f, 0.25f, 0.02f), red);
            Prim(t, PrimitiveType.Sphere, new Vector3(i * 0.12f, 1.61f, 0f), Vector3.one * 0.03f, flame);
        }
        AddFittedBoxCollider(t.gameObject);

        // Fire braziers at the dais corners.
        foreach (float side in new[] { -1f, 1f })
        {
            t = Placeholder(ritual, side < 0 ? "PH_Brazier_L" : "PH_Brazier_R", new Vector3(side * 6.4f, 0f, 12.4f), 180f);
            Prim(t, PrimitiveType.Cylinder, new Vector3(0f, 0.45f, 0f), new Vector3(0.3f, 0.45f, 0.3f), bronze);
            Prim(t, PrimitiveType.Cylinder, new Vector3(0f, 1f, 0f), new Vector3(1f, 0.15f, 1f), bronze);
            Prim(t, PrimitiveType.Sphere, new Vector3(0f, 1.15f, 0f), new Vector3(0.7f, 0.35f, 0.7f), flame);
            AddFittedBoxCollider(t.gameObject);
            AddLight(t.parent, "BrazierLight", new Vector3(side * 6.4f, 1.6f, 12.4f), new Color(1f, 0.45f, 0.2f), 4f, 9f, true, 0.35f);
        }

        // Stone lanterns in the side aisles.
        Vector3[] lanternSpots = { new Vector3(-11.5f, 0f, 14f), new Vector3(11.5f, 0f, 14f), new Vector3(-11.5f, 0f, -10f), new Vector3(11.5f, 0f, -10f) };
        for (int i = 0; i < lanternSpots.Length; i++)
        {
            string name = "PH_StoneLantern_" + (i + 1);
            t = Placeholder(ritual, name, lanternSpots[i], 0f);
            MeshBuilder ls = new MeshBuilder(lanternSpots[i], 1f);
            MeshBuilder lg = new MeshBuilder(lanternSpots[i], 1f);
            Vector3 lightPos = Lantern(ls, lg, TRS(lanternSpots[i], Quaternion.identity), true);
            Part(t, meshDir, name + "_Stone", ls, stone, false);
            Part(t, meshDir, name + "_Glow", lg, Mat("M_LampGlow_Sodium"), false);
            AddFittedBoxCollider(t.gameObject);
            AddLight(t.parent, "LanternLight", lightPos, warm, 2.5f, 7f, true, 0.25f);
        }

        // Child statues lining the aisles, facing the center.
        float[] dongjaZ = { -4f, 3f, 9f };
        foreach (float side in new[] { -1f, 1f })
        {
            for (int i = 0; i < dongjaZ.Length; i++)
            {
                t = Placeholder(statues, "PH_Dongjaseok_" + (side < 0 ? "L" : "R") + (i + 1), new Vector3(side * 12.4f, 0f, dongjaZ[i]), side < 0 ? 90f : 270f);
                Prim(t, PrimitiveType.Cube, new Vector3(0f, 0.125f, 0f), new Vector3(0.6f, 0.25f, 0.6f), granite);
                Prim(t, PrimitiveType.Capsule, new Vector3(0f, 0.75f, 0f), new Vector3(0.55f, 0.5f, 0.45f), stone);
                Prim(t, PrimitiveType.Sphere, new Vector3(0f, 1.25f, 0f), Vector3.one * 0.42f, stone);
                Prim(t, PrimitiveType.Cube, new Vector3(0f, 1.48f, 0f), new Vector3(0.3f, 0.08f, 0.3f), stone);
                AddFittedBoxCollider(t.gameObject);
            }
        }

        // Village guardian posts by the entrance (real kit models, kept under Temp like the rest).
        t = Placeholder(statues, "PH_Jangseung_L", new Vector3(-12.2f, 0f, -16f), 90f);
        Instance(t, "SM_Jangseung_Male", t.position, t.eulerAngles, 1f);
        AddFittedBoxCollider(t.gameObject);
        t = Placeholder(statues, "PH_Jangseung_R", new Vector3(12.2f, 0f, -16f), 270f);
        Instance(t, "SM_Jangseung_Female", t.position, t.eulerAngles, 1f);
        AddFittedBoxCollider(t.gameObject);

        // Ritual drum (left aisle) and bell (right aisle).
        t = Placeholder(ritual, "PH_Drum", new Vector3(-11.6f, 0f, 5.5f), 90f);
        foreach (float x in new[] { -0.8f, 0.8f })
        {
            Prim(t, PrimitiveType.Cube, new Vector3(x, 0.9f, 0f), new Vector3(0.12f, 1.8f, 0.12f), wood);
        }
        Prim(t, PrimitiveType.Cube, new Vector3(0f, 0.1f, 0f), new Vector3(1.8f, 0.2f, 0.4f), wood);
        Prim(t, PrimitiveType.Cylinder, new Vector3(0f, 1.3f, 0f), new Vector3(1.3f, 0.45f, 1.3f), red, new Vector3(90f, 0f, 0f));
        foreach (float z in new[] { -0.46f, 0.46f })
        {
            Prim(t, PrimitiveType.Cylinder, new Vector3(0f, 1.3f, z), new Vector3(1.2f, 0.01f, 1.2f), white, new Vector3(90f, 0f, 0f));
        }
        AddFittedBoxCollider(t.gameObject);

        t = Placeholder(ritual, "PH_Bell", new Vector3(11.6f, 0f, 5.5f), 270f);
        foreach (float x in new[] { -1f, 1f })
        {
            Prim(t, PrimitiveType.Cube, new Vector3(x, 1.5f, 0f), new Vector3(0.18f, 3f, 0.18f), wood);
        }
        Prim(t, PrimitiveType.Cube, new Vector3(0f, 3f, 0f), new Vector3(2.4f, 0.25f, 0.25f), red);
        Prim(t, PrimitiveType.Cylinder, new Vector3(0f, 2.75f, 0f), new Vector3(0.06f, 0.15f, 0.06f), bronze);
        Prim(t, PrimitiveType.Sphere, new Vector3(0f, 2.5f, 0f), new Vector3(1f, 0.5f, 1f), bronze);
        Prim(t, PrimitiveType.Cylinder, new Vector3(0f, 1.9f, 0f), new Vector3(1f, 0.6f, 1f), bronze);
        AddFittedBoxCollider(t.gameObject);

        // Red paper lanterns hanging from the long beams between the pillars.
        float[] lanternZ = { -11.25f, -3.75f, 3.75f, 11.25f };
        int count = 0;
        foreach (float x in new[] { -InPillarX, InPillarX })
        {
            foreach (float z in lanternZ)
            {
                t = Placeholder(hanging, "PH_HangingLantern_" + (++count), new Vector3(x, InBeamY + 0.35f, z), 0f);
                Prim(t, PrimitiveType.Cylinder, new Vector3(0f, -0.9f, 0f), new Vector3(0.02f, 0.9f, 0.02f), black);
                Prim(t, PrimitiveType.Cylinder, new Vector3(0f, -2.15f, 0f), new Vector3(0.55f, 0.35f, 0.55f), lanternRed);
                Prim(t, PrimitiveType.Cylinder, new Vector3(0f, -1.8f, 0f), new Vector3(0.4f, 0.04f, 0.4f), wood);
                Prim(t, PrimitiveType.Cylinder, new Vector3(0f, -2.5f, 0f), new Vector3(0.4f, 0.04f, 0.4f), wood);
                Prim(t, PrimitiveType.Cube, new Vector3(0f, -2.7f, 0f), new Vector3(0.05f, 0.3f, 0.05f), red);
                AddLight(t.parent, "HangingLanternLight", new Vector3(x, InBeamY + 0.35f - 2.15f, z), new Color(1f, 0.5f, 0.28f), 6f, 11f, true, 0.15f);
            }
        }

        // Tall candle stands around the fighting area; they carry most of the floor light.
        Vector3[] standSpots = { new Vector3(-6f, 0f, -8f), new Vector3(6f, 0f, -8f), new Vector3(-6f, 0f, 4f), new Vector3(6f, 0f, 4f) };
        for (int i = 0; i < standSpots.Length; i++)
        {
            t = Placeholder(ritual, "PH_CandleStand_" + (i + 1), standSpots[i], 0f);
            Prim(t, PrimitiveType.Cylinder, new Vector3(0f, 0.04f, 0f), new Vector3(0.6f, 0.04f, 0.6f), bronze);
            Prim(t, PrimitiveType.Cylinder, new Vector3(0f, 0.8f, 0f), new Vector3(0.06f, 0.8f, 0.06f), bronze);
            Prim(t, PrimitiveType.Cylinder, new Vector3(0f, 1.6f, 0f), new Vector3(0.35f, 0.02f, 0.35f), bronze);
            Prim(t, PrimitiveType.Cylinder, new Vector3(0f, 1.72f, 0f), new Vector3(0.1f, 0.1f, 0.1f), white);
            Prim(t, PrimitiveType.Sphere, new Vector3(0f, 1.88f, 0f), new Vector3(0.07f, 0.12f, 0.07f), flame);
            AddFittedBoxCollider(t.gameObject);
            AddLight(t.parent, "CandleStandLight", standSpots[i] + Vector3.up * 1.9f, warm, 5f, 10f, true, 0.3f);
        }

        // Five-color banners hanging in the aisles.
        Material[] obangsaek = { red, blue, yellow, white, black };
        int n = 0;
        foreach (float x in new[] { -11.5f, 11.5f })
        {
            foreach (float z in InPillarZ)
            {
                t = Placeholder(hanging, "PH_ObangsaekBanner_" + (n + 1), new Vector3(x, InBeamY + 0.35f, z), 0f);
                Prim(t, PrimitiveType.Cylinder, new Vector3(0f, -0.12f, 0f), new Vector3(0.03f, 0.45f, 0.03f), wood, new Vector3(0f, 0f, 90f));
                Prim(t, PrimitiveType.Cube, new Vector3(0f, -1.75f, 0f), new Vector3(0.7f, 3.2f, 0.02f), obangsaek[n % obangsaek.Length]);
                n++;
            }
        }

        // Talisman ropes strung across the hall between the pillar rows.
        count = 0;
        foreach (float z in new[] { -7.5f, 0f, 7.5f })
        {
            t = Placeholder(hanging, "PH_TalismanRope_" + (++count), new Vector3(0f, 6.2f, z), 0f);
            const int segments = 12;
            float half = InPillarX - 0.35f;
            Vector3 prev = Vector3.zero;
            for (int i = 0; i <= segments; i++)
            {
                float u = i / (float)segments;
                float x = Mathf.Lerp(-half, half, u);
                Vector3 p = new Vector3(x, 6.2f - 0.6f * (1f - Mathf.Pow(2f * u - 1f, 2f)), z);
                if (i > 0)
                {
                    Vector3 dir = p - prev;
                    GameObject seg = Prim(t, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.04f, dir.magnitude * 0.5f, 0.04f), straw);
                    seg.transform.SetPositionAndRotation((p + prev) * 0.5f, Quaternion.FromToRotation(Vector3.up, dir));
                }
                prev = p;
            }
            for (float x = -half + 0.5f; x < half - 0.3f; x += 0.7f)
            {
                float u = (x + half) / (2f * half);
                float y = 6.2f - 0.6f * (1f - Mathf.Pow(2f * u - 1f, 2f));
                Instance(t, "SM_Bujeok", new Vector3(x, y - 0.72f, z), new Vector3(0f, 0f, 0f), 2.3f);
            }
        }

        // Sacred straw ropes in front of the altar.
        t = Placeholder(hanging, "PH_Geumjul", new Vector3(0f, 3.4f, DaisFrontZ - 0.15f), 0f);
        foreach (float x in new[] { -4.2f, 0f, 4.2f })
        {
            Instance(t, "SM_Geumjul", new Vector3(x, 3.4f, DaisFrontZ - 0.15f), Vector3.zero, 1f);
        }
    }

    private static Transform Placeholder(Transform parent, string name, Vector3 position, float yaw)
    {
        Transform pivot = Group(parent, name, position);
        pivot.rotation = Quaternion.Euler(0f, yaw, 0f);
        Transform temp = Group(pivot, "Temp", position);
        temp.rotation = pivot.rotation;
        return temp;
    }

    private static GameObject Prim(Transform parent, PrimitiveType type, Vector3 localPosition, Vector3 localScale, Material mat, Vector3 localEuler = default)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPosition;
        go.transform.localRotation = Quaternion.Euler(localEuler);
        go.transform.localScale = localScale;
        go.GetComponent<MeshRenderer>().sharedMaterial = mat;
        return go;
    }

    // ------------------------------------------------------------------ shared pieces

    // Hongsalmun: red spiked gate. Local x spans the opening, built on local y=0.
    private static void RedGate(MeshBuilder red, MeshBuilder stone, Matrix4x4 m, bool damaged)
    {
        const float half = 2.4f, postH = 5.6f;
        foreach (float sx in new[] { -1f, 1f })
        {
            stone.Box(m * T(sx * half, 0.15f, 0f), new Vector3(0.6f, 0.3f, 0.6f));
            red.Cylinder(m * T(sx * half, 0f, 0f), 0.17f, postH, 10, true);
        }
        red.Box(m * T(0f, 4.55f, 0f), new Vector3(half * 2f + 0.9f, 0.24f, 0.24f));
        red.Box(m * T(0f, 5.15f, 0f), new Vector3(half * 2f + 0.5f, 0.2f, 0.2f));
        const int spikes = 15;
        for (int i = 0; i < spikes; i++)
        {
            if (damaged && (i == 3 || i == 4 || i == 11)) continue;
            float x = Mathf.Lerp(-half + 0.2f, half - 0.2f, i / (float)(spikes - 1));
            red.Box(m * T(x, 5.25f, 0f), new Vector3(0.06f, 1.5f, 0.06f));
            red.Box(m * T(x, 6.05f, 0f) * Matrix4x4.Rotate(Quaternion.Euler(0f, 45f, 0f)), new Vector3(0.09f, 0.14f, 0.09f));
        }
        red.Cylinder(m * T(0f, 5.15f, -0.13f) * Matrix4x4.Rotate(Quaternion.Euler(90f, 0f, 0f)), 0.36f, 0.06f, 16, true);
    }

    // Stone lantern, about 1.9 m tall at scale 1. Returns the world position for its light.
    private static Vector3 Lantern(MeshBuilder stone, MeshBuilder glow, Matrix4x4 m, bool lit)
    {
        stone.Box(m * T(0f, 0.125f, 0f), new Vector3(0.7f, 0.25f, 0.7f));
        stone.Box(m * T(0f, 0.32f, 0f), new Vector3(0.5f, 0.14f, 0.5f));
        stone.Cylinder(m * T(0f, 0.39f, 0f), 0.13f, 0.62f, 8, false);
        stone.Box(m * T(0f, 1.06f, 0f), new Vector3(0.62f, 0.1f, 0.62f));
        foreach (Vector2 c in new[] { new Vector2(-0.22f, -0.22f), new Vector2(0.22f, -0.22f), new Vector2(-0.22f, 0.22f), new Vector2(0.22f, 0.22f) })
        {
            stone.Box(m * T(c.x, 1.31f, c.y), new Vector3(0.09f, 0.4f, 0.09f));
        }
        if (lit)
        {
            glow.Box(m * T(0f, 1.31f, 0f), new Vector3(0.3f, 0.32f, 0.3f));
        }
        stone.Box(m * T(0f, 1.56f, 0f), new Vector3(0.78f, 0.1f, 0.78f));
        stone.Box(m * T(0f, 1.66f, 0f), new Vector3(0.56f, 0.1f, 0.56f));
        stone.Box(m * T(0f, 1.76f, 0f), new Vector3(0.32f, 0.1f, 0.32f));
        stone.Box(m * T(0f, 1.88f, 0f), new Vector3(0.14f, 0.14f, 0.14f));
        return m.MultiplyPoint3x4(new Vector3(0f, 1.31f, 0f));
    }

    private static Light AddLight(Transform parent, string name, Vector3 position, Color color, float intensity, float range, bool flicker, float flickerAmount)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        Light light = go.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = color;
        light.intensity = intensity;
        light.range = range;
        light.shadows = LightShadows.None;
        if (flicker)
        {
            SerializedObject so = new SerializedObject(go.AddComponent<LightFlicker>());
            so.FindProperty("noiseAmount").floatValue = flickerAmount;
            so.FindProperty("noiseSpeed").floatValue = 6f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        return light;
    }

    private static void Ramp(Transform parent, string name, Vector3 topCenter, Quaternion rotation, float width, float length)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(topCenter - rotation * Vector3.up * 0.2f, rotation);
        go.AddComponent<BoxCollider>().size = new Vector3(width, 0.4f, length);
    }

    private static Transform Group(Transform parent, string name, Vector3 position)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = position;
        return go.transform;
    }

    private static GameObject Part(Transform parent, string meshDir, string name, MeshBuilder mb, Material mat, bool collider)
    {
        if (mb.IsEmpty)
        {
            return null;
        }

        Mesh mesh = mb.ToMesh(name);
        string path = meshDir + name + ".asset";
        AssetDatabase.DeleteAsset(path);
        AssetDatabase.CreateAsset(mesh, path);

        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.SetPositionAndRotation(mb.Origin, Quaternion.identity);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        go.AddComponent<MeshRenderer>().sharedMaterial = mat;
        if (collider)
        {
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }
        return go;
    }

    private static GameObject Instance(Transform parent, string model, Vector3 position, Vector3 euler, float scale)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>(VillageModelDir + model + ".fbx");
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent.gameObject.scene);
        go.transform.SetParent(parent, true);
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(euler));
        go.transform.localScale = Vector3.one * scale;
        return go;
    }

    private static void AddFittedBoxCollider(GameObject go)
    {
        if (go.GetComponentInChildren<Collider>() != null)
        {
            return;
        }

        bool any = false;
        Bounds local = new Bounds();
        foreach (MeshFilter mf in go.GetComponentsInChildren<MeshFilter>())
        {
            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) != 0 ? 1f : -1f, (i & 2) != 0 ? 1f : -1f, (i & 4) != 0 ? 1f : -1f));
                Vector3 p = go.transform.InverseTransformPoint(mf.transform.TransformPoint(corner));
                if (!any) { local = new Bounds(p, Vector3.zero); any = true; }
                else local.Encapsulate(p);
            }
        }
        if (!any)
        {
            return;
        }

        BoxCollider box = go.AddComponent<BoxCollider>();
        box.center = local.center;
        box.size = local.size;
    }

    private static Material Mat(string name)
    {
        return AssetDatabase.LoadAssetAtPath<Material>(VillageMatDir + name + ".mat");
    }

    private static Material ShrineMaterial(string name, string shader, System.Action<Material> setup)
    {
        string path = ShrineDir + "Materials/" + name + ".mat";
        Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(Shader.Find(shader));
            AssetDatabase.CreateAsset(mat, path);
        }
        setup(mat);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void EnsureFolders()
    {
        foreach (string path in new[] { "Assets/@Map/Shrine", "Assets/@Map/Shrine/Meshes", "Assets/@Map/Shrine/Meshes/Village",
                     "Assets/@Map/Shrine/Meshes/Arena", "Assets/@Map/Shrine/Materials", "Assets/@Map/Shrine/Terrain" })
        {
            if (!AssetDatabase.IsValidFolder(path))
            {
                int slash = path.LastIndexOf('/');
                AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
            }
        }
    }

    private static Matrix4x4 T(float x, float y, float z) => Matrix4x4.Translate(new Vector3(x, y, z));
    private static Matrix4x4 TRS(Vector3 p, Quaternion r) => Matrix4x4.TRS(p, r, Vector3.one);
    private static float R(System.Random rng, float min, float max) => min + (float)rng.NextDouble() * (max - min);
    private static float Jitter(System.Random rng, float amount) => R(rng, -amount, amount);

    // ------------------------------------------------------------------ mesh building

    // Accumulates flat-shaded geometry in world space (stored relative to Origin) with UVs in meters / tile.
    private class MeshBuilder
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int> triangles = new List<int>();
        private readonly float tile;

        public Vector3 Origin { get; }
        public bool IsEmpty => vertices.Count == 0;

        public MeshBuilder(Vector3 origin, float tile)
        {
            Origin = origin;
            this.tile = tile;
        }

        // Winding is fixed up so the face points along `outward`.
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 ua, Vector2 ub, Vector2 uc, Vector2 ud, Vector3 outward)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (n.sqrMagnitude < 1e-10f) n = Vector3.Cross(c - a, d - a);
            if (Vector3.Dot(n, outward) < 0f)
            {
                (b, d) = (d, b);
                (ub, ud) = (ud, ub);
                n = -n;
            }
            n.Normalize();
            int i = vertices.Count;
            Add(a, ua, n); Add(b, ub, n); Add(c, uc, n); Add(d, ud, n);
            triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
            triangles.Add(i); triangles.Add(i + 2); triangles.Add(i + 3);
        }

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector2 ua, Vector2 ub, Vector2 uc, Vector3 outward)
        {
            Vector3 n = Vector3.Cross(b - a, c - a);
            if (Vector3.Dot(n, outward) < 0f)
            {
                (b, c) = (c, b);
                (ub, uc) = (uc, ub);
                n = -n;
            }
            n.Normalize();
            int i = vertices.Count;
            Add(a, ua, n); Add(b, ub, n); Add(c, uc, n);
            triangles.Add(i); triangles.Add(i + 1); triangles.Add(i + 2);
        }

        public void Box(Matrix4x4 m, Vector3 size)
        {
            Vector3 h = size * 0.5f;
            Vector3[] c = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                c[i] = new Vector3((i & 1) != 0 ? h.x : -h.x, (i & 2) != 0 ? h.y : -h.y, (i & 4) != 0 ? h.z : -h.z);
            }
            BoxFromCorners(m, c);
        }

        public void JitterBox(Matrix4x4 m, Vector3 size, System.Random rng, float amount)
        {
            Vector3 h = size * 0.5f;
            Vector3[] c = new Vector3[8];
            for (int i = 0; i < 8; i++)
            {
                Vector3 j = new Vector3(Jitter(rng, amount), Jitter(rng, amount), Jitter(rng, amount));
                c[i] = Vector3.Scale(new Vector3((i & 1) != 0 ? 1f : -1f, (i & 2) != 0 ? 1f : -1f, (i & 4) != 0 ? 1f : -1f) + j, h);
            }
            BoxFromCorners(m, c);
        }

        private void BoxFromCorners(Matrix4x4 m, Vector3[] c)
        {
            int[,] faces = { { 1, 3, 7, 5 }, { 0, 2, 6, 4 }, { 2, 3, 7, 6 }, { 0, 1, 5, 4 }, { 4, 5, 7, 6 }, { 0, 1, 3, 2 } };
            Vector3[] dirs = { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back };
            Vector3 offset = m.GetColumn(3);
            Vector2 uvOffset = new Vector2(offset.x + offset.z, offset.y);
            for (int f = 0; f < 6; f++)
            {
                int axis = f / 2;
                Vector3[] p = new Vector3[4];
                Vector2[] uv = new Vector2[4];
                for (int k = 0; k < 4; k++)
                {
                    Vector3 l = c[faces[f, k]];
                    p[k] = m.MultiplyPoint3x4(l);
                    uv[k] = (axis == 0 ? new Vector2(l.z, l.y) : axis == 1 ? new Vector2(l.x, l.z) : new Vector2(l.x, l.y)) + uvOffset;
                }
                Quad(p[0], p[1], p[2], p[3], uv[0], uv[1], uv[2], uv[3], m.MultiplyVector(dirs[f]));
            }
        }

        // Upright cylinder from local y=0 to y=height, smooth-shaded sides.
        public void Cylinder(Matrix4x4 m, float radius, float height, int segments, bool caps)
        {
            Vector3 up = m.MultiplyVector(Vector3.up).normalized;
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 b0 = m.MultiplyPoint3x4(d0 * radius), b1 = m.MultiplyPoint3x4(d1 * radius);
                Vector3 t0 = m.MultiplyPoint3x4(d0 * radius + Vector3.up * height), t1 = m.MultiplyPoint3x4(d1 * radius + Vector3.up * height);
                Vector3 n0 = m.MultiplyVector(d0).normalized, n1 = m.MultiplyVector(d1).normalized;
                float u0 = a0 * radius, u1 = a1 * radius;

                // Order b0, t0, t1, b1 faces outward when cross(t0-b0, t1-b0) agrees with the radial direction.
                bool flip = Vector3.Dot(Vector3.Cross(t0 - b0, t1 - b0), n0 + n1) < 0f;
                int i0 = vertices.Count;
                Add(b0, new Vector2(u0, 0f), n0);
                Add(t0, new Vector2(u0, height), n0);
                Add(t1, new Vector2(u1, height), n1);
                Add(b1, new Vector2(u1, 0f), n1);
                if (flip)
                {
                    triangles.Add(i0); triangles.Add(i0 + 2); triangles.Add(i0 + 1);
                    triangles.Add(i0); triangles.Add(i0 + 3); triangles.Add(i0 + 2);
                }
                else
                {
                    triangles.Add(i0); triangles.Add(i0 + 1); triangles.Add(i0 + 2);
                    triangles.Add(i0); triangles.Add(i0 + 2); triangles.Add(i0 + 3);
                }

                if (caps)
                {
                    Vector3 top = m.MultiplyPoint3x4(Vector3.up * height), bottom = m.MultiplyPoint3x4(Vector3.zero);
                    Vector2 uc = Vector2.zero, ua = new Vector2(d0.x, d0.z) * radius, ub = new Vector2(d1.x, d1.z) * radius;
                    Tri(top, t0, t1, uc, ua, ub, up);
                    Tri(bottom, b0, b1, uc, ua, ub, -up);
                }
            }
        }

        // Flat ring in the local xz plane facing local +y.
        public void Annulus(Matrix4x4 m, float inner, float outer, int segments)
        {
            Vector3 up = m.MultiplyVector(Vector3.up);
            for (int i = 0; i < segments; i++)
            {
                float a0 = i * Mathf.PI * 2f / segments, a1 = (i + 1) * Mathf.PI * 2f / segments;
                Vector3 d0 = new Vector3(Mathf.Cos(a0), 0f, Mathf.Sin(a0)), d1 = new Vector3(Mathf.Cos(a1), 0f, Mathf.Sin(a1));
                Vector3 p0 = d0 * inner, p1 = d0 * outer, p2 = d1 * outer, p3 = d1 * inner;
                Quad(m.MultiplyPoint3x4(p0), m.MultiplyPoint3x4(p1), m.MultiplyPoint3x4(p2), m.MultiplyPoint3x4(p3),
                    new Vector2(p0.x, p0.z), new Vector2(p1.x, p1.z), new Vector2(p2.x, p2.z), new Vector2(p3.x, p3.z), up);
            }
        }

        // Flat up-facing rectangle.
        public void RectXZ(Vector3 center, Vector3 along, Vector3 across, float halfAlong, float halfAcross)
        {
            Vector3 a = along * halfAlong, b = across * halfAcross;
            Vector3 p0 = center - a - b, p1 = center + a - b, p2 = center + a + b, p3 = center - a + b;
            Quad(p0, p1, p2, p3, new Vector2(p0.x, p0.z), new Vector2(p1.x, p1.z), new Vector2(p2.x, p2.z), new Vector2(p3.x, p3.z), Vector3.up);
        }

        public Mesh ToMesh(string name)
        {
            Mesh mesh = new Mesh { name = name };
            if (vertices.Count > 65000)
            {
                mesh.indexFormat = IndexFormat.UInt32;
            }
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        private void Add(Vector3 p, Vector2 uv, Vector3 n)
        {
            vertices.Add(p - Origin);
            normals.Add(n);
            uvs.Add(uv / tile);
        }
    }
}
