// Miguel Rodríguez Gallego
using UnityEngine;

namespace AICookbook.Shared
{
    /// <summary>
    ///     Runs a decision tree every frame: walks it from <see cref="rootNode"/> and executes the action it reaches.
    /// </summary>
    public class DecisionTreeAgent : MonoBehaviour, IAIDebugLabel
    {
        public DecisionTreeNode rootNode;

        /// <summary> Action chosen in the last frame (shown by the AI debug view) </summary>
        public IAction CurrentAction { get; private set; }

        /// <summary> Frame of the last walk of the tree: the nodes visited in it form the path that was taken </summary>
        public int LastDecisionFrame { get; private set; } = -1;

        /// <summary> Every agent running a tree, oldest first </summary>
        public static readonly System.Collections.Generic.List<DecisionTreeAgent> All = new System.Collections.Generic.List<DecisionTreeAgent>();

        Transform agentRoot;

        void Awake()
        {
            var body = GetComponentInParent<Rigidbody>();
            agentRoot = body != null ? body.transform : transform;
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

        void Update()
        {
            if (rootNode == null) return;
            CurrentAction = rootNode.Decide();
            LastDecisionFrame = Time.frameCount;
            if (CurrentAction != null) CurrentAction.Act();
        }

        public Vector3 LabelPosition => agentRoot.position + Vector3.up * 2.2f;

        public string DebugLabel => CurrentAction switch
        {
            null => null,
            ActionCallMethod call => "Decision: " + call.message,
            _ => "Decision: " + CurrentAction.GetType().Name,
        };
    }
}
