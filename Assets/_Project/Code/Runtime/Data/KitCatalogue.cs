using System.Collections.Generic;
using UnityEngine;

namespace Overpower.Data
{
    /// <summary>
    /// Every kit, in build order, and the pick's timing. The order matters here (unlike the weapon and ability catalogues): a player
    /// who has not picked when the pick countdown ends gets the first free playable kit in this list. Kits are still found by Id.
    /// Assigned on GameplayConfig: a GameplayConfig with a catalogue is the kit version.
    /// </summary>
    [CreateAssetMenu(menuName = "OverPower/Kit Catalogue")]
    public sealed class KitCatalogue : ScriptableObject
    {
        [Tooltip("Every kit, in build order (Silviu first). A player who has not picked when the pick countdown ends gets the first " +
                 "free kit in this order among the playable ones; with none playable they keep the old starting loadout.")]
        [SerializeField] private List<KitDefinition> kits = new List<KitDefinition>();
        public IReadOnlyList<KitDefinition> Kits => kits;

        [Tooltip("Pick seconds: when the host ends the warm-up, this many seconds of picking (kits can still change) before play " +
                 "starts. It replaces the old match-start countdown. A player joining after that gets the same time to pick from " +
                 "what is left.")]
        [SerializeField, Min(0f)] private float pickSeconds = 15f;
        public float PickSeconds => pickSeconds;

        [Tooltip("The last this-many seconds of the pick count tick on the kit screen (the number turns yellow and pulses each second).")]
        [SerializeField, Min(0)] private int tickSeconds = 5;
        public int TickSeconds => tickSeconds;

        private readonly List<int> idsScratch = new List<int>();
        private readonly List<bool> playableScratch = new List<bool>();

        public KitDefinition Resolve(int id)
        {
            foreach (KitDefinition kit in kits)
                if (kit != null && kit.Id == id)
                    return kit;
            return null;
        }

        /// <summary>The kit ids in build order and whether each is playable, side by side (KitRules.FirstFree's inputs). Reused lists.</summary>
        public void BuildOrder(out IReadOnlyList<int> ids, out IReadOnlyList<bool> playable)
        {
            idsScratch.Clear();
            playableScratch.Clear();
            foreach (KitDefinition kit in kits)
            {
                if (kit == null) continue;
                idsScratch.Add(kit.Id);
                playableScratch.Add(kit.Playable);
            }
            ids = idsScratch;
            playable = playableScratch;
        }

        public List<string> Validate()
        {
            var problems = new List<string>();
            var seen = new HashSet<int>();
            for (int i = 0; i < kits.Count; i++)
            {
                if (kits[i] == null)
                {
                    problems.Add($"Kit Catalogue slot {i} is empty. Drop a kit in or remove the slot.");
                    continue;
                }
                if (!seen.Add(kits[i].Id))
                    problems.Add($"Kit Catalogue: two kits use Id {kits[i].Id} ('{kits[i].name}'). Ids must be unique.");
            }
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
