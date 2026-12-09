using System.Collections.Generic;
using UnityEngine;

namespace Overpower.Data
{
    /// <summary>
    /// One kit: a name, a role, the weapon and three abilities it hands out from the first second, and one line per slot for the
    /// kit screen. The four references are what the player really gets; the lines say what the kit is meant to be, so a kit whose
    /// abilities are not built yet points at the closest existing ones and stays off (Playable) until they are swapped in.
    /// </summary>
    [CreateAssetMenu(menuName = "OverPower/Kit")]
    public sealed class KitDefinition : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("The number this kit is known by across the network (the kit claims in the room carry it). Unique within the " +
                 "Kit Catalogue and never changed once a build is out. 0 means not set.")]
        [SerializeField] private int id;
        public int Id => id;

        [Tooltip("The kit's name as players read it on the kit screen, e.g. Shotgun Silviu.")]
        [SerializeField] private string displayName = "";
        public string DisplayName => displayName;

        [Tooltip("The short role line under the name, e.g. Close range, catch.")]
        [SerializeField] private string role = "";
        public string Role => role;

        [Tooltip("The picture on the kit's card. Empty = the weapon's picture.")]
        [SerializeField] private Sprite icon;
        public Sprite Icon => icon != null ? icon : weapon != null ? weapon.Icon : null;

        [Header("What the kit carries (owned from the first second)")]
        [Tooltip("Left click: the weapon the kit fires.")]
        [SerializeField] private WeaponDefinition weapon;
        public WeaponDefinition Weapon => weapon;

        [Tooltip("The kit screen's line for the weapon: its name and what it does, in one short sentence.")]
        [SerializeField] private string weaponLine = "";
        public string WeaponLine => weaponLine;

        [Tooltip("Right click: the secondary. Must be an Attachment ability.")]
        [SerializeField] private AbilityDefinition secondary;
        public AbilityDefinition Secondary => secondary;

        [Tooltip("The kit screen's line for the secondary.")]
        [SerializeField] private string secondaryLine = "";
        public string SecondaryLine => secondaryLine;

        [Tooltip("Shift: must be a Mobility-slot ability (the slot Shift fires, whether or not the ability moves the player).")]
        [SerializeField] private AbilityDefinition shift;
        public AbilityDefinition Shift => shift;

        [Tooltip("The kit screen's line for the Shift ability.")]
        [SerializeField] private string shiftLine = "";
        public string ShiftLine => shiftLine;

        [Tooltip("Space: the ultimate. Owned from the first second; its meter still fills as usual before it can be cast.")]
        [SerializeField] private AbilityDefinition ultimate;
        public AbilityDefinition Ultimate => ultimate;

        [Tooltip("The kit screen's line for the ultimate.")]
        [SerializeField] private string ultimateLine = "";
        public string UltimateLine => ultimateLine;

        [Header("Heat")]
        [Tooltip("Cooling: how much heat this kit loses each second once the short wait after a shot is over. Lower = it overheats sooner " +
                 "when it keeps firing (a weakness for kits that would otherwise shoot forever). -1 = Gameplay Config's Overheat Decay Per Second.")]
        [SerializeField] private float cooling = -1f;
        public float Cooling => cooling;

        [Header("Availability")]
        [Tooltip("On: players can pick this kit. Off: it shows on the kit screen marked as coming and cannot be picked. " +
                 "Switch it on once every one of the four pieces above is the kit's real ability, not a stand-in.")]
        [SerializeField] private bool playable;
        public bool Playable => playable;

        public int WeaponId => weapon != null ? weapon.Id : Overpower.Net.LoadoutProperties.Empty;

        /// <summary>The ability id this kit puts in a slot, or Empty.</summary>
        public int AbilityId(AbilitySlot slot)
        {
            AbilityDefinition ability = slot == AbilitySlot.Attachment ? secondary
                : slot == AbilitySlot.Mobility ? shift
                : slot == AbilitySlot.Ultimate ? ultimate : null;
            return ability != null ? ability.Id : Overpower.Net.LoadoutProperties.Empty;
        }

        /// <summary>The kit screen's line for a slot (Primary = the weapon).</summary>
        public string LineFor(AbilitySlot slot) =>
            slot == AbilitySlot.Primary ? weaponLine
            : slot == AbilitySlot.Attachment ? secondaryLine
            : slot == AbilitySlot.Mobility ? shiftLine : ultimateLine;

        /// <summary>One readable line per reason this kit would hand out the wrong thing; empty means sound.</summary>
        public List<string> Validate()
        {
            var problems = new List<string>();
            if (id == 0) problems.Add($"Kit '{name}': Id is 0 (not set). Give it a unique number.");
            if (weapon == null) problems.Add($"Kit '{name}': no Weapon, so the player would keep whatever they had.");
            CheckSlot(problems, secondary, AbilitySlot.Attachment, "Secondary");
            CheckSlot(problems, shift, AbilitySlot.Mobility, "Shift");
            CheckSlot(problems, ultimate, AbilitySlot.Ultimate, "Ultimate");
            return problems;
        }

        private void CheckSlot(List<string> problems, AbilityDefinition ability, AbilitySlot slot, string field)
        {
            if (ability == null)
                problems.Add($"Kit '{name}': {field} is empty, so that key does nothing.");
            else if (ability.Slot != slot)
                problems.Add($"Kit '{name}': {field} is '{ability.name}', a {ability.Slot} ability; it must be a {slot} ability or it cannot be equipped.");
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
