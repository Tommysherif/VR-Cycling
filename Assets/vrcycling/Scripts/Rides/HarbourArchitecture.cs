using UnityEngine;
using System.Collections.Generic;

/// <summary>Fixed, spatially batched scenery for the waterfront circuit.</summary>
public static class HarbourArchitecture
{
    public static void Build(RideWorld world)
    {
        var kit = new Harbour(world);
        kit.Viaduct();
        kit.Pylon(65f, true);
        kit.Pylon(194f, true);
        kit.Pylon(world.Length * .53f, false);
        kit.Pylon(world.Length * .53f + 129f, false);
        kit.Wheel(97f);
        kit.Waterfront();
        kit.FinishLights();
    }

    private sealed class Harbour
    {
        readonly RideWorld world;
        readonly Material pier, steel, pearl, stay, amber, cyan, red, glass, lamp;
        readonly System.Random random = new System.Random(7371);
        readonly List<Vector3> centres = new List<Vector3>();
        readonly List<Vector2> offsets = new List<Vector2>();
        readonly List<Color> colours = new List<Color>();
        readonly List<int> indices = new List<int>();

        void Halo(Vector3 p, float radius, Color tint)
        {
            int i = centres.Count;
            for (int k = 0; k < 4; ++k)
            {
                centres.Add(p);
                offsets.Add(new Vector2((k == 0 || k == 3 ? -1 : 1) * radius, (k < 2 ? -1 : 1) * radius));
                colours.Add(tint);
            }
            indices.Add(i); indices.Add(i+1); indices.Add(i+2);
            indices.Add(i); indices.Add(i+2); indices.Add(i+3);
        }

        public void FinishLights()
        {
            var shader = Resources.Load<Shader>("RideArchitecture/Luminaire");
            if (!shader || !shader.isSupported) return;
            var glow = new Material(shader) { name = "Harbour light scatter" };
            world.Own(glow);
            var mesh = new Mesh();
            mesh.SetVertices(centres);
            mesh.SetUVs(0, offsets);
            mesh.SetColors(colours);
            mesh.SetTriangles(indices, 0);
            var renderer = world.AddMesh(glow, mesh).GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        public Harbour(RideWorld world)
        {
            this.world = world;
            pier = ScenicLandmarks.FinishMaterial(world, "rough_concrete", "BBC7D1", 3.15f, 1.24f);
            steel = world.Surface("485564", .6f, .52f);
            pearl = world.Surface("CAD6E2", .4f, .18f, .18f);
            stay = world.Surface("FFF3DC", .35f, .14f, .58f);
            amber = world.Surface("F8B475", .25f, 0, .95f);
            cyan = world.Surface("84CBFA", .25f, 0, 1.07f);
            red = world.Surface("DB4939", .25f, 0, 1.13f);
            lamp = world.Surface("FFDCAD", .25f, 0, 1.88f);

            Shader facade = Resources.Load<Shader>("Rides/HarbourWindows");
            if (facade != null && facade.isSupported)
            {
                glass = new Material(facade) { name = "Harbour curtain wall" };
                glass.SetTexture("_Sky", Resources.Load<Texture2D>("Rides/qwantani_dusk_1_puresky"));
                world.Own(glass);
            }
            else glass = world.Surface("52677F", .84f, .35f);
        }

        public void Viaduct()
        {
            // The post spacing divides the circuit exactly, including the last handrail joint.
            int count = Mathf.Max(1, Mathf.RoundToInt(world.Length / 32f)) * 8;
            float step = world.Length / count;
            for (int i = 0; i < count; ++i)
            {
                float d = i * step;
                Quaternion frame = world.Frame(d);
                if (i % 12 == 0)
                {
                    world.Box(pier, world.Point(d, 0, -4.2f), new Vector3(3.6f, 7, 2.4f), frame);
                    world.Box(pier, world.Point(d, 0, -1.2f), new Vector3(9.4f, 1.1f, 2.6f), frame);
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    float edge = 4.69f * side;
                    Vector3 a = world.Point(d, edge);
                    Vector3 b = world.Point(d + step, edge);
                    Vector3 up = Vector3.up;
                    world.Beam(pier, a + up * .08f, b + up * .08f, .31f, .24f);
                    world.Box(steel, a + up * .61f, new Vector3(.105f, .91f, .11f), frame);
                    world.Beam(steel, a + up * .58f, b + up * .58f, .065f, .07f);
                    world.Beam(pearl, a + up * 1.04f, b + up * 1.04f, .135f, .09f);
                    if (i % 2 == 0)
                        world.Box(amber, a + up * .83f, new Vector3(.122f, .09f, .133f), frame);

                    // Stagger the two rows of cantilever lights.
                    if (i % 8 != (side == 1 ? 2 : 6)) continue;
                    Vector3 elbow = a + up * 6.25f;
                    Vector3 tip = elbow + frame * new Vector3(-side * 1.45f, .87f, 0);
                    world.Beam(steel, a, elbow, .145f, .145f);
                    world.Beam(steel, elbow, tip, .145f, .145f);
                    Vector3 head = tip + frame * Vector3.left * (side * .49f);
                    world.Box(steel, head, new Vector3(1.12f, .16f, .33f), frame);
                    world.Box(lamp, head - up * .1f, new Vector3(.96f, .065f, .28f), frame);
                    world.Box(steel, a + up * .42f, new Vector3(.29f, .84f, .29f), frame);
                    Halo(head - up * .146f, 1.92f, new Color(.86f, .57f, .29f));
                }
            }
        }

        public void Pylon(float d, bool blue)
        {
            Quaternion frame = world.Frame(d);
            Vector3 axis = frame * Vector3.forward;
            Material strip = blue ? cyan : amber;
            float height = blue ? 36 : 43;
            for (int side = -1; side <= 1; side += 2)
            {
                Vector3 foot = world.Point(d, side * 5.92f);
                Vector3 knee = world.Point(d, side * 8.3f, 9);
                Vector3 peak = world.Point(d, side * .65f, height);
                world.Box(pier, foot - Vector3.up * 3.2f, new Vector3(3.1f, 7.7f, 4.8f), frame);
                world.Beam(pearl, foot, knee, 1.64f, 1.64f);
                world.Beam(pearl, knee - (peak - knee).normalized * .45f, peak, 1.64f, 1.64f);
                for (int dir = -1; dir <= 1; dir += 2)
                {
                    Vector3 inset = axis * (dir * .84f);
                    world.Beam(strip, foot + inset, knee + inset, .14f, .14f);
                    world.Beam(strip, knee + inset, peak + inset, .14f, .14f);
                    // Fan the stays out to anchors on the curved deck, outside the guardrail.
                    for (int j = 0; j < 10; ++j)
                    {
                        Vector3 suspension = Vector3.Lerp(knee, peak, .23f + .08f * j);
                        float anchor = d + dir * (11 + j * 5.5f);
                        Vector3 basePoint = world.Point(anchor, side * 4.98f);
                        world.Box(pier, basePoint, new Vector3(.67f, 1.22f, 1.22f), world.Frame(anchor));
                        world.Beam(stay, suspension, basePoint, .115f, .115f);
                        world.Beam(steel, basePoint, Vector3.MoveTowards(basePoint, suspension, 1.8f), .245f, .245f);
                    }
                }
            }
            world.Box(pearl, world.Point(d, 0, height), new Vector3(3, 1.1f, 1.76f), frame);
            world.Box(red, world.Point(d, 0, height + .76f), new Vector3(.42f, .44f, .42f), frame);
            Halo(world.Point(d, 0, height + .92f), 2.7f, new Color(.65f, .065f, .02f));
        }

        // A pier-mounted observation wheel gives the opening crossing a recognisable landmark.
        public void Wheel(float d)
        {
            Quaternion q = world.Frame(d) * Quaternion.Euler(0, 51, 0);
            Vector3 hub = world.Point(d, 48, 20);
            Vector3 Rim(int i, float r, float z)
            {
                float angle = Mathf.PI * i / 32;
                return hub + q * new Vector3(r * Mathf.Cos(angle), r * Mathf.Sin(angle), z);
            }
            world.Box(pier, hub - Vector3.up * 25, new Vector3(48, 4, 18), q);
            world.Box(steel, hub, new Vector3(3, 3, 6), q);
            for (int k = -1; k <= 1; k += 2)
            {
                Vector3 axle = hub + q * Vector3.forward * (k * 2.6f);
                world.Beam(pearl, axle, hub + q * new Vector3(10, -23, k * 5), 1, 1);
                world.Beam(pearl, axle, hub + q * new Vector3(-10, -23, k * 5), 1, 1);
                for (int i = 0; i < 64; ++i)
                {
                    world.Beam(red, Rim(i, 19, k), Rim(i + 1, 19, k), .29f, .29f);
                    if (i % 2 == 0) world.Beam(pearl, axle, Rim(i, 19, k), .094f, .094f);
                }
            }
            for (int i = 0; i < 64; i += 2)
            {
                Vector3 car = Rim(i, 19.5f, 0);
                world.Box(steel, car, new Vector3(1.76f, 1.92f, 2.8f), q);
                world.Box(i % 6 == 0 ? pearl : amber, car + Vector3.up * .08f, new Vector3(1.82f, .88f, 2.85f), q);
                world.Box(pearl, car + Vector3.up * .83f, new Vector3(1.87f, .22f, 2.92f), q);
                world.Box(steel, car, new Vector3(.12f, 1.1f, 2.94f), q);
                Halo(car + q * new Vector3(0, .11f, -1.47f), 2.68f, new Color(.52f, .25f, .083f));
            }
        }

        public void Waterfront()
        {
            int districts = Mathf.Max(1, Mathf.RoundToInt(world.Length / 180f));
            for (int side = -1; side <= 1; side += 2)
            for (int i = 0; i < districts; ++i)
            {
                // Break up the waterfront with open reaches. Leave room for the wheel's pier.
                if ((side > 0 && i == 0) || (i + side) % 5 == 2) continue;
                float d = (i + (side > 0 ? .5f : .14f)) * world.Length / districts;
                Quaternion q = world.Frame(d);
                float setback = 68 + random.Next(36);
                Vector3 quay = world.Point(d, side * setback, -2.7f);
                world.Box(pier, quay - Vector3.up * 2, new Vector3(79, 4, 111), q);
                // Promenade coping, fenders and restrained pools of light at the quay.
                world.Box(pier, quay + q * new Vector3(-side * 39.5f, -.16f, 0), new Vector3(.76f, .38f, 111), q);
                for (int k = -4; k <= 4; ++k)
                {
                    Vector3 cap = quay + q * new Vector3(-side * 39.88f, 0, k * 12);
                    world.Box(steel, cap - Vector3.up * 1.72f, new Vector3(.54f, 3.96f, .67f), q);
                    if ((k & 1) != 0) continue;
                    Vector3 basePoint = cap + q * new Vector3(side * 1.9f, 0, 0);
                    Vector3 lantern = basePoint + Vector3.up * 4.24f;
                    world.Beam(steel, basePoint, lantern, .13f, .13f);
                    world.Box(amber, lantern, new Vector3(.39f, .68f, .39f), q);
                    world.Box(steel, lantern + Vector3.up * .37f, new Vector3(.64f, .14f, .64f), q);
                    Halo(lantern + q * Vector3.left * (side * .25f), 3.46f, new Color(.75f,.42f,.17f));
                }
                float districtHeight = (i + side) % 4 == 0 ? 1.45f : .93f;
                for (int row = 0; row < 2; ++row)
                for (int j = -1; j <= 1; ++j)
                {
                    float height = (row == 0 ? random.Next(11, 45) : random.Next(28, 92)) * districtHeight;
                    Vector3 lot = quay + q * new Vector3(side * (34 * row - 14), 0, j * 35);
                    Tower(lot, q, height);
                }
                // A deeper, softer silhouette behind select quays establishes city
                // scale without paying for another ring of fully detailed towers.
                if ((i + side + 2) % 3 == 0) continue;
                world.Box(pier, world.Point(d, side * 198, -4.98f), new Vector3(82, 5.36f, 128), q);
                for (int j = -1; j <= 1; ++j)
                {
                    int seed = i * 17 + (j + 1) * 23 + (side + 1) * 7;
                    float h = (35 + seed % 73) * districtHeight;
                    Vector3 distant = world.Point(d, side * (180 + seed % 37), -2.4f + h * .5f) +
                        q * Vector3.forward * (j * 42f);
                    world.Box(glass, distant, new Vector3(19 + seed % 17, h, 21 + seed % 14), q);
                }
            }
        }

        void Tower(Vector3 lot, Quaternion q, float height)
        {
            // A single tiled facade material handles individual rooms without per-window geometry.
            float x = random.Next(16, 28), z = random.Next(15, 29);
            void Floor(Material material, float altitude, float thickness, float scale)
            {
                world.Box(material, lot + Vector3.up * altitude, new Vector3(x * scale, thickness, z * scale), q);
            }
            const float story = 3.45f;
            int count = Mathf.Max(3, Mathf.RoundToInt(height / story));
            height = count * story;
            int style = ((int)x + count) % 4;
            Floor(glass, height * .5f, height, 1);
            Floor(steel, .48f, .95f, 1.08f);
            Floor(steel, story, .44f, 1.1f);
            Floor(pier, height, .72f, 1.03f);
            if (style == 0)
            {
                // Recessed glazing between heavy corner columns and inset plant levels.
                for (int a = -1; a <= 1; a += 2)
                for (int b = -1; b <= 1; b += 2)
                    world.Box(pier, lot + q * new Vector3(a * x * .489f, height * .5f, b * z * .489f),
                        new Vector3(1.31f, height, 1.41f), q);
                for (int k = 6; k < count - 2; k += 6)
                    Floor(steel, story * k, 1.21f, 1.025f);
            }
            else if (style == 1)
            {
                // A narrower office wing steps away from the main tower.
                float wing = Mathf.Max(2, count / 2) * story;
                world.Box(glass, lot + q * new Vector3(x * .47f, wing * .5f, z * .18f),
                    new Vector3(x * .32f, wing, z * .58f), q);
                world.Box(pier, lot + q * new Vector3(x * .47f, wing, z * .18f),
                    new Vector3(x * .34f, .73f, z * .6f), q);
            }
            else if (style == 2)
            {
                for (int k = 2; k < count; k += 2)
                    Floor(pier, story * k, .33f, 1.057f);
            }
            else Floor(steel, height - .6f, 1.2f, 1.047f);
            if (random.Next(3) == 0) Floor(random.Next(2) == 0 ? cyan : amber, height - .43f, .154f, 1.06f);
            if (height > 65)
            {
                Floor(glass, height + story, story * 2, .79f);
                Floor(steel, height + 8.45f, 3.1f, .56f);
                if (style != 2)
                {
                    Floor(steel, height + 16f, 12.5f, .012f);
                    Floor(red, height + 22.34f, .38f, .027f);
                    Halo(lot + Vector3.up * (height + 22.55f), 3.2f, new Color(.41f,.03f,.014f));
                }
            }
            else Floor(steel, height + 1.45f, 2.8f, .39f);
        }
    }
}
