using System.Collections.Generic;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;
using Overpower.Abilities;
using Overpower.Combat;
using Overpower.Data;
using Overpower.Net;
using Overpower.Weapons;
using Hashtable = ExitGames.Client.Photon.Hashtable;

/// <summary>
/// The items a player carries and the OverPower key (X) that switches them on (cards C1, C2). The owner buys, presses X, runs the window and
/// cooldown, and pushes each item's number into the system that already computes it (speed, fire rate, damage, heat, ultimate charge, status
/// length); the carry and the window's end go out as Player Properties (ItemProperties). Every copy reads them back for the aura and Extra Plating's
/// health bar, and a victim's own client reads its attacker's properties to apply Shield Breaker, Third Strike, Chill Rounds and Deep Wounds to its
/// own hit. Off entirely when GameplayConfig has no item catalogue.
/// </summary>
public class PlayerItems : MonoBehaviourPun
{
    [SerializeField, Tooltip("Match tuning asset: its Item Catalogue holds every item and every number of the OverPower key.")]
    private GameplayConfig gameplayConfig;

    private PlayerHealth playerHealth;
    private PlayerStatusEffects statusEffects;
    private PlayerLifecycle lifecycle;
    private PlayerMotor motor;
    private WeaponFiring weaponFiring;
    private PlayerOverheat overheat;
    private UltimateCharge ultimateCharge;
    private AbilityRunner abilityRunner;
    private PlayerInputRouter input;
    private CombatFeed feed;

    // Owner: the carry and the key. A copy keeps its decoded carry in the same field, refreshed when the property changes.
    private readonly ItemLoadout carry = new ItemLoadout();
    private int decodedCode = int.MinValue;
    private OverPowerKeyState key;
    private float afterburnerLeft;
    private float afterburnerBonus;
    private bool listensForHits;
    private int warnedSecond = -1;
    private float appliedSpeed = 1f;
    private bool lastShown;

    // Victim side: the hits this player takes.
    private readonly HitStreakCounter strikes = new HitStreakCounter();
    /// <summary>Third Strike marks on this player, by the actor who marked them: (extra damage share, Time.time it ends).</summary>
    private readonly Dictionary<int, (float share, float until)> strikeMarks = new Dictionary<int, (float, float)>();
    private readonly DelayedDamageLedger delayed = new DelayedDamageLedger();
    private readonly List<DelayedDue> due = new List<DelayedDue>();

    private static readonly ItemLoadout attackerScratch = new ItemLoadout();
    private System.Func<int, bool> isSold;

    public ItemCatalogue Catalogue => gameplayConfig != null ? gameplayConfig.Items : null;

    /// <summary>This game has items and the X key (the kit version with an item catalogue).</summary>
    public bool ItemsOn => Catalogue != null;

    /// <summary>What this player carries: the owner's own, or what a copy read from the property.</summary>
    public ItemLoadout Carry
    {
        get
        {
            if (!photonView.IsMine)
                RefreshCopyCarry();
            return carry;
        }
    }

    public float CooldownFraction => key != null ? key.CooldownFraction : 0f;
    public float CooldownLeft => key != null ? key.CooldownLeft : 0f;
    public float WindowFraction => key != null ? key.WindowFraction : 0f;
    public float WindowLeft => key != null ? key.WindowLeft : 0f;
    public bool KeyReady => key != null && key.IsReady;
    public bool InEndWarning => key != null && Catalogue != null && key.InEndWarning(Catalogue.EndWarningSeconds);

    /// <summary>Owner: X's window is open right now.</summary>
    public bool WindowOpen => key != null && key.IsOpen;

    /// <summary>The window as every client sees it: the owner's own clock, a copy's published end. Never while dead.</summary>
    public bool WindowShown
    {
        get
        {
            if (!ItemsOn || (lifecycle != null && !lifecycle.IsAlive))
                return false;
            if (photonView.IsMine)
                return WindowOpen;
            Player owner = photonView.Owner;
            return owner != null && owner.CustomProperties != null
                   && owner.CustomProperties.TryGetValue(ItemProperties.WindowKey, out object raw)
                   && ItemProperties.TryDecodeWindow(raw, out int endMs)
                   && ItemProperties.WindowOpen(endMs, PhotonNetwork.ServerTimestamp);
        }
    }

    /// <summary>Extra Plating's health as every client sees it, for the health bars and the top of health.</summary>
    public float PlatingBonus => Value(ItemEffect.Plating);

    /// <summary>Raised on the owner when X opens the window.</summary>
    public event System.Action WindowOpened;
    /// <summary>Raised on the owner when the window ends: "time", "death" or "reset".</summary>
    public event System.Action<string> WindowEnded;
    /// <summary>Raised on the owner when X is refused, with why.</summary>
    public event System.Action<KeyPress> KeyRefused;
    /// <summary>Raised on the owner when an item effect fires off a moment (a takedown, a vent): the item and the number it gave.</summary>
    public event System.Action<ItemEffect, float> EffectFired;

    private void Awake()
    {
        playerHealth = GetComponent<PlayerHealth>();
        statusEffects = GetComponent<PlayerStatusEffects>();
        lifecycle = GetComponent<PlayerLifecycle>();
        motor = GetComponent<PlayerMotor>();
        weaponFiring = GetComponentInChildren<WeaponFiring>(true);
        overheat = GetComponentInChildren<PlayerOverheat>(true);
        ultimateCharge = GetComponent<UltimateCharge>();
        abilityRunner = GetComponent<AbilityRunner>();
        input = GetComponent<PlayerInputRouter>();
        isSold = IsSold;

        ItemCatalogue catalogue = Catalogue;
        key = new OverPowerKeyState(catalogue != null ? catalogue.WindowSeconds : 0f, catalogue != null ? catalogue.CooldownSeconds : 0f);

        // Awake, not Start: PlayerLifecycle's Start can already raise AliveChanged (as PlayerStatusEffects).
        if (lifecycle != null)
            lifecycle.AliveChanged += HandleAliveChanged;
    }

    private void Start()
    {
        if (!ItemsOn)
            return;

        CapsuleCollider body = GetComponent<CapsuleCollider>();
        float feetBelowRoot = body != null ? AbilityVisualGeometry.RootAboveFeet(body.center.y, body.height, transform.lossyScale.y) : 0f;
        OverPowerAuraView.TryCreate(transform, this, photonView, playerHealth != null ? playerHealth.Theme : null, Catalogue, feetBelowRoot);

        if (!photonView.IsMine)
            return;

        if (input != null)
            input.OverPowerPressed += HandleKeyPressed;
        if (overheat != null)
            overheat.Vented += HandleVented;
        feed = CombatFeed.For(photonView.OwnerActorNr);
        feed.Takedown += HandleTakedown;
        if (abilityRunner != null)
            abilityRunner.Cast += HandleAbilityCast;
        // Vampiric Rounds: only the human at this keyboard sees their own hits land (a bot here never carries items).
        if (BodyRole.IsLocalHuman(photonView))
        {
            CombatEvents.LocalWeaponHitSeen += HandleWeaponHitSeen;
            listensForHits = true;
        }

        // A rejoiner keeps what the room kept (less any item since taken out of the shop); anyone else starts with nothing.
        if (photonView.Owner != null && photonView.Owner.HasRejoined)
            carry.DecodeKnown(ItemProperties.ReadItems(photonView.Owner.CustomProperties[ItemProperties.ItemsKey]), isSold);
        else
            carry.Clear();
        Publish(new Hashtable { { ItemProperties.ItemsKey, carry.Encode() }, { ItemProperties.WindowKey, ItemProperties.NoWindow() } });
    }

    private void OnDestroy()
    {
        if (lifecycle != null)
            lifecycle.AliveChanged -= HandleAliveChanged;
        if (input != null)
            input.OverPowerPressed -= HandleKeyPressed;
        if (overheat != null)
            overheat.Vented -= HandleVented;
        if (feed != null)
            feed.Takedown -= HandleTakedown;
        if (abilityRunner != null)
            abilityRunner.Cast -= HandleAbilityCast;
        if (listensForHits)
            CombatEvents.LocalWeaponHitSeen -= HandleWeaponHitSeen;
    }

    private void Update()
    {
        ItemCatalogue catalogue = Catalogue;
        if (catalogue == null)
            return;

        bool shown = WindowShown;
        if (shown && !lastShown && !photonView.IsMine)
            PlayAt(catalogue.StartSound);
        lastShown = shown;
        if (playerHealth != null)
            playerHealth.SetPlatingBonus(PlatingBonus);

        if (!photonView.IsMine)
            return;

        bool alive = lifecycle == null || lifecycle.IsAlive;
        key.Retune(catalogue.WindowSeconds, catalogue.CooldownSeconds);
        if (key.Tick(Time.deltaTime, alive, catalogue.CooldownRunsWhileDead))
            EndWindow("time");
        TickEndWarning(catalogue);

        afterburnerLeft = Mathf.Max(0f, afterburnerLeft - Time.deltaTime);
        PushEffects();
        TickDelayed();
    }

    // ---- the key --------------------------------------------------------------------------------------

    private void HandleKeyPressed() => PressKey();

    /// <summary>Owner: X. Opens the window if the key allows it, else says why. Public so a check can press it by code.</summary>
    public KeyPress PressKey()
    {
        ItemCatalogue catalogue = Catalogue;
        if (!photonView.IsMine || catalogue == null)
            return KeyPress.NoItems;

        KeyPress result = key.TryPress(lifecycle == null || lifecycle.IsAlive, statusEffects != null && statusEffects.IsStunned,
                                       carry.Count > 0, catalogue.StunBlocksKey, catalogue.NeedsAnItem);
        if (result != KeyPress.Opened)
        {
            KeyRefused?.Invoke(result);
            return result;
        }

        warnedSecond = -1;
        int endMs = unchecked(PhotonNetwork.ServerTimestamp + Mathf.RoundToInt(key.WindowLeft * 1000f));
        Publish(new Hashtable { { ItemProperties.WindowKey, ItemProperties.EncodeWindow(endMs) } });
        PlayAt(catalogue.StartSound);
        PushEffects();
        Debug.Log($"[OPKEY] actor={photonView.OwnerActorNr} window opened for {key.WindowLeft:0.#} s with {carry.Count} item(s)");
        WindowOpened?.Invoke();
        return result;
    }

    private void EndWindow(string reason)
    {
        Publish(new Hashtable { { ItemProperties.WindowKey, ItemProperties.NoWindow() } });
        if (reason != "reset" && Catalogue != null)
            PlayAt(Catalogue.EndSound);
        PushEffects();
        Debug.Log($"[OPKEY] actor={photonView.OwnerActorNr} window ended ({reason})");
        WindowEnded?.Invoke(reason);
    }

    private void TickEndWarning(ItemCatalogue catalogue)
    {
        if (!key.InEndWarning(catalogue.EndWarningSeconds))
            return;
        int second = Mathf.CeilToInt(key.WindowLeft);
        if (second == warnedSecond)
            return;
        warnedSecond = second;
        PlayAt(catalogue.WarningSound);
    }

    /// <summary>The fresh start at go-live (and every Dominion break's): the key ready if the catalogue says so, no window, nothing stored
    /// from the last fight. keepItems is a Dominion break's: the carry stays, its picks add up over the match. Owner only.</summary>
    public void ResetForMatchStart(bool keepItems)
    {
        if (!photonView.IsMine)
            return;
        if (!keepItems)
            carry.Clear();
        ResetFight();
        Publish(new Hashtable { { ItemProperties.ItemsKey, carry.Encode() } });
    }

    /// <summary>A Dominion round starts (sudden death too): the key ready again, no window carried in. Owner only.</summary>
    public void ResetForRoundStart()
    {
        if (!photonView.IsMine)
            return;
        ResetFight();
    }

    private void ResetFight()
    {
        bool wasOpen = key.EndWindow();
        if (Catalogue != null && Catalogue.ReadyAtRoundStart)
            key.MakeReady();
        afterburnerLeft = 0f;
        delayed.Clear();
        strikes.Clear();
        strikeMarks.Clear();
        if (wasOpen)
            EndWindow("reset");
        else
            Publish(new Hashtable { { ItemProperties.WindowKey, ItemProperties.NoWindow() } });
        PushEffects();
    }

    private void HandleAliveChanged(bool alive)
    {
        if (alive || !photonView.IsMine)
            return;
        delayed.Clear();
        strikes.Clear();
        strikeMarks.Clear();
        afterburnerLeft = 0f;
        if (Catalogue != null && Catalogue.DeathEndsWindow && key.EndWindow())
            EndWindow("death");
    }

    // ---- buying ---------------------------------------------------------------------------------------

    /// <summary>What buying this item now would be (a new item, its next level, or why not).</summary>
    public ItemBuy CheckBuy(int id) => Catalogue != null && Catalogue.Resolve(id) != null ? carry.Check(id, Catalogue.MaxCarried) : ItemBuy.NotAnItem;

    /// <summary>Owner: adds the item or its next level and tells everyone. The shop has already charged for it. Returns the level reached, 0 if
    /// nothing changed.</summary>
    public int Buy(int id)
    {
        if (!photonView.IsMine || Catalogue == null || Catalogue.Resolve(id) == null || !carry.Buy(id, Catalogue.MaxCarried))
            return 0;
        Publish(new Hashtable { { ItemProperties.ItemsKey, carry.Encode() } });
        PushEffects();
        Debug.Log($"[ITEM] actor={photonView.OwnerActorNr} bought {Catalogue.Resolve(id).DisplayName} level {carry.LevelOf(id)}");
        return carry.LevelOf(id);
    }

    // ---- numbers --------------------------------------------------------------------------------------

    /// <summary>An item's number for this player right now, 0 when not carried (see ItemRules.Value).</summary>
    public float Value(ItemEffect effect)
    {
        ItemCatalogue catalogue = Catalogue;
        ItemDefinition item = catalogue != null ? catalogue.Resolve(effect) : null;
        if (item == null)
            return 0f;
        return ItemRules.Value(item.LevelValues, Carry.LevelOf(item.Id), WindowShown, catalogue.PermanentShare, item.PermanentValue);
    }

    private float BaseMaxHeat => gameplayConfig != null ? gameplayConfig.OverheatMax : 100f;

    /// <summary>Owner: hands every item's number to the system that already computes with it, each frame (cheap setters).</summary>
    private void PushEffects()
    {
        float speed = ItemRules.MoveSpeedMultiplier(Value(ItemEffect.Runner));
        if (motor != null && !Mathf.Approximately(speed, appliedSpeed))
        {
            appliedSpeed = speed;
            if (speed > 1f)
                motor.AddSpeedMultiplier(this, speed);
            else
                motor.RemoveSpeedMultiplier(this);
        }
        if (weaponFiring != null)
            weaponFiring.SetItemMultipliers(ItemRules.DamageMultiplier(Value(ItemEffect.HollowPoints)),
                ItemRules.FireRateMultiplier(Value(ItemEffect.Overclock), afterburnerLeft > 0f ? afterburnerBonus : 0f));
        if (overheat != null)
        {
            overheat.HeatGainMultiplier = ItemRules.HeatMultiplier(Value(ItemEffect.Coolant));
            overheat.SetMaxHeat(ItemRules.HeatMax(BaseMaxHeat, Value(ItemEffect.ExtraExhaust)));
        }
        if (ultimateCharge != null)
            ultimateCharge.RateMultiplier = ItemRules.ChargeRateMultiplier(Value(ItemEffect.Battery));
        if (statusEffects != null)
            statusEffects.HarmfulDurationMultiplier = ItemRules.StatusLengthMultiplier(Value(ItemEffect.Tenacity));
    }

    /// <summary>Momentum and Scavenger: a kill or an assist while they work.</summary>
    private void HandleTakedown(bool isKill)
    {
        float momentum = Value(ItemEffect.Momentum);
        if (momentum > 0f && abilityRunner != null)
        {
            abilityRunner.CutRunningCooldowns(ItemRules.CooldownCut(momentum));
            EffectFired?.Invoke(ItemEffect.Momentum, momentum);
        }
        float scavenger = Value(ItemEffect.Scavenger);
        if (scavenger > 0f && playerHealth != null)
        {
            playerHealth.RestoreArmourShare(scavenger);
            EffectFired?.Invoke(ItemEffect.Scavenger, scavenger);
        }
    }

    /// <summary>Clean Vent: a hit Vent while it works (the window, or all match at level 3) empties the item's share of the heat at once.</summary>
    private void HandleVented(VentResult result)
    {
        if (result != VentResult.Hit || overheat == null)
            return;
        float share = Mathf.Clamp01(Value(ItemEffect.CleanVent));
        if (share <= 0f)
            return;
        if (share >= 1f)
            overheat.Clear();
        else
            overheat.Refund(overheat.Heat * share);
        EffectFired?.Invoke(ItemEffect.CleanVent, share);
    }

    /// <summary>Afterburner: a fresh cast of the Shift ability while it works makes the weapon fire faster for the item's seconds; the burst
    /// taken at the cast lasts its seconds even past the window's end.</summary>
    private void HandleAbilityCast(AbilitySlot slot, int abilityId)
    {
        float bonus = Value(ItemEffect.Afterburner);
        if (!ItemRules.AfterburnerTriggers(slot == AbilitySlot.Mobility, bonus))
            return;
        ItemDefinition item = Catalogue != null ? Catalogue.Resolve(ItemEffect.Afterburner) : null;
        if (item == null)
            return;
        afterburnerBonus = bonus;
        afterburnerLeft = item.Seconds;
        PushEffects();
        EffectFired?.Invoke(ItemEffect.Afterburner, bonus);
    }

    /// <summary>Vampiric Rounds: this player's weapon hit landed on an enemy on this screen; heal the item's share through the usual heal
    /// (Deep Wounds on this player cuts it, never past the top of health).</summary>
    private void HandleWeaponHitSeen(float damage, float targetLeft)
    {
        float share = Value(ItemEffect.VampiricRounds);
        if (share <= 0f || playerHealth == null)
            return;
        float healed = playerHealth.Heal(ItemRules.LifestealHeal(damage, targetLeft, share));
        if (healed > 0f)
            EffectFired?.Invoke(ItemEffect.VampiricRounds, healed);
    }

    // ---- victim side: the hits this player takes ----------------------------------------------------

    /// <summary>An attacker's item number on a hit this client resolves, from the attacker's own properties (their carry and window).</summary>
    public float AttackerValue(Player attacker, ItemEffect effect)
    {
        ItemCatalogue catalogue = Catalogue;
        ItemDefinition item = catalogue != null ? catalogue.Resolve(effect) : null;
        if (item == null || attacker == null || attacker.CustomProperties == null)
            return 0f;
        int code = ItemProperties.ReadItems(attacker.CustomProperties[ItemProperties.ItemsKey]);
        if (code == 0)
            return 0f;
        attackerScratch.DecodeKnown(code, isSold);
        int level = attackerScratch.LevelOf(item.Id);
        if (level <= 0)
            return 0f;
        bool open = ItemProperties.TryDecodeWindow(attacker.CustomProperties[ItemProperties.WindowKey], out int endMs)
                    && ItemProperties.WindowOpen(endMs, PhotonNetwork.ServerTimestamp);
        return ItemRules.Value(item.LevelValues, level, open, catalogue.PermanentShare, item.PermanentValue);
    }

    /// <summary>Shield Breaker: how much harder this attacker's hit lands on this player's armour.</summary>
    public float ArmourMultiplierFrom(Player attacker) => ItemRules.ArmourDamageMultiplier(AttackerValue(attacker, ItemEffect.ArmourBreaker));

    /// <summary>Pain Inhibitors: stores this player's share of a hit to be paid over the item's seconds and returns it (the caller lands the rest now).</summary>
    public float StoreDelayed(in DamageInfo info)
    {
        float share = ItemRules.StoredShare(Value(ItemEffect.Delay));
        ItemDefinition item = Catalogue != null ? Catalogue.Resolve(ItemEffect.Delay) : null;
        if (share <= 0f || item == null || info.Amount <= 0f)
            return 0f;
        float stored = info.Amount * share;
        delayed.Add(stored, item.Seconds, info.SourceActorNumber, info.SourceTeamId);
        return stored;
    }

    /// <summary>Third Strike, Chill Rounds and Deep Wounds: what the attacker's items put on this player after a hit lands. Owner of the victim.</summary>
    public void AfterLandedHit(in DamageInfo info, Player attacker)
    {
        if (statusEffects == null || attacker == null)
            return;

        ItemCatalogue catalogue = Catalogue;
        float wound = AttackerValue(attacker, ItemEffect.Wound);
        if (wound > 0f)
            statusEffects.Apply(new StatusEffectSpec { kind = StatusKind.Wound, duration = SecondsOf(catalogue, ItemEffect.Wound), magnitude = wound, abilityId = -1 },
                                info.SourceActorNumber);

        if (!ItemRules.IsWeaponHit(info.WeaponId, info.AbilityId, info.Source))
            return;

        float chill = AttackerValue(attacker, ItemEffect.ChillRounds);
        if (chill > 0f)
            statusEffects.Apply(new StatusEffectSpec { kind = StatusKind.ChillSlow, duration = SecondsOf(catalogue, ItemEffect.ChillRounds), magnitude = chill, abilityId = -1 },
                                info.SourceActorNumber);

        float strike = AttackerValue(attacker, ItemEffect.ThirdStrike);
        ItemDefinition strikeItem = catalogue != null ? catalogue.Resolve(ItemEffect.ThirdStrike) : null;
        if (strike > 0f && strikeItem != null)
        {
            if (strikes.Count(info.SourceActorNumber, strikeItem.EveryHits))
            {
                strikeMarks[info.SourceActorNumber] = (strike, Time.time + strikeItem.Seconds);
                EffectFired?.Invoke(ItemEffect.ThirdStrike, strike);
            }
        }
    }

    /// <summary>Third Strike: how much harder this attacker's hits land on this player while their mark lasts (1 = no mark).</summary>
    public float StrikeMultiplierFrom(int attackerActor)
    {
        if (!strikeMarks.TryGetValue(attackerActor, out var mark))
            return 1f;
        if (Time.time >= mark.until)
        {
            strikeMarks.Remove(attackerActor);
            return 1f;
        }
        return ItemRules.VulnerableMultiplier(mark.share);
    }

    private static float SecondsOf(ItemCatalogue catalogue, ItemEffect effect)
    {
        ItemDefinition item = catalogue != null ? catalogue.Resolve(effect) : null;
        return item != null ? item.Seconds : 0f;
    }

    /// <summary>Damage still stored by Pain Inhibitors, for checks.</summary>
    public float DelayedPending => delayed.Pending;

    private void TickDelayed()
    {
        if (delayed.Count == 0 || playerHealth == null)
            return;
        due.Clear();
        delayed.Tick(Time.deltaTime, due);
        foreach (DelayedDue piece in due)
            playerHealth.ApplyDelayedDamage(piece.Amount, piece.Actor, piece.Team);
    }

    // ---- helpers ---------------------------------------------------------------------------------------

    private void Publish(Hashtable props)
    {
        if (PhotonNetwork.InRoom && photonView.Owner != null)
            PlayerProps.Set(photonView.Owner, props);
    }

    private void PlayAt(AudioClip clip)
    {
        if (clip != null && AudioManager.Instance != null)
            AudioManager.Instance.Play3D(clip, transform.position);
    }

    /// <summary>A copy decodes the owner's carry again only when the property changed.</summary>
    private void RefreshCopyCarry()
    {
        Player owner = photonView.Owner;
        int code = owner != null && owner.CustomProperties != null ? ItemProperties.ReadItems(owner.CustomProperties[ItemProperties.ItemsKey]) : 0;
        if (code == decodedCode)
            return;
        decodedCode = code;
        carry.DecodeKnown(code, isSold);
    }

    /// <summary>An item number the catalogue still sells: a carry written before an item left the shop (an old room) skips it.</summary>
    private bool IsSold(int id) => Catalogue != null && Catalogue.Resolve(id) != null;
}
