// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace AICookbook.Neuroevolution
{
    /// <summary>
    ///     A car driven by a neural network. Its inputs are five distance sensors to the edge of the track and its speed;
    ///     its outputs are the steering and the throttle.
    /// </summary>
    public class Car
    {
        public const int SensorCount = 5;
        public static readonly float[] SensorAngles = { -70f, -30f, 0f, 30f, 70f };
        public const float SensorRange = 8f;

        public readonly NeuralNetwork Brain;
        public Vector2 Position;
        public float Angle; // radians, 0 = +X
        public float Speed;
        public bool Alive = true;

        public int Segment;
        public float Along;
        /// <summary> Distance driven along the track (negative if it went backwards) </summary>
        public float Progress;
        /// <summary> Best <see cref="Progress"/> reached: the fitness </summary>
        public float BestProgress;
        public float TimeSinceImprovement;

        public readonly float[] Sensors = new float[SensorCount];
        public readonly float[] Inputs = new float[SensorCount + 1];
        public readonly float[] Outputs = new float[2];

        public Car(NeuralNetwork brain) => Brain = brain;

        public Vector2 Forward => new Vector2(Mathf.Cos(Angle), Mathf.Sin(Angle));
        public float Steering => Outputs[0];
        public float Throttle => Outputs[1];
    }

    public class RaceSettings
    {
        public int Population = 40;
        public int[] Layers = { Car.SensorCount + 1, 6, 2 };
        /// <summary> A generation ends when every car has crashed or after this many seconds </summary>
        public float MaxGenerationTime = 25f;
        /// <summary> A car that doesn't beat its best progress for this long is stopped (circling, stuck, going backwards) </summary>
        public float StallTime = 3f;
        public float MaxSpeed = 6f;
        public float Acceleration = 7f;
        public float Drag = 1.5f;
        public float TurnRate = 3.5f;
        /// <summary> Laps after which a car has finished </summary>
        public int Laps = 3;
    }

    /// <summary>
    ///     One generation of cars racing on a track at a time. When it ends, the genetic algorithm breeds the next one
    ///     from the networks that drove furthest.
    /// </summary>
    public class Race
    {
        public readonly RaceSettings Settings;
        public readonly GeneticAlgorithm Genetics;
        public Track Track { get; private set; }
        public readonly List<Car> Cars = new List<Car>();

        public int Generation { get; private set; } = 1;
        public float Time { get; private set; }
        /// <summary> Best fitness of each finished generation </summary>
        public readonly List<float> BestHistory = new List<float>();
        public readonly List<float> AverageHistory = new List<float>();
        public float AllTimeBest { get; private set; }

        List<float[]> genomes = new List<float[]>();

        public Race(int seed, Track track = null, RaceSettings settings = null)
        {
            Settings = settings ?? new RaceSettings();
            Genetics = new GeneticAlgorithm(seed);
            Track = track ?? new Track(seed);
            NewPopulation();
        }

        /// <summary> Throws away everything learnt and starts with random networks </summary>
        public void NewPopulation()
        {
            genomes = new List<float[]>();
            int length = NeuralNetwork.WeightCount(Settings.Layers);
            for (int i = 0; i < Settings.Population; i++) genomes.Add(Genetics.RandomGenome(length));
            Generation = 1;
            BestHistory.Clear();
            AverageHistory.Clear();
            AllTimeBest = 0f;
            StartGeneration();
        }

        /// <summary> Same population on another track: do they generalise? </summary>
        public void ChangeTrack(Track track)
        {
            Track = track;
            StartGeneration();
        }

        void StartGeneration()
        {
            Cars.Clear();
            Time = 0f;
            foreach (var genome in genomes)
            {
                var car = new Car(new NeuralNetwork(Settings.Layers, genome))
                {
                    Position = Track.StartPosition,
                    Angle = Mathf.Atan2(Track.StartDirection.y, Track.StartDirection.x),
                };
                var located = Track.Locate(car.Position);
                car.Segment = located.segment;
                car.Along = located.along;
                Cars.Add(car);
            }
        }

        public int AliveCount
        {
            get
            {
                int alive = 0;
                foreach (var car in Cars) if (car.Alive) alive++;
                return alive;
            }
        }

        /// <summary> Index of the car ahead among the ones still driving (or overall if all crashed) </summary>
        public int Leader()
        {
            int best = -1;
            for (int i = 0; i < Cars.Count; i++)
            {
                if (best < 0) { best = i; continue; }
                Car car = Cars[i], leader = Cars[best];
                if (car.Alive != leader.Alive) { if (car.Alive) best = i; continue; }
                if (car.BestProgress > leader.BestProgress) best = i;
            }
            return best;
        }

        public void Step(float dt)
        {
            Time += dt;
            foreach (var car in Cars)
                if (car.Alive) Drive(car, dt);

            if (AliveCount == 0 || Time >= Settings.MaxGenerationTime) EndGeneration();
        }

        void Drive(Car car, float dt)
        {
            var s = Settings;

            // Sense
            for (int i = 0; i < Car.SensorCount; i++)
            {
                float angle = car.Angle + Car.SensorAngles[i] * Mathf.Deg2Rad;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                car.Sensors[i] = Track.Raycast(car.Position, direction, Car.SensorRange, car.Segment);
                car.Inputs[i] = car.Sensors[i] / Car.SensorRange;
            }
            car.Inputs[Car.SensorCount] = car.Speed / s.MaxSpeed;

            // Think
            car.Brain.Forward(car.Inputs, car.Outputs);

            // Act: no reverse gear; it can only turn while moving
            car.Speed = Mathf.Clamp(car.Speed + (car.Throttle * s.Acceleration - s.Drag) * dt, 0f, s.MaxSpeed);
            car.Angle += car.Steering * s.TurnRate * Mathf.Min(1f, car.Speed / 2f) * dt;
            car.Position += car.Forward * car.Speed * dt;

            // Track progress
            var located = Track.Locate(car.Position, car.Segment);
            car.Progress += Track.Delta(car.Along, located.along);
            car.Segment = located.segment;
            car.Along = located.along;

            if (car.Progress > car.BestProgress + 0.01f)
            {
                car.BestProgress = car.Progress;
                car.TimeSinceImprovement = 0f;
            }
            else car.TimeSinceImprovement += dt;

            if (located.offCentre > Track.Width * 0.5f ||
                car.TimeSinceImprovement > s.StallTime ||
                car.BestProgress >= Track.Length * s.Laps)
                car.Alive = false;
        }

        /// <summary> Scores the cars by how far they got and breeds the next generation </summary>
        public void EndGeneration()
        {
            var fitness = new List<float>(Cars.Count);
            float best = 0f, sum = 0f;
            foreach (var car in Cars)
            {
                float f = Mathf.Max(0f, car.BestProgress);
                fitness.Add(f);
                best = Mathf.Max(best, f);
                sum += f;
            }
            BestHistory.Add(best);
            AverageHistory.Add(Cars.Count > 0 ? sum / Cars.Count : 0f);
            AllTimeBest = Mathf.Max(AllTimeBest, best);

            genomes = Genetics.Evolve(genomes, fitness, Settings.Population);
            Generation++;
            StartGeneration();
        }
    }
}
