// Miguel Rodríguez Gallego
using System;
using System.Collections.Generic;
using UnityEngine;

namespace AICookbook.NeuralNetworks
{
    /// <summary>
    ///     Endless handwritten digits without a data set: each one is a way of writing it, as strokes, which is then slanted,
    ///     turned, stretched and shaken before it is drawn on a small grid. What the player draws goes through the same
    ///     centring and drawing, so the network sees both in the same way.
    /// </summary>
    public static class Digits
    {
        public const int Side = 16, Pixels = Side * Side;
        const float Inner = 11.5f; // the digit fills this much of the grid

        /// <summary> Ways of writing each digit. Strokes split by '|', points as "x,y" from 0 to 1 with y up, curved between them </summary>
        static readonly string[][] Ways =
        {
            new[] { ".5,1 .18,.85 .08,.5 .18,.15 .5,0 .82,.15 .92,.5 .82,.85 .5,1", ".6,1 .25,.8 .12,.45 .25,.08 .55,0 .85,.25 .88,.6 .7,.92 .45,.97" },
            new[] { ".5,1 .5,.75 .5,.5 .5,.25 .5,0", ".28,.76 .42,.88 .55,1! .55,.5 .55,0", ".28,.76 .42,.88 .55,1! .55,.5 .55,0|.3,0! .8,0!" },
            new[] { ".12,.75 .25,.95 .55,1 .82,.85 .8,.6 .5,.3 .1,0! .5,.02 .92,0!", ".12,.8 .3,.98 .6,.98 .82,.78 .72,.5 .35,.15 .15,.05 .2,.2 .45,.12 .7,.0 .95,.08" },
            new[] { ".15,.88 .4,1 .72,.93 .78,.72 .6,.55 .38,.52! .65,.48 .85,.3 .75,.07 .42,0 .1,.12", ".15,1! .8,1! .45,.6! .75,.52 .85,.28 .7,.05 .4,0 .12,.1" },
            new[] { ".62,1! .1,.32! .92,.32!|.68,.6! .68,0!", ".18,1! .15,.5! .8,.5!|.8,1! .8,0!", ".7,0! .7,1! .08,.3! .95,.3!" },
            new[] { ".82,1! .25,1! .18,.58! .5,.64 .8,.5 .85,.25 .65,.04 .35,0 .1,.12", ".22,1! .18,.55! .5,.62 .82,.45 .8,.15 .5,0 .12,.08|.2,1! .85,1!" },
            new[] { ".75,.97 .4,.8 .17,.45 .18,.15 .45,0 .75,.1 .82,.32 .6,.5 .3,.42 .18,.25", ".5,1 .25,.6 .15,.25 .35,0 .7,.03 .82,.25 .65,.45 .35,.42 .2,.25" },
            new[] { ".1,1! .88,1! .6,.5 .4,0", ".1,1! .88,1! .6,.5 .4,0|.3,.52! .8,.52!", ".1,.85! .12,1! .88,1! .5,.4 .42,0" },
            new[] { ".5,.52 .2,.68 .22,.92 .5,1 .78,.92 .78,.68 .5,.52 .15,.32 .15,.08 .5,0 .85,.08 .85,.32 .5,.52", ".78,.85 .5,1 .22,.85 .35,.6 .7,.38 .8,.15 .5,0 .2,.15 .3,.38 .65,.6 .78,.85" },
            new[] { ".8,.75 .55,.98 .25,.88 .2,.62 .45,.48 .75,.6 .82,.8 .8,.4 .72,0", ".8,.72 .5,1 .2,.8 .3,.52 .65,.52 .82,.75 .82,.4 .65,.08 .3,.02" },
        };

        static List<Vector2[]>[][] shapes;

        /// <summary> A new digit into <paramref name="pixels"/>: 0 for paper and 1 for ink. <paramref name="wildness"/> goes from tidy (0) to hard to read (1.5) </summary>
        public static void Make(System.Random random, int digit, float[] pixels, float wildness = 1f)
        {
            if (shapes == null) shapes = Parse();
            var ways = shapes[digit];
            var shape = ways[random.Next(ways.Length)];

            float R(float size) => ((float)random.NextDouble() * 2f - 1f) * size * wildness;
            float turn = R(0.24f), slant = R(0.3f) + 0.08f * wildness, wide = (0.68f + R(0.17f));
            float bendX = R(0.09f), bendY = R(0.09f), phaseX = R(3f), phaseY = R(3f);
            float cos = Mathf.Cos(turn), sin = Mathf.Sin(turn);

            var strokes = new List<Vector2[]>(shape.Count);
            foreach (var stroke in shape)
            {
                var line = new Vector2[stroke.Length];
                Vector2 move = new Vector2(R(0.035f), R(0.035f)), drift = Vector2.zero;
                for (int i = 0; i < stroke.Length; i++)
                {
                    drift = drift * 0.8f + new Vector2(R(0.012f), R(0.012f)); // an unsteady hand
                    Vector2 p = stroke[i] - new Vector2(0.5f, 0.5f);
                    p += new Vector2(Mathf.Sin(p.y * 5f + phaseX) * bendX, Mathf.Sin(p.x * 5f + phaseY) * bendY);
                    p.x = p.x * wide + p.y * slant;
                    line[i] = new Vector2(p.x * cos - p.y * sin, p.x * sin + p.y * cos) + move + drift;
                }
                strokes.Add(line);
            }
            Draw(strokes, pixels, 0.85f + R(0.35f) + 0.1f);
        }

        /// <summary> Centres the strokes, makes them fill the grid without changing their shape, and draws them </summary>
        public static void Draw(List<Vector2[]> strokes, float[] pixels, float thickness = 1f)
        {
            Array.Clear(pixels, 0, Pixels);
            Vector2 min = new Vector2(1e9f, 1e9f), max = -min;
            foreach (var stroke in strokes)
                foreach (var p in stroke) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
            if (min.x > max.x) return;

            float size = Mathf.Max(max.x - min.x, max.y - min.y);
            float scale = Inner / Mathf.Max(size, 1e-4f);
            Vector2 middle = (min + max) * 0.5f, centre = new Vector2(Side * 0.5f, Side * 0.5f);
            foreach (var stroke in strokes)
                for (int i = 0; i < stroke.Length; i++)
                {
                    Vector2 a = (stroke[Mathf.Max(0, i - 1)] - middle) * scale + centre, b = (stroke[i] - middle) * scale + centre;
                    Segment(pixels, a, b, thickness);
                }
        }

        static void Segment(float[] pixels, Vector2 a, Vector2 b, float half)
        {
            int x0 = Mathf.Max(0, (int)(Mathf.Min(a.x, b.x) - half - 1f)), x1 = Mathf.Min(Side - 1, (int)(Mathf.Max(a.x, b.x) + half + 1f));
            int y0 = Mathf.Max(0, (int)(Mathf.Min(a.y, b.y) - half - 1f)), y1 = Mathf.Min(Side - 1, (int)(Mathf.Max(a.y, b.y) + half + 1f));
            float dx = b.x - a.x, dy = b.y - a.y, length = dx * dx + dy * dy;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float px = x + 0.5f - a.x, py = y + 0.5f - a.y;
                    float t = length > 1e-8f ? Mathf.Clamp01((px * dx + py * dy) / length) : 0f;
                    px -= dx * t; py -= dy * t;
                    float ink = Mathf.Clamp01(half + 0.5f - Mathf.Sqrt(px * px + py * py));
                    if (ink > pixels[y * Side + x]) pixels[y * Side + x] = ink;
                }
        }

        // ---------------------------------------------------------------- reading the strokes

        static List<Vector2[]>[][] Parse()
        {
            var all = new List<Vector2[]>[10][];
            for (int d = 0; d < 10; d++)
            {
                all[d] = new List<Vector2[]>[Ways[d].Length];
                for (int w = 0; w < Ways[d].Length; w++)
                {
                    all[d][w] = new List<Vector2[]>();
                    foreach (string stroke in Ways[d][w].Split('|')) all[d][w].Add(Smooth(stroke));
                }
            }
            return all;
        }

        /// <summary> Catmull-Rom through the points; the ones marked with '!' are corners </summary>
        static Vector2[] Smooth(string text)
        {
            string[] parts = text.Split(' ');
            var points = new Vector2[parts.Length];
            var corner = new bool[parts.Length];
            var culture = System.Globalization.CultureInfo.InvariantCulture;
            for (int i = 0; i < parts.Length; i++)
            {
                corner[i] = parts[i].EndsWith("!");
                string[] xy = parts[i].TrimEnd('!').Split(',');
                points[i] = new Vector2(float.Parse(xy[0], culture), float.Parse(xy[1], culture));
            }
            const int pieces = 4;
            var line = new List<Vector2> { points[0] };
            for (int i = 0; i + 1 < points.Length; i++)
            {
                Vector2 a = points[i], b = points[i + 1];
                Vector2 before = i > 0 && !corner[i] ? points[i - 1] : a, after = i + 2 < points.Length && !corner[i + 1] ? points[i + 2] : b;
                for (int k = 1; k <= pieces; k++)
                {
                    float t = k / (float)pieces, t2 = t * t, t3 = t2 * t;
                    line.Add(0.5f * (2f * a + (b - before) * t + (2f * before - 5f * a + 4f * b - after) * t2 + (3f * a - before - 3f * b + after) * t3));
                }
            }
            return line.ToArray();
        }
    }
}
