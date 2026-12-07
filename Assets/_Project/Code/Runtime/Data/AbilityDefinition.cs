using System.Collections.Generic;
using Photon.Pun;
using UnityEngine;
using Overpower.Abilities;

namespace Overpower.Data
{
    /// <summary>The four slots a player fills, and the key each is bound to. Fixed data, so loadout UI and shop both filter by it.</summary>
    public enum AbilitySlot
    {
        /// <summary>Left mouse button.</summary>
        Primary,

        /// <summary>Right mouse button.</summary>
        Attachment,

        /// <summary>Space.</summary>
        Ultimate,

        /// <summary>Left Shift.</summary>
        Mobility
    }

    /// <summary>
    /// A catalogue entry for one ability - deliberately thin, not a stat block like WeaponDefinition:
    /// a dash, a mine and a healing field share almost nothing numeric, and a shared block of mostly
    /// empty fields is worse for a designer than none. Each ability's numbers live on its own module
    /// prefab; this asset carries only what the shop and the network need to talk about it unloaded.
    /// </summary>
    [CreateAssetMenu(menuName = "OverPower/Ability")]
    public sealed class AbilityDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("The number this ability is known by across the network. It must be unique within " +
                 "the Ability Catalogue, and it must never change once a build is out, because " +
                 "clients look abilities up by this number - never by position in the catalogue " +
                 "list. A new asset starts at 0, which means you have not set it yet.")]
        [SerializeField] private int id;
        public int Id => id;

        [Tooltip("The ability's name as players read it in the shop and on the HUD.")]
        [SerializeField] private string displayName = "";
        public string DisplayName => displayName;

        [Tooltip("One line shown when a player hovers this in the loadout screen. Say what it " +
                 "does, not its numbers - numbers are shown next to it automatically.")]
        [SerializeField, TextArea(1, 3)] private string description = "";
        public string Description => description;

        [Tooltip("Which of the four slots this ability occupies, and therefore which key fires it: " +
                 "Primary is left mouse, Attachment is right mouse, Ultimate is Space, Mobility is " +
                 "Left Shift. A player can carry one ability per slot.")]
        [SerializeField] private AbilitySlot slot = AbilitySlot.Primary;
        public AbilitySlot Slot => slot;

        [Tooltip("The image shown for this ability in the shop, the loadout screen and the HUD.")]
        [SerializeField] private Sprite icon;
        public Sprite Icon => icon;

        [Tooltip("Gold a player spends to buy this ability.")]
        [SerializeField] private int goldCost;
        public int GoldCost => goldCost;

        [Tooltip("On: the free-buy shop offers this ability. Off for an ability that only comes with a kit (Silviu's Hook), " +
                 "so the old version's shop stays as it was.")]
        [SerializeField] private bool soldInShop = true;
        public bool SoldInShop => soldInShop;

        [Tooltip("On for an ability that moves the player who uses it (Blink, Dash, Sprint, Zip, the portal). A Grounded " +
                 "player cannot use it, and one already running stops the moment Grounded lands.")]
        [SerializeField] private bool movesUser;
        public bool MovesUser => movesUser;

        [Header("Behaviour")]
        [Tooltip("The prefab that actually does the ability, and that holds all of its numbers - " +
                 "cooldowns, damage, radius, duration. To retune this ability, open this prefab; " +
                 "nothing numeric about it lives on this asset.")]
        [SerializeField] private GameObject modulePrefab;
        public GameObject ModulePrefab => modulePrefab;

        /// <summary>
        /// One readable line per reason this ability could not work in a match; empty means sound.
        /// Each check is a trap that fails silently in play rather than loudly here:
        ///  - no AbilityModule: the runner has nothing to equip, and the key just does nothing;
        ///  - a PhotonView: every client creates its own copy of the module locally, so a view on it
        ///    would claim a network id nobody allocated;
        ///  - an IPunObservable: the player's PhotonView searches its children for observables, and a
        ///    second one would quietly add bytes to every network update (PlayerNetSync is the only one);
        ///  - a Collider: modules sit under the player, whose whole hierarchy moves to the DeadPlayer
        ///    layer on death - and a module's collider would block its own player's shots besides;
        ///  - slot Primary: left mouse is the weapon, and the ability runner has no Primary slot.
        /// </summary>
        public List<string> Validate()
        {
            var problems = new List<string>();

            if (slot == AbilitySlot.Primary)
                problems.Add($"Ability '{name}': Slot is Primary (left mouse), which belongs to the weapon. " +
                             "Choose Attachment, Ultimate or Mobility.");

            if (modulePrefab == null)
            {
                problems.Add($"Ability '{name}': Module Prefab is empty, so this ability does nothing when " +
                             "cast. Assign the prefab that holds its AbilityModule.");
                return problems;
            }

            if (modulePrefab.GetComponent<AbilityModule>() == null)
                problems.Add($"Ability '{name}': Module Prefab '{modulePrefab.name}' has no AbilityModule " +
                             "component on its top object, so there is nothing to cast.");
            if (modulePrefab.GetComponentInChildren<PhotonView>(true) != null)
                problems.Add($"Ability '{name}': Module Prefab '{modulePrefab.name}' contains a PhotonView. " +
                             "Ability modules are created locally on every client and must not have one - " +
                             "send later moments of a cast with SendPhase instead.");
            if (modulePrefab.GetComponentInChildren<IPunObservable>(true) != null)
                problems.Add($"Ability '{name}': Module Prefab '{modulePrefab.name}' contains an " +
                             "IPunObservable. PlayerNetSync must stay the player's only one - remove it.");
            if (modulePrefab.GetComponentInChildren<Collider>(true) != null)
                problems.Add($"Ability '{name}': Module Prefab '{modulePrefab.name}' contains a Collider. " +
                             "Modules live inside the player and must have none - spawn a separate object " +
                             "into the world for anything that needs to be hit or touched.");

            return problems;
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            foreach (string problem in Validate())
                Debug.LogError(problem, this);
        }
#endif
    }
}
