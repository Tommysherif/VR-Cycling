using UnityEngine;

public static partial class ScenicLandmarks
{
    // Metre-based UVs shared by the batched road furniture, stonework and cabins.
    internal static Material FinishMaterial(RideWorld world, string texture, string tint, float size,
        float gain = 1, float relief = .78f)
    {
        string path = "RideArchitecture/" + texture;
        var m = new Material(Resources.Load<Material>("Rides/Road")) { name = texture + " " + tint };
        world.Own(m);
        Color c = RideWorld.Hex(tint);
        m.SetColor("_BaseColor", new Color(c.r * gain, c.g * gain, c.b * gain));
        m.SetTexture("_BaseMap", Resources.Load<Texture2D>(path));
        m.SetTextureScale("_BaseMap", Vector2.one / size);
        m.SetTexture("_BumpMap", Resources.Load<Texture2D>(path + "_n"));
        m.SetFloat("_BumpScale", relief);
        m.SetFloat("_Smoothness", .19f);
        return m;
    }

    public static void TrailSigns(RideWorld world)
    {
        var kit = new Builder(world, markers: true);
        kit.MarkTrail();
        kit.Finish();
    }

    sealed partial class Builder
    {
        public void MarkTrail()
        {
            var route = world.Route;
            bool forest = route == RideRoute.Forest, alpine = route == RideRoute.Alpine;
            if (forest || alpine)
            {
                Material foundation = FinishMaterial(world, "stone_wall_05", "EFE7DE", 2.4f);
                foreach (float station in Waystations)
                {
                    if (station > world.Length - 20) break;
                    Site(station, world.Width + 4.6f, .34f, -5);
                    Shelter(foundation, alpine);
                }
            }

            var paint = world.Surface("F4BC3E", .23f, 0f, .04f);
            var metal = forest ? timber : world.Surface("A7ADA9", .37f, .22f);
            // Follow the next bend. Avoid a sign in front of a cabin or a viewpoint.
            float first = route == RideRoute.Coast ? 12.5f : alpine ? 16f : forest ? 18f : 14f;
            for (float s = first; s < world.Length - 20; s += forest ? 241 : 315)
            {
                if (route == RideRoute.Coast && KeepClear(true, s, 6) ||
                    route == RideRoute.Desert && KeepClear(false, s, 6)) continue;
                float x = world.Width + .98f;
                float turn = Vector3.SignedAngle(world.Frame(s) * Vector3.forward,
                    world.Frame(s + 85) * Vector3.forward, Vector3.up);
                if (!forest && Mathf.Abs(turn) < 8) continue;
                origin = world.LandPoint(s, x);
                basis = Quaternion.LookRotation(Vector3.ProjectOnPlane(
                    world.Frame(s) * Vector3.forward, Vector3.up)) * Quaternion.Euler(0, 9, 0);
                float sign = turn > 0 ? 1 : -1;
                world.Contact(origin, .41f);
                if (forest)
                {
                    // Routed timber blade with a painted arrow. The blade points down the trail.
                    Box(metal, 0, .59f, 0, .15f, 2.04f, .15f);
                    Box(metal, 0, 1.61f, 0, .19f, .08f, .19f);
                    Box(metal, 0, 1.3f, -.1f, .54f, .47f, .085f);
                    Box(paint, 0, 1.26f, -.15f, .064f, .22f, .024f);
                    Shape(paint).Tri(P(-.135f, 1.34f, -.166f), P(0, 1.46f, -.166f), P(.135f, 1.34f, -.166f));
                    Box(paint, 0, .91f, 0, .158f, .07f, .158f);
                    continue;
                }
                Box(metal, 0, .76f, 0, .075f, 2.41f, .067f);
                var q = basis * Quaternion.Euler(0, 0, 45);
                world.Box(metal, P(0, 1.86f, -.05f), new Vector3(.85f, .85f, .035f), q);
                world.Box(charcoal, P(0, 1.86f, -.073f), new Vector3(.813f, .813f, .016f), q);
                world.Box(paint, P(0, 1.86f, -.085f), new Vector3(.749f, .749f, .012f), q);
                // Geometric curved arrow on the plate, with no transparent text layers.
                Box(charcoal, -.098f * sign, 1.68f, -.096f, .085f, .206f, .014f);
                Vector3 last = P(-.098f * sign, 1.777f, -.096f);
                for (int j = 1; j <= 6; ++j)
                {
                    float angle = j * Mathf.PI / 12;
                    Vector3 next = P((.10f - .198f * Mathf.Cos(angle)) * sign,
                        1.777f + .198f * Mathf.Sin(angle), -.096f);
                    // Align to the sign plane even at vertical tangents.
                    world.Box(charcoal, (last + next) * .5f, new Vector3(.085f, .069f, .014f),
                        basis * Quaternion.Euler(0, 0, -(j - .5f) * sign * 15));
                    last = next;
                }
                Shape(charcoal).Tri(P(.09f * sign, 2.124f, -.106f), P(.268f * sign, 1.975f, -.106f),
                    P(.09f * sign, 1.826f, -.106f), sign < 0);
            }
        }

        void Shelter(Material stone, bool snow)
        {
            world.Contact(origin, 4.25f, .78f);
            // Deep stone plinth follows the cut slope, with the entrance toward the road.
            Box(stone, 0, -1.26f, 0, 5.8f, 2.52f, 4.1f);
            Box(timber, 0, .06f, 0, 5.95f, .17f, 4.25f);
            for (int j = 0; j < 3; ++j)
                Box(stone, 0, -.57f - .17f * j, -2.28f - j * .32f, 2.85f, 1.09f, .34f);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int end = -1; end <= 1; end += 2)
                {
                    float x = side * 2.63f, z = end * 1.77f;
                    Box(timber, x, 1.36f, z, .18f, 2.52f, .18f);
                    Box(charcoal, x, .3f, z, .194f, .31f, .194f);
                    world.Beam(timber, P(x, 1.85f, z), P(x - side * .74f, 2.58f, z), .13f, .14f);
                    world.Beam(timber, P(x, 1.85f, z), P(x, 2.58f, z - end * .74f), .13f, .14f);
                }
                Box(timber, 0, 2.53f, side * 1.77f, 6.18f, .24f, .21f);
                Box(timber, side * 2.63f, 2.54f, 0, .22f, .22f, 4f);
                Box(timber, side * 2.63f, 1, 0, .145f, .12f, 3.5f);
                for (int j = -3; j <= 3; ++j)
                    Box(timber, side * 2.63f, .54f, j * .45f, .07f, .85f, .07f);
                Box(timber, 0, 3.04f, side * 1.19f, 6.42f, .16f, 2.85f, side * 32);
                Box(snow ? ivory : charcoal, 0, 3.17f, side * 1.21f, 6.54f,
                    snow ? .19f : .089f, 2.99f, side * 32);
                Box(timber, side * 1.81f, .36f, 1.17f, .19f, .49f, .55f);
                Box(timber, side * 1.81f, .36f, -.58f, .19f, .49f, .55f);
            }
            Box(timber, 0, 1.38f, 1.83f, 5.48f, 2.48f, .17f);
            Box(timber, 0, .61f, 1.17f, 4.8f, .1f, .56f);
            Box(timber, 0, .61f, -.58f, 4.8f, .1f, .56f);
            Box(snow ? ivory : charcoal, 0, 3.94f, 0, 6.58f, .15f, .23f);
        }
    }
}
