// Miguel Rodríguez Gallego
using System.Collections.Generic;
using UnityEngine;
using AICookbook.Shared;

namespace AICookbook.BehaviourTrees
{
    /// <summary>
    ///     Zombie driven by a behaviour tree, ticked every frame from the root:
    ///     <code>
    ///     Selector  Zombie
    ///       Sequence  Hunt          Citizen in sight? → Chase it
    ///       Sequence  Search        Remembers where one was? → Go where it was seen
    ///       Action    Wander
    ///     </code>
    ///     When a citizen gets out of sight the zombie keeps its last position and goes there before giving up.
    ///     A citizen it touches becomes a zombie.
    /// </summary>
    public class ZombieMovement : MonoBehaviour, IAIDebugLabel
    {
        public static readonly List<ZombieMovement> All = new List<ZombieMovement>();
        static int nextId;

        TargetDetector_Zombie targetDetectorZombie;
        Rigidbody rb;

        /// <summary> Closest citizen in sight (shown in the inspector) </summary>
        [SerializeField] GameObject target;

        [Header("Movement values")]
        public float rotationSpeed = 500;
        [Tooltip("Speed while chasing or searching")]
        public float movementSpeed = 300;
        [Tooltip("Speed while wandering")]
        public float wanderSpeed = 200;
        public float maxSpeed = 10f;
        [SerializeField] bool randmRotateOnStart = false;

        [Header("Search")]
        [Tooltip("Seconds it keeps looking for a citizen it lost before giving up")]
        public float searchTime = 6f;

        [Header("Infection Info")]
        [Tooltip("Prefab to instantiate when infecting a citizen")]
        [SerializeField] GameObject zombiePrefab;

        [Header("State icons")]
        [SerializeField] Sprite wanderIcon;
        [SerializeField] Sprite chaseIcon;
        [SerializeField] Sprite searchIcon;
        StateIcon stateIcon;

        readonly WanderRoutine wander = new WanderRoutine();
        bool hasLead;
        Vector3 lead;
        float searchTimer;

        public int Id { get; private set; }
        public BehaviourTree Tree { get; private set; }
        /// <summary> Where it last saw a citizen, while it still looks for it </summary>
        public Vector3? Lead => hasLead ? lead : (Vector3?)null;

        void Awake()
        {
            Id = ++nextId;
            rb = GetComponent<Rigidbody>();
            targetDetectorZombie = GetComponent<TargetDetector_Zombie>();
            if (!TryGetComponent(out stateIcon)) stateIcon = gameObject.AddComponent<StateIcon>();

            Tree = new BehaviourTree(
                new Selector("Zombie",
                    new Sequence("Hunt",
                        new Condition("Citizen in sight?", () => target != null),
                        new ActionNode("Chase it", Chase)),
                    new Sequence("Search",
                        new Condition("Remembers where one was?", () => hasLead),
                        new ActionNode("Go where it was seen", GoToLead)),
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
            target = targetDetectorZombie.target;
            Tree.Tick();

            var action = Tree.ActiveAction();
            stateIcon.Show(action == null ? null : action.Name switch
            {
                "Chase it" => chaseIcon,
                "Go where it was seen" => searchIcon,
                _ => wanderIcon,
            });
        }

        // ---------------------------------------------------------------- actions

        NodeStatus Chase()
        {
            wander.Restart();
            hasLead = true;
            lead = target.transform.position;
            searchTimer = 0f;
            AgentMotor.MoveTowards(rb, lead, movementSpeed, maxSpeed, rotationSpeed);
            return NodeStatus.Running;
        }

        NodeStatus GoToLead()
        {
            searchTimer += Time.deltaTime;
            Vector3 toLead = lead - rb.position;
            toLead.y = 0f;
            if (toLead.magnitude < 1.5f || searchTimer > searchTime)
            {
                // Reached the place (or gave up) without finding anyone
                hasLead = false;
                return NodeStatus.Failure;
            }
            AgentMotor.MoveTowards(rb, lead, movementSpeed, maxSpeed, rotationSpeed);
            return NodeStatus.Running;
        }

        NodeStatus Wander()
        {
            wander.Tick(rb, wanderSpeed);
            return NodeStatus.Running;
        }

        // ---------------------------------------------------------------- infection

        /// <summary> A citizen the zombie touches becomes a zombie </summary>
        void OnCollisionEnter(Collision collision) => ConvertToZombie(collision.collider.gameObject);

        void ConvertToZombie(GameObject hit)
        {
            if (!hit.CompareTag("Citizen")) return;
            Destroy(hit);
            Instantiate(zombiePrefab, hit.transform.position, hit.transform.rotation, hit.transform.parent);
            target = null;
        }
    }
}
