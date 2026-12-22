// Miguel Rodríguez Gallego
using UnityEngine;

namespace AICookbook.Shared
{
    /// <summary> Flat shapes for the demos that draw their whole world in 2D: call them between Begin and End, in OnRenderObject </summary>
    public static class Pen
    {
        /// <summary> Multiplies every colour: the light of the hour </summary>
        public static Color Light = Color.white;

        public static bool Begin()
        {
            var material = GLMaterial.Get();
            if (material == null) return false;
            material.SetPass(0);
            GL.PushMatrix();
            GL.Begin(GL.QUADS);
            Light = Color.white;
            return true;
        }

        public static void End() { GL.End(); GL.PopMatrix(); }

        public static Color Fade(Color c, float alpha) { c.a = alpha; return c; }

        static void Ink(Color c) => GL.Color((c * Light).linear); // the shader takes colours in linear space

        public static void Four(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color color) { Ink(color); GL.Vertex(a); GL.Vertex(b); GL.Vertex(c); GL.Vertex(d); }

        /// <summary> The first two points in one colour and the others in another </summary>
        public static void Blend(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color first, Color second)
        {
            Ink(first); GL.Vertex(a); GL.Vertex(b);
            Ink(second); GL.Vertex(c); GL.Vertex(d);
        }

        public static void Triangle(Vector2 a, Vector2 b, Vector2 c, Color color) => Four(a, b, c, c, color);
        public static void Box(float x, float y, float w, float h, Color c) => Four(new Vector2(x, y), new Vector2(x, y + h), new Vector2(x + w, y + h), new Vector2(x + w, y), c);

        public static void Line(Vector2 a, Vector2 b, float half, Color c) => Taper(a, b, half, half, c);

        public static void Taper(Vector2 a, Vector2 b, float halfA, float halfB, Color c)
        {
            Vector2 side = new Vector2(a.y - b.y, b.x - a.x).normalized;
            Four(a - side * halfA, a + side * halfA, b + side * halfB, b - side * halfB, c);
        }

        /// <summary> A limb: thick line with round ends </summary>
        public static void Limb(Vector2 a, Vector2 b, float half, Color c) { Line(a, b, half, c); Disc(a, half, c, 12); Disc(b, half, c, 12); }

        public static void Disc(Vector2 at, float radius, Color c, int sides = 24) => Oval(at, radius, radius, c, sides);

        public static void Oval(Vector2 at, float rx, float ry, Color c, int sides = 24)
        {
            Ink(c);
            for (int i = 0; i < sides; i += 2)
            {
                GL.Vertex(at);
                for (int k = 0; k < 3; k++) { float a = (i + k) * Mathf.PI * 2f / sides; GL.Vertex(new Vector2(at.x + rx * Mathf.Cos(a), at.y + ry * Mathf.Sin(a))); }
            }
        }

        /// <summary> A soft light: full in the middle and nothing at the rim </summary>
        public static void Glow(Vector2 at, float radius, Color c, int sides = 28)
        {
            Color none = Fade(c, 0f);
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides, b = (i + 1) * Mathf.PI * 2f / sides;
                Blend(at, at, at + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * radius, at + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius, c, none);
            }
        }

        public static void Ring(Vector2 at, float radius, float width, Color c, int sides = 28)
        {
            for (int i = 0; i < sides; i++)
            {
                float a = i * Mathf.PI * 2f / sides, b = (i + 1) * Mathf.PI * 2f / sides;
                Vector2 p = new Vector2(Mathf.Cos(a), Mathf.Sin(a)), q = new Vector2(Mathf.Cos(b), Mathf.Sin(b));
                Four(at + p * (radius - width), at + p * radius, at + q * radius, at + q * (radius - width), c);
            }
        }
    }
}
