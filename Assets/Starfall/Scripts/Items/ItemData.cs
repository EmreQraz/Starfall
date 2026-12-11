using UnityEngine;

namespace Starfall.Items
{
    /// <summary>
    /// A tool or part the player can carry (hammer, wrench, fuel cell). Devices can require one
    /// before they can be repaired. Menu: Create > Starfall/Item.
    /// </summary>
    [CreateAssetMenu(fileName = "Item_New", menuName = "Starfall/Item")]
    public class ItemData : ScriptableObject
    {
        [SerializeField] private string displayName = "Item";
        [Tooltip("Second line of the pickup notification, e.g. \"Bring it to the engine coupling.\"")]
        [SerializeField, TextArea(1, 3)] private string pickupHint;
        [Tooltip("Glow and HUD accent color.")]
        [SerializeField] private Color color = new Color(0.2f, 0.85f, 1f);

        public string DisplayName => displayName;
        public string PickupHint => pickupHint;
        public Color Color => color;
    }
}
