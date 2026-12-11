using System.Linq;
using System.Text;
using Starfall.Items;
using Starfall.Level;
using TMPro;
using UnityEngine;

namespace Starfall.UI
{
    /// <summary>
    /// Top-right HUD list of the level's objectives (active ones bright, completed ones dimmed and
    /// struck through) plus the items the player carries. Hidden when the scene has no ObjectiveTracker.
    /// A newly changed list briefly flashes so the player notices it.
    /// </summary>
    public class ObjectiveListUI : MonoBehaviour
    {
        private const string ACTIVE_MARK = "<color=#FF9F1A>></color>";
        private const string DONE_COLOR = "#5CFF9D80";
        private const float FLASH_TIME = 1.2f;

        [SerializeField] private GameObject root;
        [SerializeField] private TMP_Text listText;
        [SerializeField] private TMP_Text carryingText;
        [SerializeField] private CanvasGroup flash;

        private ObjectiveTracker tracker;
        private PlayerInventory inventory;
        private float flashTimer;

        private void Start()
        {
            // Start, not Awake: the tracker and inventory register themselves in their own Awake.
            tracker = ObjectiveTracker.Instance;
            inventory = PlayerInventory.FindPlayer();
            root.SetActive(tracker != null);
            if (tracker == null) return;

            tracker.Changed += HandleChanged;
            if (inventory != null) inventory.Changed += HandleInventoryChanged;
            Refresh();
            if (flash != null) flash.alpha = 0f;
        }

        private void OnDestroy()
        {
            if (tracker != null) tracker.Changed -= HandleChanged;
            if (inventory != null) inventory.Changed -= HandleInventoryChanged;
        }

        private void Update()
        {
            if (flash == null || flashTimer <= 0f) return;
            flashTimer -= Time.deltaTime;
            flash.alpha = Mathf.Clamp01(flashTimer / FLASH_TIME) * (0.6f + 0.4f * Mathf.Sin(flashTimer * 18f));
        }

        private void HandleChanged()
        {
            Refresh();
            flashTimer = FLASH_TIME;
        }

        private void HandleInventoryChanged(ItemData item, bool added) => Refresh();

        private void Refresh()
        {
            var sb = new StringBuilder();
            foreach (var o in tracker.Objectives)
            {
                // '\n' rather than AppendLine, which would add '\r' on Windows.
                if (o.state == ObjectiveState.Active) sb.Append($"{ACTIVE_MARK} {o.text}\n");
                else if (o.state == ObjectiveState.Completed) sb.Append($"<color={DONE_COLOR}><s>{o.text}</s></color>\n");
            }
            listText.text = sb.ToString().TrimEnd('\n');

            bool carrying = inventory != null && inventory.Items.Count > 0;
            carryingText.gameObject.SetActive(carrying);
            if (carrying)
            {
                carryingText.text = "CARRYING: " + string.Join(", ",
                    inventory.Items.Select(i => $"<color=#{ColorUtility.ToHtmlStringRGB(i.Color)}>{i.DisplayName.ToUpperInvariant()}</color>"));
            }
        }
    }
}
