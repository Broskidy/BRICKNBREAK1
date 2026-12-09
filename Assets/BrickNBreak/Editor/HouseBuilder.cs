using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
#if UNITY_6000_0_OR_NEWER
using PhysicMaterialAlias = UnityEngine.PhysicsMaterial;
using PhysicCombineAlias = UnityEngine.PhysicsMaterialCombine;
#else
using PhysicMaterialAlias = UnityEngine.PhysicMaterial;
using PhysicCombineAlias = UnityEngine.PhysicMaterialCombine;
#endif

namespace BrickNBreak.EditorTools
{
    /// <summary>
    /// Menu: Brick N Break > Build Demo Street
    /// Generates a two-storey house (living room, kitchen, bedroom, bathroom) packed with
    /// breakable possessions, plus a road, parked cars to bounce off, a dog house, a chimney you can
    /// lob bricks down, and a camera with the test BrickThrower.
    /// Everything is made from Unity primitives in a bright low-poly style, so you can later swap any
    /// item for a downloaded model: just keep the Rigidbody + Breakable on the parent object.
    /// </summary>
    public static class HouseBuilder
    {
        const string RootName = "BrickNBreak_Street";
        const string GenFolder = "Assets/BrickNBreak/Generated";

        // House dimensions (metres)
        const float HalfW = 6f;      // x: -6..6
        const float HalfD = 4.5f;    // z: -4.5..4.5
        const float T = 0.2f;        // wall/slab thickness
        const float G = 0.2f;        // ground-floor floor height (top of slab)
        const float StoreyH = 3f;
        const float U = G + StoreyH + T;          // 3.4  upper floor height
        const float Eave = U + StoreyH + T;       // 6.6  top of attic slab
        const float RoofRise = 2.5f;

        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();
        static PhysicMaterialAlias bouncy;
        static Transform root;

        [MenuItem("Brick N Break/Build Demo Street")]
        public static void Build()
        {
            mats.Clear();
            EnsureFolder("Assets", "BrickNBreak");
            EnsureFolder("Assets/BrickNBreak", "Generated");
            EnsureFolder(GenFolder, "Materials");

            var old = GameObject.Find(RootName);
            if (old != null) Undo.DestroyObjectImmediate(old);

            root = new GameObject(RootName).transform;
            Undo.RegisterCreatedObjectUndo(root.gameObject, "Build Brick N Break street");

            bouncy = CreateBouncyMaterial();
            CreateSharedPalette();
            new GameObject("ScoreManager", typeof(ScoreManager)).transform.SetParent(root, false);

            BuildStreet(Group("Street"));
            var house = Group("House");
            BuildShell(Group("Structure", house));
            BuildChimney(Group("Chimney", house));
            BuildLivingRoom(Group("Living Room", house));
            BuildKitchen(Group("Kitchen", house));
            BuildBedroom(Group("Bedroom", house));
            BuildBathroom(Group("Bathroom", house));
            BuildRoomLights(Group("Lights", house));
            BuildGarden(Group("Garden"));
            SetupCamera();

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(EditorSceneManager.GetActiveScene());

            int count = root.GetComponentsInChildren<Breakable>().Length;
            Debug.Log($"[BrickNBreak] Built street with {count} breakable items. Save the scene, then press Play.");
            Selection.activeGameObject = root.gameObject;
        }

        // =====================================================================================
        // Street, cars, garden
        // =====================================================================================
        static void BuildStreet(Transform p)
        {
            Box(p, "Ground", new Vector3(0, -0.1f, 0), new Vector3(90, 0.2f, 60), M("Grass", new Color(0.36f, 0.75f, 0.32f)));
            Box(p, "Road", new Vector3(0, 0.01f, -11f), new Vector3(90, 0.02f, 6f), M("Asphalt", new Color(0.22f, 0.22f, 0.25f)));
            for (float x = -42; x <= 42; x += 4)
                Box(p, "Lane Marking", new Vector3(x, 0.025f, -11f), new Vector3(2f, 0.01f, 0.15f), M("Paint", Color.white), collider: false);
            Box(p, "Pavement (player side)", new Vector3(0, 0.075f, -15.75f), new Vector3(90, 0.15f, 3.5f), M("Pavement", new Color(0.72f, 0.72f, 0.75f)));
            Box(p, "Pavement (house side)", new Vector3(0, 0.075f, -7.25f), new Vector3(90, 0.15f, 1.5f), M("Pavement", Color.white));
            Box(p, "Garden Path", new Vector3(-1.5f, 0.03f, -5.5f), new Vector3(1.2f, 0.06f, 1.9f), M("Pavement", Color.white));

            Car(p, new Vector3(-5.5f, 0f, -9.3f), 90f, M("Car Red", new Color(0.9f, 0.2f, 0.2f)));
            Car(p, new Vector3(5f, 0f, -9.3f), 90f, M("Car Blue", new Color(0.2f, 0.5f, 0.95f)));
            Car(p, new Vector3(14f, 0f, -12.7f), -90f, M("Car Yellow", new Color(1f, 0.8f, 0.15f)));
        }

        static void Car(Transform parent, Vector3 pos, float rotY, Material body)
        {
            var car = Group("Parked Car (bouncy)", parent);
            car.localPosition = pos;
            car.localRotation = Quaternion.Euler(0, rotY, 0);
            var glass = M("Car Window", new Color(0.55f, 0.75f, 0.9f), 0.9f);
            var tyre = M("Tyre", new Color(0.1f, 0.1f, 0.1f));
            Bouncy(Box(car, "Body", new Vector3(0, 0.6f, 0), new Vector3(1.8f, 0.65f, 4.0f), body));
            Bouncy(Box(car, "Cabin", new Vector3(0, 1.17f, -0.2f), new Vector3(1.6f, 0.5f, 2.0f), glass));
            Bouncy(Box(car, "Roof", new Vector3(0, 1.44f, -0.2f), new Vector3(1.65f, 0.06f, 2.05f), body));
            foreach (var x in new[] { -0.9f, 0.9f })
            foreach (var z in new[] { -1.3f, 1.3f })
                Bouncy(Cyl(car, "Wheel", new Vector3(x, 0.33f, z), new Vector3(0.66f, 0.12f, 0.66f), tyre, new Vector3(0, 0, 90)));
            Box(car, "Headlight", new Vector3(0.6f, 0.7f, 2.0f), new Vector3(0.3f, 0.15f, 0.05f), M("Light Yellow", new Color(1f, 1f, 0.7f)), collider: false);
            Box(car, "Headlight", new Vector3(-0.6f, 0.7f, 2.0f), new Vector3(0.3f, 0.15f, 0.05f), M("Light Yellow", Color.white), collider: false);
        }

        static void BuildGarden(Transform p)
        {
            // Dog house (breakable) and a bowl
            var wood = M("Dog House Red", new Color(0.8f, 0.25f, 0.2f));
            var roof = M("Roof", new Color(0.55f, 0.2f, 0.15f));
            var dh = Item(p, "Dog House", new Vector3(4.2f, 0f, -5.6f), 0f, 30f, 300, 80f);
            Part(dh, PrimitiveType.Cube, new Vector3(0, 0.05f, 0), new Vector3(1.0f, 0.1f, 1.2f), wood);
            Part(dh, PrimitiveType.Cube, new Vector3(-0.475f, 0.45f, 0), new Vector3(0.05f, 0.8f, 1.2f), wood);
            Part(dh, PrimitiveType.Cube, new Vector3(0.475f, 0.45f, 0), new Vector3(0.05f, 0.8f, 1.2f), wood);
            Part(dh, PrimitiveType.Cube, new Vector3(0, 0.45f, 0.575f), new Vector3(1.0f, 0.8f, 0.05f), wood);
            Part(dh, PrimitiveType.Cube, new Vector3(-0.33f, 0.45f, -0.575f), new Vector3(0.34f, 0.8f, 0.05f), wood);
            Part(dh, PrimitiveType.Cube, new Vector3(0.33f, 0.45f, -0.575f), new Vector3(0.34f, 0.8f, 0.05f), wood);
            Part(dh, PrimitiveType.Cube, new Vector3(0, 0.75f, -0.575f), new Vector3(0.32f, 0.2f, 0.05f), wood);
            Part(dh, PrimitiveType.Cube, new Vector3(-0.28f, 1.0f, 0), new Vector3(0.68f, 0.05f, 1.35f), roof, new Vector3(0, 0, 35));
            Part(dh, PrimitiveType.Cube, new Vector3(0.28f, 1.0f, 0), new Vector3(0.68f, 0.05f, 1.35f), roof, new Vector3(0, 0, -35));
            Bowl(p, "Dog Bowl", new Vector3(3.3f, 0f, -6.2f), M("Bowl Blue", new Color(0.2f, 0.45f, 0.95f)), null);

            // Trees and a hedge
            var trunk = M("Trunk", new Color(0.45f, 0.3f, 0.18f));
            var leaves = M("Leaves", new Color(0.2f, 0.6f, 0.25f));
            foreach (var pos in new[] { new Vector3(-9f, 0, -4f), new Vector3(9.5f, 0, 2f), new Vector3(-10f, 0, 5f) })
            {
                var tree = Group("Tree", p);
                tree.localPosition = pos;
                Cyl(tree, "Trunk", new Vector3(0, 1.2f, 0), new Vector3(0.4f, 1.2f, 0.4f), trunk);
                Prim(tree, PrimitiveType.Sphere, "Canopy", new Vector3(0, 3.2f, 0), Vector3.one * 2.8f, leaves);
            }
            Box(p, "Hedge", new Vector3(-4.5f, 0.45f, -6.5f), new Vector3(3f, 0.9f, 0.6f), leaves);
            Box(p, "Hedge", new Vector3(8f, 0.45f, -6.5f), new Vector3(3f, 0.9f, 0.6f), leaves);
        }

        // =====================================================================================
        // House shell: floors, walls with doors/windows, roof, gables
        // =====================================================================================
        struct Opening
        {
            public float c, w, b, t; public bool glass;
            public Opening(float centre, float width, float bottom, float top, bool glass = true)
            { c = centre; w = width; b = bottom; t = top; this.glass = glass; }
        }

        static void BuildShell(Transform p)
        {
            var outside = M("Wall Cream", new Color(0.98f, 0.9f, 0.7f));
            var inner = M("Wall Mint", new Color(0.7f, 0.9f, 0.8f));
            var floorWood = M("Floor Wood", new Color(0.75f, 0.55f, 0.35f));
            var slab = M("Slab", new Color(0.92f, 0.92f, 0.9f));
            var roof = M("Roof", new Color(0.55f, 0.2f, 0.15f));

            Box(p, "Ground Floor", new Vector3(0, G / 2f, 0), new Vector3(HalfW * 2, G, HalfD * 2), floorWood);
            Box(p, "First Floor", new Vector3(0, G + StoreyH + T / 2f, 0), new Vector3(HalfW * 2, T, HalfD * 2), floorWood);
            Box(p, "Attic Floor", new Vector3(0, U + StoreyH + T / 2f, 0), new Vector3(HalfW * 2, T, HalfD * 2), slab);

            Box(p, "Kitchen Tiles", new Vector3(3.45f, G + 0.005f, 0), new Vector3(4.7f, 0.01f, 8.6f), M("Tiles Checker", new Color(0.95f, 0.95f, 0.98f)), collider: false);
            Box(p, "Bathroom Tiles", new Vector3(2.95f, U + 0.005f, 0), new Vector3(5.7f, 0.01f, 8.6f), M("Tiles Aqua", new Color(0.6f, 0.85f, 0.9f)), collider: false);

            float win0 = 0.9f, win1 = 2.3f;
            // --- Ground floor ---
            Wall(p, "Front Wall GF", true, -HalfD + T / 2, -HalfW, HalfW, G, StoreyH, outside,
                new Opening(-4.2f, 1.8f, win0, win1), new Opening(-1.5f, 1.0f, 0f, 2.2f, false), new Opening(3.5f, 2.0f, win0, win1));
            Wall(p, "Back Wall GF", true, HalfD - T / 2, -HalfW, HalfW, G, StoreyH, outside,
                new Opening(-3f, 1.6f, win0, win1), new Opening(3f, 1.6f, 1.2f, 2.4f));
            Wall(p, "Left Wall GF", false, -HalfW + T / 2, -HalfD + T, HalfD - T, G, StoreyH, outside,
                new Opening(-2.2f, 1.6f, win0, win1), new Opening(1.5f, 0.8f, 0f, 1.0f, false)); // second = fireplace
            Wall(p, "Right Wall GF", false, HalfW - T / 2, -HalfD + T, HalfD - T, G, StoreyH, outside,
                new Opening(-1.5f, 1.4f, win0, win1));
            Wall(p, "Kitchen Divider", false, 1.0f, -HalfD + T, HalfD - T, G, StoreyH, inner,
                new Opening(3.0f, 1.0f, 0f, 2.2f, false));

            // --- Upper floor ---
            Wall(p, "Front Wall 1F", true, -HalfD + T / 2, -HalfW, HalfW, U, StoreyH, outside,
                new Opening(-3f, 1.6f, win0, win1), new Opening(3f, 1.6f, win0, win1));
            Wall(p, "Back Wall 1F", true, HalfD - T / 2, -HalfW, HalfW, U, StoreyH, outside,
                new Opening(-1.5f, 1.2f, 1.2f, 2.4f), new Opening(3f, 1.6f, 1.2f, 2.4f));
            Wall(p, "Left Wall 1F", false, -HalfW + T / 2, -HalfD + T, HalfD - T, U, StoreyH, outside,
                new Opening(-1.5f, 1.4f, win0, win1));
            Wall(p, "Right Wall 1F", false, HalfW - T / 2, -HalfD + T, HalfD - T, U, StoreyH, outside,
                new Opening(-1.5f, 1.4f, win0, win1));
            Wall(p, "Bathroom Divider", false, 0f, -HalfD + T, HalfD - T, U, StoreyH, inner,
                new Opening(1.0f, 1.0f, 0f, 2.2f, false));

            // Front door (breakable, hangs in place until hit)
            var door = Item(p, "Front Door", new Vector3(-1.5f, G, -HalfD + T / 2), 0f, 20f, 150, 50f, attached: true);
            Part(door, PrimitiveType.Cube, new Vector3(0, 1.1f, 0), new Vector3(0.96f, 2.18f, 0.06f), M("Door Teal", new Color(0.1f, 0.6f, 0.6f)));
            Part(door, PrimitiveType.Sphere, new Vector3(0.35f, 1.05f, -0.05f), Vector3.one * 0.07f, M("Brass", new Color(0.9f, 0.75f, 0.3f), 0.8f), collider: false);

            // Roof: two sloped slabs + gable ends
            float halfDepth = HalfD + 0.2f;
            float angle = Mathf.Atan2(RoofRise, halfDepth) * Mathf.Rad2Deg;
            float slopeLen = Mathf.Sqrt(halfDepth * halfDepth + RoofRise * RoofRise) + 0.1f;
            Box(p, "Roof Front", new Vector3(0, Eave + RoofRise / 2f, -halfDepth / 2f), new Vector3(HalfW * 2 + 0.2f, T, slopeLen), roof, new Vector3(-angle, 0, 0));
            Box(p, "Roof Back", new Vector3(0, Eave + RoofRise / 2f, halfDepth / 2f), new Vector3(HalfW * 2 + 0.2f, T, slopeLen), roof, new Vector3(angle, 0, 0));
            var gableMesh = GableMesh(HalfD, RoofRise * HalfD / halfDepth, T);
            Gable(p, "Gable Left", new Vector3(-HalfW + T / 2, Eave, 0), gableMesh, outside);
            Gable(p, "Gable Right", new Vector3(HalfW - T / 2, Eave, 0), gableMesh, outside);
        }

        /// <summary>Builds a wall with rectangular holes. alongX = wall runs along X (front/back walls).</summary>
        static void Wall(Transform p, string name, bool alongX, float fixedCoord, float from, float to,
                         float yBase, float height, Material mat, params Opening[] openings)
        {
            var w = Group(name, p);
            System.Array.Sort(openings, (a, b) => a.c.CompareTo(b.c));
            float cursor = from;
            foreach (var o in openings)
            {
                float o0 = o.c - o.w / 2f, o1 = o.c + o.w / 2f;
                WallPiece(w, alongX, fixedCoord, cursor, o0, yBase, yBase + height, mat);
                WallPiece(w, alongX, fixedCoord, o0, o1, yBase, yBase + o.b, mat);
                WallPiece(w, alongX, fixedCoord, o0, o1, yBase + o.t, yBase + height, mat);
                if (o.glass) WindowPane(w, alongX, fixedCoord, o, yBase);
                cursor = o1;
            }
            WallPiece(w, alongX, fixedCoord, cursor, to, yBase, yBase + height, mat);
        }

        static void WallPiece(Transform p, bool alongX, float fixedCoord, float a0, float a1, float y0, float y1, Material mat)
        {
            if (a1 - a0 < 0.01f || y1 - y0 < 0.01f) return;
            float mid = (a0 + a1) / 2f, len = a1 - a0;
            Vector3 pos = alongX ? new Vector3(mid, (y0 + y1) / 2f, fixedCoord) : new Vector3(fixedCoord, (y0 + y1) / 2f, mid);
            Vector3 size = alongX ? new Vector3(len, y1 - y0, T) : new Vector3(T, y1 - y0, len);
            Box(p, "Wall", pos, size, mat);
        }

        static void WindowPane(Transform p, bool alongX, float fixedCoord, Opening o, float yBase)
        {
            Vector3 pos = alongX ? new Vector3(o.c, yBase + o.b, fixedCoord) : new Vector3(fixedCoord, yBase + o.b, o.c);
            var pane = Item(p, "Window", pos, alongX ? 0f : 90f, 2f, 50, 4f, attached: true);
            pane.GetComponent<Breakable>().chunkSize = 0.18f;
            pane.GetComponent<Breakable>().burstSpeed = 4f;
            pane.GetComponent<Breakable>().hitterKeepsSpeed = 0.85f;
            Part(pane, PrimitiveType.Cube, new Vector3(0, (o.t - o.b) / 2f, 0), new Vector3(o.w - 0.02f, o.t - o.b - 0.02f, 0.04f), GlassMat());
        }

        static Material GlassMat() => M("Glass", new Color(0.6f, 0.85f, 1f, 0.3f), 0.95f, transparent: true);

        // =====================================================================================
        // Chimney: hollow shaft outside the left wall, with a ramp into the living-room fireplace
        // =====================================================================================
        static void BuildChimney(Transform p)
        {
            var brick = M("Chimney Brick", new Color(0.75f, 0.32f, 0.22f));
            float top = 9.6f;
            Box(p, "Shaft Outer", new Vector3(-6.9f, top / 2f, 1.5f), new Vector3(0.2f, top, 1.2f), brick);
            Box(p, "Shaft Front", new Vector3(-6.5f, top / 2f, 1.0f), new Vector3(1.0f, top, 0.2f), brick);
            Box(p, "Shaft Back", new Vector3(-6.5f, top / 2f, 2.0f), new Vector3(1.0f, top, 0.2f), brick);
            Box(p, "Shaft Inner (above roof line)", new Vector3(-6.1f, (U + StoreyH + top) / 2f, 1.5f), new Vector3(0.2f, top - (U + StoreyH), 1.2f), brick);
            Box(p, "Shaft Base", new Vector3(-6.5f, 0.1f, 1.5f), new Vector3(1.0f, 0.2f, 1.2f), brick);
            Box(p, "Soot Ramp", new Vector3(-6.4f, 0.45f, 1.5f), new Vector3(0.95f, 0.08f, 0.8f), M("Soot", new Color(0.15f, 0.15f, 0.15f)), new Vector3(0, 0, -25f));

            // Fireplace surround inside the living room
            var stone = M("Mantel Stone", new Color(0.85f, 0.82f, 0.78f));
            Box(p, "Fireplace Pillar", new Vector3(-5.7f, G + 0.575f, 0.95f), new Vector3(0.2f, 1.15f, 0.15f), stone);
            Box(p, "Fireplace Pillar", new Vector3(-5.7f, G + 0.575f, 2.05f), new Vector3(0.2f, 1.15f, 0.15f), stone);
            Box(p, "Mantelpiece", new Vector3(-5.65f, G + 1.2f, 1.5f), new Vector3(0.3f, 0.08f, 1.5f), stone);
            Box(p, "Hearth", new Vector3(-5.5f, G + 0.005f, 1.5f), new Vector3(0.6f, 0.01f, 1.4f), M("Soot", Color.black), collider: false);
        }

        // =====================================================================================
        // Rooms
        // =====================================================================================
        static void BuildLivingRoom(Transform p)
        {
            float y = G;
            Box(p, "Rug", new Vector3(-2.5f, y + 0.005f, 2.2f), new Vector3(3.2f, 0.01f, 2.4f), M("Rug Purple", new Color(0.55f, 0.3f, 0.7f)), collider: false);

            Sofa(p, new Vector3(-2.5f, y, 3.7f), 0f);
            CoffeeTable(p, new Vector3(-2.5f, y, 2.4f));
            Vase(p, new Vector3(-2.8f, y + 0.43f, 2.4f), M("Vase Pink", new Color(1f, 0.45f, 0.65f)));
            Mug(p, new Vector3(-2.2f, y + 0.43f, 2.5f), M("Mug Orange", new Color(1f, 0.55f, 0.1f)));
            TvStand(p, new Vector3(-2.5f, y, 0.4f));
            Tv(p, new Vector3(-2.5f, y + 0.5f, 0.4f), 180f);
            GameConsole(p, new Vector3(-2.0f, y + 0.5f, 0.3f));
            Armchair(p, new Vector3(-4.6f, y, -2.6f), -135f);
            Bookshelf(p, new Vector3(0.65f, y, -2.0f), 90f);
            FloorLamp(p, new Vector3(-0.4f, y, 3.9f));
            PlantPot(p, new Vector3(-5.3f, y, -3.85f));
            PlantPot(p, new Vector3(0.4f, y, 0.6f));
            Picture(p, new Vector3(-2.5f, y + 1.9f, HalfD - T - 0.03f), 0f, M("Art Sunset", new Color(1f, 0.5f, 0.2f)));
            Picture(p, new Vector3(-HalfW + T + 0.03f, y + 2.0f, 1.5f), -90f, M("Art Sea", new Color(0.2f, 0.6f, 0.9f)));
            CeilingLamp(p, new Vector3(-2.5f, G + StoreyH, 1.5f));

            // Mantelpiece ornaments
            Clock(p, new Vector3(-5.65f, y + 1.24f, 1.5f));
            SmallVase(p, new Vector3(-5.65f, y + 1.24f, 0.95f), M("Vase Gold", new Color(0.95f, 0.75f, 0.2f), 0.7f));
            SmallVase(p, new Vector3(-5.65f, y + 1.24f, 2.05f), M("Vase Gold", Color.white));
        }

        static void BuildKitchen(Transform p)
        {
            float y = G;
            var cabinet = M("Cabinet Yellow", new Color(1f, 0.85f, 0.35f));
            var worktop = M("Worktop", new Color(0.3f, 0.3f, 0.32f), 0.6f);
            Box(p, "Counter", new Vector3(3.0f, y + 0.45f, 4.0f), new Vector3(3.2f, 0.9f, 0.6f), cabinet);
            Box(p, "Worktop", new Vector3(3.0f, y + 0.92f, 3.98f), new Vector3(3.25f, 0.04f, 0.65f), worktop);
            Box(p, "Sink", new Vector3(2.0f, y + 0.945f, 4.0f), new Vector3(0.6f, 0.01f, 0.4f), M("Steel", new Color(0.8f, 0.82f, 0.85f), 0.9f), collider: false);
            float top = y + 0.94f;

            Fridge(p, new Vector3(5.35f, y, 3.9f));
            WashingMachine(p, new Vector3(5.4f, y, 2.85f));
            Microwave(p, new Vector3(3.9f, top, 4.05f));
            Toaster(p, new Vector3(3.2f, top, 4.05f));
            Kettle(p, new Vector3(2.7f, top, 4.05f));
            for (int i = 0; i < 4; i++) Plate(p, new Vector3(1.65f, top + i * 0.025f, 4.05f));
            Mug(p, new Vector3(4.4f, top, 3.85f), M("Mug Red", new Color(0.9f, 0.2f, 0.25f)));
            Mug(p, new Vector3(4.5f, top, 4.1f), M("Mug Blue", new Color(0.2f, 0.4f, 0.9f)));

            DiningTable(p, new Vector3(3.3f, y, -0.8f));
            Chair(p, new Vector3(2.8f, y, -1.55f), 180f);
            Chair(p, new Vector3(3.8f, y, -1.55f), 180f);
            Chair(p, new Vector3(2.8f, y, -0.05f), 0f);
            Chair(p, new Vector3(3.8f, y, -0.05f), 0f);
            float t = y + 0.78f;
            Plate(p, new Vector3(2.8f, t, -1.1f));
            Plate(p, new Vector3(3.8f, t, -1.1f));
            Plate(p, new Vector3(2.8f, t, -0.5f));
            Plate(p, new Vector3(3.8f, t, -0.5f));
            Bowl(p, "Fruit Bowl", new Vector3(3.3f, t, -0.8f), M("Bowl White", new Color(0.95f, 0.95f, 0.95f)),
                new[] { M("Apple", new Color(0.9f, 0.15f, 0.15f)), M("Orange", new Color(1f, 0.6f, 0.1f)), M("Lime", new Color(0.5f, 0.85f, 0.2f)) });
            Bin(p, new Vector3(1.45f, y, 1.6f));
            Picture(p, new Vector3(HalfW - T - 0.03f, y + 1.9f, 0.8f), 90f, M("Art Lemon", new Color(1f, 0.9f, 0.2f)));
            CeilingLamp(p, new Vector3(3.3f, G + StoreyH, -0.8f));
        }

        static void BuildBedroom(Transform p)
        {
            float y = U;
            Box(p, "Rug", new Vector3(-3.3f, y + 0.005f, 1.0f), new Vector3(2.4f, 0.01f, 1.8f), M("Rug Blue", new Color(0.3f, 0.5f, 0.85f)), collider: false);
            Bed(p, new Vector3(-3.5f, y, 3.25f));
            BedsideTable(p, new Vector3(-4.75f, y, 3.95f));
            TableLamp(p, new Vector3(-4.8f, y + 0.5f, 3.95f));
            AlarmClock(p, new Vector3(-4.6f, y + 0.5f, 3.85f));
            Wardrobe(p, new Vector3(-0.45f, y, 3.4f), 90f);
            Desk(p, new Vector3(-3f, y, -3.95f));
            Monitor(p, new Vector3(-3f, y + 0.765f, -4.05f), 180f);
            Keyboard(p, new Vector3(-3f, y + 0.765f, -3.8f));
            Mug(p, new Vector3(-2.5f, y + 0.765f, -3.85f), M("Mug Green", new Color(0.3f, 0.8f, 0.4f)));
            TableLamp(p, new Vector3(-3.5f, y + 0.765f, -4.05f));
            Chair(p, new Vector3(-3f, y, -3.25f), 0f);
            Teddy(p, new Vector3(-5.2f, y, 0.6f));
            Guitar(p, new Vector3(-5.6f, y, -0.6f));
            Picture(p, new Vector3(-3.5f, y + 1.8f, HalfD - T - 0.03f), 0f, M("Art Space", new Color(0.3f, 0.2f, 0.6f)));
            CeilingLamp(p, new Vector3(-3f, U + StoreyH, 0.5f));
        }

        static void BuildBathroom(Transform p)
        {
            float y = U;
            Bath(p, new Vector3(3.4f, y, 3.85f));
            Toilet(p, new Vector3(5.45f, y, 1.0f), 90f);
            Sink(p, new Vector3(0.45f, y, -1.5f), -90f);
            Mirror(p, new Vector3(0.13f, y + 1.55f, -1.5f), -90f);
            LaundryBasket(p, new Vector3(5.2f, y, -3.6f));
            var bottleCols = new[] { new Color(1f, 0.4f, 0.7f), new Color(0.3f, 0.8f, 1f), new Color(0.6f, 1f, 0.4f) };
            for (int i = 0; i < 3; i++)
                Bottle(p, new Vector3(2.75f + i * 0.15f, y + 0.555f, 4.1f), M("Bottle " + i, bottleCols[i], 0.7f));
            Box(p, "Bath Mat", new Vector3(3.4f, y + 0.012f, 3.0f), new Vector3(1.0f, 0.01f, 0.6f), M("Rug Pink", new Color(1f, 0.6f, 0.75f)), collider: false);
            CeilingLamp(p, new Vector3(3f, U + StoreyH, 0.5f));
        }

        static void BuildRoomLights(Transform p)
        {
            bool srp = GraphicsSettings.currentRenderPipeline != null;
            float intensity = srp ? 3f : 1.2f;
            RoomLight(p, new Vector3(-2.5f, G + 2.4f, 0.5f), intensity);
            RoomLight(p, new Vector3(3.4f, G + 2.4f, 0.5f), intensity);
            RoomLight(p, new Vector3(-3f, U + 2.4f, 0.5f), intensity);
            RoomLight(p, new Vector3(3f, U + 2.4f, 0.5f), intensity);
        }

        static void RoomLight(Transform p, Vector3 pos, float intensity)
        {
            var go = new GameObject("Room Light");
            go.transform.SetParent(p, false);
            go.transform.localPosition = pos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.range = 8f;
            l.intensity = intensity;
            l.color = new Color(1f, 0.93f, 0.8f);
            l.shadows = LightShadows.None;
        }

        // =====================================================================================
        // Furniture (each item: parent with Rigidbody + Breakable, children are the visible parts)
        // Local convention: y = 0 is the floor, the item's "front" faces -Z.
        // =====================================================================================
        static void Sofa(Transform p, Vector3 pos, float rot)
        {
            var fabric = M("Sofa Teal", new Color(0.15f, 0.65f, 0.7f));
            var cushion = M("Cushion Orange", new Color(1f, 0.6f, 0.25f));
            var s = Item(p, "Sofa", pos, rot, 40f, 300, 120f);
            Part(s, PrimitiveType.Cube, new Vector3(0, 0.25f, 0), new Vector3(2.0f, 0.4f, 0.9f), fabric);
            Part(s, PrimitiveType.Cube, new Vector3(0, 0.65f, 0.35f), new Vector3(2.0f, 0.6f, 0.2f), fabric);
            Part(s, PrimitiveType.Cube, new Vector3(-0.95f, 0.5f, 0), new Vector3(0.15f, 0.4f, 0.9f), fabric);
            Part(s, PrimitiveType.Cube, new Vector3(0.95f, 0.5f, 0), new Vector3(0.15f, 0.4f, 0.9f), fabric);
            Part(s, PrimitiveType.Cube, new Vector3(-0.45f, 0.51f, -0.05f), new Vector3(0.85f, 0.12f, 0.75f), cushion);
            Part(s, PrimitiveType.Cube, new Vector3(0.45f, 0.51f, -0.05f), new Vector3(0.85f, 0.12f, 0.75f), cushion);
            // throw cushion (separate item)
            var c = Item(p, "Cushion", pos + new Vector3(-0.7f, 0.57f, 0.15f), 0f, 0.5f, 20, 1000f);
            Part(c, PrimitiveType.Cube, new Vector3(0, 0.15f, 0), new Vector3(0.35f, 0.3f, 0.12f), M("Cushion Pink", new Color(1f, 0.4f, 0.6f)));
        }

        static void Armchair(Transform p, Vector3 pos, float rot)
        {
            var fabric = M("Armchair Mustard", new Color(0.9f, 0.7f, 0.2f));
            var a = Item(p, "Armchair", pos, rot, 20f, 150, 70f);
            Part(a, PrimitiveType.Cube, new Vector3(0, 0.25f, 0), new Vector3(0.9f, 0.4f, 0.85f), fabric);
            Part(a, PrimitiveType.Cube, new Vector3(0, 0.65f, 0.33f), new Vector3(0.9f, 0.6f, 0.2f), fabric);
            Part(a, PrimitiveType.Cube, new Vector3(-0.4f, 0.55f, 0), new Vector3(0.12f, 0.25f, 0.85f), fabric);
            Part(a, PrimitiveType.Cube, new Vector3(0.4f, 0.55f, 0), new Vector3(0.12f, 0.25f, 0.85f), fabric);
        }

        static void CoffeeTable(Transform p, Vector3 pos)
        {
            var wood = M("Wood Light", new Color(0.85f, 0.65f, 0.4f));
            var t = Item(p, "Coffee Table", pos, 0f, 12f, 80, 40f);
            Part(t, PrimitiveType.Cube, new Vector3(0, 0.4f, 0), new Vector3(1.1f, 0.06f, 0.6f), wood);
            foreach (var x in new[] { -0.5f, 0.5f }) foreach (var z in new[] { -0.25f, 0.25f })
                Part(t, PrimitiveType.Cube, new Vector3(x, 0.185f, z), new Vector3(0.06f, 0.37f, 0.06f), wood);
        }

        static void TvStand(Transform p, Vector3 pos)
        {
            var t = Item(p, "TV Stand", pos, 0f, 15f, 100, 50f);
            Part(t, PrimitiveType.Cube, new Vector3(0, 0.25f, 0), new Vector3(1.6f, 0.5f, 0.45f), M("Wood Dark", new Color(0.4f, 0.25f, 0.15f)));
        }

        static void Tv(Transform p, Vector3 pos, float rot)
        {
            var black = M("Plastic Black", new Color(0.08f, 0.08f, 0.1f), 0.6f);
            var tv = Item(p, "Big Telly", pos, rot, 10f, 500, 25f);
            Part(tv, PrimitiveType.Cube, new Vector3(0, 0.02f, 0), new Vector3(0.4f, 0.04f, 0.25f), black);
            Part(tv, PrimitiveType.Cube, new Vector3(0, 0.12f, 0.02f), new Vector3(0.08f, 0.2f, 0.04f), black);
            Part(tv, PrimitiveType.Cube, new Vector3(0, 0.55f, 0), new Vector3(1.3f, 0.75f, 0.08f), black);
            Part(tv, PrimitiveType.Cube, new Vector3(0, 0.55f, -0.045f), new Vector3(1.2f, 0.66f, 0.01f), M("Screen Glow", new Color(0.3f, 0.7f, 1f), 0.9f), collider: false);
        }

        static void GameConsole(Transform p, Vector3 pos)
        {
            var c = Item(p, "Games Console", pos, 0f, 3f, 400, 8f);
            Part(c, PrimitiveType.Cube, new Vector3(0, 0.04f, 0), new Vector3(0.3f, 0.08f, 0.25f), M("Plastic White", new Color(0.95f, 0.95f, 0.97f), 0.6f));
        }

        static void Bookshelf(Transform p, Vector3 pos, float rot)
        {
            var wood = M("Wood Dark", Color.white);
            var b = Item(p, "Bookshelf", pos, rot, 25f, 120, 80f);
            Part(b, PrimitiveType.Cube, new Vector3(-0.48f, 0.9f, 0), new Vector3(0.04f, 1.8f, 0.35f), wood);
            Part(b, PrimitiveType.Cube, new Vector3(0.48f, 0.9f, 0), new Vector3(0.04f, 1.8f, 0.35f), wood);
            Part(b, PrimitiveType.Cube, new Vector3(0, 0.9f, 0.16f), new Vector3(1.0f, 1.8f, 0.03f), wood);
            float[] shelves = { 0.05f, 0.62f, 1.19f, 1.76f };
            foreach (var sy in shelves)
                Part(b, PrimitiveType.Cube, new Vector3(0, sy, 0), new Vector3(0.92f, 0.04f, 0.33f), wood);

            var bookCols = new[] { new Color(0.9f, 0.2f, 0.2f), new Color(0.2f, 0.5f, 0.9f), new Color(0.95f, 0.8f, 0.2f),
                                   new Color(0.3f, 0.75f, 0.35f), new Color(0.7f, 0.3f, 0.8f), new Color(1f, 0.5f, 0.1f) };
            for (int s = 0; s < 3; s++)
            for (int i = 0; i < 6; i++)
            {
                Vector3 local = new Vector3(-0.36f + i * 0.13f, shelves[s] + 0.02f, -0.02f);
                Vector3 world = b.TransformPoint(local);
                var book = Item(p, "Book", world, rot, 0.5f, 10, 6f);
                Part(book, PrimitiveType.Cube, new Vector3(0, 0.125f, 0), new Vector3(0.06f, 0.25f, 0.18f), M("Book " + ((s * 6 + i) % 6), bookCols[(s * 6 + i) % 6]));
            }
        }

        static void FloorLamp(Transform p, Vector3 pos)
        {
            var metal = M("Metal Black", new Color(0.1f, 0.1f, 0.1f), 0.7f);
            var l = Item(p, "Floor Lamp", pos, 0f, 3f, 60, 8f);
            Part(l, PrimitiveType.Cylinder, new Vector3(0, 0.02f, 0), new Vector3(0.3f, 0.02f, 0.3f), metal);
            Part(l, PrimitiveType.Cylinder, new Vector3(0, 0.75f, 0), new Vector3(0.04f, 0.73f, 0.04f), metal);
            Part(l, PrimitiveType.Cylinder, new Vector3(0, 1.5f, 0), new Vector3(0.4f, 0.15f, 0.4f), M("Lampshade", new Color(1f, 0.95f, 0.75f)));
        }

        static void TableLamp(Transform p, Vector3 pos)
        {
            var l = Item(p, "Table Lamp", pos, 0f, 1f, 50, 4f);
            Part(l, PrimitiveType.Cylinder, new Vector3(0, 0.02f, 0), new Vector3(0.14f, 0.02f, 0.14f), M("Brass", Color.white));
            Part(l, PrimitiveType.Cylinder, new Vector3(0, 0.15f, 0), new Vector3(0.03f, 0.12f, 0.03f), M("Brass", Color.white));
            Part(l, PrimitiveType.Cylinder, new Vector3(0, 0.33f, 0), new Vector3(0.24f, 0.08f, 0.24f), M("Lampshade", Color.white));
        }

        static void CeilingLamp(Transform p, Vector3 ceilingPos)
        {
            var l = Item(p, "Ceiling Light", ceilingPos, 0f, 3f, 120, 5f, attached: true);
            Part(l, PrimitiveType.Cylinder, new Vector3(0, -0.25f, 0), new Vector3(0.02f, 0.25f, 0.02f), M("Metal Black", Color.white), collider: false);
            Part(l, PrimitiveType.Sphere, new Vector3(0, -0.6f, 0), new Vector3(0.45f, 0.3f, 0.45f), M("Lampshade Pink", new Color(1f, 0.55f, 0.7f)));
        }

        static void PlantPot(Transform p, Vector3 pos)
        {
            var pl = Item(p, "Pot Plant", pos, Random.Range(0f, 360f), 5f, 80, 10f);
            Part(pl, PrimitiveType.Cylinder, new Vector3(0, 0.2f, 0), new Vector3(0.4f, 0.2f, 0.4f), M("Terracotta", new Color(0.85f, 0.45f, 0.25f)));
            var leaf = M("Leaves", Color.white);
            Part(pl, PrimitiveType.Sphere, new Vector3(0, 0.6f, 0), new Vector3(0.5f, 0.55f, 0.5f), leaf);
            Part(pl, PrimitiveType.Sphere, new Vector3(0.12f, 0.85f, 0.05f), new Vector3(0.3f, 0.4f, 0.3f), leaf);
        }

        static void Vase(Transform p, Vector3 pos, Material mat)
        {
            var v = Item(p, "Fancy Vase", pos, 0f, 1f, 150, 3f);
            Part(v, PrimitiveType.Cylinder, new Vector3(0, 0.15f, 0), new Vector3(0.16f, 0.15f, 0.16f), mat);
            Part(v, PrimitiveType.Sphere, new Vector3(0, 0.38f, 0), Vector3.one * 0.2f, M("Flowers", new Color(1f, 0.9f, 0.2f)), collider: false);
        }

        static void SmallVase(Transform p, Vector3 pos, Material mat)
        {
            var v = Item(p, "Ornament", pos, 0f, 0.5f, 120, 2f);
            Part(v, PrimitiveType.Cylinder, new Vector3(0, 0.1f, 0), new Vector3(0.1f, 0.1f, 0.1f), mat);
            Part(v, PrimitiveType.Sphere, new Vector3(0, 0.22f, 0), Vector3.one * 0.08f, mat, collider: false);
        }

        static void Clock(Transform p, Vector3 pos)
        {
            var c = Item(p, "Grandma's Clock", pos, -90f, 1f, 200, 3f);
            Part(c, PrimitiveType.Cube, new Vector3(0, 0.15f, 0), new Vector3(0.25f, 0.3f, 0.1f), M("Wood Dark", Color.white));
            Part(c, PrimitiveType.Cylinder, new Vector3(0, 0.17f, -0.055f), new Vector3(0.18f, 0.005f, 0.18f), M("Plastic White", Color.white), new Vector3(90, 0, 0), collider: false);
        }

        static void Picture(Transform p, Vector3 pos, float rot, Material art)
        {
            var pic = Item(p, "Painting", pos, rot, 2f, 100, 6f, attached: true);
            Part(pic, PrimitiveType.Cube, Vector3.zero, new Vector3(0.8f, 0.6f, 0.04f), M("Frame Gold", new Color(0.85f, 0.65f, 0.2f), 0.7f));
            Part(pic, PrimitiveType.Cube, new Vector3(0, 0, -0.022f), new Vector3(0.7f, 0.5f, 0.005f), art, collider: false);
        }

        static void Mug(Transform p, Vector3 pos, Material mat)
        {
            var m = Item(p, "Mug", pos, Random.Range(0f, 360f), 0.3f, 20, 2f);
            Part(m, PrimitiveType.Cylinder, new Vector3(0, 0.05f, 0), new Vector3(0.08f, 0.05f, 0.08f), mat);
            Part(m, PrimitiveType.Cube, new Vector3(0.05f, 0.05f, 0), new Vector3(0.02f, 0.06f, 0.015f), mat, collider: false);
        }

        static void Plate(Transform p, Vector3 pos)
        {
            var pl = Item(p, "Plate", pos, 0f, 0.4f, 25, 2f);
            Part(pl, PrimitiveType.Cylinder, new Vector3(0, 0.01f, 0), new Vector3(0.25f, 0.01f, 0.25f), M("Plate White", new Color(0.97f, 0.97f, 1f), 0.8f));
        }

        static void Bowl(Transform p, string name, Vector3 pos, Material bowlMat, Material[] fruit)
        {
            var b = Item(p, name, pos, 0f, 1.5f, 70, 4f);
            Part(b, PrimitiveType.Cylinder, new Vector3(0, 0.04f, 0), new Vector3(0.3f, 0.04f, 0.3f), bowlMat);
            if (fruit == null) return;
            for (int i = 0; i < fruit.Length; i++)
            {
                float a = i * Mathf.PI * 2f / fruit.Length;
                Part(b, PrimitiveType.Sphere, new Vector3(Mathf.Cos(a) * 0.07f, 0.13f, Mathf.Sin(a) * 0.07f), Vector3.one * 0.1f, fruit[i], collider: false);
            }
        }

        static void Fridge(Transform p, Vector3 pos)
        {
            var white = M("Appliance White", new Color(0.95f, 0.96f, 0.98f), 0.7f);
            var f = Item(p, "Fridge", pos, 0f, 70f, 400, 150f);
            Part(f, PrimitiveType.Cube, new Vector3(0, 0.9f, 0), new Vector3(0.8f, 1.8f, 0.7f), white);
            Part(f, PrimitiveType.Cube, new Vector3(0, 1.2f, -0.355f), new Vector3(0.78f, 0.01f, 0.01f), M("Steel", Color.white), collider: false);
            Part(f, PrimitiveType.Cube, new Vector3(0.3f, 1.45f, -0.37f), new Vector3(0.03f, 0.3f, 0.03f), M("Steel", Color.white), collider: false);
            Part(f, PrimitiveType.Cube, new Vector3(0.3f, 0.8f, -0.37f), new Vector3(0.03f, 0.4f, 0.03f), M("Steel", Color.white), collider: false);
        }

        static void WashingMachine(Transform p, Vector3 pos)
        {
            var w = Item(p, "Washing Machine", pos, -90f, 60f, 300, 120f);
            Part(w, PrimitiveType.Cube, new Vector3(0, 0.425f, 0), new Vector3(0.6f, 0.85f, 0.6f), M("Appliance White", Color.white));
            Part(w, PrimitiveType.Cylinder, new Vector3(0, 0.4f, -0.3f), new Vector3(0.38f, 0.01f, 0.38f), M("Car Window", Color.white), new Vector3(90, 0, 0), collider: false);
        }

        static void Microwave(Transform p, Vector3 pos)
        {
            var m = Item(p, "Microwave", pos, 0f, 12f, 250, 30f);
            Part(m, PrimitiveType.Cube, new Vector3(0, 0.15f, 0), new Vector3(0.5f, 0.3f, 0.35f), M("Steel", Color.white));
            Part(m, PrimitiveType.Cube, new Vector3(-0.05f, 0.15f, -0.176f), new Vector3(0.3f, 0.2f, 0.005f), M("Plastic Black", Color.white), collider: false);
        }

        static void Toaster(Transform p, Vector3 pos)
        {
            var t = Item(p, "Toaster", pos, 0f, 2f, 80, 8f);
            Part(t, PrimitiveType.Cube, new Vector3(0, 0.1f, 0), new Vector3(0.28f, 0.2f, 0.16f), M("Toaster Red", new Color(0.95f, 0.25f, 0.3f), 0.7f));
        }

        static void Kettle(Transform p, Vector3 pos)
        {
            var k = Item(p, "Kettle", pos, 0f, 1.5f, 60, 5f);
            Part(k, PrimitiveType.Cylinder, new Vector3(0, 0.12f, 0), new Vector3(0.18f, 0.12f, 0.18f), M("Kettle Mint", new Color(0.5f, 0.9f, 0.8f), 0.7f));
            Part(k, PrimitiveType.Sphere, new Vector3(0, 0.25f, 0), new Vector3(0.12f, 0.06f, 0.12f), M("Plastic Black", Color.white), collider: false);
        }

        static void DiningTable(Transform p, Vector3 pos)
        {
            var wood = M("Wood Light", Color.white);
            var t = Item(p, "Dining Table", pos, 0f, 30f, 150, 90f);
            Part(t, PrimitiveType.Cube, new Vector3(0, 0.75f, 0), new Vector3(1.6f, 0.06f, 0.9f), wood);
            foreach (var x in new[] { -0.72f, 0.72f }) foreach (var z in new[] { -0.38f, 0.38f })
                Part(t, PrimitiveType.Cube, new Vector3(x, 0.36f, z), new Vector3(0.07f, 0.72f, 0.07f), wood);
        }

        static void Chair(Transform p, Vector3 pos, float rot)
        {
            var wood = M("Chair Red", new Color(0.85f, 0.3f, 0.25f));
            var c = Item(p, "Chair", pos, rot, 6f, 50, 20f);
            Part(c, PrimitiveType.Cube, new Vector3(0, 0.45f, 0), new Vector3(0.45f, 0.05f, 0.45f), wood);
            Part(c, PrimitiveType.Cube, new Vector3(0, 0.78f, 0.2f), new Vector3(0.45f, 0.6f, 0.05f), wood);
            foreach (var x in new[] { -0.19f, 0.19f }) foreach (var z in new[] { -0.19f, 0.19f })
                Part(c, PrimitiveType.Cube, new Vector3(x, 0.21f, z), new Vector3(0.04f, 0.42f, 0.04f), wood);
        }

        static void Bin(Transform p, Vector3 pos)
        {
            var b = Item(p, "Bin", pos, 0f, 3f, 30, 15f);
            Part(b, PrimitiveType.Cylinder, new Vector3(0, 0.3f, 0), new Vector3(0.35f, 0.3f, 0.35f), M("Steel", Color.white));
        }

        static void Bed(Transform p, Vector3 pos)
        {
            var b = Item(p, "Bed", pos, 0f, 50f, 250, 150f);
            Part(b, PrimitiveType.Cube, new Vector3(0, 0.15f, 0), new Vector3(1.5f, 0.3f, 2.0f), M("Wood Light", Color.white));
            Part(b, PrimitiveType.Cube, new Vector3(0, 0.4f, 0), new Vector3(1.45f, 0.2f, 1.95f), M("Plate White", Color.white));
            Part(b, PrimitiveType.Cube, new Vector3(0, 0.53f, -0.25f), new Vector3(1.5f, 0.06f, 1.45f), M("Duvet Blue", new Color(0.3f, 0.55f, 0.95f)));
            Part(b, PrimitiveType.Cube, new Vector3(-0.35f, 0.56f, 0.72f), new Vector3(0.55f, 0.12f, 0.32f), M("Plate White", Color.white));
            Part(b, PrimitiveType.Cube, new Vector3(0.35f, 0.56f, 0.72f), new Vector3(0.55f, 0.12f, 0.32f), M("Plate White", Color.white));
            Part(b, PrimitiveType.Cube, new Vector3(0, 0.55f, 0.98f), new Vector3(1.6f, 1.1f, 0.08f), M("Wood Dark", Color.white));
        }

        static void BedsideTable(Transform p, Vector3 pos)
        {
            var t = Item(p, "Bedside Table", pos, 0f, 8f, 60, 25f);
            Part(t, PrimitiveType.Cube, new Vector3(0, 0.25f, 0), new Vector3(0.45f, 0.5f, 0.4f), M("Wood Light", Color.white));
        }

        static void AlarmClock(Transform p, Vector3 pos)
        {
            var c = Item(p, "Alarm Clock", pos, 30f, 0.4f, 40, 3f);
            Part(c, PrimitiveType.Cube, new Vector3(0, 0.05f, 0), new Vector3(0.14f, 0.1f, 0.06f), M("Toaster Red", Color.white));
        }

        static void Wardrobe(Transform p, Vector3 pos, float rot)
        {
            var w = Item(p, "Wardrobe", pos, rot, 60f, 250, 140f);
            Part(w, PrimitiveType.Cube, new Vector3(0, 1.0f, 0), new Vector3(1.2f, 2.0f, 0.6f), M("Wardrobe Lilac", new Color(0.75f, 0.6f, 0.9f)));
            Part(w, PrimitiveType.Cube, new Vector3(0, 1.0f, -0.301f), new Vector3(0.01f, 1.9f, 0.005f), M("Wood Dark", Color.white), collider: false);
            Part(w, PrimitiveType.Sphere, new Vector3(-0.08f, 1.0f, -0.31f), Vector3.one * 0.04f, M("Brass", Color.white), collider: false);
            Part(w, PrimitiveType.Sphere, new Vector3(0.08f, 1.0f, -0.31f), Vector3.one * 0.04f, M("Brass", Color.white), collider: false);
        }

        static void Desk(Transform p, Vector3 pos)
        {
            var d = Item(p, "Desk", pos, 0f, 20f, 100, 60f);
            var wood = M("Wood Light", Color.white);
            Part(d, PrimitiveType.Cube, new Vector3(0, 0.74f, 0), new Vector3(1.3f, 0.05f, 0.6f), wood);
            foreach (var x in new[] { -0.6f, 0.6f }) foreach (var z in new[] { -0.25f, 0.25f })
                Part(d, PrimitiveType.Cube, new Vector3(x, 0.36f, z), new Vector3(0.05f, 0.72f, 0.05f), wood);
        }

        static void Monitor(Transform p, Vector3 pos, float rot)
        {
            var black = M("Plastic Black", Color.white);
            var m = Item(p, "Gaming Monitor", pos, rot, 5f, 350, 15f);
            Part(m, PrimitiveType.Cube, new Vector3(0, 0.015f, 0), new Vector3(0.25f, 0.03f, 0.18f), black);
            Part(m, PrimitiveType.Cube, new Vector3(0, 0.15f, 0.03f), new Vector3(0.05f, 0.25f, 0.03f), black);
            Part(m, PrimitiveType.Cube, new Vector3(0, 0.33f, 0), new Vector3(0.6f, 0.36f, 0.04f), black);
            Part(m, PrimitiveType.Cube, new Vector3(0, 0.33f, -0.021f), new Vector3(0.56f, 0.32f, 0.005f), M("Screen Glow", Color.white), collider: false);
        }

        static void Keyboard(Transform p, Vector3 pos)
        {
            var k = Item(p, "Keyboard", pos, 0f, 0.8f, 40, 5f);
            Part(k, PrimitiveType.Cube, new Vector3(0, 0.015f, 0), new Vector3(0.45f, 0.03f, 0.15f), M("Plastic White", Color.white));
        }

        static void Teddy(Transform p, Vector3 pos)
        {
            var fur = M("Teddy Brown", new Color(0.7f, 0.45f, 0.25f));
            var t = Item(p, "Teddy Bear", pos, 60f, 0.5f, 75, 8f);
            Part(t, PrimitiveType.Sphere, new Vector3(0, 0.15f, 0), new Vector3(0.3f, 0.3f, 0.25f), fur);
            Part(t, PrimitiveType.Sphere, new Vector3(0, 0.38f, 0), Vector3.one * 0.2f, fur);
            Part(t, PrimitiveType.Sphere, new Vector3(-0.08f, 0.48f, 0), Vector3.one * 0.07f, fur, collider: false);
            Part(t, PrimitiveType.Sphere, new Vector3(0.08f, 0.48f, 0), Vector3.one * 0.07f, fur, collider: false);
        }

        static void Guitar(Transform p, Vector3 pos)
        {
            var g = Item(p, "Guitar", pos, 90f, 3f, 250, 10f);
            var body = M("Guitar Orange", new Color(0.95f, 0.5f, 0.15f), 0.7f);
            // lying flat on the floor
            Part(g, PrimitiveType.Cylinder, new Vector3(0, 0.05f, 0), new Vector3(0.38f, 0.05f, 0.38f), body);
            Part(g, PrimitiveType.Cylinder, new Vector3(0, 0.05f, 0.3f), new Vector3(0.3f, 0.05f, 0.3f), body);
            Part(g, PrimitiveType.Cube, new Vector3(0, 0.02f, 0.75f), new Vector3(0.06f, 0.04f, 0.6f), M("Wood Dark", Color.white));
        }

        static void Bath(Transform p, Vector3 pos)
        {
            var b = Item(p, "Bath", pos, 0f, 80f, 300, 200f);
            Part(b, PrimitiveType.Cube, new Vector3(0, 0.275f, 0), new Vector3(1.7f, 0.55f, 0.75f), M("Appliance White", Color.white));
            Part(b, PrimitiveType.Cube, new Vector3(0, 0.552f, 0), new Vector3(1.55f, 0.005f, 0.6f), M("Bath Water", new Color(0.4f, 0.75f, 1f), 0.95f), collider: false);
            Part(b, PrimitiveType.Cylinder, new Vector3(-0.75f, 0.65f, 0), new Vector3(0.04f, 0.1f, 0.04f), M("Steel", Color.white), collider: false);
            // rubber duck
            var d = Item(p, "Rubber Duck", pos + new Vector3(0.2f, 0.555f, 0f), 45f, 0.1f, 100, 1000f);
            Part(d, PrimitiveType.Sphere, new Vector3(0, 0.05f, 0), new Vector3(0.12f, 0.1f, 0.15f), M("Duck Yellow", new Color(1f, 0.9f, 0.1f)));
            Part(d, PrimitiveType.Sphere, new Vector3(0, 0.12f, -0.05f), Vector3.one * 0.08f, M("Duck Yellow", Color.white), collider: false);
        }

        static void Toilet(Transform p, Vector3 pos, float rot)
        {
            var white = M("Appliance White", Color.white);
            var t = Item(p, "Toilet", pos, rot, 25f, 200, 40f);
            Part(t, PrimitiveType.Cube, new Vector3(0, 0.2f, -0.03f), new Vector3(0.4f, 0.4f, 0.5f), white);
            Part(t, PrimitiveType.Cube, new Vector3(0, 0.42f, -0.05f), new Vector3(0.42f, 0.04f, 0.5f), M("Toilet Seat", new Color(0.4f, 0.8f, 0.9f)));
            Part(t, PrimitiveType.Cube, new Vector3(0, 0.62f, 0.25f), new Vector3(0.45f, 0.45f, 0.18f), white);
        }

        static void Sink(Transform p, Vector3 pos, float rot)
        {
            var white = M("Appliance White", Color.white);
            var s = Item(p, "Sink", pos, rot, 15f, 150, 30f);
            Part(s, PrimitiveType.Cube, new Vector3(0, 0.4f, 0.05f), new Vector3(0.15f, 0.8f, 0.15f), white);
            Part(s, PrimitiveType.Cube, new Vector3(0, 0.85f, 0), new Vector3(0.6f, 0.15f, 0.45f), white);
            Part(s, PrimitiveType.Cylinder, new Vector3(0, 0.98f, 0.17f), new Vector3(0.03f, 0.06f, 0.03f), M("Steel", Color.white), collider: false);
        }

        static void Mirror(Transform p, Vector3 pos, float rot)
        {
            var m = Item(p, "Mirror", pos, rot, 3f, 150, 3f, attached: true);
            m.GetComponent<Breakable>().chunkSize = 0.15f;
            Part(m, PrimitiveType.Cube, Vector3.zero, new Vector3(0.6f, 0.8f, 0.04f), M("Frame Gold", Color.white));
            Part(m, PrimitiveType.Cube, new Vector3(0, 0, -0.022f), new Vector3(0.52f, 0.72f, 0.005f), M("Mirror", new Color(0.8f, 0.9f, 0.95f), 1f), collider: false);
        }

        static void LaundryBasket(Transform p, Vector3 pos)
        {
            var b = Item(p, "Laundry Basket", pos, 0f, 2f, 30, 10f);
            Part(b, PrimitiveType.Cylinder, new Vector3(0, 0.25f, 0), new Vector3(0.45f, 0.25f, 0.45f), M("Wicker", new Color(0.85f, 0.7f, 0.45f)));
        }

        static void Bottle(Transform p, Vector3 pos, Material mat)
        {
            var b = Item(p, "Shampoo", pos, 0f, 0.3f, 15, 2f);
            Part(b, PrimitiveType.Cylinder, new Vector3(0, 0.09f, 0), new Vector3(0.07f, 0.09f, 0.07f), mat);
        }

        // =====================================================================================
        // Low-level helpers
        // =====================================================================================
        static Transform Group(string name, Transform parent = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent != null ? parent : root, false);
            return go.transform;
        }

        static Transform Item(Transform parent, string name, Vector3 pos, float rotY, float mass, int points, float health, bool attached = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0, rotY, 0);
            var rb = go.AddComponent<Rigidbody>();
            rb.mass = mass;
            rb.isKinematic = attached;
            // Speculative CCD stops a fast brick passing straight through thin things (glass, plates, books)
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var b = go.AddComponent<Breakable>();
            b.displayName = name;
            b.points = points;
            b.health = health;
            b.startsAttached = attached;
            b.minImpulseToDamage = Mathf.Min(1.5f, health * 0.3f);
            return go.transform;
        }

        static GameObject Part(Transform item, PrimitiveType type, Vector3 localPos, Vector3 scale, Material mat, Vector3? euler = null, bool collider = true)
        {
            return Prim(item, type, item.name + " part", localPos, scale, mat, euler, collider);
        }

        static GameObject Prim(Transform parent, PrimitiveType type, string name, Vector3 localPos, Vector3 scale, Material mat, Vector3? euler = null, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler ?? Vector3.zero);
            go.transform.localScale = scale;
            if (mat != null) go.GetComponent<MeshRenderer>().sharedMaterial = mat;

            var col = go.GetComponent<Collider>();
            if (!collider)
            {
                Object.DestroyImmediate(col);
            }
            else if (type == PrimitiveType.Cylinder)
            {
                // Unity's cylinder uses a capsule collider, which turns flat discs (plates) into balls.
                Object.DestroyImmediate(col);
                go.AddComponent<BoxCollider>();
            }
            return go;
        }

        static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, Vector3? euler = null, bool collider = true)
            => Prim(parent, PrimitiveType.Cube, name, pos, size, mat, euler, collider);

        static GameObject Cyl(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, Vector3? euler = null)
            => Prim(parent, PrimitiveType.Cylinder, name, pos, size, mat, euler);

        static void Bouncy(GameObject go)
        {
            var c = go.GetComponent<Collider>();
            if (c != null) c.sharedMaterial = bouncy;
        }

        static void Gable(Transform parent, string name, Vector3 pos, Mesh mesh, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
        }

        /// <summary>Triangular prism: base on y=0 from z=-halfBase..halfBase, apex at y=height, thickness along x.</summary>
        static Mesh GableMesh(float halfBase, float height, float thickness)
        {
            string path = GenFolder + "/GableMesh.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null) { mesh = new Mesh { name = "Gable" }; AssetDatabase.CreateAsset(mesh, path); }
            mesh.Clear();

            float h = thickness / 2f;
            Vector3 A0 = new Vector3(-h, 0, -halfBase), B0 = new Vector3(-h, 0, halfBase), C0 = new Vector3(-h, height, 0);
            Vector3 A1 = new Vector3(h, 0, -halfBase), B1 = new Vector3(h, 0, halfBase), C1 = new Vector3(h, height, 0);

            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var tris = new List<int>();
            void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 n)
            {
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), n) < 0) { var tmp = b; b = c; c = tmp; }
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                norms.Add(n); norms.Add(n); norms.Add(n);
                tris.Add(i); tris.Add(i + 1); tris.Add(i + 2);
            }
            void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 n) { Tri(a, b, c, n); Tri(a, c, d, n); }

            Tri(A0, B0, C0, Vector3.left);
            Tri(A1, B1, C1, Vector3.right);
            Quad(A0, B0, B1, A1, Vector3.down);
            Quad(A0, A1, C1, C0, new Vector3(0, halfBase, -height).normalized);
            Quad(B0, C0, C1, B1, new Vector3(0, halfBase, height).normalized);

            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static PhysicMaterialAlias CreateBouncyMaterial()
        {
            string path = GenFolder + "/Bouncy.asset";
            var pm = AssetDatabase.LoadAssetAtPath<PhysicMaterialAlias>(path);
            if (pm == null) { pm = new PhysicMaterialAlias("Bouncy"); AssetDatabase.CreateAsset(pm, path); }
            pm.bounciness = 0.85f;
            pm.dynamicFriction = 0.3f;
            pm.staticFriction = 0.3f;
            pm.bounceCombine = PhysicCombineAlias.Maximum;
            EditorUtility.SetDirty(pm);
            return pm;
        }

        // ---------- Materials (saved as assets so they survive saving the scene) ----------
        /// <summary>Materials that are reused by name in many places, created up front with their real colours.</summary>
        static void CreateSharedPalette()
        {
            M("Appliance White", new Color(0.95f, 0.96f, 0.98f), 0.7f);
            M("Brass", new Color(0.9f, 0.75f, 0.3f), 0.8f);
            M("Car Window", new Color(0.55f, 0.75f, 0.9f), 0.9f);
            M("Duck Yellow", new Color(1f, 0.9f, 0.1f));
            M("Frame Gold", new Color(0.85f, 0.65f, 0.2f), 0.7f);
            M("Lampshade", new Color(1f, 0.95f, 0.75f));
            M("Leaves", new Color(0.2f, 0.6f, 0.25f));
            M("Light Yellow", new Color(1f, 1f, 0.7f));
            M("Metal Black", new Color(0.1f, 0.1f, 0.1f), 0.7f);
            M("Pavement", new Color(0.72f, 0.72f, 0.75f));
            M("Plastic Black", new Color(0.08f, 0.08f, 0.1f), 0.6f);
            M("Plastic White", new Color(0.95f, 0.95f, 0.97f), 0.6f);
            M("Plate White", new Color(0.97f, 0.97f, 1f), 0.8f);
            M("Screen Glow", new Color(0.3f, 0.7f, 1f), 0.9f);
            M("Steel", new Color(0.8f, 0.82f, 0.85f), 0.9f);
            M("Toaster Red", new Color(0.95f, 0.25f, 0.3f), 0.7f);
            M("Vase Gold", new Color(0.95f, 0.75f, 0.2f), 0.7f);
            M("Wood Dark", new Color(0.4f, 0.25f, 0.15f));
            M("Wood Light", new Color(0.85f, 0.65f, 0.4f));
            M("Soot", new Color(0.15f, 0.15f, 0.15f));
        }

        static bool UsingSRP => GraphicsSettings.currentRenderPipeline != null;

        static Shader LitShader()
        {
            Shader s = null;
            if (UsingSRP)
            {
                s = Shader.Find("Universal Render Pipeline/Lit");
                if (s == null) s = Shader.Find("HDRP/Lit");
            }
            if (s == null) s = Shader.Find("Standard");
            return s;
        }

        /// <summary>Gets/creates a material by name. The colour is only used the first time a name is created in a build.</summary>
        static Material M(string name, Color colour, float smoothness = 0.15f, bool transparent = false)
        {
            if (mats.TryGetValue(name, out var cached)) return cached;

            string path = $"{GenFolder}/Materials/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var shader = LitShader();
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            else if (m.shader != shader) m.shader = shader;

            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", colour);
            if (m.HasProperty("_Color")) m.SetColor("_Color", colour);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            if (transparent) MakeTransparent(m);

            EditorUtility.SetDirty(m);
            mats[name] = m;
            return m;
        }

        static void MakeTransparent(Material m)
        {
            m.SetOverrideTag("RenderType", "Transparent");
            if (m.HasProperty("_Surface"))   // URP
            {
                m.SetFloat("_Surface", 1f);
                m.SetFloat("_Blend", 0f);
                m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
                m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                if (m.HasProperty("_SrcBlendAlpha")) m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
                if (m.HasProperty("_DstBlendAlpha")) m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                m.SetFloat("_ZWrite", 0f);
                m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            }
            else                              // Built-in Standard shader
            {
                m.SetFloat("_Mode", 3f);
                m.SetInt("_SrcBlend", (int)BlendMode.One);
                m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                m.SetInt("_ZWrite", 0);
                m.DisableKeyword("_ALPHATEST_ON");
                m.DisableKeyword("_ALPHABLEND_ON");
                m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            }
            m.renderQueue = (int)RenderQueue.Transparent;
        }

        // ---------- Camera ----------
        static void SetupCamera()
        {
            var cam = Camera.main;
            if (cam == null)
            {
                var go = new GameObject("Main Camera") { tag = "MainCamera" };
                cam = go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
                Undo.RegisterCreatedObjectUndo(go, "Create camera");
            }
            Undo.RecordObject(cam.transform, "Move camera");
            cam.transform.position = new Vector3(0f, 1.8f, -16.5f);
            cam.transform.LookAt(new Vector3(0f, 3f, 0f));
            cam.fieldOfView = 60f;

            var thrower = cam.GetComponent<BrickThrower>();
            if (thrower == null) thrower = Undo.AddComponent<BrickThrower>(cam.gameObject);
            thrower.brickMaterial = M("Brick", new Color(0.78f, 0.3f, 0.2f));
            EditorUtility.SetDirty(thrower);
        }

        static void EnsureFolder(string parent, string name)
        {
            if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
        }
    }
}
