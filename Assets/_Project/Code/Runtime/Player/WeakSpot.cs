using System;
using Photon.Pun;
using UnityEngine;
using Overpower.Abilities;
using Overpower.Combat;
using Overpower.Dominion;
using Overpower.Match;
using Overpower.Net;
using Overpower.UI;

/// <summary>
/// The weak spot Charlie's missile opened on this player (or practice dummy), on every client's copy: which side it faces in the world, whose it is
/// and until when. One at a time; a new one replaces it. PlayerHealth asks Takes for every hit. It outlives Charlie, and goes with the marked
/// player's death, a new round or the match going live. Opened by the missile's own message, so nothing here crosses the wire.
/// </summary>
[DisallowMultipleComponent]
public sealed class WeakSpot : MonoBehaviour
{
    private const float CueGapSeconds = 0.12f; // a shotgun's pellets land together: one tick

    private float endsAt = float.NegativeInfinity;
    private float degrees, bonus;
    private UiTheme theme;
    private Action bonusTaken;
    private WeakSpotView view;
    private PhotonView body;
    private PlayerLifecycle lifecycle;
    private DominionStage openedIn;
    private bool openedLive;
    private float cueAt = float.NegativeInfinity;

    /// <summary>The bearing from this player toward the side the missile came from (WeakSpotRule.Bearing).</summary>
    public float Side { get; private set; }
    public int OpenerActor { get; private set; } = -1;
    public int OpenerTeam { get; private set; } = -1;
    public bool IsOpen => Time.time < endsAt;
    public float SecondsLeft => Mathf.Max(0f, endsAt - Time.time);

    public static WeakSpot Ensure(GameObject body) => body.TryGetComponent(out WeakSpot spot) ? spot : body.AddComponent<WeakSpot>();

    private void Awake()
    {
        body = GetComponent<PhotonView>();
        lifecycle = GetComponent<PlayerLifecycle>();
        if (lifecycle != null)
            lifecycle.AliveChanged += HandleAliveChanged;
        enabled = false;
    }

    private void OnDestroy()
    {
        if (lifecycle != null)
            lifecycle.AliveChanged -= HandleAliveChanged;
        Close(); // the zone on the floor is not under this object
    }

    private void HandleAliveChanged(bool alive)
    {
        if (!alive)
            Close();
    }

    public void Open(float side, float zoneDegrees, float bonusShare, float seconds, int openerActor, int openerTeam, UiTheme openerTheme, int abilityId,
                     Action onBonus)
    {
        Close();
        if (seconds <= 0f)
            return;
        Side = side;
        degrees = zoneDegrees;
        bonus = bonusShare;
        endsAt = Time.time + seconds;
        OpenerActor = openerActor;
        OpenerTeam = openerTeam;
        theme = openerTheme;
        bonusTaken = onBonus;
        openedIn = StageNow();
        openedLive = LiveNow();
        view = WeakSpotView.Begin(theme, abilityId, openerTeam, transform, body, side, zoneDegrees, endsAt);
        enabled = true;
    }

    public void Close()
    {
        endsAt = float.NegativeInfinity;
        bonusTaken = null;
        enabled = false;
        if (view != null)
            view.End();
        view = null;
    }

    private static DominionStage StageNow() => DominionDirector.Instance != null ? DominionDirector.Instance.Stage : DominionStage.None;
    private static bool LiveNow() => MatchDirector.Instance != null && MatchDirector.Instance.IsLive;

    private void Update()
    {
        // A round start heals and moves this player through its own client only; every copy sees the stage change.
        if (!IsOpen || StageNow() != openedIn || LiveNow() != openedLive)
            Close();
    }

    /// <summary>True when this hit came in through the open zone from the opener's team's guns: the same answer on every client.</summary>
    public bool Takes(in DamageInfo info) =>
        WeakSpotRule.Counts(IsOpen, ItemRules.IsWeaponHit(info.WeaponId, info.AbilityId, info.Source), info.ShotDirection, Side, degrees,
                            OpenerActor, OpenerTeam, info.SourceActorNumber, info.SourceTeamId);

    public float Boosted(float amount) => WeakSpotRule.Boosted(amount, bonus);

    /// <summary>Every client, for a hit that Takes: the zone flashes; the shooter and the player hit also hear it, and the shooter's number wears the
    /// weak spot's colour.</summary>
    public void ShowBonusHit(int shooterActor)
    {
        bonusTaken?.Invoke();
        if (view != null)
            view.Flash();
        bool mine = PhotonNetwork.LocalPlayer != null && shooterActor == PhotonNetwork.LocalPlayer.ActorNumber;
        if (mine)
            CombatEvents.RaiseWeakSpotSeen(transform);
        if ((!mine && !BodyRole.IsLocalHuman(body)) || Time.time - cueAt < CueGapSeconds)
            return;
        cueAt = Time.time;
        PhotonView heardBy = mine ? PlayerLookup.GetPhotonViewFor(shooterActor) : body;
        PlayCue(heardBy != null ? heardBy.transform.position : transform.position);
    }

    private void PlayCue(Vector3 at)
    {
        AudioClip clip = theme != null && theme.arenaLook != null ? theme.arenaLook.weakSpotHitSound : null;
        if (clip == null || AudioManager.Instance == null || AudioManager.Instance.AudioPrefab == null)
            return;
        AudioSource source = Instantiate(AudioManager.Instance.AudioPrefab, at, Quaternion.identity).GetComponent<AudioSource>();
        source.clip = clip;
        source.pitch = theme.arenaLook.weakSpotHitPitch;
        source.Play();
        Destroy(source.gameObject, clip.length / Mathf.Max(0.1f, source.pitch));
    }
}
