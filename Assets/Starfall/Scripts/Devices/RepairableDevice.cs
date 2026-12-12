using System;
using System.Collections.Generic;
using Starfall.Combat;
using Starfall.Interaction;
using Starfall.Items;
using Starfall.Questions;
using Starfall.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.Serialization;

namespace Starfall.Devices
{
    public enum DeviceState
    {
        Broken,
        Repaired
    }

    /// <summary>
    /// A broken device the player repairs by answering all of its questions correctly. It can also require
    /// an item (e.g. a hammer): without it the prompt says "Requires Hammer" and the panel does not open.
    /// The questions are picked at random from a pool when the scene starts, so they change every playthrough.
    /// Needs a (non-trigger) collider on itself or a child so the interactor can hit it.
    /// </summary>
    public class RepairableDevice : MonoBehaviour, IInteractable, IBlockedInteractable
    {
        [SerializeField] private string deviceName = "panel";
        [Tooltip("Verb shown in the prompt and panel title, e.g. \"Repair\" or \"Unlock\".")]
        [SerializeField] private string actionVerb = "Repair";
        [Tooltip("Label of the question panel's button after the last correct answer.")]
        [SerializeField] private string finishLabel = "Finish repair";
        [Tooltip("Every question on this device's topic. Each time the scene starts, questionsPerRepair of them are picked at random.")]
        [FormerlySerializedAs("questions")]
        [SerializeField] private List<QuestionData> questionPool = new List<QuestionData>();
        [Tooltip("How many pool questions the player must answer (0 = all of them).")]
        [SerializeField, Min(0)] private int questionsPerRepair = 2;

        [Header("Required item (optional)")]
        [SerializeField] private ItemData requiredItem;
        [Tooltip("Remove the item from the inventory once the device is repaired.")]
        [SerializeField] private bool consumeItem = true;
        [Tooltip("Second line of the notification when the player tries without the item, e.g. \"Search ROOM 1.\"")]
        [SerializeField, TextArea(1, 3)] private string missingItemHint;

        [Header("On repaired (optional)")]
        [SerializeField] private Door doorToOpen;
        [Tooltip("Objects (lights, screens, effects) switched on when repaired.")]
        [SerializeField] private GameObject[] activateOnRepair = Array.Empty<GameObject>();
        [Tooltip("Objects (warning lights, sparks) switched off when repaired.")]
        [SerializeField] private GameObject[] deactivateOnRepair = Array.Empty<GameObject>();

        [SerializeField] private QuestionPanel questionPanel;

        public UnityEvent OnRepaired = new UnityEvent();

        /// <summary>Code-side notification, used by LevelManager.</summary>
        public event Action<RepairableDevice> Repaired;

        public DeviceState State { get; private set; } = DeviceState.Broken;
        public bool IsRepaired => State == DeviceState.Repaired;
        public string DeviceName => deviceName;

        /// <summary>The questions picked from the pool for this playthrough.</summary>
        public IReadOnlyList<QuestionData> ActiveQuestions => activeQuestions;

        public ItemData RequiredItem => requiredItem;
        public bool HasRequiredItem => requiredItem == null || (Inventory != null && Inventory.Has(requiredItem));

        public string Prompt => $"{actionVerb} {deviceName}";
        public bool CanInteract => !IsRepaired && HasRequiredItem && questionPanel != null && !questionPanel.IsOpen;
        public string BlockedPrompt => !IsRepaired && !HasRequiredItem ? $"Requires {requiredItem.DisplayName}" : null;

        private PlayerInventory inventory;
        private List<QuestionData> activeQuestions;
        private PlayerInventory Inventory => inventory != null ? inventory : inventory = PlayerInventory.FindPlayer();

        private void Awake()
        {
            activeQuestions = QuestionPool.Pick(questionPool, questionsPerRepair);
            if (questionPanel == null) questionPanel = FindAnyObjectByType<QuestionPanel>();
            if (questionPanel == null)
            {
                Debug.LogError($"No QuestionPanel in the scene; '{deviceName}' cannot be repaired.", this);
            }
        }

        public void Interact()
        {
            if (!CanInteract) return;
            questionPanel.Open($"{actionVerb.ToUpperInvariant()}: {deviceName.ToUpperInvariant()}", activeQuestions, Repair,
                finishText: finishLabel);
        }

        public void InteractBlocked()
        {
            if (IsRepaired || HasRequiredItem) return;
            string hint = string.IsNullOrEmpty(missingItemHint) ? "" : $"\n<size=60%>{missingItemHint}</size>";
            HudBanner.Show($"{requiredItem.DisplayName.ToUpperInvariant()} REQUIRED{hint}", ProceduralSfx.Denied);
        }

        private void Repair()
        {
            if (IsRepaired) return;
            State = DeviceState.Repaired;
            if (consumeItem && requiredItem != null && Inventory != null) Inventory.Remove(requiredItem);

            if (doorToOpen != null) doorToOpen.Open();
            SetAllActive(activateOnRepair, true);
            SetAllActive(deactivateOnRepair, false);

            OnRepaired.Invoke();
            Repaired?.Invoke(this);
        }

        private static void SetAllActive(GameObject[] objects, bool isActive)
        {
            foreach (var go in objects)
            {
                if (go != null) go.SetActive(isActive);
            }
        }
    }
}
