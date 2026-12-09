using System.Collections.Generic;
using Newtonsoft.Json;

namespace Overpower.EditorTools.Telemetry
{
    /// <summary>The kit version's part of a match report: how each character (kit) fared and which items its players bought. Null on a
    /// ModeReport when the log has no kit lines, so an old log's report stays what it was. Every row is one kit, split by Bots: bots take no kit,
    /// so they sit in their own "No kit (bots)" row, and a person who never picked one in "No kit".</summary>
    public sealed class KitReportData
    {
        [JsonIgnore] public KitTimeline KitLines;
        [JsonIgnore] public ItemTimeline Carries;
        [JsonIgnore] public KitNames Names;

        /// <summary>Per kit over the whole match: players, and how often the X window was opened.</summary>
        public List<KitRow> Kits = new List<KitRow>();
        /// <summary>Per tab and kit: kills, deaths, damage, healing and win rate.</summary>
        public List<KitPerformanceRow> Performance = new List<KitPerformanceRow>();
        /// <summary>Per kit and item (whole match): bought, level reached, X window uses, times it fired.</summary>
        public List<KitItemRow> Items = new List<KitItemRow>();
        /// <summary>Per kit: the most common sets of items held at the end (rank 1 is the most common; at most three ranks).</summary>
        public List<KitBuildRow> FinalBuilds = new List<KitBuildRow>();
        /// <summary>Dominion only: per break, kit and item, the picks made in that break.</summary>
        public List<KitPickRow> BreakPicks = new List<KitPickRow>();
    }

    public sealed class KitRow
    {
        public int Kit = -1;
        public bool Bots;
        public string Name = "";
        public int Players;
        /// <summary>Times the X window was opened by this kit's players (opKey start lines).</summary>
        public int WindowUses;
        /// <summary>Players who opened it at least once.</summary>
        public int WindowPlayers;
    }

    public sealed class KitPerformanceRow
    {
        public string Scope = "";
        public int Kit = -1;
        public bool Bots;
        public string Name = "";
        public int Players;
        public int Kills;
        public int Deaths;
        public int Assists;
        public double DamageDealt;
        public double DamageTaken;
        public double Healing;
        public int WindowUses;
        /// <summary>Players of this kit on a team that won the scope (a round, or the match).</summary>
        public int Wins;
        /// <summary>Players of this kit in a scope that had a winner; 0 when the scope has none (a phase tab, an undecided round).</summary>
        public int Decided;
        /// <summary>Wins / Decided; null when nothing was decided.</summary>
        public double? WinRate;
    }

    public sealed class KitItemRow
    {
        public int Kit = -1;
        public bool Bots;
        public string KitName = "";
        public int Item;
        public string ItemName = "";
        public string Page = "";
        public int PageOrder;
        /// <summary>Players who played this kit.</summary>
        public int Players;
        /// <summary>Players of the kit who bought the item at least once.</summary>
        public int Buyers;
        /// <summary>Buyers / Players.</summary>
        public double BoughtShare;
        /// <summary>The highest level each buyer reached, averaged over the buyers; null when nobody bought it.</summary>
        public double? AverageTopLevel;
        /// <summary>Buyers whose highest level was 1, 2 and 3.</summary>
        public int[] TopLevelCounts = new int[3];
        /// <summary>Times the X window was opened with the item carried, and by how many players.</summary>
        public int WindowUses;
        public int WindowPlayers;
        /// <summary>Times the item's effect fired (itemFx lines).</summary>
        public int Fired;
    }

    public sealed class KitBuildRow
    {
        public int Kit = -1;
        public bool Bots;
        public string KitName = "";
        public int Rank;
        /// <summary>The items and levels, e.g. "Overclock 3 + Coolant 2"; "no items" for an empty carry.</summary>
        public string Build = "";
        /// <summary>Canonical key: item:level pairs by item number, e.g. "6:2,14:3".</summary>
        public string Key = "";
        public int Players;
        public int KitPlayers;
    }

    public sealed class KitPickRow
    {
        /// <summary>The round the break leads into.</summary>
        public int Round;
        public int Kit = -1;
        public bool Bots;
        public string KitName = "";
        public int Item;
        public string ItemName = "";
        public string Page = "";
        public int PageOrder;
        /// <summary>Picks of this item in the break (a new item or a next level each count one).</summary>
        public int Picks;
        /// <summary>Of those picks, the ones that raised an item already carried.</summary>
        public int Upgrades;
        public int Buyers;
    }

    /// <summary>One tab the kit rows are worked out for: its window, and the teams that won it (null when the scope has no winner).</summary>
    public sealed class KitScope
    {
        public string Key = "";
        public TimeWindow Window;
        public int[] Winners;
    }

    /// <summary>Names for kits and items, so the report reads "Heal Herbert" and "Overclock" instead of numbers. A missing name falls back to
    /// "Kit 3" / "Item 14"; ProjectKitNames fills it from the catalogues.</summary>
    public sealed class KitNames
    {
        public readonly Dictionary<int, string> Kits = new Dictionary<int, string>();
        public readonly Dictionary<int, ItemInfo> Items = new Dictionary<int, ItemInfo>();

        public string KitName(int kit, bool bots)
        {
            if (kit < 0) return bots ? "No kit (bots)" : "No kit";
            return Kits.TryGetValue(kit, out string name) && !string.IsNullOrEmpty(name) ? name : "Kit " + kit;
        }

        public string ItemName(int item) =>
            Items.TryGetValue(item, out ItemInfo info) && !string.IsNullOrEmpty(info.Name) ? info.Name : "Item " + item;

        public string PageOf(int item) => Items.TryGetValue(item, out ItemInfo info) ? info.Page : "";

        public int PageOrderOf(int item) => Items.TryGetValue(item, out ItemInfo info) ? info.PageOrder : 99;
    }

    public sealed class ItemInfo
    {
        public string Name = "";
        /// <summary>The shop page the item is sold on (Damage, Durability, Mobility), read from the item asset.</summary>
        public string Page = "";
        public int PageOrder;
    }
}
