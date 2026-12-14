// Miguel Rodríguez Gallego
using System;

namespace AICookbook.Director
{
    public enum Phase { BuildUp, SustainPeak, PeakFade, Relax }

    /// <summary>
    ///     The AI director: it watches the survivor's intensity and paces the enemies in a cycle.
    ///     <list type="bullet">
    ///         <item>Build up: send groups of enemies from out of sight until the intensity reaches the peak</item>
    ///         <item>Peak: hold off for a few seconds while the survivor fights what has come</item>
    ///         <item>Fade: send nothing more and let the survivor finish what is left, until the intensity is low</item>
    ///         <item>Relax: a quiet stretch, ended by time or by how far the survivor walks; a health kit ahead if it needs one</item>
    ///     </list>
    ///     A survivor that fights badly takes more damage, reaches the peak with fewer enemies and gets its rest sooner;
    ///     one that fights well gets more enemies before the peak. The same rules give each the same rhythm.
    /// </summary>
    public class AIDirector : IPacer
    {
        public float PeakIntensity = 0.75f, RelaxIntensity = 0.2f;
        public float SustainSeconds = 4f, RelaxSeconds = 25f, RelaxDistance = 45f;
        /// <summary> Seconds between waves at least; a wave only comes once the last one is (nearly) dealt with </summary>
        public float SpawnInterval = 3f;
        public float MinGroup = 2f, MaxGroup = 8f, StartGroup = 3f;
        /// <summary> The health a wave may cost: a dearer wave makes the next ones smaller, a cheaper one bigger </summary>
        public float WaveDamageBudget = 20f, Shrink = 0.7f, Grow = 0.5f;
        /// <summary> The share of groups that come from ahead; the rest come from behind </summary>
        public float AheadShare = 0.75f;
        public float KitBelowHealth = 70f;
        /// <summary> A survivor this badly hurt gets no new wave: once the last one is over, it rests (and gets a kit) </summary>
        public float SpareBelowHealth = 40f;

        public Phase Current { get; private set; }
        public float PhaseTime { get; private set; }
        public int Peaks { get; private set; }
        /// <summary> How many enemies the next wave brings: the director's guess at what this survivor can take </summary>
        public float GroupSize { get; private set; }
        /// <summary> What the last wave cost the survivor </summary>
        public float LastWaveDamage { get; private set; }
        float spawnTimer, relaxStart, waveStartDamage;
        bool waveOut;

        public string Name => "AI director";
        public string Phase => Current switch
        {
            Director.Phase.BuildUp => "Build up",
            Director.Phase.SustainPeak => "Peak",
            Director.Phase.PeakFade => "Fade",
            _ => "Relax",
        };

        public void Reset()
        {
            Current = Director.Phase.Relax;
            PhaseTime = 0f;
            Peaks = 0;
            spawnTimer = 0f;
            relaxStart = 0f;
            GroupSize = StartGroup;
            LastWaveDamage = 0f;
            waveOut = false;
        }

        void Enter(Phase phase, Run run)
        {
            Current = phase;
            PhaseTime = 0f;
            if (phase == Director.Phase.BuildUp) spawnTimer = 0f;
            if (phase == Director.Phase.SustainPeak) Peaks++;
            if (phase == Director.Phase.Relax)
            {
                relaxStart = run.S;
                if (run.Health < KitBelowHealth) run.PlaceKit();
            }
        }

        public void Step(Run run, float dt)
        {
            PhaseTime += dt;
            if (run.S < relaxStart) relaxStart = run.S; // a new lap
            if (waveOut && run.ActiveEnemies == 0)
            {
                // The wave is over: was it too much for this survivor, or too little?
                waveOut = false;
                LastWaveDamage = run.DamageTaken - waveStartDamage;
                GroupSize = LastWaveDamage > WaveDamageBudget ? Math.Max(MinGroup, GroupSize * Shrink) : Math.Min(MaxGroup, GroupSize + Grow);
            }
            switch (Current)
            {
                case Director.Phase.BuildUp:
                    if (run.Intensity >= PeakIntensity) Enter(Director.Phase.SustainPeak, run);
                    else SpawnNow(run, dt);
                    break;

                case Director.Phase.SustainPeak:
                    if (PhaseTime >= SustainSeconds) Enter(Director.Phase.PeakFade, run);
                    break;

                case Director.Phase.PeakFade:
                    if (run.Intensity <= RelaxIntensity && run.ActiveEnemies == 0) Enter(Director.Phase.Relax, run);
                    break;

                case Director.Phase.Relax:
                    if (PhaseTime >= RelaxSeconds || run.S - relaxStart >= RelaxDistance) Enter(Director.Phase.BuildUp, run);
                    break;
            }
        }

        void SpawnNow(Run run, float dt)
        {
            spawnTimer -= dt;
            if (spawnTimer > 0f || waveOut) return;
            if (run.Health < SpareBelowHealth)
            {
                Enter(Director.Phase.Relax, run);
                return;
            }
            // A hurt survivor gets a smaller wave than its best
            int size = Math.Max(1, (int)Math.Round(GroupSize * Math.Clamp(run.Health / 100f, 0.5f, 1f)));
            bool ahead = run.Random.NextDouble() < AheadShare;
            if (run.Spawn(size, ahead) == 0 && run.Spawn(size, !ahead) == 0) return;
            waveOut = true;
            waveStartDamage = run.DamageTaken;
            spawnTimer = SpawnInterval;
        }
    }

    /// <summary>
    ///     The baseline: a group of enemies every so many seconds and a health kit every so often, whatever the survivor
    ///     is going through
    /// </summary>
    public class FixedTimer : IPacer
    {
        public float Interval = 10f;
        public int Group = 4;
        public float AheadShare = 0.75f;
        public float KitInterval = 45f;
        float timer, kitTimer;

        public string Name => "Fixed timer";
        public string Phase => "Timer";

        public void Reset()
        {
            timer = Interval * 0.5f;
            kitTimer = KitInterval;
        }

        public void Step(Run run, float dt)
        {
            kitTimer -= dt;
            if (kitTimer <= 0f && run.PlaceKit()) kitTimer = KitInterval;
            timer -= dt;
            if (timer > 0f) return;
            timer = Interval;
            bool ahead = run.Random.NextDouble() < AheadShare;
            if (run.Spawn(Group, ahead) == 0) run.Spawn(Group, !ahead);
        }
    }
}
