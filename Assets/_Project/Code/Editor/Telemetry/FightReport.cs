using System.Collections.Generic;

namespace Overpower.EditorTools.Telemetry
{
    /// <summary>The report's pace numbers: how long a kill takes, how long a life lasts, how often a weapon overheats, and whether the match
    /// stalled. FightReportBuilder fills it; the page embeds it, CsvReportWriter writes its files and summary.json. Null on a ModeReport built
    /// without a log.</summary>
    public sealed class FightReport
    {
        /// <summary>A fight ends after this many seconds without damage to the victim.</summary>
        public double FightGapSeconds;
        /// <summary>No zone changing owner for this long while the match is live is a stalemate.</summary>
        public double StalemateSeconds;
        /// <summary>True when the log names kits: the kit splits are filled only then.</summary>
        public bool HasKits;
        public List<FightScope> Scopes = new List<FightScope>();
        public List<StalemateStretch> Stalemates = new List<StalemateStretch>();
        public bool Stalemate;
        /// <summary>Deaths in the live match that a player (bot or not) is credited with.</summary>
        public int Kills;
        /// <summary>The longest live stretch (the whole match, or one Dominion round) with no zone changing owner.</summary>
        public double LongestNoChangeSeconds;
        public double LongestNoChangeStartT;
    }

    /// <summary>One tab's numbers, for everyone and for the humans and bots alone (a death, life or lock-out counts for the player it happened to).</summary>
    public sealed class FightScope
    {
        public string Scope = "";
        public FightGroup All = new FightGroup();
        public FightGroup Humans = new FightGroup();
        public FightGroup Bots = new FightGroup();
    }

    public sealed class FightGroup
    {
        /// <summary>Deaths whose time to kill was measured.</summary>
        public int TtkCount;
        public double? AverageTtk;
        public double? MedianTtk;
        /// <summary>Deaths left out: no damage since the last respawn, or the last damage more than a fight gap before the death (a fall, the sudden-death circle).</summary>
        public int SkippedDeaths;
        public List<KitTtkRow> TtkByKit = new List<KitTtkRow>();
        public List<TeamLifeRow> Lives = new List<TeamLifeRow>();
        public int Overheats;
        /// <summary>Lock-outs per minute of the tab's length.</summary>
        public double OverheatsPerMinute;
        /// <summary>Lock-outs per minute of a player being alive (all players added together).</summary>
        public double OverheatsPerPlayerMinute;
        public List<KitOverheatRow> OverheatByKit = new List<KitOverheatRow>();
    }

    /// <summary>Time to kill for the kills one kit made (the killer's kit when the kill happened).</summary>
    public sealed class KitTtkRow
    {
        public int Kit = -1;
        public bool Bots;
        public string Name = "";
        public int Count;
        public double Average;
        public double Median;
    }

    public sealed class TeamLifeRow
    {
        public int Team = -1;
        public int Lives;
        public double AverageSeconds;
    }

    public sealed class KitOverheatRow
    {
        public int Kit = -1;
        public bool Bots;
        public string Name = "";
        public int Overheats;
        public double PerMinute;
        public double PerPlayerMinute;
    }

    public sealed class StalemateStretch
    {
        /// <summary>"Match", or the Dominion round it happened in.</summary>
        public string Label = "";
        public double StartT;
        public double Seconds;
    }
}
