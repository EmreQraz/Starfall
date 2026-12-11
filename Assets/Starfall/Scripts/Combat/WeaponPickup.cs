using Starfall.Items;
using UnityEngine;

namespace Starfall.Combat
{
    /// <summary>
    /// The blaster lying in the world: an ItemPickup that equips the first person Weapon instead of going
    /// into the inventory. It starts hidden; Drop() lets it fall out of the weapon locker with physics.
    /// Needs a non-trigger collider and a Rigidbody (kinematic until dropped).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class WeaponPickup : ItemPickup
    {
        [SerializeField] private Weapon weapon;

        public override bool CanInteract => base.CanInteract && weapon != null;
        protected override string DisplayName => "blaster";

        protected override void Awake()
        {
            base.Awake();
            if (weapon == null) weapon = FindAnyObjectByType<Weapon>(FindObjectsInactive.Include);
            if (weapon == null) Debug.LogError("WeaponPickup has no Weapon to equip.", this);
        }

        protected override void OnPicked() => weapon.Equip();
    }
}
