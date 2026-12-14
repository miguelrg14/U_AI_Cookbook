// Miguel Rodriguez Gallego
using System.Collections.Generic;
using UnityEngine;

namespace AICookbook.FiniteStateMachines
{
    using AICookbook.Shared;


    /// <summary>
    ///     Manages states logic, the conditions check
    /// </summary>
    public class StatesManager : MonoBehaviour, IAIDebugLabel
    {
        FsmEntityStats entityStats;
        TargetDetector targetDetector;
        TargetDetector_Colleague targetDetector_Colleague;

        [Header("Management variables (Visualization)")]
        public State activeState;
        State initialState;

        [Space]

        [Header("Main states")]
        [SerializeField] List<State> states;

        /// <summary> Every state of this machine </summary>
        public IReadOnlyList<State> States => states;
        /// <summary> State left in the last transition (null before the first) </summary>
        public State PreviousState { get; private set; }
        /// <summary> Transition taken last and when </summary>
        public Transition LastTransition { get; private set; }
        public float LastTransitionTime { get; private set; } = -100f;

        /// <summary> Every state machine running, oldest first </summary>
        public static readonly List<StatesManager> All = new List<StatesManager>();


        void Awake()
        {
            entityStats = GetComponentInParent<FsmEntityStats>();
            targetDetector = GetComponentInParent<TargetDetector>();
            targetDetector_Colleague = GetComponentInParent<TargetDetector_Colleague>();
            var body = GetComponentInParent<Rigidbody>();
            agentRoot = body != null ? body.transform : transform;

            states.Clear();

            // Fill states list
            State[] state = gameObject.GetComponentsInChildren<State>();
            states.AddRange(state);

            // Define states at the beginning
            if (initialState != null)
                activeState = initialState;
            else
                if (states[0] != null)
                    activeState = states[0];
        }

        Transform agentRoot;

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

        public Vector3 LabelPosition => (agentRoot != null ? agentRoot : transform).position + Vector3.up * 2.2f;
        public string DebugLabel => activeState != null ? "State: " + activeState.name : null;

        void Update()
        {
            CheckConditions();
            activeState.action.Act();
        }

        /// <summary>
        ///     Check conditions in "State" of active state & if it has to transition
        ///     [Main logic about transitioning]
        /// </summary>
        void CheckConditions()
        {
            for (int i = 0; i < activeState.transitions.Count; i++)
            {
                int positiveConditionCount = 0;

                var transition = activeState.transitions[i];
                for (int x = 0; x < transition.conditions.Length; x++)
                {
                    bool result = transition.conditions[x].Test();
                    transition.Record(x, result);
                    if (result)
                    {
                        positiveConditionCount++;
                    }
                    if (positiveConditionCount == transition.conditions.Length)
                    {
                        PreviousState = activeState;
                        LastTransition = transition;
                        LastTransitionTime = Time.time;
                        activeState.isActive = false;
                        activeState = transition.targetState;
                        activeState.isActive = true;
                        return;
                    }
                }
            }
        }
    }
}
