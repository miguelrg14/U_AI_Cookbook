// Miguel Rodríguez Gallego
using UnityEngine;

namespace AICookbook.BellWarden
{
    /// <summary> Helpers to pose bodies made of rigid parts </summary>
    static class Rig
    {
        /// <summary> Elbow or knee for a two-part limb from root to target, bent towards the pole. The end is what it can reach </summary>
        public static Vector3 Bend(Vector3 root, ref Vector3 target, float a, float b, Vector3 pole)
        {
            Vector3 d = target - root;
            float length = Mathf.Clamp(d.magnitude, Mathf.Abs(a - b) + 0.01f, a + b - 0.01f);
            Vector3 along = d.normalized;
            target = root + along * length;
            float x = (a * a - b * b + length * length) / (2f * length), h = Mathf.Sqrt(Mathf.Max(0f, a * a - x * x));
            Vector3 side = Vector3.ProjectOnPlane(pole, along).normalized;
            return root + along * x + side * h;
        }

        /// <summary> Lays a part built along +Z from one point towards another </summary>
        public static void Lay(Transform part, Vector3 from, Vector3 to, Vector3 up) => part.SetPositionAndRotation(from, Quaternion.LookRotation(to - from, up));

        public static float Out(float t) { t = 1f - Mathf.Clamp01(t); return 1f - t * t * t; }
        public static float In(float t) { t = Mathf.Clamp01(t); return t * t * t; }
        public static float Smooth(float t) { t = Mathf.Clamp01(t); return t * t * (3f - 2f * t); }
    }

    /// <summary> A foot that stays where it was put until the body has moved on, then steps </summary>
    sealed class Foot
    {
        public Vector3 At;
        Vector3 from, to;
        float step = 1f;
        public bool Stepping => step < 1f;

        public void Put(Vector3 at) { At = from = to = at; step = 1f; }

        /// <summary> True on the frame it comes down </summary>
        public bool Move(Vector3 wanted, float slack, float time, float lift, float dt, bool may)
        {
            if (step >= 1f)
            {
                if ((At - wanted).sqrMagnitude < slack * slack || !may) return false;
                from = At; to = wanted + (wanted - At) * 0.25f; to.y = wanted.y; step = 0f;
            }
            step = Mathf.Min(1f, step + dt / time);
            At = Vector3.Lerp(from, to, Rig.Smooth(step)) + Vector3.up * (Mathf.Sin(step * Mathf.PI) * lift);
            return step >= 1f;
        }
    }
}
