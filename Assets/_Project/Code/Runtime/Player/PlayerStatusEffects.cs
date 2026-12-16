using Photon.Pun;
using UnityEngine;
using Overpower.Combat;
using Overpower.Data;
using Overpower.Net;
using Overpower.UI;
using Hashtable = ExitGames.Client.Photon.Hashtable;

/// <summary>
/// Owns the StatusEffectState for one player - burns, slows, stuns, vulnerability and
/// invulnerability. A status is not health: PlayerHealth only reads Vulnerability back out and is
/// told about burn damage.
///
/// Also hosts this player's DamageReductionStack: a reduction buff stacks multiplicatively and never
/// expires on its own, which StatusEffectState has no notion of, so it gets its own small stack
/// rather than being forced into StatusKind.
/// </summary>
public class PlayerStatusEffects : MonoBehaviour, IStatusReceiver, IArmedShield
{
    [SerializeField, Tooltip("Match tuning asset. Caps how far Slow and Vulnerability can stack, " +
             "however many effects are landing at once.")]
    private GameplayConfig gameplayConfig;

    private PhotonView photonView;
    private PlayerHealth playerHealth;
    private PlayerLifecycle lifecycle;
    private PlayerMotor motor;
    private Overpower.Dominion.IEffectShield effectShield; // respawn shield: stops an enemy's status while up (null without Dominion)
    private StatusEffectState state;
    private DamageReductionStack reductionStack;

    // The Invulnerability ultimate's armed window; see ReactiveInvulnerabilityState for why this is not a StatusKind.
    private readonly ReactiveInvulnerabilityState reactiveInvulnerability = new ReactiveInvulnerabilityState();

    // Set by TryConsumeReactiveInvulnerability, read (and cleared) once by InvulnerabilityAbility's next
    // OwnerTick. A flag, not an event: the trigger happens deep inside PlayerHealth.ApplyDamage, which can
    // itself be reached from this class's Update (a burn tick), and an event raised there would let a
    // subscriber re-enter the damage funnel mid-frame. One frame of latency on a cosmetic shield is
    // invisible; a re-entrant ApplyDamage is not.
    private bool reactiveInvulnerabilityJustTriggered;

    // The tuning numbers the arm was last cast with, cached until TryConsumeReactiveInvulnerability
    // consumes it (see ArmReactiveInvulnerability); they live here, not on PlayerHealth.
    private float cachedInvincibleSeconds;
    private float cachedStunSeconds;
    private float cachedMinimumTriggerDamage;
    private int cachedAbilityId = -1;

    // A key of its own, distinct from `this`: Slow keys its multiplier on `this`, and a stunned, slowed
    // player needs both to compose (0 speed either way) rather than one overwriting the other's entry.
    private static readonly object StunKey = new object();

    // Held (a trap) freezes the walk like a stun, under its own key so the two lift independently.
    private static readonly object HeldKey = new object();
    private bool heldAppliedToMotor;

    // Mirrors IsStunned so ApplyStunToMotor only touches the motor on the frame stun starts or ends,
    // like ApplySlowToMotor with appliedSlow.
    private bool stunAppliedToMotor;

    // StatusEffectSpec carries no source actor (a tested type shared by every kind, most with no
    // "caster"), so the source for kill credit is tracked here. Burn stacks with StackRule.Refresh, so
    // at most one is live and "most recent burn owns credit" is exactly right; revisit if burn ever stacks.
    private int burnSourceActorNumber = -1;

    // The ability id the CURRENT burn was applied with; same "most recent burn owns it" reasoning.
    private int burnAbilityId = -1;

    // The server ms the CURRENT burn was last applied or refreshed. Its damage carries it
    // (DamageInfo.EffectPlacedMs), so a burn lit before its owner's respawn does not end the new shield,
    // while one re-lit after the respawn does (A26).
    private int burnAppliedMs;

    // Firebob's stacked burn is its own status beside today's burn, so the two run side by side, each crediting its own source.
    private int stackBurnSourceActorNumber = -1;
    private int stackBurnAbilityId = -1;
    private int stackBurnAppliedMs;

    // The burn stacks last published (BurnStackProperty), so a stack that changes nothing is not sent again.
    private int publishedBurnStacks;
    private int publishedBurnEndMs;

    // Pushed into the motor only when the total changes, per AddSpeedMultiplier's contract.
    private float appliedSlow;

    /// <summary>Raised on the victim's own client every time a status is applied through Apply;
    /// PlayerTelemetry logs a `status` line from it. Carries the spec's abilityId (-1 when it did not come
    /// from an ability) and BOTH duration and magnitude for every kind, so seconds can be summed uniformly.</summary>
    public event System.Action<StatusKind, int, int, float, float> StatusApplied;

    // STUNNED / SLOWED label (D18). Statuses live only on the victim's client, so it publishes the label it
    // wears as a Player Property (StatusLabelProperty) and every other client reads that; the label over the
    // head is built on every copy, real state feeding the owner's and the property feeding the rest.
    private const int LabelEndToleranceMs = 120;
    private StatusLabelOverhead overheadLabel;
    private float stunTotal;
    private float slowTotal;
    private float heldTotal;
    private float silenceTotal;
    private StatusLabel publishedLabel;
    private int publishedEndMs;
    private int publishedTotalMs;
    private bool publishedOnce;

    // The Grounded end last published (GroundedProperty), 0 = none.
    private int publishedGroundedEndMs;

    // The Ice barrier's end last published (BarrierProperty), 0 = none.
    private int publishedBarrierEndMs;

    public bool IsStunned => state.IsActive(StatusKind.Stun);
    /// <summary>Stunned as every client sees it: IsStunned is true on the owner only, a remote copy knows the stun from the label the
    /// owner publishes.</summary>
    public bool ShowsStunned
    {
        get
        {
            TryGetStatusLabel(out StatusLabel label, out _, out _);
            return label == StatusLabel.Stunned;
        }
    }
    public bool IsInvulnerable => state.IsActive(StatusKind.Invulnerability);

    /// <summary>Owner only, like IsStunned: an ability that moves its user cannot be used (AbilityDefinition.MovesUser).</summary>
    public bool IsGrounded => state.IsActive(StatusKind.Grounded);

    /// <summary>Silviu's empowered shot: no abilities until it runs out (the gun still fires).</summary>
    public bool IsSilenced => state.IsActive(StatusKind.Silenced);

    /// <summary>Owner only, like IsStunned: a trap holds this player (Lazer Larry's Trap). Cannot move or use an ability that moves
    /// its user; can still aim, shoot and use the others.</summary>
    public bool IsHeld => state.IsActive(StatusKind.Held);

    /// <summary>Grounded as every client sees it, for the sparks at the feet: the owner's real state, the published end on a copy.
    /// False while dead.</summary>
    public bool ShowsGrounded
    {
        get
        {
            if (lifecycle != null && !lifecycle.IsAlive)
                return false;
            if (photonView.IsMine)
                return IsGrounded;
            Photon.Realtime.Player owner = photonView.Owner;
            return owner != null && owner.CustomProperties != null
                   && owner.CustomProperties.TryGetValue(GroundedProperty.Key, out object raw)
                   && GroundedProperty.TryDecode(raw, out int endMs)
                   && GroundedProperty.Shows(endMs, PhotonNetwork.ServerTimestamp);
        }
    }

    /// <summary>What every harmful status's length is multiplied by as it lands (StatusDurationRule). 1 today; the hook for an
    /// item that shortens statuses. Owner only, like the statuses themselves.</summary>
    public float HarmfulDurationMultiplier { get; set; } = 1f;

    /// <summary>0..1 - what PlayerHealth multiplies incoming damage by.</summary>
    public float Vulnerability => state.Magnitude(StatusKind.Vulnerability);

    /// <summary>0..1 fraction of speed lost.</summary>
    public float Slow => state.Magnitude(StatusKind.Slow);

    /// <summary>0..1: how much less every heal gives (an enemy's Wound item). Owner only, like the statuses.</summary>
    public float Wound => state.Magnitude(StatusKind.Wound);

    /// <summary>0..1: how much less the next hit deals (Totem Tommy's Ice barrier, one charge's share); 0 with none. Owner only, like the statuses.</summary>
    public float Barrier => state.Magnitude(StatusKind.Barrier);

    /// <summary>How many Ice barrier charges this player holds. Owner only.</summary>
    public int BarrierCharges => state.StackCount(StatusKind.Barrier);

    /// <summary>Owner only: one barrier charge's share, and that charge is gone (PlayerHealth.ApplyDamage, for the one hit that uses it).</summary>
    public float ConsumeBarrier()
    {
        if (!photonView.IsMine)
            return 0f;
        float share = state.TakeOne(StatusKind.Barrier);
        PublishBarrier();
        return share;
    }

    /// <summary>The Ice barrier as every client sees it, for the shell round the body: the owner's real state, the published end on a
    /// copy. False while dead.</summary>
    public bool ShowsBarrier
    {
        get
        {
            if (lifecycle != null && !lifecycle.IsAlive)
                return false;
            if (photonView.IsMine)
                return state.IsActive(StatusKind.Barrier);
            int endMs = BarrierEndServerMs;
            return endMs != 0 && BarrierProperty.Shows(endMs, PhotonNetwork.ServerTimestamp);
        }
    }

    /// <summary>When the barrier would end in server ms as this client knows it, 0 with none: the shell tells a barrier used up by a hit
    /// (gone before this) from one that ran out.</summary>
    public int BarrierEndServerMs
    {
        get
        {
            if (photonView.IsMine)
                return state.IsActive(StatusKind.Barrier)
                    ? unchecked(PhotonNetwork.ServerTimestamp + Mathf.RoundToInt(state.Remaining(StatusKind.Barrier) * 1000f))
                    : 0;
            Photon.Realtime.Player owner = photonView.Owner;
            return owner != null && owner.CustomProperties != null
                   && owner.CustomProperties.TryGetValue(BarrierProperty.Key, out object raw)
                   && BarrierProperty.TryDecode(raw, out int endMs)
                ? endMs
                : 0;
        }
    }

    /// <summary>0..1 - what PlayerHealth.CurrentDamageReduction() reports to DamageResolver; the one
    /// place every reduction source is combined.</summary>
    public float CurrentDamageReduction => reductionStack.Total;

    private void Awake()
    {
        photonView = GetComponent<PhotonView>();
        playerHealth = GetComponent<PlayerHealth>();
        lifecycle = GetComponent<PlayerLifecycle>();
        motor = GetComponent<PlayerMotor>();
        effectShield = GetComponent<Overpower.Dominion.IEffectShield>();

        state = new StatusEffectState(
            gameplayConfig != null ? gameplayConfig.SlowCap : 0f,
            gameplayConfig != null ? gameplayConfig.VulnerabilityCap : 0f,
            gameplayConfig != null ? gameplayConfig.BurnStackCap : 1);
        reductionStack = new DamageReductionStack();

        // Awake, not Start: PlayerLifecycle's Start can already raise AliveChanged (as AbilityRunner).
        if (lifecycle != null)
            lifecycle.AliveChanged += HandleAliveChanged;
    }

    private void OnDestroy()
    {
        if (lifecycle != null)
            lifecycle.AliveChanged -= HandleAliveChanged;
    }

    /// <summary>Death ends Grounded at once (the card's rule); the other statuses still wait for the respawn's ClearAll.</summary>
    private void HandleAliveChanged(bool alive)
    {
        if (alive || photonView == null || !photonView.IsMine)
            return;
        state.Clear(StatusKind.Grounded);
        state.Clear(StatusKind.Held);
        ApplyHeldToMotor();
        PublishGrounded();
    }

    private void Start()
    {
        overheadLabel = StatusLabelOverhead.TryCreate(this,
            playerHealth != null ? playerHealth.Theme : null,
            playerHealth != null ? playerHealth.OverheadCanvas : null);
        // Crackles round the body while the label above says STUNNED, on every client's copy, so it reads what the label reads.
        CapsuleCollider body = GetComponent<CapsuleCollider>();
        Overpower.Abilities.StunArcsView.TryCreate(transform, this, photonView,
            playerHealth != null ? playerHealth.Theme : null, body != null ? body.center.y : 1f);
        // Sparks at the feet while Grounded, on every copy, read from ShowsGrounded.
        float feetBelowRoot = body != null
            ? AbilityVisualGeometry.RootAboveFeet(body.center.y, body.height, transform.lossyScale.y)
            : 0f;
        Overpower.Abilities.GroundedSparksView.TryCreate(transform, this, photonView,
            playerHealth != null ? playerHealth.Theme : null, feetBelowRoot);
        // Flames on the body that grow with Firebob's burn stacks, and one pip per stack at the feet, on every copy.
        Overpower.Abilities.BurnStacksView.TryCreate(transform, this, photonView,
            playerHealth != null ? playerHealth.Theme : null, feetBelowRoot);
        // A shell of ice round the body while Tobias's barrier waits for the next hit, on every copy.
        Overpower.Abilities.BarrierShellView.TryCreate(transform, this, photonView,
            playerHealth != null ? playerHealth.Theme : null, body != null ? body.center.y : 1f);
    }

    /// <summary>How many of Firebob's burn stacks this player carries, as every client sees it: the owner's real state, the published
    /// stacks on a copy. 0 while dead.</summary>
    public int ShownBurnStacks
    {
        get
        {
            if (lifecycle != null && !lifecycle.IsAlive)
                return 0;
            if (photonView.IsMine)
                return state.StackCount(StatusKind.BurnStack);
            Photon.Realtime.Player owner = photonView.Owner;
            if (owner == null || owner.CustomProperties == null
                || !owner.CustomProperties.TryGetValue(BurnStackProperty.Key, out object raw)
                || !BurnStackProperty.TryDecode(raw, out int stacks, out int endMs))
                return 0;
            return BurnStackProperty.ShownStacks(stacks, endMs, PhotonNetwork.ServerTimestamp);
        }
    }

    /// <summary>Owner only: publishes the stacks and their end when a stack lands or a respawn clears them.</summary>
    private void PublishBurnStacks()
    {
        if (!PhotonNetwork.InRoom || photonView.Owner == null)
            return;
        int stacks = state.StackCount(StatusKind.BurnStack);
        int endMs = stacks > 0 ? unchecked(PhotonNetwork.ServerTimestamp + Mathf.RoundToInt(state.Remaining(StatusKind.BurnStack) * 1000f)) : 0;
        if (stacks == publishedBurnStacks && Mathf.Abs(unchecked(endMs - publishedBurnEndMs)) <= LabelEndToleranceMs)
            return;
        publishedBurnStacks = stacks;
        publishedBurnEndMs = endMs;
        PlayerProps.Set(photonView.Owner, new Hashtable { { BurnStackProperty.Key, stacks > 0 ? BurnStackProperty.Encode(stacks, endMs) : BurnStackProperty.None() } });
    }

    /// <summary>Owner only: publishes the Ice barrier's end when one lands or is renewed, and none once a hit uses it or a respawn clears it.</summary>
    private void PublishBarrier()
    {
        if (!PhotonNetwork.InRoom || photonView.Owner == null)
            return;
        bool on = state.IsActive(StatusKind.Barrier);
        int endMs = on
            ? BarrierProperty.Encode(unchecked(PhotonNetwork.ServerTimestamp + Mathf.RoundToInt(state.Remaining(StatusKind.Barrier) * 1000f)))
            : BarrierProperty.None();
        if (on == (publishedBarrierEndMs != 0) && Mathf.Abs(unchecked(endMs - publishedBarrierEndMs)) <= LabelEndToleranceMs)
            return;
        publishedBarrierEndMs = endMs;
        PlayerProps.Set(photonView.Owner, new Hashtable { { BarrierProperty.Key, endMs } });
    }

    /// <summary>Owner only: publishes Grounded's end when it lands, restarts or is cleared.</summary>
    private void PublishGrounded()
    {
        if (!PhotonNetwork.InRoom || photonView.Owner == null)
            return;
        int endMs = IsGrounded
            ? GroundedProperty.Encode(unchecked(PhotonNetwork.ServerTimestamp + Mathf.RoundToInt(state.Remaining(StatusKind.Grounded) * 1000f)))
            : GroundedProperty.None();
        if (endMs == publishedGroundedEndMs)
            return;
        publishedGroundedEndMs = endMs;
        PlayerProps.Set(photonView.Owner, new Hashtable { { GroundedProperty.Key, endMs } });
    }

    /// <summary>The label this player wears, its time left and its starting length (for the bar). The
    /// owner reads its real status; every other copy reads what the owner published. Stun beats slow;
    /// None when neither runs and while dead (IsAlive is replicated, so every client hides the label at
    /// once; death does not clear the statuses, only the respawn does).</summary>
    public void TryGetStatusLabel(out StatusLabel label, out float remaining, out float total)
    {
        if (lifecycle != null && !lifecycle.IsAlive)
        {
            label = StatusLabel.None;
            remaining = 0f;
            total = 0f;
            return;
        }

        if (photonView.IsMine)
        {
            float stunLeft = state.Remaining(StatusKind.Stun);
            float heldLeft = state.Remaining(StatusKind.Held);
            float slowLeft = state.Remaining(StatusKind.Slow);
            float silenceLeft = state.Remaining(StatusKind.Silenced);
            label = StatusLabelRule.Choose(stunLeft, heldLeft, silenceLeft, slowLeft);
            remaining = label == StatusLabel.Stunned ? stunLeft : label == StatusLabel.Held ? heldLeft : label == StatusLabel.Silenced ? silenceLeft
                : label == StatusLabel.Slowed ? slowLeft : 0f;
            total = label == StatusLabel.Stunned ? stunTotal : label == StatusLabel.Held ? heldTotal : label == StatusLabel.Silenced ? silenceTotal
                : label == StatusLabel.Slowed ? slowTotal : 0f;
            return;
        }

        label = StatusLabel.None;
        remaining = 0f;
        total = 0f;
        Photon.Realtime.Player owner = photonView.Owner;
        if (owner == null || owner.CustomProperties == null
            || !owner.CustomProperties.TryGetValue(StatusLabelProperty.Key, out object raw)
            || !StatusLabelProperty.TryDecode(raw, out int publishedKind, out int endMs, out int durationMs))
            return;

        remaining = StatusLabelRule.SecondsLeft(endMs, PhotonNetwork.ServerTimestamp);
        if (remaining <= 0f)
            return;

        label = (StatusLabel)publishedKind;
        total = durationMs / 1000f;
    }

    /// <summary>Owner only: publishes the label when it or its end changes (a refresh), never every frame.</summary>
    private void PublishStatusLabel()
    {
        stunTotal = StatusLabelRule.TrackedTotal(stunTotal, state.Remaining(StatusKind.Stun));
        slowTotal = StatusLabelRule.TrackedTotal(slowTotal, state.Remaining(StatusKind.Slow));
        heldTotal = StatusLabelRule.TrackedTotal(heldTotal, state.Remaining(StatusKind.Held));
        silenceTotal = StatusLabelRule.TrackedTotal(silenceTotal, state.Remaining(StatusKind.Silenced));

        if (!PhotonNetwork.InRoom || photonView.Owner == null)
            return;

        TryGetStatusLabel(out StatusLabel label, out float remaining, out float total);
        int endMs = label == StatusLabel.None ? 0 : unchecked(PhotonNetwork.ServerTimestamp + Mathf.RoundToInt(remaining * 1000f));
        int totalMs = Mathf.RoundToInt(total * 1000f);

        if (!StatusLabelRule.ShouldPublish(publishedOnce, publishedLabel, publishedEndMs, publishedTotalMs,
                                           label, endMs, totalMs, LabelEndToleranceMs))
            return;

        publishedOnce = true;
        publishedLabel = label;
        publishedEndMs = endMs;
        publishedTotalMs = totalMs;
        PlayerProps.Set(photonView.Owner, new Hashtable
        {
            { StatusLabelProperty.Key, label == StatusLabel.None ? StatusLabelProperty.None() : StatusLabelProperty.Encode((int)label, endMs, totalMs) },
        });
    }

    private void Update()
    {
        if (!photonView.IsMine)
        {
            overheadLabel?.Tick(); // a remote copy only shows the label the owner published
            return; // no other client simulates your statuses, as PlayerHealth
        }

        // Order matters: ConsumeBurnDamage reports the burn as it stood before this step, then Tick
        // ages every status, that burn included, by the same deltaTime.
        float burn = state.ConsumeBurnDamage(Time.deltaTime);
        float stackedBurn = state.ConsumeStackedBurnDamage(Time.deltaTime);
        state.Tick(Time.deltaTime);
        reactiveInvulnerability.Tick(Time.deltaTime);

        // ORDER IS LOAD-BEARING. ApplyBurnDamage re-enters PlayerHealth.ApplyDamage, which can call
        // TryConsumeReactiveInvulnerability, which calls Apply(), which ADDS A DICTIONARY ENTRY to
        // `state`. That is only safe because both Tick calls have already returned. Do not move
        // ApplyBurnDamage above them.
        if (burn > 0f)
            ApplyBurnDamage(burn);
        if (stackedBurn > 0f)
            ApplyStackedBurnDamage(stackedBurn);

        ApplySlowToMotor();
        ApplyStunToMotor(); // every frame, so a stun that just expired unfreezes the same frame
        ApplyHeldToMotor();
        PublishStatusLabel();
        overheadLabel?.Tick();
    }

    /// <summary>
    /// Applies one timed status effect. sourceActorNumber only matters for Burn (see burnSourceActorNumber)
    /// and defaults to -1 (unknown).
    ///
    /// Owner-only: every client's copy of a projectile or beam can reach the target and call this, but
    /// only the target's own client may act. A status applied to a remote copy would run forever, since
    /// only Update (also owner-only) ticks it down.
    /// </summary>
    public void Apply(in StatusEffectSpec spec, int sourceActorNumber = -1)
    {
        // The attacker's side (A25): if the effect is from a body this client plays and hits a living enemy, that body's respawn
        // shield hears of it. Asked on every client, not only on a copy: on the host the victim may be a bot it simulates itself,
        // hit by its own human or another bot. RespawnShield decides whether to report; nothing is applied by it.
        Overpower.Dominion.RespawnShieldRules.EffectReportDecision mine =
            Overpower.Dominion.RespawnShield.NoteMyEffectOnCopy(photonView, sourceActorNumber, spec.effectPlacedMs);
        if (RaybeamMarkRule.ShowsOnEnemy(spec.kind, mine.Report, mine.VictimShielded))
        {
            if (IsLocalHumanActor(sourceActorNumber))
                CombatEvents.RaiseVulnerabilitySeen(transform, spec.duration);
        }

        if (!photonView.IsMine)
            return; // only the victim's own client applies it

        // A respawned player is untouchable: no enemy stun, slow, burn or vulnerability while the bubble
        // is up (A24). Own and teammate statuses land as always.
        if (effectShield != null && effectShield.StopsEnemyEffectFrom(sourceActorNumber))
            return;

        if (spec.kind == StatusKind.Burn)
        {
            burnSourceActorNumber = sourceActorNumber;
            burnAbilityId = spec.abilityId;
            burnAppliedMs = PhotonNetwork.ServerTimestamp;
        }

        if (spec.kind == StatusKind.BurnStack)
        {
            stackBurnSourceActorNumber = sourceActorNumber;
            stackBurnAbilityId = spec.abilityId;
            stackBurnAppliedMs = PhotonNetwork.ServerTimestamp;
        }

        // Firebob's stack arrives without numbers; this player's own GameplayConfig gives them, so they have one home.
        StatusEffectSpec landed = gameplayConfig != null
            ? BurnStackRule.Landed(spec, gameplayConfig.BurnPerStackDamagePerSecond, gameplayConfig.BurnStackSeconds)
            : spec;
        landed.duration = StatusDurationRule.Effective(landed.kind, landed.duration, HarmfulDurationMultiplier);
        state.Apply(landed);
        ApplyStunToMotor(); // freeze at once so the stun and the movement it blocks read as the same frame
        ApplyHeldToMotor();
        if (landed.kind == StatusKind.Grounded)
            PublishGrounded();
        if (landed.kind == StatusKind.BurnStack)
            PublishBurnStacks();
        if (landed.kind == StatusKind.Barrier)
            PublishBarrier();

        Overpower.Arena.ArenaLook look = playerHealth != null && playerHealth.Theme != null ? playerHealth.Theme.arenaLook : null;
        if (look != null && StunShakeRule.ShakesOnApply(spec.kind, BodyRole.IsLocalHuman(photonView), look.stunShakeOn, look.stunShakeStrength)
            && CameraTracking.Instance != null)
            CameraTracking.Instance.Shake(look.stunShakeSeconds, look.stunShakeStrength, look.stunShakeFrequency);

        // Both raw numbers for every kind, not one picked per kind.
        StatusApplied?.Invoke(landed.kind, sourceActorNumber, landed.abilityId, landed.duration, landed.magnitude);
    }

    /// <summary>The human at this keyboard did it: the screen-only events are theirs, never a bot's the host plays.</summary>
    private static bool IsLocalHumanActor(int actorNumber) =>
        PhotonNetwork.LocalPlayer != null && actorNumber == PhotonNetwork.LocalPlayer.ActorNumber;

    /// <summary>IStatusReceiver's generic entry point, for callers that found this through
    /// GetComponentInParent&lt;IStatusReceiver&gt;. Forwards to Apply.</summary>
    public void ApplyStatus(in StatusEffectSpec spec, int sourceActor) => Apply(spec, sourceActor);

    /// <summary>Owner only, like Apply. The Invulnerability ultimate's cast (ReactiveInvulnerabilityState).
    /// The ability passes every number it owns, so they stay in one home on its prefab.</summary>
    public void ArmReactiveInvulnerability(float armedSeconds, float invincibleSeconds, float stunSeconds,
                                           float minimumTriggerDamage, int abilityId)
    {
        if (!photonView.IsMine)
            return;

        cachedInvincibleSeconds = invincibleSeconds;
        cachedStunSeconds = stunSeconds;
        cachedMinimumTriggerDamage = minimumTriggerDamage;
        cachedAbilityId = abilityId;
        reactiveInvulnerability.Arm(armedSeconds);
    }

    /// <summary>True while a cast is waiting for a hit - for the caster's own HUD glow only.</summary>
    public bool IsReactiveInvulnerabilityArmed => reactiveInvulnerability.IsArmed;

    /// <summary>
    /// PlayerHealth.ApplyDamage's one consuming veto. True means "this hit never happened": the caller
    /// must return default() before resolving any of it.
    ///
    /// On a trigger this applies the ordinary Invulnerability status for its own span, so the funnel's
    /// IsInvulnerable check, the `status` telemetry line and the motor freeze keep working unchanged.
    /// Stun is NOT part of that by default: only applied when cachedStunSeconds is above 0
    /// (InvulnerabilityAbility's stunSeconds is where a designer dials a drawback back in). Whichever
    /// spans apply start HERE, AT THE HIT, never at the cast: freezing a caster during the armed window
    /// would punish a cast nobody answered.
    /// </summary>
    public bool TryConsumeReactiveInvulnerability(float damageAmount)
    {
        if (!photonView.IsMine)
            return false;

        if (!reactiveInvulnerability.TryConsume(damageAmount, cachedMinimumTriggerDamage))
            return false;

        Apply(new StatusEffectSpec { kind = StatusKind.Invulnerability, duration = cachedInvincibleSeconds, abilityId = cachedAbilityId },
              photonView.OwnerActorNr);
        if (cachedStunSeconds > 0f)
            Apply(new StatusEffectSpec { kind = StatusKind.Stun, duration = cachedStunSeconds, abilityId = cachedAbilityId },
                  photonView.OwnerActorNr);

        reactiveInvulnerabilityJustTriggered = true;
        return true;
    }

    /// <summary>HitVerdictRule.Classify's IArmedShield: the damage funnel asks through the interface so it
    /// can be tested with a fake. Explicit so ordinary callers use the named method above.</summary>
    bool IArmedShield.TryConsume(float damageAmount) => TryConsumeReactiveInvulnerability(damageAmount);

    /// <summary>Owner only, read once. InvulnerabilityAbility's OwnerTick sends the shield's phase to
    /// every client, the one thing the other machines cannot work out for themselves.</summary>
    public bool ConsumeReactiveInvulnerabilityTrigger()
    {
        bool triggered = reactiveInvulnerabilityJustTriggered;
        reactiveInvulnerabilityJustTriggered = false;
        return triggered;
    }

    /// <summary>
    /// Clears the arm AND any pending trigger, but leaves an immunity that has ALREADY started alone: by
    /// then it is an ordinary StatusKind.Invulnerability running on its own timer. Disarming matters for
    /// an UNANSWERED cast: swap the ultimate away inside the armed window and, without this, a later hit
    /// was still nullified with no sphere on any screen, and the stale trigger flag could draw a sphere on
    /// a player who is not immune once Invulnerability is re-equipped. Cutting a running immunity short
    /// would be a new way to lose the shield's protection, so it runs on purpose.
    ///
    /// Owner only. Called from InvulnerabilityAbility's Interrupt(Unequipped), which fires on EVERY
    /// client (PlayerLoadout applies the same synced slot change everywhere). Harmless on a remote copy:
    /// only the owner ever arms, so a remote copy's arm is already clear.
    /// </summary>
    public void DisarmReactiveInvulnerability()
    {
        if (!photonView.IsMine)
            return;

        reactiveInvulnerability.Clear();
        reactiveInvulnerabilityJustTriggered = false;
    }

    /// <summary>
    /// The one-caster-decides path: for an effect that only ONE client resolves and tells the victim
    /// about, unlike every status above, which every client resolves for itself off a shared seed.
    /// Sonic pulse's player-into-player collision stun is the first user: only the pulse owner's
    /// physics sees that collision.
    ///
    /// Applies locally when this client simulates the victim; otherwise RPCs the one client that does (its
    /// controller: the owner, or the host for a bot, which cannot receive an RPC itself).
    /// Never RpcTarget.All: every other client would also try to apply a status meant for one victim.
    /// </summary>
    public void RequestOnOwner(in StatusEffectSpec spec, int sourceActor)
    {
        if (photonView.IsMine)
        {
            Apply(spec, sourceActor);
            return;
        }

        // abilityId is appended LAST: appending an RPC parameter does not touch the RpcList (it indexes
        // method NAMES, see WeaponFiring.RPC_FireWeapon), but every client must run the same build for
        // the extra parameter to line up.
        photonView.RPC(nameof(RPC_ApplyStatusFromPeer), photonView.Controller,
                       (byte)spec.kind, spec.duration, spec.magnitude, sourceActor, spec.abilityId);
    }

    /// <summary>
    /// RequestOnOwner's wire side. Rebuilds the spec on the owning machine and applies it through
    /// Apply; the stacking rule comes from `kind` alone (StatusEffectState.RuleFor).
    /// </summary>
    [PunRPC]
    private void RPC_ApplyStatusFromPeer(byte kind, float duration, float magnitude, int sourceActor, int abilityId)
    {
        var spec = new StatusEffectSpec { kind = (StatusKind)kind, duration = duration, magnitude = magnitude, abilityId = abilityId };
        Apply(spec, sourceActor);
    }

    /// <summary>Adds or replaces one source of damage reduction. Owner-only, like ApplyDamage.</summary>
    public void AddDamageReduction(object key, float fraction)
    {
        if (!photonView.IsMine)
            return;

        reductionStack.Set(key, fraction);
    }

    public void RemoveDamageReduction(object key)
    {
        if (!photonView.IsMine)
            return;

        reductionStack.Remove(key);
    }

    public void ClearAll()
    {
        state.ClearAll();
        burnSourceActorNumber = -1;
        burnAbilityId = -1;
        burnAppliedMs = 0;
        stackBurnSourceActorNumber = -1;
        stackBurnAbilityId = -1;
        stackBurnAppliedMs = 0;
        reductionStack.Clear();
        DisarmReactiveInvulnerability(); // death and respawn must never carry an armed shield or stale trigger forward
        ApplySlowToMotor(); // slow is now 0: drop the motor's multiplier
        ApplyStunToMotor(); // same for stun: no freeze left behind
        ApplyHeldToMotor();
        if (photonView != null && photonView.IsMine)
        {
            PublishStatusLabel(); // a respawn wipes the label off every client at once (death is covered by TryGetStatusLabel's alive check)
            PublishGrounded();
            PublishBurnStacks();
            PublishBarrier();
        }
    }

    public float Remaining(StatusKind kind) => state.Remaining(kind);

    /// <summary>Burn goes through the one damage funnel, never straight off health.</summary>
    private void ApplyBurnDamage(float burn)
    {
        if (playerHealth == null)
            return;

        Teams.TryGetTeam(burnSourceActorNumber, out int sourceTeamId);
        playerHealth.ApplyDamage(PlacedEffects.StatusBurn(burn, burnSourceActorNumber, sourceTeamId, transform.position, burnAbilityId, burnAppliedMs));
    }

    /// <summary>Firebob's stacked burn, through the same funnel, credited to whoever added the latest stack.</summary>
    private void ApplyStackedBurnDamage(float burn)
    {
        if (playerHealth == null)
            return;

        Teams.TryGetTeam(stackBurnSourceActorNumber, out int sourceTeamId);
        playerHealth.ApplyDamage(PlacedEffects.StatusBurn(burn, stackBurnSourceActorNumber, sourceTeamId, transform.position, stackBurnAbilityId, stackBurnAppliedMs));
    }

    private void ApplySlowToMotor()
    {
        float slow = Slow;
        if (Mathf.Approximately(slow, appliedSlow) || motor == null)
            return;

        appliedSlow = slow;

        if (slow > 0f)
            motor.AddSpeedMultiplier(this, 1f - slow);
        else
            motor.RemoveSpeedMultiplier(this);
    }

    /// <summary>Held freezes the walk through its own keyed multiplier, like the stun, but leaves shooting and abilities alone.</summary>
    private void ApplyHeldToMotor()
    {
        bool held = IsHeld;
        if (held == heldAppliedToMotor || motor == null)
            return;

        heldAppliedToMotor = held;

        if (held)
            motor.AddSpeedMultiplier(HeldKey, 0f);
        else
            motor.RemoveSpeedMultiplier(HeldKey);
    }

    /// <summary>
    /// Stun freezes movement like Slow throttles it, through a keyed multiplier, but under StunKey
    /// rather than `this`, so the two compose: a stunned AND slowed player is frozen the instant the
    /// stun lands and resumes at the slowed speed, not full speed, once it lifts.
    /// </summary>
    private void ApplyStunToMotor()
    {
        bool stunned = IsStunned;
        if (stunned == stunAppliedToMotor || motor == null)
            return;

        stunAppliedToMotor = stunned;

        if (stunned)
            motor.AddSpeedMultiplier(StunKey, 0f);
        else
            motor.RemoveSpeedMultiplier(StunKey);
    }
}
