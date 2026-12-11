using System;
using System.Collections.Generic;
using UnityEngine;

namespace Starfall.Items
{
    /// <summary>
    /// The items the player carries. Put it on the PlayerCapsule. Each item is held at most once.
    /// </summary>
    public class PlayerInventory : MonoBehaviour
    {
        private const string PLAYER_TAG = "Player";

        private readonly List<ItemData> items = new List<ItemData>();

        /// <summary>(item, true if added / false if removed)</summary>
        public event Action<ItemData, bool> Changed;

        public IReadOnlyList<ItemData> Items => items;

        /// <summary>The inventory of the object tagged "Player", or null.</summary>
        public static PlayerInventory FindPlayer()
        {
            var player = GameObject.FindWithTag(PLAYER_TAG);
            return player != null ? player.GetComponentInParent<PlayerInventory>() : null;
        }

        public bool Has(ItemData item) => item != null && items.Contains(item);

        public void Add(ItemData item)
        {
            if (item == null || items.Contains(item)) return;
            items.Add(item);
            Changed?.Invoke(item, true);
        }

        public bool Remove(ItemData item)
        {
            if (item == null || !items.Remove(item)) return false;
            Changed?.Invoke(item, false);
            return true;
        }
    }
}
