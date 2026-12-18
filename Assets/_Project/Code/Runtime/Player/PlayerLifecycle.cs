using System.Collections;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Overpower.Abilities;
using Overpower.Combat;
using Overpower.Data;
using Overpower.Dominion;
using Overpower.Match;
using Overpower.Net;
using Overpower.UI;
using Overpower.Weapons;
using Hashtable = ExitGames.Client.Photon.Hashtable;

/// <summary>
/// One player's whole alive/dead/respawn cycle: reacting to a lethal hit, deciding whether that
/// death is temporary or permanent, timing the respawn wait, putting the player back on their
/// spawn point, and replicating "is this player alive" to every other client.
/// Alive state lives in a Photon Custom Property, not an RPC: it is state, not an event, and a player
/// joining mid-match needs to know who is dead (an unbuffered RPC cannot tell them; CODING-STANDARDS.md
/// section 5, rule 2). Deliberately NOT IPunObservable: the PhotonView uses AutoFindAll, which searches
/// children too, so a second observable here would silently add a serialization block every tick.
/// PlayerNetSync is the sole observable.
/// </summary>
public class PlayerLifecycle : MonoBehaviour, IInRoomCallbacks
{
    /// The Custom Property key holding alive state (a property, not an RPC: see the class comment).
    public const string AliveKey = "alive";

    /// <summary>The Custom Property key marking this player "out for the last stand": dead and waiting, no respawn
    /// countdown running, for a teammate to retake or adopt a base (a last-stand death, an ended countdown, or a join
    /// into a last stand). Distinct from AliveKey: a player on a respawn countdown is dead too but not yet waiting.
    /// MatchDirector also counts a dead member on a countdown toward the last stand once the team has no base (it
    /// reads AliveKey for that); this key stays the "waiting" fact.</summary>
    public const string LastStandKey = "lastStand";

    /// <summary>The server ms of this player's last last-stand death, written by the owner in the SAME call as
    /// LastStandKey (SetLastStandOut) so the two can never disagree - a sibling key, so every LastStandKey reader keeps
    /// working. Read only by MatchDirector.BuildTeamStatuses into TeamStatus.LastOutAtMs, for the no-draw rule: in a
    /// same-instant wipe the team whose last player died LATEST stays in and wins.</summary>
    public const string LastStandAtKey = "lastStandAt";
    // While dead, LastStandAtKey holds the server ms of this player's latest DEATH, written at the moment of death (also
    // for a death that starts a respawn countdown: alive false, lastStand false) and kept through the countdown's end
    // into the wait. Cleared when they are back in the match.

    [Header("Respawn")]
    [SerializeField, Tooltip("Match tuning asset. The base respawn wait, the per-death increase " +
             "and the cap all come from here, so all three respawn numbers live in one place with " +
             "everything else a designer tunes.")]
    private GameplayConfig gameplayConfig;

    /// <summary>MatchDirector has no serialized fields of its own (BuildingManager.Awake adds it at runtime), so it
    /// reads the countdown length through the master's own player: this getter over the reference this class holds,
    /// rather than a second GameplayConfig on the director.</summary>
    public GameplayConfig Config => gameplayConfig;

    [SerializeField, Tooltip("The character model, hidden while this player is dead and shown " +
             "again on respawn. Must be the parent of the visible meshes, not the player root - " +
             "disabling the root would switch this whole component off with it.")]
    private GameObject playerMesh;

    /// <summary>The character model root (EnemyVisibility collects the body renderers under it).</summary>
    public GameObject PlayerMesh => playerMesh;

    [SerializeField, Tooltip("Colours and text for the capital-under-attack respawn note/toast. The same theme asset PlayerHud " +
             "reads for the HUD.")]
    private UiTheme theme;

    private PhotonView photonView;
    private Rigidbody rigidbody;
    private CapsuleCollider capsuleCollider;

    // Health, armor and the damage funnel live on PlayerHealth; this class reacts to its Died
    // event instead of computing health itself. See PlayerHealth.cs.
    private PlayerHealth playerHealth;

    // Movement, remote-player interpolation and the kill-height safety net live on PlayerMotor;
    // this class only freezes it while dead and reacts to falling out of the map. See PlayerMotor.cs.
    private PlayerMotor playerMotor;

    // THE mover both respawn paths use to place the player - see TeleportToSpawnPoint below for
    // why a bare transform.position write is not safe here.
    private PlayerDisplacement playerDisplacement;

    // Shooting keeps its own Update, so ApplyAliveState switches the component itself off rather than relying on
    // gated input alone. Searched for in children as well as on the root: it lives on a child, and a GetComponent on
    // the root returns null.
    private WeaponFiring weaponFiring;

    // The death and respawn panels belong to MatchUi; this class tells it what happened rather
    // than holding panel references of its own. See MatchUi.cs.
    private MatchUi matchUI;

    // The HUD toast shown after respawning at T2 because the capital was under attack. Fetched the
    // same way matchUI is - a sibling component on this same player root.
    private PlayerHud playerHud;

    /// <summary>The team behind this player's last lethal hit (DamageInfo.SourceTeamId), -1 before any death and for a rejoined
    /// process. Owner side only - the victim's client is the one that decides damage. SpectateView reads it.</summary>
    public int LastKillerTeam { get; private set; } = -1;

    private bool death = false;
    private bool respawnStarted = false;
    private int deathCount = 0;
    /// <summary>Set when this body is a rejoiner's (D28). Its first respawn wait (either path) is the flat
    /// GameplayConfig.RejoinRespawnSeconds and charges no death (a drop is not a death): deathCount was restored at Start to exactly what the room's
    /// "sb" deaths held, and the rejoin respawn adds nothing to it. Cleared once that wait has been computed, and at go-live.</summary>
    private bool rejoinRespawnPending = false;

    /// <summary>True while the respawn now under way is a rejoiner's first one (set when its wait is worked out, cleared once the
    /// body is back). The respawn shield reads it from AliveChanged(true): a player who left while dead gets the shield on coming back, like
    /// after a death, though this body never saw the death.</summary>
    public bool RespawnIsAfterRejoin { get; private set; }
    /// <summary>True from the moment a respawn countdown starts (NextRespawnDelay charged that death) until the player is
    /// back: a countdown that ended in the wait already paid, so the retake respawn must not charge a second death
    /// (RespawnDelayRules.DeathCountForRetake). A last-stand death or a join into a last stand never counted, so the
    /// retake charges it once.</summary>
    private bool deathCounted = false;
    /// <summary>The server ms this player last died - what the countdown's end re-publishes as lastStandAt, so the
    /// no-draw rule reads the moment of death, not when a countdown ended.</summary>
    private int deathStampMs;

    /// <summary>The running RespawnPlayer coroutine, or null when nothing is waiting (both StartCoroutine sites
    /// assign it, RespawnPlayer nulls it at the end). ResetForMatchStart needs the handle to stop it, so a countdown
    /// already running when the match went live cannot teleport the player a second time once it finishes.</summary>
    private Coroutine respawnRoutine;
    private float respawnWaitLeft;

    /// <summary>Seconds until the running respawn wait ends (game time, as the wait counts), or 0 when none runs. The death card counts down from it.</summary>
    public float RespawnSecondsLeft => Overpower.UI.DeathCardRules.SecondsLeft(respawnRoutine != null, respawnWaitLeft);

    // Caches the last value shown on the respawn note so UpdateRespawnNote only touches MatchUi's
    // text when the under-attack state actually flips, not every frame it is polled.
    private bool respawnNoteShowing = false;

    // Mirrors the replicated alive state so input and physics can be gated on it locally.
    private bool isAlive = true;

    /// <summary>False from the moment a lethal hit lands until the respawn completes. Gate any
    /// ability, dash or input on this: without that gate a player could act during the respawn
    /// wait and, in the dash's case, reappear where they died instead of at their base.</summary>
    public bool IsAlive => isAlive;

    /// <summary>Raised on every client whenever this player's alive state changes, with the new
    /// value. Anything holding a coroutine that moves the player must subscribe and cancel on
    /// false - see the note in ApplyAliveState.</summary>
    public event System.Action<bool> AliveChanged;

    /// <summary>Whether the most recent respawn (RespawnPlayer) landed this player at the capital-under-attack spawn
    /// instead of the normal one: ChooseSpawnPoint's bool, remembered so PlayerTelemetry's `respawn` line (raised from
    /// AliveChanged(true), after this field is set) can read it. False until the first respawn.</summary>
    public bool LastRespawnWasUnderAttackSpawn { get; private set; }

    /// <summary>True when the most recent AliveChanged(true) came from ResetForMatchStart reviving a player who was
    /// dead the instant the match went live, not from an ordinary respawn. PlayerTelemetry's `respawn` line (raised
    /// from that same event) reads it to mark itself `fresh:true`: LastRespawnWasUnderAttackSpawn is never touched by
    /// ResetForMatchStart, so it would otherwise carry over this player's last REAL respawn. Set true immediately
    /// before ResetForMatchStart's SetAlive(true); set false before RespawnPlayer's SetAlive(true) (the one
    /// real-respawn path), so it reflects whichever call raised the event.</summary>
    public bool LastAliveChangeWasFreshStart { get; private set; }

    void Start()
    {
        // A silent null here would make every respawn use the hardcoded fallbacks in
        // NextRespawnDelay with no way to tell from the Inspector that the asset was never wired up.
        if (gameplayConfig == null)
            Debug.LogError($"[PlayerLifecycle] {name}: GameplayConfig is not assigned - respawn " +
                            "timing will use hardcoded fallbacks.");
        if (theme == null)
            Debug.LogError($"[PlayerLifecycle] {name}: UiTheme is not assigned - the capital-under-" +
                            "attack respawn note and toast will be skipped.");

        photonView = GetComponent<PhotonView>();
        rigidbody = GetComponent<Rigidbody>();
        capsuleCollider = GetComponent<CapsuleCollider>();
        weaponFiring = GetComponentInChildren<WeaponFiring>(true);
        matchUI = GetComponent<MatchUi>();
        playerHud = GetComponent<PlayerHud>();
        if (playerHud == null)
            Debug.LogError($"[PlayerLifecycle] {name}: no PlayerHud on this player - the capital-under-" +
                            "attack respawn toast will be skipped.");

        playerHealth = GetComponent<PlayerHealth>();
        playerHealth.Died += HandlePlayerHealthDied;
        playerMotor = GetComponent<PlayerMotor>();
        playerMotor.FellBelowKillHeight += HandleFellBelowKillHeight;
        playerMotor.LeftArena += HandleLeftArena;
        playerDisplacement = GetComponent<PlayerDisplacement>();

        // How an actor number is turned back into a PhotonView across the codebase: MatchDirector finds each client's
        // own player through it, as ZipBoltView, MinimapView and PlayerTelemetry do.
        PlayerLookup.Register(photonView.OwnerActorNr, photonView);

        // MatchDirector.OnJoinedRoom is a room-level Photon callback that can run BEFORE this network-instantiated
        // player exists (reliably so for a late joiner), so its first attempt to show an already-decided match result
        // can find no local view and silently skip it. Catching up here, once this player (and the PlayerLookup
        // registration above) exists, closes that gap.
        if (BodyRole.IsLocalHuman(photonView))
            MatchDirector.Instance?.CatchUpLocalPlayer();

        // Once per player per match. A team of -1 here means the Custom Property had not arrived
        // yet, which is the thing to look for if teams or friendly fire ever behave oddly.
        PlayerTeam pt = GetComponent<PlayerTeam>();
        Debug.Log($"[TEAM] {photonView.Owner?.NickName} team={(pt != null ? pt.teamID : PlayerTeam.NoTeam)} isMine={photonView.IsMine}");

        ApplyAliveStateFromProperties();

        // A REJOINED actor (its connection dropped, or the game was closed, and it came back inside the room's rejoin
        // window) is not a new joiner (D21). The room kept its Player Properties (team, gold, loadout) and this is its
        // new body (RoomManager.WatchOwnBodyAfterRejoin; or the old one, if the room still had it). It respawns as after a
        // death (TryRespawnAfterRejoin below); the join-into-a-last-stand check would only judge the same thing a second time.
        bool rejoined = photonView.IsMine && photonView.Owner != null && photonView.Owner.HasRejoined;
        joinCheckPending = photonView.IsMine && !rejoined;
        if (joinCheckPending)
            TryEnterTheWaitIfJoiningALastStand();
        if (rejoined)
        {
            rejoinPending = true;
            // Keep the death penalty - the next death counts on from where it was (the "sb" deaths the room kept; see
            // RespawnDelayRules.DeathCountOnRejoin) - and wait the flat rejoin time instead of the scaled one.
            // KNOWN LIMIT (accepted, rare): a drop that spans go-live restores the WARM-UP's sb deaths - the go-live reset of sb and of
            // deathCount happened on a client that was away, and the new process has only what the room still holds.
            photonView.Owner.CustomProperties.TryGetValue(ScoreboardRules.Key, out object keptScore);
            deathCount = RespawnDelayRules.DeathCountOnRejoin(keptScore as int[]);
            rejoinRespawnPending = true;
            death = true; // a body that is already "dead" must not die again on the next lethal tick
            // Published at once (not just applied here): no flash of a hittable, standing body on everyone else's screen while the
            // respawn path below waits for the team and the territory.
            arrivedDeadInSuddenDeath = DominionStageNow() == Overpower.Dominion.DominionStage.SuddenDeath; // only a sudden-death arrival is stamped specially
            SetAlive(false, ArrivalStampMs()); // in sudden death: the real stamp of a player who was already dead, else the earliest moment (never "now" - that could win the verdict)
            // Dominion sudden death (A32): someone who drops and rejoins while it is on comes back DEAD. TryRespawnAfterRejoin below takes the
            // ordinary death path, which refuses a respawn there (RespawnAllowedNow) - so the rejoiner waits dead like anyone who fell, and the master
            // counts them dead (their flag and stamp were just written above). Deliberate: a drop is no way back into a fight nobody can re-enter.
            Debug.LogWarning($"[REJOIN] actor {photonView.OwnerActorNr} has a body again - respawning as after a death");
            TryRespawnAfterRejoin();
        }

        if (BodyRole.IsLocalHuman(photonView))
        {
            // Transitional home: pointing the camera at the local player is spawn-time wiring rather than lifecycle;
            // a future camera-rig component should claim it.
            Camera mainCamera = Camera.main;
            if (mainCamera != null)
            {
                CameraTracking cameraFollow = mainCamera.GetComponent<CameraTracking>();
                if (cameraFollow != null)
                {
                    cameraFollow.target = transform;
                }
            }
        }
        else if (!photonView.IsMine)
        {
            rigidbody.isKinematic = false;
        }
    }

    /// <summary>The team RoomManager picked, carried in the Instantiate data, or null for a player spawned without it.</summary>
    int? InstantiatedTeam =>
        photonView.InstantiationData != null && photonView.InstantiationData.Length > 0 && photonView.InstantiationData[0] is int t ? t : (int?)null;

    /// <summary>Joining or rejoining a team already in its last stand spawns you dead into the wait (the same wait an
    /// ended countdown starts); you come back only if the team retakes or adopts a base (CheckForCathedralCapture).
    /// The death was never counted, so that respawn charges it once. Owner only. Asks once, as soon as it can be
    /// answered (Start, else each physics step until the team and the territory are known - a fresh process joining a
    /// live match has neither at Start), and never again.</summary>
    void TryEnterTheWaitIfJoiningALastStand()
    {
        MatchDirector director = MatchDirector.Instance;
        if (director == null || !director.JoinCheckReady)
            return;
        int? propertyTeam = Teams.TryGetTeam(photonView.Owner, out int p) ? p : (int?)null;
        int? judged = MatchPhaseRules.TeamForJoinCheck(InstantiatedTeam, propertyTeam);
        if (!judged.HasValue)
            return;
        joinCheckPending = false;
        int team = judged.Value;

        // Dominion sudden death (A4): someone seated on a team after it started can only wait dead - nobody respawns there.
        if (!RespawnAllowedNow())
        {
            Debug.Log($"[DOMINION] joined during sudden death on team {team}: waiting dead");
            death = true;
            arrivedDeadInSuddenDeath = true;
            DieForGoodInSuddenDeath();
            return;
        }

        if (!director.SpawnsIntoLastStand(team))
            return;

        Debug.LogWarning($"[VIS] JOINED INTO A LAST STAND  team={team} - spawning dead into the wait");
        death = true; // a body that is already dead must not "die" again on the next lethal tick
        deathStampMs = PhotonNetwork.ServerTimestamp;
        SetAlive(false);
        SetLastStandOut(true, deathStampMs);
        matchUI?.ShowWaitingPanel();
    }

    private bool joinCheckPending;
    private bool rejoinPending;

    /// <summary>A rejoined player comes back exactly as after a death - PlayerDied decides between the respawn
    /// countdown (a base to respawn at, or the warm-up) and the last-stand wait (the team has no base in a live match:
    /// the rejoiner waits like everyone else on that team, consistent with the join-into-a-last-stand rule). Asked once,
    /// as soon as the team and the territory are known (a fresh process has neither at Start).</summary>
    void TryRespawnAfterRejoin()
    {
        MatchDirector director = MatchDirector.Instance;
        if (director == null || !director.JoinCheckReady || !Teams.TryGetTeam(photonView.Owner, out _))
            return;
        rejoinPending = false;
        // A rejoiner onto a KNOCKED-OUT team is a spectator of it - the "You lost" panel with the Spectate button,
        // not the last-stand wait (which would read as if a teammate could still win the base back).
        if (Teams.TryGetTeam(photonView.Owner, out int rejoinTeam) && RejoinRules.LandsOnLosePanel(director.IsEliminated(rejoinTeam), director.Phase))
        {
            Debug.LogWarning($"[REJOIN] team {rejoinTeam} was knocked out - back as its spectator");
            rejoinRespawnPending = false;
            deathStampMs = PhotonNetwork.ServerTimestamp;
            SetLastStandOut(true, deathStampMs);
            matchUI?.ShowYouLost();
            return;
        }
        // KNOWN LIMIT (accepted for now): this takes the ordinary death path, so the last living member of a team with no base
        // who returns inside the grace (GameplayConfig.DroppedGraceSeconds) still lands in the last-stand wait, counts dead, and the team
        // is out - the grace only protects the team WHILE the player is away. A rejoiner on a knocked-out team stays dead (spectator).
        PlayerDied();
    }

    void FixedUpdate()
    {
        if (joinCheckPending)
            TryEnterTheWaitIfJoiningALastStand();
        if (rejoinPending)
            TryRespawnAfterRejoin();

        CheckForCathedralCapture();
    }

    void OnEnable() => PhotonNetwork.AddCallbackTarget(this);
    void OnDisable() => PhotonNetwork.RemoveCallbackTarget(this);

    void OnDestroy()
    {
        if (playerHealth != null)
            playerHealth.Died -= HandlePlayerHealthDied;
        if (playerMotor != null)
        {
            playerMotor.FellBelowKillHeight -= HandleFellBelowKillHeight;
            playerMotor.LeftArena -= HandleLeftArena;
        }
    }

    /// Reacts to PlayerHealth reporting a lethal hit, rather than polling health every frame.
    /// PlayerHealth already latches Died to fire only once; this keeps this class's own `death`
    /// flag (read by the respawn coroutine and CheckForCathedralCapture) in step with it.
    private void HandlePlayerHealthDied(DamageInfo info)
    {
        LastKillerTeam = info.SourceTeamId; // who a knocked-out player may spectate first (SpectateRules.KnockerTeam)
        if (!death)
            PlayerDied();

        death = true;
    }

    /// PlayerMotor only detects falling below the kill height and raises this; it does not know about isAlive, so
    /// the guard lives here (a dead player's Rigidbody is kinematic and should not be moving, but this costs nothing).
    private void HandleFellBelowKillHeight()
    {
        if (isAlive)
            ReturnToSpawn();
    }

    /// PlayerMotor found this player's centre outside the arena outline - through a boundary wall, or
    /// by some way out nobody has found yet - and hands over the last spot they stood safely inside. Deliberately NOT a
    /// death, exactly like falling out of the world: leaving the arena is a level problem, not a play outcome. Whatever
    /// move is running is cancelled first, so it can't carry the body on from outside and so a knockback can't make
    /// TeleportTo refuse.
    private void HandleLeftArena(Vector3 lastSafePosition)
    {
        if (!isAlive || playerDisplacement == null)
            return;

        Vector3 outside = rigidbody != null ? rigidbody.position : transform.position;
        playerDisplacement.Cancel();
        if (playerDisplacement.TeleportTo(lastSafePosition))
            Debug.Log($"[VIS] left the arena at {outside}, returned to {lastSafePosition}");
    }

    void PlayerDied()
    {
        if (!photonView.IsMine)
            return;

        int teamID = (int)photonView.Owner.CustomProperties[PlayerTeam.TeamKey];
        int actorNumber = photonView.OwnerActorNr;

        // Dominion's sudden death has no respawns: the death is for good, before any countdown or last-stand logic below is considered.
        if (!RespawnAllowedNow())
        {
            DieForGoodInSuddenDeath();
            return;
        }

        // Marcel's Second Chance: a death inside its window comes back at the after-image instead (before any last stand: he is not out).
        if (TryRevive(teamID, actorNumber))
            return;

        MatchDirector director = MatchDirector.Instance;

        // TeamHasACapital reads "any capital in play" - this team's own, an enemy's, or a knocked-out team's (adoption),
        // never one behind the phase-two wall - in both phases, so IsLastStandDeath's capital-less check below covers
        // adoption; nothing here special-cases it.
        // Dominion has no last stand: a death there is always an ordinary respawn.
        bool live = director != null && director.IsLive && !Overpower.Dominion.DominionMode.IsActive();
        bool hasCapital = director != null && director.TeamHasACapital(teamID);

        // live comes from MatchDirector.IsLive, the room's own echoed mPhase: a countdown death is still a warm-up death
        // (mPhase is not written until GoLive), whatever the capital situation, so IsLastStandDeath can never fire
        // during it.
        if (MatchPhaseRules.IsLastStandDeath(live, teamHasACapital: hasCapital))
        {
            // DELIBERATE: dying with your team holding no capital in play is a last-stand death - no respawn
            // countdown, a wait for a teammate to retake or adopt one instead (GDD p.20). This branch was once
            // misdiagnosed as a networking bug ("players sometimes go invisible") and nearly removed; it is the
            // design. TeamHasACapital reads BuildingManager's in-memory mirror of the room's replicated
            // TerritorySnapshot (BuildingManager.Apply), updated the moment this client's copy changes. A client
            // whose copy is still stale could take this branch early - that staleness is the thing to fix if this
            // ever fires when it should not, not the branch itself.
            int respawnCapital = director != null ? director.RespawnCapitalOf(teamID) : TerritoryMap.Neutral;
            Debug.LogWarning($"[VIS] LAST-STAND DEATH  team={teamID} respawnCapital={respawnCapital}");

            deathStampMs = PhotonNetwork.ServerTimestamp;
            SetAlive(false);
            SetLastStandOut(true, deathStampMs);
            matchUI?.ShowWaitingPanel();
            photonView.RPC("RPC_HandleDeathMaster", RpcTarget.MasterClient, teamID, actorNumber);
            return;
        }

        // A warm-up death (countdown included) is always an ordinary respawn, capital lost or not: IsLastStandDeath
        // above already sent every LIVE capital-less death down the other branch, so reaching here means the warm-up
        // (any capital state) or a live death with the capital still held.
        if (!respawnStarted)
        {
            respawnStarted = true;

            // The moment of death goes out WITH the alive flag (one write): with no base a countdown still running counts
            // as out, and the no-draw rule must read this instant.
            deathStampMs = PhotonNetwork.ServerTimestamp;
            SetAlive(false, deathStampMs);
            Debug.Log("[PlayerDied] Player Respawn Entered");
            matchUI?.SetRespawnPanelVisible(true);

            deathCounted = true;
            float delay = NextRespawnDelay();
            Debug.Log($"[VIS] death {deathCount}, respawning in {delay}s");

            respawnRoutine = StartCoroutine(RespawnPlayer(delay, teamID, actorNumber));
        }

        Debug.Log($"{photonView.Owner?.NickName} respawned at team {teamID} spawn point.");
    }

    /// The second way back into the match: your team lost its capital, you are sitting on the
    /// waiting card, and a teammate recaptures it. MatchUi.IsWaitingForRespawn (what the card is
    /// shown from) is the flag for "I am stuck waiting" - no second piece of state here that
    /// could disagree with what the player can see on screen.
    void CheckForCathedralCapture()
    {
        if (!photonView.IsMine || matchUI == null || !matchUI.IsWaitingForRespawn || !death)
            return;

        int actorNumber = photonView.OwnerActorNr;

        object teamIDObj;
        int teamID = -1;
        if (photonView.Owner != null && photonView.Owner.CustomProperties.TryGetValue(PlayerTeam.TeamKey, out teamIDObj) && teamIDObj != null)
        {
            teamID = (int)teamIDObj;
        }
        else
        {
            Debug.LogWarning("teamID not yet set in CustomProperties.");
            return;
        }

        MatchDirector director = MatchDirector.Instance;
        if (director == null)
            return;

        // ANY capital in play (never one behind the phase-two wall), not just this team's own: a last-stand team that
        // adopts an enemy's (or a knocked-out team's) capital comes back the same way a recapture of its own does.
        // A knocked-out team never respawns, whatever it captures.
        if (director.RespawnCapitalOf(teamID) != TerritoryMap.Neutral && !director.IsEliminated(teamID) && !respawnStarted)
        {
            Debug.Log("[PlayerDied] Player Respawn Entered");
            matchUI?.SetRespawnPanelVisible(true);
            matchUI?.HideWaitingPanel();
            respawnStarted = true;

            // NextRespawnDelay is the one place both paths compute this, so a capital-recapture respawn scales with
            // repeated deaths like a normal one. A player whose countdown already ended in the wait was charged that
            // death when it started: not twice.
            float delay = NextRespawnDelay(chargeDeath: !deathCounted);
            deathCounted = true;
            Debug.Log($"[VIS] cathedral-recapture death {deathCount}, respawning in {delay}s");
            respawnRoutine = StartCoroutine(RespawnPlayer(delay, teamID, actorNumber));
        }
        // else: still waiting - the waiting panel already shows that. Do not log here: this runs every FixedUpdate, and
        // a build's stack trace per line turned two minutes of a genuine last stand into about 6,000 log lines.
    }

    /// <summary>
    /// The owner-side "fresh start" that runs on this client the instant it sees the match go live, after the
    /// master's territory reset (BuildingManager.ResetForMatchStart) has been applied on every client (territory
    /// first, then live).
    ///
    /// THE ONE HOME for the reset/kept lists. RESET here, in this order: any respawn wait or countdown (stopped before
    /// anything moves the player); every ability's interrupt/cooldown/respawn cleanup and this player's own
    /// deployables (destroyed); the loadout - weapon, and all three ability slots (Mobility, Attachment, Ultimate)
    /// back to empty - and armour to level 0/0; gold to TerritoryConfig.StartingGold; the ultimate meter; overheat;
    /// the purchase ledger and the loadout screen (closed); full health and armour, every status effect cleared (an
    /// armed shield included), the combat clock; deathCount; position (this player's own team spawn); alive with
    /// lastStand false. RESET ELSEWHERE: territory, towers and capture progress (the master, before the live write
    /// lands here) and the Photon score (nothing reads it, so nothing clears it). KEPT: the team and the name; fire
    /// fields/projectiles already in flight last only a few seconds regardless.
    ///
    /// ORDER MATTERS. The respawn routine is stopped and every panel hidden BEFORE anything below can move the
    /// player, or a coroutine still counting down past this point could teleport the player again once its own
    /// wait ends. The loadout resets BEFORE playerHealth.ResetForRespawn(), because armour capacity must already be
    /// at level 0 when that refill decides what "full" means.
    /// </summary>
    public void ResetForMatchStart(int team, bool keepScoreboard = false)
    {
        if (!photonView.IsMine)
            return;

        // 1. Stop any respawn wait/countdown and hide every panel it was driving, before anything below can
        // move the player.
        if (respawnRoutine != null)
        {
            StopCoroutine(respawnRoutine);
            respawnRoutine = null;
        }
        death = false;
        respawnStarted = false;
        deathCounted = false;
        Overpower.Dominion.ArrivalDeathRules.Take(ref arrivedDeadInSuddenDeath); // a fresh start: nobody is "arriving dead" any more
        deathCount = 0;
        rejoinRespawnPending = false;
        GetComponent<RespawnShield>()?.ClearForFreshStart(); // Dominion A16: a fresh start comes with no shield
        matchUI?.SetRespawnPanelVisible(false);
        matchUI?.HideWaitingPanel();
        matchUI?.SetRespawnNote("");
        respawnNoteShowing = false;

        // 2. Interrupt everything the player was doing.
        GetComponentInChildren<Overpower.Weapons.WeaponFiring>(true)?.CancelBeamWindup();
        GetComponent<AbilityRunner>()?.ResetForMatchStart();
        playerDisplacement?.Cancel();
        NetworkedDeployable.DestroyAllPlacedBy(photonView.OwnerActorNr);

        // 3. The economy and loadout, back to the starter kit - loadout BEFORE health, so armour capacity is
        // already at level 0 when ResetForRespawn decides what "full armour" means.
        GetComponent<PlayerLoadout>()?.ResetForMatchStart();
        GoldWallet goldWallet = GetComponent<GoldWallet>();
        goldWallet?.ResetForMatchStart();
        GetComponent<UltimateCharge>()?.ResetForMatchStart();
        GetComponent<PlayerCombatCredit>()?.ResetForMatchStart(); // Warm-up hits must not become live assists.
        // D12: the scoreboard starts from zero at go-live. A Dominion break's fresh start keeps it (A15: it counts the whole match).
        if (!keepScoreboard)
            GetComponent<ScoreboardPublisher>()?.ResetForMatchStart();
        GetComponentInChildren<PlayerOverheat>(true)?.Clear();
        GetComponent<LoadoutScreen>()?.ResetForMatchStart();
        // The items go at go-live only; a Dominion break's fresh start (the one that keeps the scoreboard) keeps them, so picks add up (card C2).
        GetComponent<PlayerItems>()?.ResetForMatchStart(keepItems: keepScoreboard);
        playerHealth.ResetForRespawn();

        // 4. Back to your own team's spawn - guarded like MoveToSpawnPoint. Everyone moves at once, so the own slot, never the free-slot pick.
        RoomManager roomManager = FindObjectOfType<RoomManager>();
        Transform teamSpawn = roomManager != null ? roomManager.SpawnPointFor(team, team, photonView.OwnerActorNr, false) : null;
        if (teamSpawn != null)
            TeleportToSpawnPoint(teamSpawn.position, teamSpawn.rotation);

        // 5. Alive with no last stand. An already-alive player gets no AliveChanged here (SetAlive is only
        // called when isAlive was false), which avoids a telemetry `respawn` line firing for everyone at once
        // just because the match went live. A player who WAS dead does get one - marked fresh
        // (LastAliveChangeWasFreshStart) so the report never reads it as an ordinary respawn.
        if (!isAlive)
        {
            LastAliveChangeWasFreshStart = true;
            SetAlive(true);
        }
        SetLastStandOut(false);

        Debug.Log($"[MATCH] fresh start team={team} position={rigidbody.position} " +
                  $"gold={(goldWallet != null ? goldWallet.Balance : 0)} deathCount={deathCount}");
    }

    /// <summary>Dominion: a new round starts after a break. Back at this team's own spawn with full health, alive and out of any respawn wait -
    /// and nothing else: the build, gold, ultimate charge and every pick the player made in the shop stay exactly as they are (that is what
    /// ResetForMatchStart, the fresh start a break begins with, is not). Only the owner's client does anything.</summary>
    public void ResetForRoundStart(int team)
    {
        if (!photonView.IsMine)
            return;

        // The same respawn wait cleanup as the fresh start, so a coroutine still counting down cannot teleport the player again afterwards.
        if (respawnRoutine != null)
        {
            StopCoroutine(respawnRoutine);
            respawnRoutine = null;
        }
        death = false;
        respawnStarted = false;
        deathCounted = false;
        rejoinRespawnPending = false;
        Overpower.Dominion.ArrivalDeathRules.Take(ref arrivedDeadInSuddenDeath); // a new round: nobody is "arriving dead" any more
        GetComponent<RespawnShield>()?.ClearForFreshStart(); // Dominion A16: a new round comes with no shield
        matchUI?.SetRespawnPanelVisible(false);
        matchUI?.HideWaitingPanel();
        matchUI?.SetRespawnNote("");
        respawnNoteShowing = false;

        // Whatever was started in the break must not carry into the round (A9): abilities stop and cooldowns refill (the picks are not
        // touched - AbilityRunner.ResetForMatchStart only interrupts the modules and refills cooldowns), placed deployables go.
        GetComponentInChildren<Overpower.Weapons.WeaponFiring>(true)?.CancelBeamWindup();
        GetComponent<AbilityRunner>()?.ResetForMatchStart();
        playerDisplacement?.Cancel();
        NetworkedDeployable.DestroyAllPlacedBy(photonView.OwnerActorNr);
        GetComponent<PlayerItems>()?.ResetForRoundStart();
        playerHealth.ResetForRespawn();

        RoomManager roomManager = FindObjectOfType<RoomManager>();
        Transform teamSpawn = roomManager != null ? roomManager.SpawnPointFor(team, team, photonView.OwnerActorNr, false) : null; // everyone moves at once: own slot
        if (teamSpawn != null)
            TeleportToSpawnPoint(teamSpawn.position, teamSpawn.rotation);

        if (!isAlive)
        {
            LastAliveChangeWasFreshStart = true;
            SetAlive(true);
        }
        SetLastStandOut(false);

        Debug.Log($"[DOMINION] round start: back at spawn team={team} position={rigidbody.position} deathCount={deathCount}");
    }

    /// <summary>Dominion sudden death starts (or starts over after everyone fell at once): a player of a tied team is put back exactly as a round
    /// start puts them - at their own spawn, full health, alive, no shield, abilities and cooldowns refreshed, the build and picks kept - and a
    /// player of any other team is dead and waits (no respawn, no panel: they just watch). Only the owner's client does anything.</summary>
    public void ResetForSuddenDeath(int team, bool playsSuddenDeath)
    {
        if (!photonView.IsMine)
            return;

        if (playsSuddenDeath)
        {
            ResetForRoundStart(team);
            return;
        }
        WaitDeadForSuddenDeath();
    }

    /// <summary>A team that is not tied sits sudden death out dead. Everything a round start would stop is stopped (a respawn countdown still
    /// running must not bring the body back), then the body is dead on every client. respawnStarted stays true so no death path starts a respawn.
    /// No waiting panel: its words are the last stand's ("capture a base"), which would be wrong here.</summary>
    private void WaitDeadForSuddenDeath()
    {
        if (respawnRoutine != null)
        {
            StopCoroutine(respawnRoutine);
            respawnRoutine = null;
        }
        death = true;
        respawnStarted = true;
        deathCounted = true;
        rejoinRespawnPending = false;
        GetComponent<RespawnShield>()?.ClearForFreshStart();
        matchUI?.SetRespawnPanelVisible(false);
        matchUI?.HideWaitingPanel();
        matchUI?.SetRespawnNote("");
        respawnNoteShowing = false;

        GetComponent<AbilityRunner>()?.ResetForMatchStart();
        playerDisplacement?.Cancel();
        NetworkedDeployable.DestroyAllPlacedBy(photonView.OwnerActorNr);

        deathStampMs = PhotonNetwork.ServerTimestamp;
        SetAlive(false, deathStampMs);
        Debug.Log($"[DOMINION] sudden death: waiting dead (team not tied), position={rigidbody.position}");
    }

    /// <summary>True from a join or rejoin that lands dead in sudden death until the death is recorded (see DieForGoodInSuddenDeath).</summary>
    private bool arrivedDeadInSuddenDeath;

    /// <summary>The stamp this player's arrival-death carries (DominionRoomWrites.ArrivalDeathStamp, through the director which reads the room).</summary>
    private int ArrivalStampMs() =>
        Overpower.Dominion.DominionDirector.Instance != null ? Overpower.Dominion.DominionDirector.Instance.ArrivalStampMs(photonView.Owner) : PhotonNetwork.ServerTimestamp;

    /// <summary>The Dominion stage in the room right now (None outside a Dominion room).</summary>
    private static Overpower.Dominion.DominionStage DominionStageNow() =>
        Overpower.Dominion.DominionDirector.Instance != null ? Overpower.Dominion.DominionDirector.Instance.Stage : Overpower.Dominion.DominionStage.None;

    /// <summary>The respawn rule, asked in every place a body could come back: false in a live Dominion match's sudden death (DominionRules.RespawnAllowed).</summary>
    private static bool RespawnAllowedNow() =>
        Overpower.Dominion.DominionRules.RespawnAllowed(Overpower.Dominion.DominionMode.IsLive(), DominionStageNow());

    /// <summary>A death in sudden death is for good: dead on every client, no countdown, no respawn panel, no coroutine - the respawn itself never
    /// starts (not only its delay). The Died event also sets the death flag.</summary>
    private void DieForGoodInSuddenDeath()
    {
        // Taken (and cleared) before the early return: a flag left standing by a call that returned here would stamp a LATER real death as an arrival.
        bool arrivedDead = Overpower.Dominion.ArrivalDeathRules.Take(ref arrivedDeadInSuddenDeath);
        if (respawnStarted)
            return;
        respawnStarted = true;
        // A body that ARRIVES dead (a late joiner on a team seat, a rejoiner) keeps its real stamp or gets the earliest moment, never "now": a stamp of now
        // could make their team the one that "fell last" and win. A player who really dies here is stamped with now.
        deathStampMs = Overpower.Dominion.ArrivalDeathRules.StampFor(arrivedDead, arrivedDead ? ArrivalStampMs() : 0, PhotonNetwork.ServerTimestamp);
        SetAlive(false, deathStampMs);
        matchUI?.SetRespawnPanelVisible(false);
        matchUI?.HideWaitingPanel();
        Debug.Log("[DOMINION] died in sudden death: no respawn");
    }

    /// The one place the respawn wait is computed, called from both death paths (PlayerDied and the
    /// capital-recapture death in CheckForCathedralCapture) so they cannot diverge. Each death costs a bit more than
    /// the last, up to a cap, so repeated deaths carry a growing price without benching anyone for an unreasonable
    /// stretch - all three numbers live on GameplayConfig, not here.
    // Only used when the scene has no DominionConfig (a setup error, logged once): not a design number.
    private const float MissingDominionConfigRespawnSeconds = 6f;
    private bool dominionConfigMissingLogged;

    private float NextRespawnDelay(bool chargeDeath = true)
    {
        bool rejoinRespawn = rejoinRespawnPending;
        deathCount = RespawnDelayRules.DeathCountForRetake(deathCount, countdownAlreadyCounted: !chargeDeath, rejoinRespawn: rejoinRespawn);

        // In a LIVE Dominion match every death waits the same fixed time for the match size (the count above still feeds the
        // scoreboard), a rejoiner included (A13). The warm-up keeps the Conquest wait (A22). RespawnDelayRules.WaitFor is the one
        // decision; this only gathers its inputs.
        bool dominion = Overpower.Dominion.DominionMode.IsLive();
        float dominionSeconds = 0f;
        if (dominion)
        {
            Overpower.Data.DominionConfig dominionConfig = Overpower.Dominion.DominionMode.Config();
            if (dominionConfig != null)
                dominionSeconds = Overpower.Dominion.DominionHealRules.RespawnSeconds(Overpower.Dominion.DominionMode.TeamCountOfCurrentRoom(),
                    dominionConfig.RespawnSeconds2v2, dominionConfig.RespawnSeconds3v3v3);
            else
            {
                dominionSeconds = MissingDominionConfigRespawnSeconds;
                if (!dominionConfigMissingLogged)
                {
                    dominionConfigMissingLogged = true;
                    Debug.LogError($"[DOMINION] the RoomManager has no DominionConfig - every respawn waits {MissingDominionConfigRespawnSeconds:0} s (a stand-in, not a tuned number).");
                }
            }
        }

        RespawnIsAfterRejoin = rejoinRespawn;
        if (rejoinRespawn)
        {
            rejoinRespawnPending = false;
            if (dominion) Debug.Log($"[DOMINION] rejoin respawn waits the fixed {dominionSeconds}s like everyone");
        }

        float baseSeconds = gameplayConfig != null ? gameplayConfig.RespawnBaseSeconds : 5f;
        float perDeathSeconds = gameplayConfig != null ? gameplayConfig.RespawnPerDeathSeconds : 1f;
        float maxSeconds = gameplayConfig != null ? gameplayConfig.RespawnMaxSeconds : 10f;
        float rejoinSeconds = gameplayConfig != null ? gameplayConfig.RejoinRespawnSeconds : 5f;

        return RespawnDelayRules.WaitFor(dominion, rejoinRespawn, dominionSeconds, deathCount, baseSeconds, perDeathSeconds, maxSeconds, rejoinSeconds);
    }

    /// <summary>Owner: an ability that brings this body back (IReviveOnDeath) takes this death; the ordinary respawn then runs at its spot.</summary>
    private bool TryRevive(int teamID, int actorNumber)
    {
        if (respawnStarted)
            return false;
        var revive = GetComponent<AbilityRunner>()?.StatusFor(Overpower.Data.AbilitySlot.Ultimate) as Overpower.Abilities.IReviveOnDeath;
        if (revive == null || !revive.TryTakeRevive(out Vector3 at, out float health, out float shield))
            return false;

        respawnStarted = true;
        deathStampMs = PhotonNetwork.ServerTimestamp;
        SetAlive(false, deathStampMs);
        deathCounted = true;
        Debug.Log($"[VIS] death taken by a revive: back at {at} in {revive.DelaySeconds}s");
        respawnRoutine = StartCoroutine(RevivePlayer(revive.DelaySeconds, at, health, shield, teamID, actorNumber));
        return true;
    }

    private IEnumerator RevivePlayer(float delay, Vector3 at, float health, float shield, int teamID, int actorNumber)
    {
        float elapsed = 0f;
        while (elapsed < delay)
        {
            yield return null;
            elapsed += Time.deltaTime;
        }
        if (!RespawnAllowedNow())
        {
            respawnRoutine = null;
            yield break; // sudden death began while he was down: he stays down, as any respawn would.
        }

        TeleportToSpawnPoint(at, transform.rotation);
        LastRespawnWasUnderAttackSpawn = false;
        LastAliveChangeWasFreshStart = false;
        playerHealth.RestoreAfterRevive(health, shield);
        SetAlive(true);
        // A revive is not a respawn from base: no respawn shield.
        GetComponent<RespawnShield>()?.ClearForFreshStart();
        SetLastStandOut(false);
        deathCounted = false;
        photonView.RPC("RPC_HandleRespawnMaster", RpcTarget.MasterClient, teamID, actorNumber);
        death = false;
        respawnStarted = false;
        respawnRoutine = null;
        matchUI?.SetRespawnPanelVisible(false);
    }

    private IEnumerator RespawnPlayer(float delay, int teamID, int actorNumber)
    {
        // A per-frame wait rather than a single WaitForSeconds(delay), so the capital-under-attack note can update
        // live on the death card while this wait runs (UpdateRespawnNote).
        float elapsed = 0f;
        while (elapsed < delay)
        {
            respawnWaitLeft = delay - elapsed;
            UpdateRespawnNote(teamID);
            yield return null;
            elapsed += Time.deltaTime;
        }
        respawnWaitLeft = 0f;

        // The stage can move into sudden death while the wait runs (the edge stops this coroutine, but a client that missed it must not bring
        // the body back either): stay dead.
        if (!RespawnAllowedNow())
        {
            matchUI?.SetRespawnPanelVisible(false);
            matchUI?.SetRespawnNote("");
            respawnNoteShowing = false;
            respawnRoutine = null;
            Debug.Log("[DOMINION] respawn wait ended in sudden death: staying dead");
            yield break;
        }

        // A team change while dead in the warm-up (seats are locked at Start, so this is a safety net) would leave the
        // team PlayerDied captured when the wait STARTED stale by the time it ends, and SpawnCapitalFor below would
        // answer for the old team's corner. Re-read now, when everything else is re-decided - Teams.TryGetTeam, the one
        // place team membership is read and compared. Leaves teamID as PlayerDied captured it if the property is
        // (impossibly) still missing.
        if (Teams.TryGetTeam(photonView.Owner, out int currentTeam))
            teamID = currentTeam;

        // The decision is made now, when the timer ends, not when the player died (D17). Warm-up: home. Live with a base in play (own or adopted): respawn there. Live with no base, in either
        // phase: the countdown becomes the same wait a last-stand death starts (SetLastStandOut below counts this
        // player as out, so the team is knocked out once every member is). A knocked-out team never respawns either
        // (SpawnCapitalFor's own Eliminated check).
        int capital = MatchDirector.Instance != null ? MatchDirector.Instance.SpawnCapitalFor(teamID) : TerritoryMap.Neutral;
        if (capital == TerritoryMap.Neutral)
        {
            matchUI?.SetRespawnPanelVisible(false);
            matchUI?.ShowWaitingPanel();
            SetLastStandOut(true, deathStampMs); // the moment of death, not the countdown's end
            respawnStarted = false;
            respawnRoutine = null;
            yield break; // death stays true - this player is still dead, now waiting instead of counting down.
        }

        Debug.Log($"{photonView.Owner?.NickName} has been revived after recapture!");

        // Cleared here regardless of the outcome: whichever spawn is chosen, the preview note no
        // longer applies once the respawn actually happens.
        matchUI?.SetRespawnNote("");
        respawnNoteShowing = false;

        // Null-guarded inside MatchUi: an NRE here would kill the coroutine after the wait but
        // BEFORE SetAlive(true) below, leaving the player hidden on every client forever.
        matchUI?.HideWaitingPanel();

        RoomManager roomManager = FindObjectOfType<RoomManager>();
        bool atUnderAttackSpawn = false;
        Transform spawn = roomManager != null ? ChooseSpawnPoint(roomManager, teamID, capital, out atUnderAttackSpawn) : null;
        if (spawn != null)
            TeleportToSpawnPoint(spawn.position, spawn.rotation);

        // Set before SetAlive(true) below raises AliveChanged: PlayerTelemetry's `respawn` line reads this from that
        // same event. This is the one real-respawn path (ordinary or capital recapture), so
        // LastAliveChangeWasFreshStart is always false here.
        LastRespawnWasUnderAttackSpawn = atUnderAttackSpawn;
        LastAliveChangeWasFreshStart = false;

        playerHealth.ResetForRespawn();

        // Layer, mesh, collider and speed are all restored by SetAlive(true) - in particular the
        // speed freeze is LIFTED by removing a multiplier, never by assigning a speed. A respawn
        // that wrote a speed value here is exactly how "you move faster after respawning" happened.
        SetAlive(true);
        RespawnIsAfterRejoin = false; // after AliveChanged(true) has been heard: the next respawn is judged on its own

        // Whichever path got this player here (an ordinary respawn never set it true in the first
        // place - this is then a harmless repeat write - or a last-stand recapture), they are back in
        // the fight and no longer count toward their team's last stand.
        SetLastStandOut(false);
        deathCounted = false;

        // No fallback string: theme's own null already logged an error in Start, and playerHud's a
        // second one - showing wrong or missing-theme text here would just be a second symptom.
        if (BodyRole.IsLocalHuman(photonView))
        {
            if (atUnderAttackSpawn && theme != null)
                playerHud?.ShowToast(theme.capitalUnderAttackRespawnToast);
        }

        // Logged because "respawning where you died" cannot be verified from the editor. Reads rigidbody.position, not
        // transform.position: logging transform.position right after writing it always "looks" right, even on the
        // ~1-in-10 runs where PlayerMotor.Move()'s rb.MovePosition silently reverts the write a tick later (see
        // TeleportToSpawnPoint) - the log could never catch its own bug.
        Debug.Log($"[VIS] respawned at {rigidbody.position} (team {teamID} " +
                  $"{(atUnderAttackSpawn ? "T2 (capital under attack)" : "capital")})");
        photonView.RPC("RPC_HandleRespawnMaster", RpcTarget.MasterClient, teamID, actorNumber);

        Debug.Log($"{photonView.Owner?.NickName} fully respawned at base after cathedral recapture.");

        death = false;
        respawnStarted = false;
        respawnRoutine = null;

        matchUI?.SetRespawnPanelVisible(false);
    }

    /// Puts a player who fell out of the world back on their team's spawn point. Deliberately NOT a
    /// death: falling is a level problem, not a play outcome, so it must not feed the respawn timer
    /// or the elimination count.
    public void ReturnToSpawn() =>
        MoveToSpawnPoint($"fell below y={playerMotor.KillHeight}", true);

    /// <summary>MatchDirector's caller: on the three-to-two team transition, every living player's own client sends
    /// them home to their team's spawn point (which today is also where "return to your capital" lands,
    /// RoomManager.teamSpawnPoints) - the same move as ReturnToSpawn, with a log line that does not claim they
    /// fell.</summary>
    public void ReturnToSpawnForPhaseChange() =>
        MoveToSpawnPoint("sent home for the two-team phase change", false);

    // avoidOccupied: RoomManager.SpawnPointFor's, true only for a player arriving on their own.
    private void MoveToSpawnPoint(string logReason, bool avoidOccupied)
    {
        PlayerTeam pt = GetComponent<PlayerTeam>();
        RoomManager roomManager = FindObjectOfType<RoomManager>();

        if (pt == null || !pt.HasTeam || roomManager == null || roomManager.teamSpawnPoints == null)
            return;

        // A fall or the three-to-two trip home goes to the RESPAWN capital's own spawn point - this team's own while
        // it holds it, else the in-play capital it adopted - falling back to the team's own spawn index when it holds
        // no capital at all. SpawnCapitalFor, not RespawnCapitalOf: the difference is the warm-up and the countdown.
        // SpawnCapitalFor pins the team's own capital there ("nothing counts yet"), where RespawnCapitalOf honours a
        // warm-up capture of another capital; with that, a player falling off the arena during the countdown would be
        // sent to that capital instead of home.
        int spawnIndex = pt.teamID;
        MatchDirector director = MatchDirector.Instance;
        BuildingManager buildings = BuildingManager.Instance;
        if (director != null && buildings != null && buildings.Map != null)
        {
            int spawnCapital = director.SpawnCapitalFor(pt.teamID);
            if (spawnCapital != TerritoryMap.Neutral)
                spawnIndex = buildings.Map.CapitalTeamOf(spawnCapital);
        }

        Transform home = roomManager.SpawnPointFor(spawnIndex, pt.teamID, photonView.OwnerActorNr, avoidOccupied);
        if (home == null)
            return;

        TeleportToSpawnPoint(home.position, home.rotation);

        Debug.Log($"[VIS] {logReason}, returned to spawn at {rigidbody.position}");
    }

    /// While your capital is under attack (an enemy standing in it, or who just left - see ZonePresenceTracker) you
    /// come back at your capital's Tier 2 zone instead, whoever owns it, rather than straight into the fight.
    /// Decided when the timer ends, not when you died, because the attack may be over by then. "capital" is
    /// whichever zone the caller (RespawnPlayer, from MatchDirector.SpawnCapitalFor) decided this player respawns
    /// at - this team's own, or an in-play capital it adopted. The spawn point used belongs to THAT capital's team
    /// (Map.CapitalTeamOf), not necessarily teamID's: respawning at an adopted capital puts you where that capital's
    /// team spawns, next to the zone you actually hold.
    private Transform ChooseSpawnPoint(RoomManager roomManager, int teamID, int capital, out bool atUnderAttackSpawn)
    {
        atUnderAttackSpawn = false;
        BuildingManager manager = BuildingManager.Instance;
        if (manager == null || manager.Map == null)
            return null;

        int spawnIndex = manager.Map.CapitalTeamOf(capital);
        Transform normal = roomManager.SpawnPointFor(spawnIndex, teamID, photonView.OwnerActorNr, true);

        ZonePresenceTracker presence = ZonePresenceTracker.Instance;
        if (presence == null)
            return normal;

        // IsUnderAttack judges the CURRENT owner of the capital; a respawn capital read as "this team holds it" a
        // moment ago (SpawnCapitalFor), but an attack/capture race can flip that: trust the presence check only while
        // this team STILL owns it.
        bool underAttackNow = manager.Current != null && manager.Current.OwnerOf(capital) == teamID && presence.IsUnderAttack(capital);

        // Dominion (A21): always the team's normal spawn. The under-attack points sit 28.6 m from each capital, outside its healing circle,
        // and the respawn shield already protects a player who comes back next to enemies.
        if (!DominionRules.UsesCapitalUnderAttackSpawn(DominionMode.IsActive(), underAttackNow))
            return normal;

        Transform[] underAttack = roomManager.capitalUnderAttackSpawnPoints;
        if (underAttack == null || underAttack.Length <= spawnIndex || underAttack[spawnIndex] == null)
        {
            Debug.LogWarning($"[PlayerLifecycle] team {teamID}'s capital (zone {capital}) is under attack but RoomManager has no Capital Under Attack Spawn Point for spawn index {spawnIndex} - respawning at the capital.");
            return normal;
        }

        atUnderAttackSpawn = true;
        return underAttack[spawnIndex];
    }

    /// <summary>Refreshes the "your capital is under attack" line on the death card, polled every frame of
    /// RespawnPlayer's wait (the countdown is up: an ordinary death, capital still owned but possibly under
    /// attack). NOT also called from CheckForCathedralCapture's waiting poll: the waiting card shows no note,
    /// so writing it there would be invisible. Only
    /// writes MatchUi's text when the bool flips, and only trusts IsUnderAttack while this team still owns the
    /// capital (the race in ChooseSpawnPoint).</summary>
    private void UpdateRespawnNote(int teamID)
    {
        if (matchUI == null || theme == null)
            return;

        // The same capital ChooseSpawnPoint will use if the wait ends right now - this team's own, or an adopted one -
        // so the live preview matches what happens at the end of the wait. SpawnCapitalFor reads Neutral for "wait
        // instead", which never matches any owner below.
        MatchDirector director = MatchDirector.Instance;
        BuildingManager manager = BuildingManager.Instance;
        ZonePresenceTracker presence = ZonePresenceTracker.Instance;
        int capital = director != null ? director.SpawnCapitalFor(teamID) : TerritoryMap.Neutral;
        bool underAttack = capital != TerritoryMap.Neutral && manager != null && manager.Current != null
            && manager.Current.OwnerOf(capital) == teamID && presence != null && presence.IsUnderAttack(capital);

        if (underAttack == respawnNoteShowing)
            return;

        respawnNoteShowing = underAttack;
        matchUI.SetRespawnNote(underAttack ? theme.capitalUnderAttackRespawnNote : "");
    }

    /// <summary>
    /// The only way either respawn path (a normal respawn or falling below the kill height) may move this player.
    /// A bare transform.position write is not safe: PlayerMotor.Move() calls rb.MovePosition(rb.position + ...)
    /// every FixedUpdate the owner has, and rb.position is the physics engine's cached position, not a mirror of
    /// transform.position - Unity syncs the two on its own schedule. Writing transform.position leaves rb.position
    /// stale until that sync, and if Move() reads rb.position first it re-asserts the STALE pre-teleport position as
    /// the Rigidbody's target, permanently overwriting the teleport (measured: 1 of 10 single-client respawns left
    /// the player at the death spot despite the "[VIS] respawned at spawn" log line). See two-client-harness.md item
    /// 15 for the same mechanism on an already-alive player.
    ///
    /// PlayerDisplacement.TeleportTo writes rb.position directly (no transform-sync race possible) and zeroes
    /// residual velocity. Works whether the Rigidbody is kinematic (mid-death) or dynamic (mid-fall): the position
    /// setter does not care about the kinematic flag.
    /// </summary>
    void TeleportToSpawnPoint(Vector3 position, Quaternion rotation)
    {
        if (playerDisplacement == null || !playerDisplacement.TeleportTo(position))
        {
            // Defensive fallback only - should not happen for the owner. TeleportTo can refuse
            // only while a Forced (knockback) move is running, and death already cancels any move
            // in flight via AliveChanged before either caller of this method runs.
            if (rigidbody != null)
            {
                rigidbody.position = position;
                RigidbodyRest.Stop(rigidbody, turningToo: true);
            }
            else
            {
                transform.position = position;
            }
        }

        transform.rotation = rotation;
        if (rigidbody != null)
            rigidbody.rotation = rotation;
    }

    void SetLayerRecursively(GameObject o, int layer)
    {
        o.layer = layer;
        foreach (Transform child in o.transform)
            SetLayerRecursively(child.gameObject, layer);
    }

    // ---- alive / dead as replicated state -------------------------------------------------

    /// Owner-only. Applies the change locally straight away so dying feels instant, then
    /// publishes it so every other client -- including anyone who joins later -- agrees.
    void SetAlive(bool alive, int? deathStamp = null)
    {
        if (!photonView.IsMine)
            return;

        ApplyAliveState(alive);
        var props = new Hashtable { { AliveKey, alive } };
        if (deathStamp.HasValue)
            props[LastStandAtKey] = deathStamp.Value; // one write, so no reader sees dead without its moment
        PlayerProps.Set(photonView.Owner, props);
    }

    /// Owner-only, published the same way as SetAlive: the "out for the last stand" fact MatchDirector's team
    /// recompute reads, set true exactly on a last-stand death and cleared the moment this player is on their way
    /// back into the match (RespawnPlayer), whichever path got them there. Writes LastStandAtKey in the SAME call -
    /// the moment of death (diedAtMs; the server clock now when none is given), null alongside LastStandKey going
    /// false - so a reader can never see one without the other.
    void SetLastStandOut(bool outForLastStand, int? diedAtMs = null)
    {
        if (!photonView.IsMine)
            return;

        PlayerProps.Set(photonView.Owner, new Hashtable
        {
            { LastStandKey, outForLastStand },
            { LastStandAtKey, outForLastStand ? (object)(diedAtMs ?? PhotonNetwork.ServerTimestamp) : null },
        });
    }

    /// Hide and show in one place so they cannot drift apart (a hide that moves the hierarchy to the DeadPlayer layer
    /// on every client needs a show that moves it back on every client, not just the owner). Runs on every client for
    /// every player.
    void ApplyAliveState(bool alive)
    {
        isAlive = alive;

        SetLayerRecursively(gameObject, LayerMask.NameToLayer(alive ? "Default" : "DeadPlayer"));

        if (playerMesh != null)
            playerMesh.SetActive(alive);

        // Collider off while dead, so a corpse blocks no shots or bodies. Kinematic as well, otherwise removing the
        // collider just drops it through the floor for the length of the respawn wait.
        if (capsuleCollider != null)
            capsuleCollider.enabled = alive;

        if (rigidbody != null)
        {
            RigidbodyRest.Stop(rigidbody, turningToo: false);
            rigidbody.isKinematic = !alive;
            if (photonView.IsMine)
            {
                // Keyed so this can never step on some other system's own multiplier (a sprint ability, a slow
                // debuff), and removed rather than overwritten on respawn. Assigning a raw speed field would be a
                // silent no-op, since PlayerMotor reads this stack: a corpse could still slide around.
                if (alive)
                    playerMotor.RemoveSpeedMultiplier(this);
                else
                    playerMotor.AddSpeedMultiplier(this, 0f);
            }
        }

        // Shooting runs its own Update, so gating input in this class does not stop it.
        if (weaponFiring != null)
            weaponFiring.enabled = alive;

        // The overhead bar's fills already read 0/0 while dead (PlayerHealth.UpdateOverheadBar), but a
        // correct-but-empty bar would float over a corpse for the whole respawn wait on every OTHER client's screen.
        // This method runs on every client, so this is the one place that hides it for a remote copy.
        if (playerHealth != null)
            playerHealth.SetOverheadBarVisible(alive);

        // A dash already in flight would keep moving the body after death and could land it away from the spawn
        // point. AliveChanged is the hook abilities and movers must use to cancel anything in flight; IsAlive is the
        // gate that stops one starting while dead.
        AliveChanged?.Invoke(alive);

        Debug.Log($"[VIS] alive={alive}  owner={photonView.Owner?.NickName}  isMine={photonView.IsMine}");
    }

    /// Reads the current value, for a client that arrived after the change was published.
    void ApplyAliveStateFromProperties()
    {
        if (photonView.Owner == null)
            return;

        if (photonView.Owner.CustomProperties.TryGetValue(AliveKey, out object raw) && raw is bool alive)
            ApplyAliveState(alive);
    }

    public void OnPlayerPropertiesUpdate(Player targetPlayer, Hashtable changedProps)
    {
        // OnEnable registers this callback before Start assigns photonView, so a property update
        // arriving in that window would dereference null.
        if (photonView == null || photonView.Owner == null)
            return;

        if (targetPlayer != photonView.Owner)
            return;

        // The owner already applied this in SetAlive before publishing, so reacting again would
        // just repeat the work and log every visibility change twice for the local player.
        if (photonView.IsMine)
            return;

        if (changedProps.TryGetValue(AliveKey, out object raw) && raw is bool alive)
            ApplyAliveState(alive);
    }

    // Unused IInRoomCallbacks members.
    public void OnPlayerEnteredRoom(Player newPlayer) { }

    /// <summary>An actor whose connection dropped stays in the room as "inactive" for the rejoin window, and
    /// PUN keeps its body. Nobody is left to write its "alive" flag, so every other client hides it and counts it as
    /// not alive right here (PresenceRules). It comes back through the rejoiner's own respawn, which publishes the flag
    /// again. A real leave (not inactive) still destroys the body.</summary>
    public void OnPlayerLeftRoom(Player otherPlayer)
    {
        // AmOwner, not IsMine: PUN hands a dropped player's objects to the master, so IsMine turns TRUE there for a body whose
        // owner is gone - exactly the body this must hide.
        if (photonView == null || photonView.AmOwner || otherPlayer == null || photonView.Owner != otherPlayer)
            return;
        if (PresenceRules.IsPresent(Presence.IsDropped(otherPlayer)))
            return;
        Debug.Log($"[REJOIN] actor {otherPlayer.ActorNumber} dropped - its body is hidden and counts as not alive until it rejoins");
        ApplyAliveState(false);
    }

    public void OnRoomPropertiesUpdate(Hashtable propertiesThatChanged) { }
    public void OnMasterClientSwitched(Player newMasterClient) { }

    // ---- retired master-client elimination bookkeeping -------------------------
    // Elimination and the match phase are recomputed by MatchDirector from replicated state (team rosters, the "alive"
    // Player Property SetAlive publishes, and capital ownership - MatchDirector.MasterRecompute), not tallied on the
    // master's heap, which did not survive a master switch or a second match in the same session. Both RPCs below are
    // kept only because PUN dispatches an RPC by its index into the committed RpcList in PhotonServerSettings.asset:
    // removing or renaming either would mis-dispatch every RPC listed after it, on any client that already shipped.

    [PunRPC]
    public void RPC_HandleRespawnMaster(int teamID, int actorNumber)
    {
        if (!PhotonNetwork.IsMasterClient) return;
        Debug.Log($"[PlayerLifecycle] (Master) RPC_HandleRespawnMaster retired - actor {actorNumber} " +
                  $"team {teamID}; MatchDirector already reacted to this player's own \"alive\" Player Property.");
    }

    [PunRPC]
    public void RPC_HandleDeathMaster(int teamID, int actorNumber)
    {
        if (!PhotonNetwork.IsMasterClient) return;
        Debug.Log($"[PlayerLifecycle] (Master) RPC_HandleDeathMaster retired - actor {actorNumber} " +
                  $"team {teamID}; asking MatchDirector to recompute in case this RPC beats the \"lastStand\" " +
                  "Player Property SetLastStandOut(true) already published across the wire.");
        MatchDirector.Instance?.RequestRecompute();
    }
}
