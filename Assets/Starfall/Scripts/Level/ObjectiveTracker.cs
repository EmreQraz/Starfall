using System;
using System.Collections.Generic;
using Starfall.Combat;
using Starfall.UI;
using UnityEngine;

namespace Starfall.Level
{
    public enum ObjectiveState
    {
        Hidden,
        Active,
        Completed
    }

    /// <summary>
    /// The level's objective list shown in the HUD (ObjectiveListUI). Objectives are designer-authored in
    /// the scene; Activate / Complete are called from UnityEvents (devices, pickups, triggers) with the id.
    /// Completing one can reveal the next ones ('then'), so the list always shows the next step.
    /// </summary>
    public class ObjectiveTracker : MonoBehaviour
    {
        [Serializable]
        public class Objective
        {
            public string id;
            [TextArea(1, 2)] public string text;
            public bool activeAtStart = true;
            [Tooltip("Objective ids revealed when this one is completed.")]
            public string[] then = Array.Empty<string>();
            [NonSerialized] public ObjectiveState state;
        }

        [SerializeField] private List<Objective> objectives = new List<Objective>();
        [Tooltip("Banner shown shortly after the level starts (optional).")]
        [SerializeField, TextArea(1, 3)] private string startBanner;
        [SerializeField] private float startBannerDelay = 2f;

        public static ObjectiveTracker Instance { get; private set; }

        /// <summary>Fired whenever an objective appears or is completed.</summary>
        public event Action Changed;

        public IReadOnlyList<Objective> Objectives => objectives;

        private void Awake()
        {
            Instance = this;
            foreach (var o in objectives) o.state = o.activeAtStart ? ObjectiveState.Active : ObjectiveState.Hidden;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Start()
        {
            if (!string.IsNullOrEmpty(startBanner)) Invoke(nameof(ShowStartBanner), startBannerDelay);
        }

        private void ShowStartBanner() => HudBanner.Show(startBanner);

        public ObjectiveState GetState(string id) => Find(id)?.state ?? ObjectiveState.Hidden;

        public bool IsCompleted(string id) => GetState(id) == ObjectiveState.Completed;

        /// <summary>Shows a hidden objective (no effect if it is already active or completed).</summary>
        public void Activate(string id)
        {
            var objective = Find(id);
            if (objective == null || objective.state != ObjectiveState.Hidden) return;
            objective.state = ObjectiveState.Active;
            Changed?.Invoke();
        }

        /// <summary>Marks the objective done, reveals its 'then' objectives and shows a banner.</summary>
        public void Complete(string id)
        {
            var objective = Find(id);
            if (objective == null || objective.state == ObjectiveState.Completed) return;

            objective.state = ObjectiveState.Completed;
            foreach (var next in objective.then)
            {
                var o = Find(next);
                if (o != null && o.state == ObjectiveState.Hidden) o.state = ObjectiveState.Active;
            }
            Changed?.Invoke();
            HudBanner.Show($"<color=#5CFF9D>OBJECTIVE COMPLETE</color>\n<size=60%>{objective.text}</size>",
                ProceduralSfx.ObjectiveComplete);
        }

        /// <summary>Shows a banner with the objective chime (for UnityEvents, e.g. "ENGINE ONLINE").</summary>
        public void Announce(string message) => HudBanner.Show(message, ProceduralSfx.ObjectiveComplete);

        private Objective Find(string id)
        {
            var objective = objectives.Find(o => o.id == id);
            if (objective == null) Debug.LogWarning($"Unknown objective '{id}'.", this);
            return objective;
        }
    }
}
