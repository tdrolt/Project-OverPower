using Overpower.Match;

namespace Overpower.Dominion
{
    /// <summary>
    /// Which fight was on when something started, for what must not outlive it on any screen (a weak spot, a laser's warning line). A round start
    /// heals and moves each player through its own client only, but every client sees the stage change. Outside Dominion only going live counts.
    /// </summary>
    public readonly struct FightMoment
    {
        private readonly DominionStage stage;
        private readonly bool live;

        private FightMoment(DominionStage stage, bool live)
        {
            this.stage = stage;
            this.live = live;
        }

        public static FightMoment Now() =>
            new FightMoment(DominionDirector.Instance != null ? DominionDirector.Instance.Stage : DominionStage.None,
                            MatchDirector.Instance != null && MatchDirector.Instance.IsLive);

        public bool StillOn()
        {
            FightMoment now = Now();
            return live == now.live && DominionRules.SameFight(stage, now.stage);
        }
    }
}
