// Miguel Rodríguez Gallego
using UnityEngine;

namespace AICookbook.BellWarden
{
    /// <summary>
    ///     The Bell Warden: a tall keeper in bronze with a bell for a helm, a yoke of small bells on its back and the
    ///     clapper of a great bell for a maul. Built from turned and rounded shapes and posed by hand: it gathers itself
    ///     before each blow, lands it and takes its time to straighten.
    /// </summary>
    sealed class BossRig
    {
        static readonly Paint Bronze = new Paint(0xa07a42, 0.9f), DarkBronze = new Paint(0x6a5030, 0.85f), Gold = new Paint(0xd2ac5e, 1f), Iron = new Paint(0x3b3b48, 0.75f),
            Mail = new Paint(0x2a2a33, 0.45f), Verdigris = new Paint(0x548a78, 0.55f), Cloth = new Paint(0x6e2230), ClothDark = new Paint(0x451722), Leather = new Paint(0x3d2b22),
            Wood = new Paint(0x4a3525), Void = new Paint(0x07070a), Ember = new Paint(0xffab38, 0f, 1f), Crack = new Paint(0xff6a20, 0f, 1f);

        const float Thigh = 1.02f, Shin = 1.02f, Upper = 1.0f, Fore = 1.0f, HipHeight = 1.9f;

        struct Pose
        {
            public Vector3 Grip, Haft;
            public float Lean, Twist, Crouch, Forward, Head, Two, Lift, Spin;
            public static Pose Mix(Pose a, Pose b, float t) => new Pose
            {
                Grip = Vector3.LerpUnclamped(a.Grip, b.Grip, t), Haft = Vector3.SlerpUnclamped(a.Haft.normalized, b.Haft.normalized, t),
                Lean = Mathf.LerpUnclamped(a.Lean, b.Lean, t), Twist = Mathf.LerpUnclamped(a.Twist, b.Twist, t), Crouch = Mathf.LerpUnclamped(a.Crouch, b.Crouch, t),
                Forward = Mathf.LerpUnclamped(a.Forward, b.Forward, t), Head = Mathf.LerpUnclamped(a.Head, b.Head, t), Two = Mathf.Lerp(a.Two, b.Two, t),
                Lift = Mathf.LerpUnclamped(a.Lift, b.Lift, t), Spin = Mathf.LerpUnclamped(a.Spin, b.Spin, t)
            };
        }

        static Pose P(float gx, float gy, float gz, float hx, float hy, float hz, float lean, float twist, float crouch, float forward = 0f, float head = 0f, float two = 1f)
            => new Pose { Grip = new Vector3(gx, gy, gz), Haft = new Vector3(hx, hy, hz).normalized, Lean = lean, Twist = twist, Crouch = crouch, Forward = forward, Head = head, Two = two };

        static readonly Pose Rest = P(1.15f, 2.35f, 0.55f, 0.14f, 1f, 0.1f, 4f, 0f, 0.08f, 0f, 0f, 0f);
        static readonly Pose Reeling = P(1.0f, 1.45f, 1.0f, 0.25f, -0.55f, 0.8f, 30f, -8f, 0.85f, -0.1f, 24f, 0f);

        public readonly Transform Root;
        readonly Transform hips, torso, head, cracks, weapon, tabardFront, tabardBack, chainBell;
        readonly Transform[] upper = new Transform[2], fore = new Transform[2], hand = new Transform[2], shoulder = new Transform[2],
            thigh = new Transform[2], shin = new Transform[2], boot = new Transform[2], hung = new Transform[4];
        public readonly Material Skin;
        readonly Foot[] feet = { new Foot(), new Foot() };
        Pose pose = Rest;
        Vector3 lastAt;
        Vector2 sway, swayed;
        float yaw, spin;
        public bool Stepped;
        /// <summary> Ends of the striking part of the maul, for its trail </summary>
        public Vector3 TipNear => weapon.TransformPoint(new Vector3(0f, 1.7f, 0f));
        public Vector3 TipFar => weapon.TransformPoint(new Vector3(0f, 3.05f, 0f));
        public Vector3 LeftHand { get; private set; }
        public Vector3 HeadAt => head.TransformPoint(new Vector3(0f, 0.55f, 0f));
        public Transform ChainBell => chainBell;

        public BossRig(Transform parent, Material material)
        {
            Skin = material;
            Root = new GameObject("BellWarden").transform;
            Root.SetParent(parent, false);
            var s = new Shapes();
            Material m = material;

            // Hips: belt, a skirt of plates and the two cloths that hang from it
            s.Turn(Leather, Shapes.Profile(0.5f, -0.06f, 0.55f, 0.04f, 0.53f, 0.2f, 0.45f, 0.26f), 22, 0f, 360f, 0.78f);
            s.Turn(Gold, Shapes.Profile(0.56f, 0.04f, 0.585f, 0.08f, 0.56f, 0.12f), 22, 0f, 360f, 0.78f);
            for (int i = 0; i < 8; i++)
            {
                float a = i * 45f + 22.5f;
                s.Turn(i % 2 == 0 ? Bronze : DarkBronze, Shapes.Profile(0.55f, 0.04f, 0.68f, -0.28f, 0.76f, -0.56f, 0.74f, -0.62f), 5, a - 20f, a + 20f, 0.8f);
                s.Turn(Gold, Shapes.Profile(0.765f, -0.55f, 0.775f, -0.63f), 5, a - 20f, a + 20f, 0.8f);
            }
            s.Turn(Mail, Shapes.Profile(0.5f, 0.02f, 0.6f, -0.7f), 18, 0f, 360f, 0.75f);
            hips = s.Part("Hips", Root, m);

            Transform Tabard(string name, float z, float length)
            {
                s.Plate(Cloth, new Vector3(-0.32f, 0f, 0f), new Vector3(0.32f, 0f, 0f), new Vector3(0.27f, -length, 0f), new Vector3(-0.27f, -length, 0f));
                s.Plate(Gold, new Vector3(-0.27f, -length + 0.14f, 0.006f), new Vector3(0.27f, -length + 0.14f, 0.006f), new Vector3(0.265f, -length + 0.06f, 0.006f), new Vector3(-0.265f, -length + 0.06f, 0.006f));
                s.Plate(ClothDark, new Vector3(-0.27f, -length, 0f), new Vector3(0f, -length, 0f), new Vector3(-0.14f, -length - 0.24f, 0f), new Vector3(-0.2f, -length - 0.14f, 0f));
                s.Plate(ClothDark, new Vector3(0f, -length, 0f), new Vector3(0.27f, -length, 0f), new Vector3(0.2f, -length - 0.2f, 0f), new Vector3(0.1f, -length - 0.1f, 0f));
                s.Turn(Gold, Shapes.Profile(0.11f, -0.55f, 0.085f, -0.5f, 0.07f, -0.38f, 0.02f, -0.33f, 0f, -0.33f), 10);
                return s.Part(name, hips, m, new Vector3(0f, -0.02f, z));
            }
            tabardFront = Tabard("Tabard", 0.66f, 1.05f);
            tabardBack = Tabard("TabardBack", -0.66f, 1.25f);

            // Torso: waist, cuirass with a keel, gorget and the yoke behind
            s.Turn(Mail, Shapes.Profile(0.42f, 0.1f, 0.38f, 0.42f, 0.56f, 0.72f), 18, 0f, 360f, 0.72f);
            for (int i = 0; i < 3; i++) s.Turn(Iron, Shapes.Profile(0.44f + i * 0.03f, 0.2f + i * 0.17f, 0.47f + i * 0.04f, 0.36f + i * 0.17f), 16, -80f, 80f, 0.8f);
            s.Blob(Bronze, new Vector3(0f, 0.95f, 0.02f), new Vector3(0.78f, 0.5f, 0.5f), 0.78f, 22, 14, 0.2f);
            s.Tube(Gold, new Vector3(0f, 0.58f, 0.43f), new Vector3(0f, 1.3f, 0.57f), 0.03f, 0.045f, 8);
            s.Turn(Verdigris, Shapes.Profile(0.66f, 1.27f, 0.5f, 1.4f, 0.36f, 1.55f, 0.32f, 1.62f), 22, 0f, 360f, 0.78f);
            s.Turn(Gold, Shapes.Profile(0.67f, 1.25f, 0.68f, 1.3f), 22, 0f, 360f, 0.78f);
            s.At = Matrix4x4.TRS(new Vector3(0f, 0.98f, 0.55f), Quaternion.identity, Vector3.one * 0.9f);
            s.Turn(Gold, Shapes.Profile(0.17f, -0.13f, 0.13f, -0.09f, 0.105f, 0.07f, 0.04f, 0.15f, 0f, 0.15f), 14, 0f, 360f, 0.55f);
            s.Blob(Void, new Vector3(0f, -0.15f, 0.02f), Vector3.one * 0.04f);
            s.At = Matrix4x4.identity;
            for (int side = -1; side <= 1; side += 2)
                for (int i = 0; i < 3; i++) s.Blob(Gold, new Vector3(side * (0.22f + i * 0.17f), 1.22f - i * 0.02f, 0.45f - i * 0.07f), Vector3.one * 0.035f, 1f, 8, 6);
            s.Tube(Wood, new Vector3(-1.3f, 1.55f, -0.58f), new Vector3(1.3f, 1.55f, -0.58f), 0.09f, 0.09f, 8);
            for (int side = -1; side <= 1; side += 2)
            {
                s.Tube(Gold, new Vector3(side * 1.25f, 1.55f, -0.58f), new Vector3(side * 1.4f, 1.55f, -0.58f), 0.12f, 0.12f, 8);
                s.Tube(Leather, new Vector3(side * 0.4f, 1.55f, -0.56f), new Vector3(side * 0.45f, 1.05f, -0.35f), 0.05f, 0.05f, 6);
            }
            torso = s.Part("Torso", hips, m, new Vector3(0f, 0.12f, 0f));
            for (int i = 0; i < 4; i++)
            {
                float size = i == 0 || i == 3 ? 1f : 0.78f;
                s.Tube(Iron, Vector3.zero, new Vector3(0f, -0.3f, 0f), 0.014f, 0.014f, 5);
                s.At = Matrix4x4.TRS(new Vector3(0f, -0.3f - 0.3f * size, 0f), Quaternion.identity, Vector3.one * size);
                s.Turn(i % 2 == 0 ? Bronze : Verdigris, Shapes.Profile(0.21f, 0f, 0.2f, 0.03f, 0.14f, 0.08f, 0.11f, 0.22f, 0.06f, 0.29f, 0f, 0.3f), 14);
                s.Blob(Iron, new Vector3(0f, 0f, 0f), Vector3.one * 0.05f, 1f, 8, 6);
                hung[i] = s.Part("Bell" + i, torso, m, new Vector3(-1.1f + i * 0.73f + (i == 1 ? -0.05f : i == 2 ? 0.05f : 0f), 1.47f, -0.62f));
            }

            // The helm is a bell: a flared lip, a dark brow with a burning slit, and the loop it once hung from
            s.Turn(Mail, Shapes.Profile(0.24f, -0.08f, 0.2f, 0.2f), 14);
            s.Turn(Gold, Shapes.Profile(0.55f, 0.02f, 0.64f, 0.02f, 0.645f, 0.085f, 0.57f, 0.1f), 28);
            s.Turn(Bronze, Shapes.Profile(0.6f, 0.09f, 0.49f, 0.2f, 0.45f, 0.36f, 0.42f, 0.6f, 0.37f, 0.78f, 0.26f, 0.91f, 0.12f, 0.97f, 0f, 0.98f), 28);
            s.Turn(Void, Shapes.Profile(0.4f, 0.1f, 0.52f, 0.02f), 24);
            s.Turn(Verdigris, Shapes.Profile(0.43f, 0.6f, 0.445f, 0.64f, 0.42f, 0.69f), 28);
            s.Turn(Gold, Shapes.Profile(0.385f, 0.76f, 0.392f, 0.8f, 0.355f, 0.83f), 28);
            s.Turn(Iron, Shapes.Profile(0.475f, 0.27f, 0.488f, 0.31f, 0.468f, 0.47f, 0.44f, 0.52f), 16, -55f, 55f);
            s.Turn(Void, Shapes.Profile(0.497f, 0.33f, 0.483f, 0.44f), 14, -42f, 42f);
            s.Turn(Ember, Shapes.Profile(0.503f, 0.37f, 0.496f, 0.405f), 14, -36f, 36f);
            s.Turn(Iron, Shapes.Profile(0.5f, 0.09f, 0.52f, 0.2f, 0.505f, 0.34f), 3, -6f, 6f);
            for (int i = -1; i <= 1; i += 2) s.Turn(Void, Shapes.Profile(0.525f, 0.16f, 0.5f, 0.28f), 2, i * 17f - 2.5f, i * 17f + 2.5f);
            for (int i = 0; i < 12; i++)
            {
                float a = i * Mathf.PI / 6f + 0.26f;
                s.Blob(Gold, new Vector3(Mathf.Sin(a) * 0.6f, 0.13f, Mathf.Cos(a) * 0.6f), Vector3.one * 0.03f, 1f, 8, 6);
            }
            for (int i = 0; i < 10; i++)
            {
                float a = Mathf.PI * i / 10f, b = Mathf.PI * (i + 1) / 10f;
                s.Tube(DarkBronze, new Vector3(Mathf.Cos(a) * 0.2f, 0.94f + Mathf.Sin(a) * 0.23f, 0f), new Vector3(Mathf.Cos(b) * 0.2f, 0.94f + Mathf.Sin(b) * 0.23f, 0f), 0.055f, 0.055f, 8);
            }
            head = s.Part("Helm", torso, m, new Vector3(0f, 1.62f, 0.04f));
            // Cracks that open in the last phase
            Vector3 OnHelm(float angle, float y)
            {
                float r = y < 0.2f ? 0.54f : y < 0.36f ? 0.475f : y < 0.6f ? 0.44f : y < 0.78f ? 0.4f : 0.31f;
                return new Vector3(Mathf.Sin(angle) * (r + 0.012f), y, Mathf.Cos(angle) * (r + 0.012f));
            }
            var paths = new[] { new[] { -0.2f, 0.92f, -0.35f, 0.76f, -0.22f, 0.66f, -0.45f, 0.54f, -0.6f, 0.36f }, new[] { -0.35f, 0.76f, -0.6f, 0.7f, -0.8f, 0.58f }, new[] { 0.55f, 0.12f, 0.68f, 0.3f, 0.56f, 0.4f, 0.72f, 0.56f } };
            foreach (var p in paths)
                for (int i = 0; i + 3 < p.Length; i += 2) s.Tube(Crack, OnHelm(p[i], p[i + 1]), OnHelm(p[i + 2], p[i + 3]), 0.014f, 0.014f, 5);
            cracks = s.Part("Cracks", head, m);

            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1f : -1f;
                // Pauldron: a dome over two lames, a gold rim and a stud
                s.At = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(0f, 0f, -side * 24f), Vector3.one);
                s.Turn(Bronze, Shapes.Profile(0.54f, -0.02f, 0.5f, 0.16f, 0.38f, 0.31f, 0.2f, 0.4f, 0f, 0.43f), 22);
                s.Turn(Gold, Shapes.Profile(0.55f, -0.05f, 0.575f, 0.01f, 0.54f, 0.04f), 22);
                s.Turn(DarkBronze, Shapes.Profile(0.46f, 0f, 0.53f, -0.18f), 22);
                s.Turn(Bronze, Shapes.Profile(0.41f, -0.14f, 0.48f, -0.32f), 22);
                s.Turn(Gold, Shapes.Profile(0.485f, -0.31f, 0.49f, -0.35f), 22);
                s.Turn(Gold, Shapes.Profile(0.09f, 0.4f, 0.07f, 0.46f, 0.03f, 0.55f, 0f, 0.56f), 10);
                shoulder[i] = s.Part("Pauldron", torso, m, new Vector3(side * 0.96f, 1.24f, 0f));

                s.Tube(Mail, Vector3.zero, new Vector3(0f, 0f, Upper), 0.23f, 0.19f, 12);
                s.Tube(Iron, new Vector3(0f, 0f, 0.3f), new Vector3(0f, 0f, 0.75f), 0.245f, 0.225f, 12);
                upper[i] = s.Part("UpperArm", Root, m);
                s.Blob(Bronze, Vector3.zero, new Vector3(0.24f, 0.24f, 0.24f), 1f, 12, 8);
                s.Tube(DarkBronze, new Vector3(0f, 0f, 0.05f), new Vector3(0f, 0f, 0.55f), 0.18f, 0.2f, 12);
                s.Tube(Bronze, new Vector3(0f, 0f, 0.5f), new Vector3(0f, 0f, 0.88f), 0.21f, 0.29f, 12);
                s.Tube(Gold, new Vector3(0f, 0f, 0.86f), new Vector3(0f, 0f, 0.92f), 0.3f, 0.3f, 12);
                s.Tube(Mail, new Vector3(0f, 0f, 0.9f), new Vector3(0f, 0f, Fore), 0.15f, 0.15f, 10);
                fore[i] = s.Part("Forearm", Root, m);
                s.Blob(Iron, new Vector3(0f, 0f, 0.05f), new Vector3(0.21f, 0.2f, 0.23f), 0.6f, 12, 8);
                for (int f = 0; f < 4; f++) s.Blob(DarkBronze, new Vector3(-0.13f + f * 0.087f, 0.13f, 0.14f), new Vector3(0.045f, 0.09f, 0.11f), 0.6f, 8, 6);
                hand[i] = s.Part("Gauntlet", Root, m);

                s.Tube(Mail, Vector3.zero, new Vector3(0f, 0f, Thigh), 0.3f, 0.21f, 12);
                s.Tube(Iron, new Vector3(0f, 0f, 0.15f), new Vector3(0f, 0f, 0.72f), 0.33f, 0.27f, 12);
                thigh[i] = s.Part("Thigh", Root, m);
                s.Blob(Gold, new Vector3(0f, 0f, 0.02f), new Vector3(0.2f, 0.23f, 0.2f), 0.8f, 12, 8);
                s.Tube(DarkBronze, new Vector3(0f, 0f, 0.05f), new Vector3(0f, 0f, 0.55f), 0.23f, 0.22f, 12);
                s.Tube(Bronze, new Vector3(0f, 0f, 0.5f), new Vector3(0f, 0f, Shin - 0.06f), 0.22f, 0.3f, 12);
                s.Tube(Gold, new Vector3(0f, 0f, Shin - 0.1f), new Vector3(0f, 0f, Shin - 0.03f), 0.315f, 0.315f, 12);
                shin[i] = s.Part("Greave", Root, m);
                s.Blob(Iron, new Vector3(0f, 0.12f, 0.1f), new Vector3(0.27f, 0.14f, 0.42f), 0.6f, 14, 8);
                s.Blob(Bronze, new Vector3(0f, 0.18f, 0f), new Vector3(0.25f, 0.14f, 0.27f), 0.7f, 14, 8);
                s.Blob(Gold, new Vector3(0f, 0.1f, 0.45f), new Vector3(0.14f, 0.07f, 0.1f), 0.7f, 10, 6);
                boot[i] = s.Part("Sabaton", Root, m);
            }

            // The maul: a long haft bound in leather and the clapper of a great bell at its end
            s.Tube(Wood, new Vector3(0f, -1.0f, 0f), new Vector3(0f, 2.15f, 0f), 0.085f, 0.095f, 10);
            for (int i = 0; i < 5; i++) s.Tube(Leather, new Vector3(0f, -0.95f + i * 0.28f, 0f), new Vector3(0f, -0.76f + i * 0.28f, 0f), 0.102f, 0.102f, 10);
            s.Tube(Gold, new Vector3(0f, -1.1f, 0f), new Vector3(0f, -0.98f, 0f), 0.12f, 0.1f, 10);
            s.Tube(Iron, new Vector3(0f, 1.55f, 0f), new Vector3(0f, 1.68f, 0f), 0.13f, 0.13f, 10);
            s.Turn(Iron, Shapes.Profile(0.1f, 1.95f, 0.17f, 2.15f, 0.14f, 2.3f, 0.3f, 2.45f, 0.43f, 2.68f, 0.4f, 2.88f, 0.24f, 3.02f, 0.11f, 3.06f, 0.1f, 3.2f, 0f, 3.25f), 18);
            s.Turn(Gold, Shapes.Profile(0.425f, 2.63f, 0.465f, 2.68f, 0.43f, 2.75f), 18);
            for (int i = 0; i < 6; i++)
            {
                float a = i * Mathf.PI / 3f;
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                s.Tube(Bronze, d * 0.38f + Vector3.up * 2.68f, d * 0.58f + Vector3.up * 2.68f, 0.09f, 0.01f, 8);
            }
            weapon = s.Part("Clapper", Root, m);

            s.Turn(Bronze, Shapes.Profile(0.34f, -0.3f, 0.32f, -0.24f, 0.22f, -0.14f, 0.18f, 0.14f, 0.09f, 0.24f, 0f, 0.26f), 16);
            s.Turn(Ember, Shapes.Profile(0.2f, -0.29f, 0f, -0.27f), 16);
            chainBell = s.Part("ChainBell", Root, m);
            Snap(Vector3.zero, Vector3.forward);
        }

        /// <summary> Puts the body somewhere at once, feet and all </summary>
        public void Snap(Vector3 at, Vector3 facing)
        {
            yaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg; spin = 0f;
            var turn = Quaternion.Euler(0f, yaw, 0f);
            for (int i = 0; i < 2; i++) feet[i].Put(at + turn * new Vector3(i == 0 ? 0.55f : -0.55f, 0f, 0f));
            pose = Rest; lastAt = at;
        }

        /// <summary> What the body should be doing: gather, strike, hold, straighten </summary>
        static Pose Attack(Move move, float t, float wind, float active, float length, float time)
        {
            Pose ready, hit;
            switch (move)
            {
                case Move.Jab:
                    ready = P(0.95f, 2.45f, -0.75f, -0.05f, 0.02f, 1f, -6f, 42f, 0.3f, -0.25f, -4f);
                    hit = P(0.45f, 2.15f, 1.45f, -0.02f, -0.2f, 1f, 24f, -24f, 0.5f, 0.55f, -8f);
                    break;
                case Move.Sweep:
                    ready = P(1.35f, 2.15f, -0.45f, 0.85f, 0.12f, -0.55f, 8f, 58f, 0.4f, -0.1f);
                    hit = P(-0.8f, 1.9f, 0.55f, -0.95f, -0.25f, -0.1f, 22f, -58f, 0.5f, 0.2f);
                    break;
                case Move.Backhand:
                    ready = P(-0.75f, 2.3f, 0.5f, -0.75f, 0.1f, -0.65f, 8f, -62f, 0.35f);
                    hit = P(1.2f, 2.0f, 0.4f, 0.9f, -0.2f, -0.4f, 14f, 66f, 0.45f);
                    break;
                case Move.Ring:
                    ready = P(0.3f, 3.85f, 0.75f, 0f, 1f, -0.1f, -16f, 0f, 0f, 0f, -18f);
                    hit = P(0.3f, 2.55f, 1.35f, 0f, -1f, 0.1f, 34f, 0f, 0.75f, 0.2f, 10f);
                    break;
                case Move.Whirl:
                    ready = P(1.0f, 2.1f, -0.2f, 0.95f, 0.05f, -0.3f, 12f, 48f, 0.45f);
                    hit = P(1.05f, 2.1f, 0.5f, 1f, -0.12f, 0.15f, 16f, 10f, 0.4f);
                    break;
                case Move.Bells:
                    ready = P(0.35f, 3.95f, 0.35f, 0f, 1f, 0.05f, -20f, 0f, 0f, 0f, -26f);
                    hit = P(0.35f, 3.7f, 0.6f, 0.1f, 1f, 0.1f, -8f, 0f, 0.2f, 0f, -14f);
                    break;
                case Move.Chain:
                    ready = P(1.25f, 2.2f, 0f, 0.45f, 0.8f, -0.35f, -4f, -40f, 0.25f, -0.2f, 0f, 0f);
                    hit = P(1.25f, 2.0f, -0.35f, 0.55f, 0.55f, -0.6f, 20f, 36f, 0.4f, 0.45f, 0f, 0f);
                    break;
                default: // the great toll and the end of a leap: up over the head and down
                    ready = P(0.25f, 3.95f, -0.3f, 0f, 0.62f, -0.78f, -22f, 8f, 0.15f, -0.2f, -12f);
                    hit = P(0.2f, 1.55f, 1.55f, 0f, -0.42f, 0.91f, 40f, -6f, 0.85f, 0.45f, 6f);
                    break;
            }
            float drop = move == Move.Leap ? 8f : 9f, gathered = Mathf.Max(1f, wind - drop);
            Pose p;
            if (t < gathered)
            {
                // Most of the way quickly, then it keeps creeping back: a held blow never stands still
                float q = t / Mathf.Min(gathered, 34f);
                p = Pose.Mix(Rest, ready, Rig.Out(q));
                float held = Mathf.Clamp01((t - 24f) / 40f);
                p.Lean -= 5f * held; p.Grip.y += 0.12f * held;
                if (t > gathered - 14f) p.Grip += new Vector3(Mathf.Sin(time * 70f), Mathf.Sin(time * 83f), 0f) * 0.018f;
            }
            else if (t < wind) p = Pose.Mix(ready, hit, Rig.In((t - gathered) / (wind - gathered)) * 0.4f + Rig.Smooth((t - gathered) / (wind - gathered)) * 0.6f);
            else
            {
                float after = t - wind, rest = length - wind;
                float back = Rig.Smooth((after - Mathf.Max(active, rest * 0.4f)) / Mathf.Max(1f, rest - Mathf.Max(active, rest * 0.4f)));
                p = Pose.Mix(hit, Rest, back);
                // The weight carries it a little past
                if (after < 14f) { float over = Mathf.Sin(after / 14f * Mathf.PI); p.Lean += 6f * over; p.Crouch += 0.12f * over; }
            }
            // The sweeps go round through the front, not across the body
            if ((move == Move.Sweep || move == Move.Backhand) && t >= gathered && t < wind + active)
            {
                float q = Mathf.Clamp01((t - gathered) / (wind + active * 0.7f - gathered));
                float from = move == Move.Sweep ? 125f : -130f, to = move == Move.Sweep ? -115f : 215f;
                float a = Mathf.Lerp(from, to, Rig.Smooth(q)) * Mathf.Deg2Rad;
                p.Haft = new Vector3(Mathf.Sin(a), -0.22f, Mathf.Cos(a)).normalized;
                p.Grip = new Vector3(Mathf.Sin(a) * 0.95f, 2.0f, Mathf.Cos(a) * 0.75f + 0.25f);
                p.Twist = Mathf.Clamp(Mathf.Sin(a) * 55f, -60f, 60f);
                if (move == Move.Backhand) p.Spin = 360f * Rig.Smooth(q);
            }
            if (move == Move.Whirl && t >= wind && t < wind + active) p.Spin = (t - wind) / active * 1080f;
            if (move == Move.Leap && t > 14f && t < wind)
            {
                float q = (t - 14f) / (wind - 14f);
                p.Lift = Mathf.Sin(q * Mathf.PI) * 4.2f;
                p.Crouch = 0.55f * Mathf.Sin(q * Mathf.PI);
            }
            return p;
        }

        public void Animate(Fight f, Vector3 at, Vector3 facing, float t, float dt, float time)
        {
            var boss = f.Boss;
            Pose target = Rest;
            float speed = 9f;
            if (f.Winner < 0) speed = 3f;
            if (boss.Hp <= 0f)
            {
                target = Reeling; target.Crouch = 1.35f; target.Lean = 55f; target.Head = 35f; speed = 2.2f;
            }
            else if (boss.Change > 0)
            {
                float q = 1f - boss.Change / 130f;
                target = P(0.35f, 3.95f, 0.45f, 0.05f, 1f, 0f, -20f + Mathf.Sin(time * 34f) * 3f * Mathf.Clamp01(q * 3f), Mathf.Sin(time * 17f) * 8f, q < 0.15f ? 0.6f : 0f, 0f, -30f);
            }
            else if (boss.Reel > 0) { target = Reeling; target.Lean += Mathf.Sin(time * 3f) * 3f; speed = 8f; }
            else if (boss.Move != Move.None)
            {
                target = Attack(boss.Move, t, boss.Wind, MoveDef.Of(boss.Move).Active, Mathf.Max(boss.Length, boss.Wind + 14), time);
                speed = t >= boss.Wind - 10 && t < boss.Wind + MoveDef.Of(boss.Move).Active + 2 ? 60f : 18f;
            }
            else target.Grip.y += Mathf.Sin(time * 1.7f) * 0.04f;
            float blend = 1f - Mathf.Exp(-speed * dt), spun = target.Spin;
            pose = Pose.Mix(pose, target, blend);
            pose.Spin = 0f;
            pose.Lift = target.Lift;
            spin = spun;

            yaw = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
            var turn = Quaternion.Euler(0f, yaw + spin, 0f);
            Root.SetPositionAndRotation(at, turn);
            Vector3 velocity = (at - lastAt) / Mathf.Max(dt, 1e-4f);
            lastAt = at;

            // Feet: planted in the world, one steps while the other holds
            Stepped = false;
            bool air = pose.Lift > 0.05f || Mathf.Abs(spin % 360f) > 5f;
            float breathe = Mathf.Sin(time * 1.7f) * 0.025f;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1f : -1f;
                Vector3 wanted = at + turn * new Vector3(side * (0.5f + pose.Crouch * 0.18f), 0f, (i == 0 ? -0.25f : 0.3f) * pose.Crouch + pose.Forward * (i == 0 ? 0f : 1.2f));
                if (air) feet[i].Put(wanted + Vector3.up * pose.Lift * 0.92f);
                else
                {
                    if ((feet[i].At - wanted).sqrMagnitude > 9f) feet[i].Put(wanted);
                    bool may = !feet[1 - i].Stepping && (feet[i].At - wanted).sqrMagnitude >= (feet[1 - i].At - wanted).sqrMagnitude * 0.04f;
                    if (feet[i].Move(wanted, 0.42f, 0.24f, 0.28f, dt, may)) Stepped = true;
                }
            }

            float bob = (feet[0].Stepping || feet[1].Stepping) && !air ? -0.05f : 0f;
            hips.localPosition = new Vector3(0f, HipHeight - pose.Crouch * 0.62f + pose.Lift + breathe + bob, pose.Forward * 0.45f);
            hips.localRotation = Quaternion.Euler(pose.Lean * 0.25f, pose.Twist * 0.35f, 0f);
            torso.localRotation = Quaternion.Euler(pose.Lean * 0.75f, pose.Twist * 0.65f, 0f);
            head.localRotation = Quaternion.Euler(pose.Head - pose.Lean * 0.35f, -pose.Twist * 0.6f, 0f);
            cracks.gameObject.SetActive(boss.Phase >= 3);

            // Arms reach for the haft
            Vector3 grip = Root.TransformPoint(pose.Grip + new Vector3(0f, pose.Lift - pose.Crouch * 0.4f, pose.Forward * 0.45f));
            Vector3 haft = Root.TransformDirection(pose.Haft).normalized;
            var hands = new Vector2(0f, 0f); hands.x = pose.Two;
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1f : -1f;
                Vector3 from = shoulder[i].position - torso.up * 0.12f;
                Vector3 to = grip;
                if (i == 1)
                {
                    Vector3 loose = Root.TransformPoint(new Vector3(-1.25f, 1.75f - pose.Crouch * 0.6f + pose.Lift, 0.35f));
                    if (boss.Move == Move.Chain)
                        loose = Root.TransformPoint(t < boss.Wind - 8 ? new Vector3(-1.2f, 3.3f + Mathf.Sin(time * 22f) * 0.15f, -0.5f + Mathf.Cos(time * 22f) * 0.3f) : new Vector3(-0.35f, 2.3f, 1.8f));
                    to = Vector3.Lerp(loose, weapon.position - haft * 0.68f, hands.x);
                }
                Vector3 elbow = Rig.Bend(from, ref to, Upper, Fore, Root.TransformDirection(new Vector3(side, -0.55f, -0.45f)));
                Rig.Lay(upper[i], from, elbow, Root.forward);
                Rig.Lay(fore[i], elbow, to, Root.up);
                hand[i].SetPositionAndRotation(to, Quaternion.LookRotation(to - elbow, haft));
                if (i == 0) weapon.SetPositionAndRotation(to, Quaternion.FromToRotation(Vector3.up, haft));
                else LeftHand = to;
            }

            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1f : -1f;
                Vector3 from = hips.TransformPoint(new Vector3(side * 0.34f, -0.08f, 0f));
                Vector3 to = feet[i].At + Vector3.up * 0.28f;
                Vector3 knee = Rig.Bend(from, ref to, Thigh, Shin, Root.TransformDirection(new Vector3(side * 0.25f, 0f, 1f)));
                Rig.Lay(thigh[i], from, knee, Root.forward);
                Rig.Lay(shin[i], knee, to, Root.forward);
                boot[i].SetPositionAndRotation(to - Vector3.up * 0.26f, Quaternion.Euler(air ? 25f : 0f, yaw + spin + side * 9f, 0f));
            }

            // What hangs lags behind: cloth and the small bells
            Vector3 local = Root.InverseTransformDirection(velocity);
            var push = new Vector2(Mathf.Clamp(local.x * 7f, -30f, 30f), Mathf.Clamp(local.z * 7f, -30f, 40f));
            swayed += ((push - sway) * 38f - swayed * 4f) * Mathf.Min(dt, 0.033f);
            sway += swayed * Mathf.Min(dt, 0.033f);
            float legs = pose.Crouch * 26f;
            tabardFront.localRotation = Quaternion.Euler(-legs - Mathf.Max(0f, sway.y) * 0.2f - pose.Lift * 6f, 0f, sway.x * 0.4f);
            tabardBack.localRotation = Quaternion.Euler(Mathf.Max(0f, sway.y) * 0.6f + legs * 0.7f + pose.Lift * 8f + 4f, 0f, sway.x * 0.4f);
            for (int i = 0; i < 4; i++)
                hung[i].rotation = Quaternion.Euler(0f, yaw + spin, 0f) * Quaternion.Euler(sway.y * 0.8f + Mathf.Sin(time * 2.1f + i) * 3f, 0f, -sway.x * 0.8f + Mathf.Sin(time * 1.6f + i * 2f) * 4f);
            chainBell.gameObject.SetActive(boss.Move == Move.Chain);
            if (boss.Move == Move.Chain)
            {
                Vector3 end = LeftHand - Vector3.up * 0.55f;
                if (t >= boss.Wind - 6)
                {
                    float q = t < boss.Wind + 6 ? Mathf.Clamp01((t - boss.Wind + 6) / 8f) : 1f - Mathf.Clamp01((t - boss.Wind - 6) / Mathf.Max(8f, (boss.Length - boss.Wind) * 0.5f));
                    end = Vector3.Lerp(LeftHand, at + facing * MoveDef.Of(Move.Chain).Range + Vector3.up * 0.8f, Rig.Out(q));
                }
                chainBell.SetPositionAndRotation(end, Quaternion.FromToRotation(Vector3.down, (end - LeftHand).normalized));
            }
        }
    }
}
