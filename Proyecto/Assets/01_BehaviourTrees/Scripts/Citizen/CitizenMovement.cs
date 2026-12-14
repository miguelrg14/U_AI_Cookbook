// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using AICookbook.Shared;

namespace AICookbook.BehaviourTrees
{
    /// <summary>
    ///     Citizen driven by a behaviour tree, ticked every frame from the root:
    ///     <code>
    ///     Selector  Citizen
    ///       Sequence  Escape        Zombie in sight? → Has breath left? → Run away
    ///       Sequence  Recover       Out of breath? → Catch breath
    ///       Action    Wander
    ///     </code>
    ///     Running drains the citizen's stamina. When it runs out the Escape branch fails and the citizen stops to catch
    ///     its breath, even with a zombie in sight: that is when zombies catch it.
    /// </summary>
    public class CitizenMovement : MonoBehaviour, IAIDebugLabel
    {
        public static readonly List<CitizenMovement> All = new List<CitizenMovement>();
        static int nextId;

        TargetDetector_Citizen targetDetector;
        Rigidbody rb;

        /// <summary> Closest zombie in sight (shown in the inspector) </summary>
        [SerializeField] GameObject target;

        [Header("Movement values")]
        public float rotationSpeed = 500;
        [Tooltip("Speed while wandering")]
        public float movementSpeed = 200;
        [Tooltip("Speed while running away: faster than a zombie, but only while the citizen has breath")]
        public float fleeSpeed = 350;
        public float maxSpeed = 10f;
        [SerializeField] bool randmRotateOnStart = false;

        [Header("Stamina")]
        [Tooltip("Seconds the citizen can run")]
        public float maxStamina = 4f;
        [Tooltip("Stamina recovered per second while standing still to catch its breath")]
        public float recoverRate = 1.2f;
        [Tooltip("Stamina recovered per second while wandering")]
        public float wanderRecoverRate = 0.4f;
        [Tooltip("Fraction of the stamina it waits for before running again")]
        [Range(0.1f, 1f)] public float rested = 0.6f;

        [Header("State icons")]
        [SerializeField] Sprite wanderIcon;
        [SerializeField] Sprite fleeIcon;
        [SerializeField] Sprite restIcon;
        StateIcon stateIcon;

        readonly WanderRoutine wander = new WanderRoutine();
        bool outOfBreath;

        public int Id { get; private set; }
        public float Stamina { get; private set; }
        public BehaviourTree Tree { get; private set; }

        void Awake()
        {
            Id = ++nextId;
            rb = GetComponent<Rigidbody>();
            targetDetector = GetComponent<TargetDetector_Citizen>();
            if (!TryGetComponent(out stateIcon)) stateIcon = gameObject.AddComponent<StateIcon>();
            Stamina = maxStamina;

            Tree = new BehaviourTree(
                new Selector("Citizen",
                    new Sequence("Escape",
                        new Condition("Zombie in sight?", () => target != null),
                        new Condition("Has breath left?", () => !outOfBreath),
                        new ActionNode("Run away", RunAway)),
                    new Sequence("Recover",
                        new Condition("Out of breath?", () => outOfBreath),
                        new ActionNode("Catch breath", CatchBreath)),
                    new ActionNode("Wander", Wander)));
        }

        void Start()
        {
            if (randmRotateOnStart)
                transform.Rotate(transform.up * Random.Range(-180, 180));
        }

        void OnEnable()
        {
            All.Add(this);
            AIDebugView.Register(this);
        }

        void OnDisable()
        {
            All.Remove(this);
            AIDebugView.Unregister(this);
        }

        public Vector3 LabelPosition => transform.position + Vector3.up * 2.2f;
        public string DebugLabel => Tree.ActiveAction()?.Name;

        void Update()
        {
            target = targetDetector.target;
            Tree.Tick();

            var action = Tree.ActiveAction();
            stateIcon.Show(action == null ? null : action.Name switch
            {
                "Run away" => fleeIcon,
                "Catch breath" => restIcon,
                _ => wanderIcon,
            });
        }

        // ---------------------------------------------------------------- actions

        NodeStatus RunAway()
        {
            wander.Restart();
            Stamina -= Time.deltaTime;
            if (Stamina <= 0f)
            {
                Stamina = 0f;
                outOfBreath = true;
                return NodeStatus.Failure;
            }
            AgentMotor.MoveAwayFrom(rb, target.transform.position, fleeSpeed, maxSpeed, rotationSpeed);
            return NodeStatus.Running;
        }

        NodeStatus CatchBreath()
        {
            rb.linearVelocity = Vector3.zero;
            Stamina = Mathf.Min(maxStamina, Stamina + recoverRate * Time.deltaTime);
            if (Stamina < maxStamina * rested) return NodeStatus.Running;
            outOfBreath = false;
            return NodeStatus.Success;
        }

        NodeStatus Wander()
        {
            Stamina = Mathf.Min(maxStamina, Stamina + wanderRecoverRate * Time.deltaTime);
            wander.Tick(rb, movementSpeed);
            return NodeStatus.Running;
        }
    }
}
