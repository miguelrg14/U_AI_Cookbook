// Miguel Rodríguez Gallego
using UnityEngine;

namespace AICookbook.BellWarden
{
    /// <summary> A small hooded wanderer with a steel visor, a round shield and a short blade </summary>
    sealed class HeroRig
    {
        static readonly Paint Blue = new Paint(0x2f7290), BlueDark = new Paint(0x1d4a61), Linen = new Paint(0xd8cbaa), Leather = new Paint(0x6a4830),
            Dark = new Paint(0x2a2a30), Steel = new Paint(0xc8ccd6, 0.95f), Brass = new Paint(0xd0a454, 1f), Void = new Paint(0x08080b), Red = new Paint(0xc0453a),
            Flask = new Paint(0xff8a30, 0f, 0.9f);

        const float Thigh = 0.46f, Shin = 0.46f, Upper = 0.34f, Fore = 0.33f, HipHeight = 0.9f;

        public readonly Transform Root;
        readonly Transform body, hips, torso, head, sword, shield, flask;
        readonly Transform[] upper = new Transform[2], fore = new Transform[2], hand = new Transform[2], thigh = new Transform[2], shin = new Transform[2], boot = new Transform[2], cloak = new Transform[3];
        public readonly Material Skin;
        float stride, yaw, moving, raise;
        Vector3 lastAt, handR, handL;
        Quaternion blade = Quaternion.identity;
        public Vector3 TipNear => sword.TransformPoint(new Vector3(0f, 0.3f, 0f));
        public Vector3 TipFar => sword.TransformPoint(new Vector3(0f, 1.05f, 0f));

        public HeroRig(Transform parent, Material material)
        {
            Skin = material;
            Root = new GameObject("Wanderer").transform;
            Root.SetParent(parent, false);
            body = new GameObject("Body").transform;
            body.SetParent(Root, false);
            var s = new Shapes();
            Material m = material;

            s.Turn(Leather, Shapes.Profile(0.19f, -0.03f, 0.2f, 0.06f, 0.18f, 0.09f), 16, 0f, 360f, 0.75f);
            s.Turn(Linen, Shapes.Profile(0.19f, 0f, 0.27f, -0.24f), 16, 0f, 360f, 0.75f);
            s.Turn(Brass, Shapes.Profile(0.268f, -0.215f, 0.277f, -0.245f), 16, 0f, 360f, 0.75f);
            s.Blob(Brass, new Vector3(0f, 0.03f, 0.15f), new Vector3(0.05f, 0.04f, 0.02f), 0.6f, 8, 6);
            hips = s.Part("Hips", body, m, new Vector3(0f, HipHeight, 0f));
            s.Blob(Blue, new Vector3(0f, 0.3f, 0f), new Vector3(0.25f, 0.27f, 0.17f), 0.8f, 16, 10, 0.18f);
            s.Tube(Leather, new Vector3(-0.2f, 0.48f, 0.14f), new Vector3(0.17f, 0.12f, 0.17f), 0.025f, 0.025f, 6);
            s.Turn(Red, Shapes.Profile(0.17f, 0.45f, 0.2f, 0.52f, 0.12f, 0.6f), 16, 0f, 360f, 0.85f);
            torso = s.Part("Torso", hips, m, new Vector3(0f, 0.05f, 0f));

            // Head: a visor of steel in the shadow of a hood
            s.Blob(Void, new Vector3(0f, 0f, -0.01f), new Vector3(0.14f, 0.155f, 0.13f));
            s.Blob(Steel, new Vector3(0f, -0.005f, 0.075f), new Vector3(0.105f, 0.135f, 0.075f), 0.85f, 16, 12, 0.12f);
            s.Turn(Void, Shapes.Profile(0.118f, 0.012f, 0.118f, 0.04f), 10, -46f, 46f, 1.33f);
            s.Tube(Brass, new Vector3(0f, -0.11f, 0.148f), new Vector3(0f, 0.125f, 0.143f), 0.009f, 0.009f, 6);
            s.Turn(Blue, Shapes.Profile(0.16f, -0.14f, 0.19f, 0f, 0.175f, 0.11f, 0.11f, 0.18f, 0f, 0.2f), 18, 48f, 312f);
            s.Turn(BlueDark, Shapes.Profile(0.11f, 0.18f, 0.175f, 0.11f), 10, -48f, 48f);
            s.Turn(BlueDark, Shapes.Profile(0.11f, 0.18f, 0f, 0.2f), 10, -48f, 48f);
            s.Turn(Blue, Shapes.Profile(0.17f, -0.13f, 0.08f, -0.02f, 0.02f, 0.09f), 8, 150f, 210f, 1.9f);
            head = s.Part("Head", torso, m, new Vector3(0f, 0.72f, 0.02f));

            Transform from = torso;
            for (int i = 0; i < 3; i++)
            {
                float top = 0.2f + i * 0.045f, low = 0.245f + i * 0.045f, length = i == 2 ? 0.3f : 0.32f;
                var paint = i % 2 == 0 ? BlueDark : Blue;
                s.Plate(paint, new Vector3(-top, 0f, 0f), new Vector3(top, 0f, 0f), new Vector3(low, -length, -0.02f), new Vector3(-low, -length, -0.02f));
                if (i == 2) s.Plate(Brass, new Vector3(-low + 0.01f, -length + 0.05f, -0.028f), new Vector3(low - 0.01f, -length + 0.05f, -0.028f), new Vector3(low, -length + 0.02f, -0.03f), new Vector3(-low, -length + 0.02f, -0.03f));
                cloak[i] = from = s.Part("Cloak" + i, from, m, i == 0 ? new Vector3(0f, 0.5f, -0.17f) : new Vector3(0f, -0.31f, -0.02f));
            }

            for (int i = 0; i < 2; i++)
            {
                s.Tube(Linen, Vector3.zero, new Vector3(0f, 0f, Upper), 0.085f, 0.065f, 10);
                s.Blob(Leather, Vector3.zero, new Vector3(0.11f, 0.11f, 0.12f), 0.9f, 10, 8);
                upper[i] = s.Part("Upper", Root, m);
                s.Tube(Leather, Vector3.zero, new Vector3(0f, 0f, Fore), 0.07f, 0.058f, 10);
                s.Tube(Brass, new Vector3(0f, 0f, Fore - 0.07f), new Vector3(0f, 0f, Fore - 0.04f), 0.068f, 0.068f, 10);
                fore[i] = s.Part("Fore", Root, m);
                s.Blob(Dark, Vector3.zero, new Vector3(0.065f, 0.065f, 0.075f), 0.7f, 10, 8);
                hand[i] = s.Part("Hand", Root, m);
                s.Tube(Dark, Vector3.zero, new Vector3(0f, 0f, Thigh), 0.11f, 0.08f, 10);
                thigh[i] = s.Part("Thigh", Root, m);
                s.Tube(Leather, Vector3.zero, new Vector3(0f, 0f, Shin), 0.085f, 0.07f, 10);
                s.Blob(Steel, Vector3.zero, new Vector3(0.085f, 0.085f, 0.085f), 1f, 10, 8);
                shin[i] = s.Part("Shin", Root, m);
                s.Blob(Leather, new Vector3(0f, 0f, 0.05f), new Vector3(0.09f, 0.07f, 0.15f), 0.7f, 10, 8);
                boot[i] = s.Part("Boot", Root, m);
            }

            s.Tube(Leather, new Vector3(0f, -0.11f, 0f), new Vector3(0f, 0.09f, 0f), 0.028f, 0.028f, 8);
            s.Blob(Brass, new Vector3(0f, -0.13f, 0f), Vector3.one * 0.04f, 1f, 8, 6);
            s.Blob(Brass, new Vector3(0f, 0.11f, 0f), new Vector3(0.15f, 0.028f, 0.035f), 0.6f, 10, 6);
            s.Plate(Steel, new Vector3(-0.055f, 0.12f, 0f), new Vector3(0f, 0.12f, 0.022f), new Vector3(0f, 0.95f, 0.014f), new Vector3(-0.045f, 0.92f, 0f));
            s.Plate(Steel.Times(0.75f), new Vector3(0f, 0.12f, 0.022f), new Vector3(0.055f, 0.12f, 0f), new Vector3(0.045f, 0.92f, 0f), new Vector3(0f, 0.95f, 0.014f));
            s.Plate(Steel.Times(0.75f), new Vector3(-0.055f, 0.12f, 0f), new Vector3(0f, 0.12f, -0.022f), new Vector3(0f, 0.95f, -0.014f), new Vector3(-0.045f, 0.92f, 0f));
            s.Plate(Steel, new Vector3(0f, 0.12f, -0.022f), new Vector3(0.055f, 0.12f, 0f), new Vector3(0.045f, 0.92f, 0f), new Vector3(0f, 0.95f, -0.014f));
            s.Plate(Steel, new Vector3(-0.045f, 0.92f, 0f), new Vector3(0f, 0.95f, 0.014f), new Vector3(0f, 1.07f, 0f), new Vector3(0f, 0.95f, -0.014f));
            s.Plate(Steel, new Vector3(0.045f, 0.92f, 0f), new Vector3(0f, 0.95f, 0.014f), new Vector3(0f, 1.07f, 0f), new Vector3(0f, 0.95f, -0.014f));
            sword = s.Part("Blade", Root, m);

            // The shield faces +Z
            s.At = Matrix4x4.TRS(Vector3.zero, Quaternion.Euler(90f, 0f, 0f), Vector3.one);
            s.Turn(BlueDark, Shapes.Profile(0.38f, 0f, 0.28f, 0.055f, 0.13f, 0.085f, 0f, 0.09f), 24);
            s.Turn(Leather, Shapes.Profile(0f, -0.01f, 0.38f, 0f), 24);
            s.Turn(Brass, Shapes.Profile(0.36f, -0.015f, 0.42f, 0.005f, 0.37f, 0.035f), 24);
            s.Turn(Steel, Shapes.Profile(0.11f, 0.07f, 0.09f, 0.14f, 0.04f, 0.17f, 0f, 0.175f), 14);
            for (int i = 0; i < 4; i++) s.Turn(Linen, Shapes.Profile(0.29f, 0.062f, 0.16f, 0.09f), 2, i * 90f + 38f, i * 90f + 52f);
            shield = s.Part("Shield", Root, m);
            s.Blob(Flask, Vector3.zero, new Vector3(0.075f, 0.09f, 0.075f), 1f, 10, 8);
            s.Tube(Brass, new Vector3(0f, 0.08f, 0f), new Vector3(0f, 0.15f, 0f), 0.028f, 0.035f, 8);
            flask = s.Part("Flask", Root, m);
        }

        public void Animate(Fight f, Vector3 at, Vector3 facing, float t, float dt, float time)
        {
            var hero = f.Hero;
            float wanted = Mathf.Atan2(facing.x, facing.z) * Mathf.Rad2Deg;
            yaw = Mathf.LerpAngle(yaw, wanted, 1f - Mathf.Exp(-(hero.State == HeroState.Roll || hero.Attacking ? 40f : 16f) * dt));
            var turn = Quaternion.Euler(0f, yaw, 0f);
            Root.SetPositionAndRotation(at, turn);
            Vector3 step = at - lastAt;
            lastAt = at;
            float speed = step.magnitude / Mathf.Max(dt, 1e-4f);
            bool walking = speed > 0.4f && speed < 12f && hero.State != HeroState.Roll && !hero.Attacking && hero.State != HeroState.Dead;
            moving = Mathf.MoveTowards(moving, walking ? 1f : 0f, dt * 7f);
            Vector3 along = speed > 0.4f ? Quaternion.Inverse(turn) * step.normalized : Vector3.forward;
            if (walking) stride += step.magnitude * 3.4f;
            raise = Mathf.MoveTowards(raise, hero.Blocking ? 1f : 0f, dt * 11f);

            float lean = 8f * moving * along.z, twist = 0f, crouch = 0.04f, roll = 0f, fallen = 0f;
            Vector3 right = new Vector3(0.36f, 0.95f, 0.22f), left = new Vector3(-0.32f, 1.02f, 0.3f), point = new Vector3(0.15f, 0.55f, 0.82f), face = new Vector3(-0.35f, 0f, 1f);
            float pace = 22f;
            if (hero.State == HeroState.Roll)
            {
                float q = t / Hero.RollTicks;
                roll = 360f * Mathf.Clamp01(q * 1.35f);
                crouch = 0.45f * Mathf.Sin(Mathf.Clamp01(q * 1.2f) * Mathf.PI);
                lean = 25f; right = new Vector3(0.28f, 0.95f, 0.35f); left = new Vector3(-0.28f, 0.95f, 0.35f); point = new Vector3(-0.6f, 0.1f, -0.6f); pace = 30f;
            }
            else if (hero.State == HeroState.Light)
            {
                pace = 45f;
                if (t < Hero.LightHit - 3) { right = new Vector3(0.6f, 1.45f, -0.15f); point = new Vector3(0.8f, 0.35f, -0.5f); twist = 45f; }
                else
                {
                    float q = Rig.Out((t - Hero.LightHit + 3) / 7f), a = Mathf.Lerp(110f, -100f, q) * Mathf.Deg2Rad;
                    right = new Vector3(Mathf.Sin(a) * 0.55f, 1.15f - q * 0.15f, Mathf.Cos(a) * 0.55f + 0.1f);
                    point = new Vector3(Mathf.Sin(a), -0.1f, Mathf.Cos(a)); twist = Mathf.Lerp(45f, -48f, q); lean = 16f; crouch = 0.14f;
                }
            }
            else if (hero.State == HeroState.Heavy)
            {
                pace = 40f;
                left = new Vector3(-0.4f, 1.15f, 0.25f);
                if (t < Hero.HeavyHit - 5)
                {
                    float q = Rig.Out(t / 18f);
                    right = Vector3.Lerp(right, new Vector3(0.22f, 1.95f, -0.25f), q); point = Vector3.Slerp(point, new Vector3(0f, 0.25f, -1f), q); lean = -16f * q; pace = 25f;
                    if (t > 14) right.x += Mathf.Sin(time * 60f) * 0.012f;
                }
                else
                {
                    float q = Rig.In((t - Hero.HeavyHit + 5) / 7f);
                    right = Vector3.Lerp(new Vector3(0.22f, 1.95f, -0.25f), new Vector3(0.15f, 0.62f, 0.72f), q);
                    float a = Mathf.Lerp(-104f, 28f, q) * -Mathf.Deg2Rad;
                    point = new Vector3(0f, Mathf.Sin(a) * 1f, Mathf.Cos(a));
                    point = Vector3.Slerp(new Vector3(0f, 0.25f, -1f).normalized, new Vector3(0f, -0.45f, 0.9f).normalized, q);
                    lean = Mathf.Lerp(-16f, 34f, q); crouch = 0.28f * q;
                }
            }
            else if (hero.State == HeroState.Heal)
            {
                float q = Mathf.Clamp01(t / 18f) * Mathf.Clamp01((Hero.HealTicks - t) / 8f);
                left = Vector3.Lerp(left, new Vector3(-0.08f, 1.55f, 0.24f), q); lean = -10f * q; right = new Vector3(0.38f, 0.8f, 0.1f); point = new Vector3(0.2f, -0.8f, 0.5f); pace = 14f;
            }
            else if (hero.State == HeroState.Hurt)
            {
                float q = 1f - t / Hero.HurtTicks;
                lean = -30f * q; crouch = 0.2f * q; twist = 20f * q; right = new Vector3(0.6f, 0.85f, -0.1f); left = new Vector3(-0.55f, 1.1f, 0f); point = new Vector3(0.6f, -0.5f, 0.2f);
            }
            else if (hero.State == HeroState.Dead)
            {
                fallen = Rig.In(t / 40f);
                crouch = 0.5f * Rig.Out(t / 20f); lean = 20f; right = new Vector3(0.7f, 0.8f, 0.2f); left = new Vector3(-0.7f, 0.8f, 0.2f); point = new Vector3(1f, -0.3f, 0.3f); pace = 8f;
            }
            if (raise > 0f && hero.State == HeroState.Free)
            {
                left = Vector3.Lerp(left, new Vector3(-0.04f, 1.22f, 0.52f), raise); face = Vector3.Slerp(face, Vector3.forward, raise);
                right = Vector3.Lerp(right, new Vector3(0.45f, 1.0f, -0.05f), raise); crouch += 0.14f * raise; lean += 8f * raise;
            }

            float swing = Mathf.Sin(stride) * moving;
            float bob = Mathf.Abs(Mathf.Cos(stride)) * 0.06f * moving + Mathf.Sin(time * 2.3f) * 0.008f;
            float hipY = HipHeight - crouch * 0.6f + bob;
            // The roll turns the whole body about a point near its middle, towards where it goes
            var tumble = Quaternion.AngleAxis(roll, Vector3.right);
            var fall = Quaternion.Euler(-fallen * 84f, 0f, 0f);
            Vector3 pivot = new Vector3(0f, 0.62f, 0f);
            float sink = roll > 0f ? Mathf.Sin(roll * Mathf.Deg2Rad * 0.5f) * 0.18f : 0f;
            body.localRotation = fall * tumble;
            body.localPosition = fallen > 0f ? Vector3.up * fallen * 0.15f : pivot - tumble * pivot - Vector3.up * sink;
            hips.localPosition = new Vector3(0f, hipY, 0f);
            hips.localRotation = Quaternion.Euler(lean * 0.3f, twist * 0.3f + swing * 6f, 0f);
            torso.localRotation = Quaternion.Euler(lean * 0.7f, twist * 0.7f - swing * 10f, 0f);
            head.localRotation = Quaternion.Euler(-lean * 0.5f, -twist * 0.8f + swing * 4f, 0f);
            float billow = Mathf.Clamp(speed * 7f, 0f, 45f);
            for (int i = 0; i < 3; i++) cloak[i].localRotation = Quaternion.Euler(billow * (i == 0 ? 0.55f : 0.4f) + (i == 0 ? Mathf.Max(0f, lean) * 0.2f : 0f) + Mathf.Sin(time * 5f - i * 1.3f) * (3f + billow * 0.1f) + 4f, 0f, 0f);

            float blend = 1f - Mathf.Exp(-pace * dt);
            right.z += swing * -0.12f; left.z += swing * 0.1f;
            handR = Vector3.Lerp(handR, right, blend); handL = Vector3.Lerp(handL, left, blend);
            blade = Quaternion.Slerp(blade, Quaternion.FromToRotation(Vector3.up, point.normalized), blend);
            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1f : -1f;
                Vector3 shoulder = torso.TransformPoint(new Vector3(side * 0.27f, 0.46f, 0f));
                Vector3 to = body.TransformPoint((i == 0 ? handR : handL) - Vector3.up * (crouch * 0.6f - bob));
                Vector3 elbow = Rig.Bend(shoulder, ref to, Upper, Fore, body.TransformDirection(new Vector3(side, -0.7f, -0.5f)));
                Rig.Lay(upper[i], shoulder, elbow, body.forward);
                Rig.Lay(fore[i], elbow, to, body.up);
                hand[i].position = to;
                if (i == 0) sword.SetPositionAndRotation(to, body.rotation * blade);
                else
                {
                    shield.SetPositionAndRotation(to + body.TransformDirection(face.normalized) * 0.07f, Quaternion.LookRotation(body.TransformDirection(face), body.up));
                    flask.SetPositionAndRotation(to + body.up * 0.07f, body.rotation * Quaternion.Euler(-60f * Mathf.Clamp01((t - 20f) / 20f), 0f, 0f));
                }
            }
            bool drinking = hero.State == HeroState.Heal;
            flask.gameObject.SetActive(drinking);
            shield.gameObject.SetActive(!drinking);

            for (int i = 0; i < 2; i++)
            {
                float side = i == 0 ? 1f : -1f, phase = stride + (i == 0 ? 0f : Mathf.PI);
                Vector3 hip = hips.TransformPoint(new Vector3(side * 0.12f, -0.02f, 0f));
                Vector3 foot = new Vector3(side * 0.16f, 0.09f, (i == 0 ? -0.14f : 0.16f) * (1f - moving));
                foot += new Vector3(along.x, 0f, along.z) * (Mathf.Sin(phase) * 0.33f * moving);
                foot.y += Mathf.Max(0f, Mathf.Cos(phase)) * 0.2f * moving;
                if (hero.Attacking) foot.z += i == 1 ? 0.25f : -0.2f;
                if (roll > 0f && roll < 360f) foot = new Vector3(side * 0.14f, 0.5f, 0.2f);
                Vector3 to = body.TransformPoint(foot);
                Vector3 knee = Rig.Bend(hip, ref to, Thigh, Shin, body.TransformDirection(Vector3.forward));
                Rig.Lay(thigh[i], hip, knee, body.forward);
                Rig.Lay(shin[i], knee, to, body.forward);
                boot[i].SetPositionAndRotation(to - body.up * 0.03f, body.rotation);
            }
        }
    }
}
