using System.Collections.Generic;
using UnityEngine;

/// <summary>Roadside structures in route coordinates. All measurements are in metres.</summary>
public static partial class ScenicLandmarks
{
    static readonly int[] Villages = { 76, 408, 842, 1235, 1568, 2102, 2490 };
    static readonly int[] Waystations = { 41, 534, 1145, 1748, 2316, 3025 };
    static readonly int[] Ruins = { -354, 728, -1213, 1772, 2246, -2785 };

    public static bool NearShelter(RideRoute route, float metres, float lateral)
    {
        if ((route != RideRoute.Forest && route != RideRoute.Alpine) || lateral < 3 || lateral > 13) return false;
        foreach (int centre in Waystations)
            if (Mathf.Abs(metres - centre) < 6) return true;
        return false;
    }
    // Negative distances indicate an outpost on the left bank of the highway.
    static readonly int[] Outposts = { 92, -541, 968, -1496, -2048, 2425 };
    const int TurbineCount = 13;
    static float TurbineDistance(int i) => i < 6 ? 105f + 109f * i : 1427f + (i - 6) * 133f;
    static float TurbineSide(int i) => (i < 6 ? -1f : 1f) * (56f + i * 35 % 82);

    public static bool KeepClear(bool coast, float metres, float lateral)
    {
        if (coast)
        {
            if (lateral <= 0f) return false;
            if (metres > 28f && metres < 64f && lateral < 34f) return true;
            foreach (int start in Villages)
            {
                float d = metres - start;
                if (lateral > 22f && lateral < 44f && d > -18f && d < 68f) return true;
                if ((Mathf.Abs(d) < 10f || Mathf.Abs(d - 22f) < 10f ||
                     Mathf.Abs(d - 48f) < 10f) && lateral < 23f) return true;
                if (Mathf.Abs(d - 12f) < 11f && lateral > 18f && lateral < 35f) return true;
            }
        }
        else
        {
            if (Mathf.Abs(lateral) > 30f)
            {
                for (int i = 0; i < TurbineCount; i++)
                    if (Mathf.Abs(metres - TurbineDistance(i)) < 53f &&
                        Mathf.Abs(lateral - TurbineSide(i)) < 50f) return true;
            }
            foreach (int station in Outposts)
                if (station * lateral > 0f && Mathf.Abs(metres - Mathf.Abs(station)) < 19f &&
                    Mathf.Abs(lateral) < 24f) return true;
            foreach (int ruin in Ruins)
                if (ruin * lateral > 0f && Mathf.Abs(metres - Mathf.Abs(ruin)) < 11f &&
                    Mathf.Abs(lateral) < 27f) return true;
        }
        return false;
    }

    public static void Coast(RideWorld world)
    {
        var build = new Builder(world);
        build.Seaside();
        build.Finish();
    }

    public static void Desert(RideWorld world)
    {
        var build = new Builder(world);
        build.Badlands();
        build.Finish();
    }

    sealed partial class Builder
    {
        readonly RideWorld world;
        readonly Dictionary<(Material, int, int), Geometry> shapes = new Dictionary<(Material, int, int), Geometry>();
        readonly Material ivory, charcoal, glass, timber, brick;
        Vector3 origin;
        Quaternion basis;

        public Builder(RideWorld world, bool markers = false)
        {
            this.world = world;
            ivory = world.Surface("EAE4D4");
            charcoal = world.Surface("353F41", .42f, .45f);
            if (markers && world.Route != RideRoute.Alpine && world.Route != RideRoute.Forest) return;
            timber = FinishMaterial(world, "weathered_brown_planks", "DEC7BE", 1.95f);
            if (markers) return;
            brick = FinishMaterial(world, "clay_roof_tiles", "FFFFFF", 3.86f, 1.22f);
            Shader windows = Resources.Load<Shader>("Rides/HarbourWindows");
            if (windows && windows.isSupported)
            {
                glass = new Material(windows) { name = "Reflective windows" };
                glass.SetTexture("_Sky", RideWorld.Texture(RideLighting.SkyName(world.Route)));
                glass.SetFloat("_SkyTurn", RideLighting.SkyTurn(world.Route));
                glass.SetFloat("_Daylight", 1);
                world.Own(glass);
            }
            else glass = world.Surface("294451", .78f, .26f);
        }

        // Stay plumb even where the road has a gradient. The front facade faces -Z.
        void Site(float distance, float side, float lift = 0f, float yaw = 0f)
        {
            origin = world.LandPoint(distance, side, lift);
            Vector3 depth = world.Frame(distance) * (side < 0 ? Vector3.left : Vector3.right);
            basis = Quaternion.LookRotation(Vector3.ProjectOnPlane(depth, Vector3.up)) * Quaternion.Euler(0f, yaw, 0f);
        }

        Vector3 P(float x, float y, float z) => origin + basis * new Vector3(x, y, z);
        void Box(Material mat, float x, float y, float z, float w, float h, float d, float pitch = 0f)
        {
            world.Box(mat, P(x, y, z), new Vector3(w, h, d), basis * Quaternion.Euler(pitch, 0f, 0f));
        }

        Geometry Shape(Material mat)
        {
            var cell = (mat, Mathf.FloorToInt(origin.x / 145f), Mathf.FloorToInt(origin.z / 145f));
            if (!shapes.TryGetValue(cell, out Geometry shape)) shapes.Add(cell, shape = new Geometry());
            return shape;
        }

        void Round(Material m, float low, float high, float r0, float r1, int sides = 24)
        {
            Shape(m).Tube(P(0, low, 0), P(0, high, 0), r0, r1, sides);
        }

        public void Finish()
        {
            foreach (var pair in shapes)
                world.AddMesh(pair.Key.Item1, pair.Value.Build());
        }

        public void Seaside()
        {
            Material stone = FinishMaterial(world, "stone_wall_05", "FFEED9", 2.13f, 1.15f);
            Material crimson = FinishMaterial(world, "plastered_wall_03", "C03527", 3.4f, 1.65f);
            Material limewash = FinishMaterial(world, "plastered_wall_03", "F3F8FE", 3.4f, 1.62f);
            Material gold = world.Surface("FFCE76", .6f, .1f, .94f);
            Material teal = world.Surface("326A6C"), blue = world.Surface("365473");
            Material[] facade = { limewash, FinishMaterial(world, "plastered_wall_03", "FFE8C5", 4f, 1.52f),
                FinishMaterial(world, "plastered_wall_03", "E9A782", 4f, 1.6f) };

            Site(46f, 13f, .38f, -43f);
            world.Contact(origin, 6.3f, .74f);
            Round(stone, -3.5f, .2f, 4.7f, 4.26f, 48);
            Round(ivory, .2f, .33f, 4.35f, 4.35f, 48);
            Round(stone, .33f, .55f, 3.45f, 3.3f, 48);
            for (int i = 0; i < 5; i++)
                Round((i & 1) == 0 ? limewash : crimson, .55f + 3.4f * i, 3.95f + 3.4f * i,
                    3f - .24f * i, 2.76f - .24f * i, 48);
            Round(ivory, 17.55f, 18.2f, 1.8f, 2.45f, 48);
            Round(charcoal, 18.2f, 18.42f, 2.53f, 2.53f);
            Round(crimson, 18.42f, 19.28f, 1.54f, 1.54f);
            Round(glass, 19.28f, 20.92f, 1.37f, 1.37f, 12);
            Round(gold, 19.68f, 20.45f, 1.39f, 1.39f, 12);
            Round(charcoal, 20.92f, 21.09f, 1.68f, 1.68f);
            Round(crimson, 21.09f, 22.29f, 1.75f, .16f);
            Round(charcoal, 22.29f, 23.5f, .12f, .035f, 10);
            Box(charcoal, 0, 1.86f, -2.92f, 1.46f, 2.62f, .22f);
            Box(teal, 0, 1.81f, -3.04f, 1.22f, 2.5f, .09f);
            Box(ivory, 0, 3.2f, -3f, 1.82f, .18f, .47f);
            Box(glass, 0, 2.32f, -3.1f, .91f, .86f, .07f);
            Box(teal, 0, 2.32f, -3.15f, .055f, .86f, .05f);
            Box(teal, 0, 2.32f, -3.15f, .91f, .055f, .05f);
            Box(charcoal, -.47f, 1.56f, -3.14f, .14f, .07f, .1f);
            Box(stone, 0, .43f, -3.72f, 2.12f, .24f, 1.44f);
            for (int step = 0; step < 8; ++step)
                Box(stone, 0, -.43f - .17f * step, -4.61f - .32f * step, 2.15f, 1.6f, .33f);
            foreach (int side in new[] {-1,1})
            {
                Box(ivory, side * .75f, 1.82f, -2.94f, .17f, 2.57f, .29f);
                world.Beam(charcoal, P(side, 1.28f, -4.47f), P(side, .22f, -6.43f), .065f, .065f);
                for (int j = 0; j < 3; ++j)
                    Box(charcoal, side, .74f - .53f * j, -4.47f - .98f * j, .065f, 1.13f, .065f);
            }
            for (int i = 0; i < 4; i++)
            {
                float z = -2.64f + .24f * i;
                float y = 5.4f + 3.4f * i;
                Box(charcoal, 0, y, z, .74f, 1.29f, .22f, -4f);
                Box(glass, 0, y, z - .12f, .56f, 1.09f, .04f, -4f);
                Box(ivory, 0, y, z - .15f, .06f, 1.12f, .045f, -4f);
                Box(ivory, 0, y, z - .15f, .62f, .07f, .045f);
                Box(ivory, 0, y - .64f, z - .13f, .94f, .14f, .35f);
                Box(ivory, 0, y + .68f, z - .03f, .97f, .13f, .3f);
            }
            for (int i = 0; i < 24; i++)
            {
                float t = Mathf.PI * i / 12f, u = t + Mathf.PI / 12f;
                float x = Mathf.Cos(t), z = Mathf.Sin(t);
                if ((i & 1) == 0) Box(charcoal, x * 1.4f, 20.13f, z * 1.4f, .11f, 1.77f, .11f);
                Box(charcoal, x * 2.37f, 18.95f, z * 2.37f, .062f, 1.08f, .062f);
                for (int j = 0; j < 2; j++)
                {
                    float h = 18.92f + j * .55f;
                    world.Beam(charcoal, P(x * 2.37f, h, z * 2.37f),
                        P(Mathf.Cos(u) * 2.37f, h, Mathf.Sin(u) * 2.37f), .056f, .056f);
                }
            }

            // Keeper's cottage and a low boundary wall along the headland.
            Site(56f, 11.5f, .22f, -8f);
            Villa(limewash, blue, stone, 7.65f, false, false, false);
            for (int i = 0; i < 7; ++i)
            {
                float d = 32f + 1.95f * i;
                if (i == 4 || i == 5) continue;
                Site(d, 7.27f);
                Box(stone, 0, -.18f, 0, 2.02f, 1.76f, .42f);
                Box(limewash, 0, .745f, 0, 2.03f, .106f, .51f);
                world.Contact(origin, 1.34f, .51f);
            }
            int id = 0;
            foreach (int start in Villages)
            {
                if (start + 56f >= world.Length) continue;
                for (int k = 0; k < 4; k++, id++)
                {
                    bool upper = k == 3;
                    float distance = start + (upper ? 12 : k == 2 ? 48 : k * 22);
                    float setback = upper ? 26f : 13.5f + id % 3 * 1.3f;
                    Site(distance, setback, upper ? .84f : .26f, (id * 7 % 15) - 7f);
                    Villa(facade[(id + id / 5) % facade.Length], (id % 3 == 0) ? blue : teal,
                        stone, 8.4f + id % 4 * .64f, upper || id % 3 == 1, id % 5 == 3, k == 1);
                }
            }

            // Small groups of boats at moorings below the cliff road.
            for (int i = 0; i < 19; i++)
            {
                float metres = 64f + i * 137f + Mathf.Sin(i * .8f) * 66f;
                if (metres >= world.Length) break;
                float offshore = -36f - (i * 31 % 43);
                origin = world.Point(metres, offshore);
                origin.y = -5f;
                Vector3 heading = Vector3.ProjectOnPlane(world.Frame(metres) * Vector3.forward, Vector3.up);
                basis = Quaternion.LookRotation(heading) * Quaternion.Euler(0, i * 67f + 14f, 0);
                Sailboat(i % 4 == 0 ? crimson : blue, 7.2f + i % 5);
            }
        }

        void Villa(Material wall, Material shutter, Material stone, float width, bool tall, bool flat, bool shop)
        {
            world.Contact(origin, width * .78f, .72f);
            float top = tall ? 6.5f : 3.42f;
            float half = width / 2f;
            Box(stone, 0, -3.53f, -.7f, width + 1.8f, 7.06f, 9f);
            Box(ivory, 0, 0f, -.7f, width + 2f, .2f, 9.2f);
            Box(wall, 0, top / 2, 0, width, top, 6.3f);
            Box(ivory, 0, top - .14f, 0, width + .27f, .22f, 6.55f);
            if (flat)
            {
                Box(wall, 0, top + .24f, -3f, width, .52f, .24f);
                Box(ivory, 0, top + .52f, -3f, width + .12f, .1f, .34f);
                for (int side = -1; side <= 1; side += 2)
                    Box(wall, side * (half - .12f), top + .24f, 0, .24f, .52f, 6.2f);
            }
            else
            {
                // Pitch the two roof planes and close both gable ends.
                var ends = Shape(wall);
                ends.Tri(P(half, top, -3.15f), P(half, top + 1.15f, 0), P(half, top, 3.15f));
                ends.Tri(P(-half, top, 3.15f), P(-half, top + 1.15f, 0), P(-half, top, -3.15f));
                for (int sign = -1; sign <= 1; sign += 2)
                {
                    Box(brick, 0, top + .54f, sign * 1.72f, width + .74f, .15f, 3.68f, sign * 20f);
                    Box(charcoal, 0, top - .12f, sign * 3.44f, width + .87f, .14f, .17f);
                    Box(charcoal, sign * (half - .2f), top * .5f, -3.31f, .093f, top, .093f);
                    world.Beam(timber, P(sign * (half + .34f), top - .09f, -3.51f),
                        P(sign * (half + .34f), top + 1.16f, 0), .13f, .18f);
                }
                Box(brick, 0, top + 1.23f, 0, width + .9f, .24f, .24f);
            }
            Box(wall, half * .62f, top + .85f, .84f, .7f, 1.95f, .75f);
            Box(brick, half * .62f, top + 1.85f, .84f, .94f, .15f, .96f);
            Box(shutter, 0, 1.3f, -3.18f, 1.42f, 2.55f, .14f);
            Box(glass, 0, 1.74f, -3.26f, 1.08f, 1.22f, .05f);
            Box(ivory, 0, 2.6f, -3.23f, 1.7f, .17f, .26f);
            for (int floor = 0; floor < (tall ? 2 : 1); floor++)
            {
                float y = 1.79f + floor * 3.04f;
                for (int i = -1; i <= 1; i++)
                {
                    if (floor == 0 && i == 0) continue;
                    float x = i * half * .62f;
                    Box(glass, x, y, -3.18f, 1.27f, 1.66f, .12f);
                    Box(ivory, x, y, -3.26f, .06f, 1.66f, .05f);
                    Box(ivory, x, y + .25f, -3.26f, 1.27f, .08f, .05f);
                    Box(ivory, x, y + .87f, -3.25f, 1.54f, .14f, .24f);
                    Box(ivory, x, y - .86f, -3.25f, 1.54f, .12f, .32f);
                    Box(shutter, x - .93f, y, -3.2f, .5f, 1.68f, .12f);
                    Box(shutter, x + .93f, y, -3.2f, .5f, 1.68f, .12f);
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    Box(glass, side * half, y, -.74f, .15f, 1.66f, 1.27f);
                    Box(ivory, side * (half + .08f), y, -.74f, .065f, 1.66f, .058f);
                    Box(ivory, side * (half + .08f), y + .25f, -.74f, .065f, .07f, 1.27f);
                    Box(ivory, side * half, y + .86f, -.74f, .4f, .12f, 1.55f);
                    Box(ivory, side * half, y - .86f, -.74f, .48f, .13f, 1.55f);
                    Box(shutter, side * half, y, .24f, .21f, 1.68f, .54f);
                    Box(shutter, side * half, y, -1.72f, .21f, 1.68f, .54f);
                }
            }
            if (shop || !tall)
                for (int step = 0; step < 9; ++step)
                    Box(stone, 0, -.65f - .16f * step, -5.41f - .29f * step, 2.24f, 1.19f, .3f);
            if (shop)
            {
                for (int i = -8; i <= 8; i++)
                {
                    Material stripe = (i & 1) == 0 ? shutter : ivory;
                    Box(stripe, i * .44f, 2.72f, -4.2f, .441f, .065f, 2.24f, -14f);
                    Box(stripe, i * .44f, 2.34f, -5.27f, .441f, .23f, .06f);
                }
                Box(timber, -3.64f, 1.2f, -5.14f, .1f, 2.52f, .1f);
                Box(timber, 3.64f, 1.2f, -5.14f, .1f, 2.52f, .1f);
            }
            else if (tall)
            {
                Box(ivory, 0, 3.47f, -3.72f, 3.3f, .2f, 1.3f);
                Box(charcoal, 0, 4.48f, -4.3f, 3.3f, .08f, .08f);
                for (int i = -6; i <= 6; i++)
                    Box(charcoal, i * .26f, 4f, -4.3f, .04f, .96f, .04f);
            }
        }

        void Sailboat(Material paint, float length)
        {
            float bow = length * .5f, stern = -.46f * length;
            var hull = Shape(paint);
            Vector3 nose = P(0, .92f, bow), keel = P(0, -.35f, bow - 1.1f);
            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * length * .14f;
                Vector3 a = P(x * .8f, .65f, stern), b = P(x, .7f, .5f);
                Vector3 c = P(x * .5f, -.4f, .5f), d = P(x * .4f, -.4f, stern);
                hull.Quad(a, b, c, d, s < 0);
                hull.Quad(b, nose, keel, c, s < 0);
                Shape(ivory).Tri(b, P(0, .7f, .5f), nose, s < 0);
            }
            Box(ivory, 0, .48f, stern * .5f, length * .228f, .44f, -stern + 1f);
            Box(ivory, 0, .95f, -.65f, length * .17f, .7f, 2.55f);
            Box(glass, 0, 1.1f, -.65f, length * .177f, .24f, 2.58f);
            Box(charcoal, 0, length * .58f, .52f, .095f, length * 1.16f, .095f);
            Box(charcoal, 0, 1.86f, stern * .35f, .1f, .12f, -stern * .91f);
            var sail = Shape(ivory);
            sail.Cloth(P(0, length * 1.11f, .47f), P(0, 1.92f, .47f), P(0, 1.92f, stern * .8f));
            sail.Cloth(P(0, length, .61f), P(0, 1.44f, .83f), P(0, 1.05f, bow * .96f));
        }

        public void Badlands()
        {
            Material cedar = FinishMaterial(world, "weathered_brown_planks", "FFE6D5", 2.42f, 1.25f);
            Material dry = FinishMaterial(world, "weathered_brown_planks", "D5E0E3", 2.1f, 1.23f);
            Material steel = world.Surface("867C71", .34f, .52f);
            Material sage = world.Surface("637550"), pine = world.Surface("405539");
            Material light = world.Surface("DCAD71", .4f, 0, .46f);
            int id = 0;
            foreach (int station in Outposts)
            {
                float s = Mathf.Abs(station);
                if (s + 30f >= world.Length) continue;
                int side = station > 0 ? 1 : -1;
                Site(s, side * 14f, .36f, id % 2 == 0 ? 4f : -7f);
                world.Contact(origin, 8f, .87f);
                Cabin(id % 2 == 0 ? cedar : dry, id % 3 == 0 ? steel : brick, light);
                if (id % 3 != 2)
                {
                    Site(s - 12f, side * 16f);
                    world.Contact(origin, 3.8f, .64f);
                    WaterTower(steel, cedar);
                }
                Fence(s - 85f, 16, 7.85f * side, dry);
                Fence(s + 16f, 24 + id, 7.85f * side, dry);
                id++;
            }
            Fence(8f, 29, -9.4f, dry);
            Fence(720f, 37, 8.9f, dry);
            Fence(1688f, 42, 9.2f, dry);
            Fence(2640f, 44, -8.4f, dry);

            // Re-use the low-poly scenery from the locally owned Unity sample for
            // a second family of buildings, keeping separate window and wall finishes.
            var ruins = new SampleMesh("Ruins01");
            var tower = new SampleMesh("Building01");
            var works = new SampleMesh("Building02");
            var plaster = FinishMaterial(world, "plastered_wall_03", "FFE7CF", 3.3f, 1.25f);
            var masonry = FinishMaterial(world, "stone_wall_05", "FADDC5", 2.4f);
            for (int j = 0; j < Ruins.Length; ++j)
            {
                int d = Ruins[j];
                float s = Mathf.Abs(d), lateral = 16.2f * Mathf.Sign(d);
                if (s >= world.Length - 19) continue;
                bool derelict = j % 3 == 0;
                Site(s, lateral, derelict ? -.31f : .36f, j % 2 == 0 ? 7 : -17);
                world.Contact(origin, 7.2f, .75f);
                if (derelict)
                    Stamp(ruins, 8.8f, masonry);
                else
                {
                    SampleMesh source = j % 3 == 1 ? works : tower;
                    float width = j % 3 == 1 ? 11.7f : 8.2f;
                    Box(masonry, 0, -1.21f, 0, width + .08f, 2.54f, width * source.aspect + .08f);
                    if (source == works) Stamp(source, width, plaster, glass, dry, steel, masonry, timber);
                    else Stamp(source, width, plaster, dry, steel, glass, masonry);
                }
            }

            // Several staggered rows of turbines, with a long unbuilt section of plain between.
            for (int i = 0; i < TurbineCount; i++)
            {
                float s = TurbineDistance(i);
                if (s >= world.Length) break;
                Site(s, TurbineSide(i), 0f, i < 6 ? 35f : -22f);
                world.Contact(origin, 5.6f, .76f);
                Turbine(44f + i % 4 * 2f, i * 71f);
            }

            var rng = new System.Random(623);
            var cactus = new SampleMesh("Cactus");
            for (float s = 16f; s < world.Length - 6f; s += 9f + (float)rng.NextDouble() * 18f)
            {
                int side = rng.Next(2) == 0 ? 1 : -1;
                float lateral = (10.6f + 16f * (float)rng.NextDouble()) * side;
                if (KeepClear(false, s, lateral)) continue;
                Site(s, lateral, -.16f, rng.Next(-47, 48));
                float height = 2.4f + (float)rng.NextDouble() * 3.1f;
                var plant = rng.Next(2) == 0 ? sage : pine;
                int arms = rng.Next(1, 4);
                if (arms == 1) Stamp(cactus, height * .5f, plant);
                else Saguaro(plant, height, arms);
                world.Contact(origin, 1.38f, .72f);
            }
        }

        sealed class SampleMesh
        {
            internal readonly Vector3[] vertices;
            internal readonly int[][] indices;
            internal readonly float aspect;

            // Convert source units and pivot once per asset. Preserve the FBX's root
            // rotation so that prefabs exported with a different up axis remain upright.
            public SampleMesh(string name)
            {
                var source = Resources.Load<GameObject>("RideTerrain/" + name);
                var filter = source.GetComponentInChildren<MeshFilter>(true);
                Mesh mesh = filter.sharedMesh;
                Matrix4x4 local = filter.transform.localToWorldMatrix;
                vertices = mesh.vertices;
                var bounds = new Bounds(local.MultiplyPoint3x4(vertices[0]), Vector3.zero);
                for (int i = 0; i < vertices.Length; ++i)
                {
                    vertices[i] = local.MultiplyPoint3x4(vertices[i]);
                    bounds.Encapsulate(vertices[i]);
                }
                var foot = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                for (int i = 0; i < vertices.Length; ++i)
                    vertices[i] = (vertices[i] - foot) / bounds.size.x;
                aspect = bounds.size.z / bounds.size.x;
                indices = new int[mesh.subMeshCount][];
                for (int i = 0; i < indices.Length; ++i)
                {
                    indices[i] = mesh.GetTriangles(i);
                    if (local.determinant < 0) System.Array.Reverse(indices[i]);
                }
            }
        }

        void Stamp(SampleMesh model, float width, params Material[] parts)
        {
            Vector3 Position(int v) => origin + basis * (model.vertices[v] * width);
            for (int sub = 0; sub < model.indices.Length; ++sub)
            {
                Geometry batch = Shape(parts[Mathf.Min(sub, parts.Length - 1)]);
                int[] tris = model.indices[sub];
                for (int j = 0; j < tris.Length; j += 3)
                    batch.Tri(Position(tris[j]), Position(tris[j+1]), Position(tris[j+2]));
            }
        }

        void Fence(float s, int count, float side, Material post)
        {
            Vector3 last = Vector3.zero;
            for (int i = 0; i <= count; i++, s += 3.85f)
            {
                Site(s, side);
                float h = 1.29f + Mathf.Sin(s) * .046f;
                Box(post, 0, h * .5f - .15f, 0, .16f, h + .3f, .16f);
                if (i > 0)
                {
                    Vector3 gap = basis * Vector3.back * .08f;
                    for (int j = 0; j < 2; j++)
                    {
                        Vector3 offset = gap + Vector3.up * (.54f + .56f * j);
                        world.Beam(timber, last + offset, origin + offset, .076f, .145f);
                    }
                }
                last = origin;
            }
        }

        void Cabin(Material siding, Material roof, Material light)
        {
            Box(timber, 0, -1.39f, -.8f, 11.7f, 2.78f, 9.4f);
            Box(siding, 0, 1.93f, 0, 11f, 3.86f, 6.4f);
            for (int i = -2; i <= 2; i++)
            {
                Box(timber, i * 2.69f, 1.51f, -5.2f, .17f, 3.02f, .17f);
                Box(timber, i * 2.69f, 3.29f, -4.25f, .13f, .18f, 2.44f, -18f);
            }
            Box(roof, 0, 3.4f, -4.25f, 11.78f, .16f, 2.66f, -18f);
            Box(timber, 0, 2.9f, -5.22f, 11.6f, .22f, .24f);
            Box(roof, 0, 3.91f, .1f, 11.6f, .22f, 6.8f, 3f);
            Box(timber, 0, 4.1f, -3.16f, 11.3f, 1.12f, .32f);
            Box(siding, 0, 4.65f, -3.16f, 11.65f, .16f, .5f);
            Box(charcoal, 0, 1.37f, -3.26f, 1.48f, 2.74f, .22f);
            Box(light, 0, 1.83f, -3.39f, 1.04f, 1.17f, .08f);
            Box(timber, 0, 1.83f, -3.46f, .074f, 1.18f, .065f);
            Box(timber, 0, 1.85f, -3.46f, 1.11f, .081f, .065f);
            Box(siding, 0, 2.51f, -3.44f, 1.39f, .118f, .18f);
            Box(siding, -.51f, 1.06f, -3.43f, .16f, .054f, .13f);
            for (int i = -1; i <= 1; i += 2)
            {
                float x = 3.32f * i;
                Box(timber, x, 1.73f, -3.29f, 2.77f, 1.86f, .22f);
                Box(glass, x, 1.72f, -3.42f, 2.48f, 1.59f, .07f);
                Box(siding, x, 1.72f, -3.48f, .08f, 1.59f, .06f);
                Box(siding, x, 1.72f, -3.48f, 2.52f, .08f, .06f);
                Box(timber, 5.5f * i, 1.72f, -.3f, .21f, 1.74f, 2.4f);
                Box(glass, 5.63f * i, 1.72f, -.3f, .07f, 1.47f, 2.08f);
                Box(timber, 4.02f * i, 1f, -5.21f, 2.68f, .15f, .12f);
                world.Beam(timber, P(2.69f * i, .1f, -5.22f), P(5.38f * i, 1f, -5.22f), .1f, .12f);
            }
            for (int i = 0; i < 8; i++)
                Box(timber, 0, -.79f - i * .17f, -5.66f - i * .32f, 3.2f, 1.29f, .33f);
        }

        void WaterTower(Material steel, Material boards)
        {
            for (int i = -1; i <= 1; i += 2)
            {
                for (int j = -1; j <= 1; j += 2)
                {
                    world.Beam(timber, P(i * 1.9f, -1.5f, j * 1.9f), P(i * 1.25f, 6.1f, j * 1.25f), .26f, .26f);
                    world.Beam(boards, P(i * 1.76f, .1f, j * 1.76f), P(-i * 1.25f, 6f, j * 1.25f), .14f, .17f);
                    world.Beam(boards, P(i * 1.76f, .1f, j * 1.76f), P(i * 1.25f, 6f, -j * 1.25f), .14f, .17f);
                }
            }
            Box(timber, 0, 6.1f, 0, 4.6f, .36f, 4.6f);
            Round(boards, 6.28f, 9.46f, 1.94f, 1.94f);
            for (int i = 0; i < 4; i++)
                Round(charcoal, 6.4f + .94f * i, 6.51f + .94f * i, 1.98f, 1.98f);
            Round(steel, 9.46f, 10.53f, 2.24f, .16f);
        }

        void Saguaro(Material plant, float height, int arms)
        {
            var g = Shape(plant);
            float radius = .115f + height * .022f;
            g.Tube(origin, P(0, height, 0), radius, radius * .86f, 10);
            g.Tube(P(0, height, 0), P(0, height + radius, 0), radius * .86f, .04f, 10);
            for (int j = 0; j < arms; j++)
            {
                float y = height * (.34f + .137f * j);
                float x = (.41f + height * .082f) * (j == 1 ? -1f : 1f);
                Vector3 arm = (j == 2 ? Vector3.back : Vector3.right) * x;
                Vector3 a = origin + Vector3.up * y;
                Vector3 b = a + basis * arm * .72f;
                Vector3 c = a + basis * arm + Vector3.up * .24f;
                Vector3 d = c + Vector3.up * height * (j == 0 ? .29f : .21f);
                float r = radius * .71f;
                g.Tube(a, b, r, r, 8);
                Vector3 axis = (c - b).normalized;
                g.Tube(b - axis * .08f, c + axis * .07f, r, r, 8);
                g.Tube(c - Vector3.up * .07f, d, r, r * .86f, 8);
                g.Tube(d, d + Vector3.up * r, r * .86f, .042f, 8);
            }
        }

        void Turbine(float height, float phase)
        {
            Round(ivory, -5f, height, 1.86f, .87f, 16);
            Box(ivory, 0, height, .87f, 2.96f, 2.67f, 6.86f);
            Box(charcoal, 0, height, 4.33f, 2.46f, 1.54f, .14f);
            Shape(ivory).Tube(P(0, height, -2.4f), P(0, height, -4.38f), 1.27f, 1.27f, 16);
            Shape(ivory).Tube(P(0, height, -4.38f), P(0, height, -5.44f), 1.27f, .24f, 16);

            // One pivot and one draw per rotor. Each blade flares from a cylindrical
            // attachment into a broad shoulder before tapering to a swept tip.
            var rotor = new Geometry();
            for (int i = 0; i < 3; i++)
            {
                Quaternion q = Quaternion.Euler(0, 0, 120f * i);
                Vector3 a = Vector3.zero, b = Vector3.zero, c = Vector3.zero;
                void Section(float span, float leading, float trailing, float thickness)
                {
                    Vector3 d = q * new Vector3(leading, span, 0);
                    Vector3 e = q * new Vector3(trailing, span, -.22f);
                    Vector3 f = q * new Vector3(leading * .66f + trailing * .34f, span, thickness);
                    if (span > 1f)
                    {
                        rotor.Quad(a, d, e, b);
                        rotor.Quad(b, e, f, c);
                        rotor.Quad(c, f, d, a);
                    }
                    a = d; b = e; c = f;
                }
                Section(.82f, -.48f, .48f, .55f);
                Section(3.7f, -.6f, .86f, .59f);
                Section(6.4f, -.68f, 1.93f, .51f);
                Section(12f, -.69f, 1.18f, .36f);
                Section(22f, -.42f, .5f, .16f);
                Section(25f, -.05f, .25f, .03f);
                rotor.Tri(a, c, b);
            }
            Transform fan = world.AddMesh(ivory, rotor.Build());
            fan.localPosition = P(0, height, -3.79f);
            fan.localRotation = basis * Quaternion.Euler(0f, 0f, phase);
            fan.gameObject.AddComponent<ScenicWindRotor>().speed = 38f + Mathf.Repeat(phase, 11f);
        }
    }

    // Closed cylinders share normals around the sides and have separate cap vertices.
    // The material and route cell determine the mesh, not the number of details.
    sealed class Geometry
    {
        readonly List<Vector3> points = new List<Vector3>();
        readonly List<Vector2> uv = new List<Vector2>();
        readonly List<(int,int)> seams = new List<(int,int)>();
        readonly List<int> indices = new List<int>();
        void Face(int a, int b, int c)
        {
            indices.Add(a); indices.Add(b); indices.Add(c);
        }
        public void Tri(Vector3 a, Vector3 b, Vector3 c, bool reverse = false)
        {
            int i = points.Count;
            points.Add(a); points.Add(b); points.Add(c);
            Vector3 n = Vector3.Cross(b - a, c - a).normalized;
            // Project masonry onto the dominant plane. All triangles on one surface
            // share coordinates, including detail meshes imported without UVs.
            Vector3 u = Mathf.Abs(n.y) > .74f ? Vector3.right :
                Mathf.Abs(n.x) > Mathf.Abs(n.z) ? Vector3.forward : Vector3.right;
            Vector3 v = Mathf.Abs(n.y) > .74f ? Vector3.forward : Vector3.up;
            uv.Add(new Vector2(Vector3.Dot(a, u), Vector3.Dot(a, v)));
            uv.Add(new Vector2(Vector3.Dot(b, u), Vector3.Dot(b, v)));
            uv.Add(new Vector2(Vector3.Dot(c, u), Vector3.Dot(c, v)));
            if (reverse) Face(i, i + 2, i + 1);
            else Face(i, i + 1, i + 2);
        }
        public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, bool reverse = false)
        {
            Tri(a, b, c, reverse);
            Tri(a, c, d, reverse);
        }
        public void Cloth(Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 belly = (a + b + c) / 3f + Vector3.right * .38f;
            Tri(a, b, belly); Tri(b, c, belly); Tri(c, a, belly);
            Tri(b, a, belly); Tri(c, b, belly); Tri(a, c, belly);
        }
        public void Tube(Vector3 a, Vector3 b, float r0, float r1, int count)
        {
            Vector3 axis = (b - a).normalized;
            Vector3 u = Vector3.Cross(axis, Mathf.Abs(axis.y) > .94f ? Vector3.forward : Vector3.up).normalized;
            Vector3 v = Vector3.Cross(u, axis);
            int k = points.Count;
            float perimeter = Mathf.PI * (r0 + r1);
            float height = Vector3.Distance(a, b);
            for (int i = 0; i <= count; i++)
            {
                float angle = i == count ? 0 : i * (2f * Mathf.PI / count);
                Vector3 n = Mathf.Cos(angle) * u + Mathf.Sin(angle) * v;
                points.Add(a + n * r0);
                points.Add(b + n * r1);
                uv.Add(new Vector2(i * perimeter / count, 0));
                uv.Add(new Vector2(i * perimeter / count, height));
            }
            seams.Add((k, k + 2 * count));
            for (int i = 0; i < count; i++)
            {
                int from = k + 2 * i, to = from + 2;
                Face(from, from + 1, to + 1);
                Face(from, to + 1, to);
                Tri(a, points[from], points[to]);
                Tri(b, points[to + 1], points[from + 1]);
            }
        }
        public Mesh Build()
        {
            var mesh = new Mesh();
            if (points.Count > 65534) mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(points);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(indices, 0);
            mesh.RecalculateNormals();
            if (seams.Count > 0)
            {
                var normals = mesh.normals;
                foreach (var (start, end) in seams)
                    for (int i = 0; i < 2; ++i)
                        normals[start+i] = normals[end+i] = (normals[start+i] + normals[end+i]).normalized;
                mesh.normals = normals;
            }
            mesh.RecalculateTangents();
            return mesh;
        }
    }
}

// Attached only to the route-owned rotor objects and destroyed along with them.
public sealed class ScenicWindRotor : MonoBehaviour
{
    internal float speed;
    void Update() => transform.Rotate(0f, 0f, speed * Time.deltaTime, Space.Self);
}
