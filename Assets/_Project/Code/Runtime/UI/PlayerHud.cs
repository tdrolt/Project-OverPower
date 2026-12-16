using System.Collections.Generic;
using System.Globalization;
using Photon.Pun;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Overpower.Abilities;
using Overpower.Combat;
using Overpower.Data;
using Overpower.Match;
using Overpower.Net;
using Overpower.Weapons;

namespace Overpower.UI
{
    /// <summary>
    /// The local player's own on-screen HUD: health, armor and overheat bars, the weapon slot and the three ability
    /// slots. Built in code like TestRangePanel (every listener sits on its control's line, so nothing is wired to the
    /// wrong button). SCREEN SPACE, OWNER ONLY (created when BodyRole.IsLocalHuman), unlike HealthBarCanvas, the world-space
    /// bar everyone sees. Polls every value in LateUpdate, so it reads this frame's final state, rather than subscribing
    /// per bar; writes are guarded by change checks so an unmoving bar allocates nothing. The exception is
    /// overheatFill.color, written every frame while warning (to pulse); Graphic.color no-ops when set to its own value.
    /// </summary>
    public partial class PlayerHud : MonoBehaviourPun
    {
        [Header("Config")]
        [SerializeField, Tooltip("Match tuning asset. Read LIVE every frame for the overheat warning " +
                 "threshold and max health - never cached at spawn - so retuning either number in " +
                 "Play Mode moves the HUD immediately instead of waiting for this player's next life. " +
                 "This is the same asset PlayerHealth and PlayerOverheat already read; the HUD holds " +
                 "its own reference only because it draws on its own schedule (LateUpdate).")]
        private GameplayConfig gameplayConfig;

        [SerializeField, Tooltip("Colours, text sizes and the bar sprite for this HUD.")]
        private UiTheme theme;

        // One Material shared by every TextMeshProUGUI this HUD builds, instead of each auto-instantiating its own the
        // moment its outline is touched (see AddLabel).
        private Material hudTextMaterial;

        // ---- component refs, read off this same player root --------------------------------------

        private PlayerHealth playerHealth;
        private PlayerOverheat playerOverheat;
        private PlayerStatusEffects statusEffects;
        private WeaponFiring weaponFiring;
        private AbilityRunner abilityRunner;
        private UltimateCharge ultimateCharge;
        private GoldWallet goldWallet;
        private OverPowerBuff overPowerBuff;

        // ---- built UI: bars ------------------------------------------------------------------------

        private Image healthFill;
        private Image overheatFill;
        private RectTransform overheatTickRect; // Repositioned live (UpdateOverheat).
        private Image ventBandImage; // The Vent window band, repositioned/recoloured live (UpdateVentBand).
        private VentPromptView ventPrompt;
        private Image armorFill;
        private RectTransform armorTrackRect; // The drawn armour track; off while the player can hold no armour.
        private BarDividers healthLines;
        private BarDividers armorLines;
        private TextMeshProUGUI healthNumber;
        private TextMeshProUGUI armorNumber;

        // The yellow immunity look is a FRAME round each bar (four thin edge Images), not a recolour and not a translucent
        // overlay (a wash over blue read grey, see UiTheme.immuneBarColor). One frame each: the HUD's health and armor bars
        // are two separate tracks (the overhead bar draws shield over health in the SAME rect). Both start inactive.
        private ImmuneFrame healthImmuneFrame;
        private ImmuneFrame armorImmuneFrame;
        private bool lastImmuneLook;

        // ---- built UI: damage numbers ---------------------------------------------------------------

        // The mark diamond shares this overlay canvas/rect; no other reference to its canvas is held past BuildUi.
        private RectTransform hitFeedbackCanvasRect;
        private GameObject silencedBanner;
        private TextMeshProUGUI goldText; // "Gold 1234" over "+7.7/s", bottom-right (BuildGoldCorner).

        // The transient toast: one pre-built label toggled on/off (BuildToast/UpdateToast), so a toast never allocates UI,
        // used by every ShowToast(string) caller (bounty, respawn tier...).
        // toastGo is the toast's OWN root, what SetActive toggles - NOT toastText.gameObject, its child: toggling the
        // child while the parent is inactive is a no-op (the toast silently never showed).
        private GameObject toastGo;
        private TextMeshProUGUI toastText;
        // Time.unscaledTime the toast should hide by; < 0 means "not currently showing". Unscaled so a debug
        // Time.timeScale change cannot freeze a stale toast on screen.
        private float toastHideAtTime = -1f;

        // A PERSISTENT label (the toast hides on a timer): shown for as long as the buff is armed or active.
        private TextMeshProUGUI overPowerLabel;

        // ---- built UI: slots -----------------------------------------------------------------------

        /// <summary>The yellow "shield immunity" look for ONE HUD bar (a wash could never read yellow over the blue shield
        /// fill, see UiTheme.immuneBarColor). `edges` reuses SlotFrame (BuildFrameStrip) and `wash` is the optional faint
        /// reinforcement UNDER them (Immune Bar Wash Alpha; 0 = frame only). Both live under one root so
        /// UpdateHealthAndArmor shows/hides the whole look with a single SetActive.</summary>
        private sealed class ImmuneFrame
        {
            public readonly GameObject root;
            private readonly SlotFrame edges;
            private readonly Image wash;

            public ImmuneFrame(GameObject root, SlotFrame edges, Image wash)
            {
                this.root = root;
                this.edges = edges;
                this.wash = wash;
            }

            /// <summary>frameColor keeps ITS OWN alpha (Immune Bar Colour); washAlpha overrides the wash's alpha
            /// independently, so the two never fight over one shared alpha.</summary>
            public void Apply(Color frameColor, float washAlpha)
            {
                edges.color = frameColor;
                Color washColor = frameColor;
                washColor.a = washAlpha;
                wash.color = washColor;
            }

            public void SetShown(bool shown) => root.SetActive(shown);
        }

        private float blockWidth; // the bars' width: the slot row's, HudLayout.SlotRowWidth
        private HudTeammateCards teammateCards;
        private PlayerTeam ownTeam;
        private bool pickerShown;
        private Image pickerTimer;
        private HudSlotWidget dialUi;

        private HudSlotWidget weaponSlotUi;
        private readonly HudSlotWidget[] abilitySlotUi = new HudSlotWidget[3];

        // Index order for abilitySlotUi and every "lastXxx" array below; Primary (the weapon) is separate, no runner slot.
        private static readonly (AbilitySlot slot, KeyIconKind key)[] AbilitySlotOrder =
        {
            (AbilitySlot.Attachment, KeyIconKind.MouseRight),
            (AbilitySlot.Ultimate, KeyIconKind.Space),
            (AbilitySlot.Mobility, KeyIconKind.Shift),
        };

        // ---- change-detection caches: why LateUpdate never allocates ----

        private float lastHealthFraction = -1f;
        private float lastArmorFraction = -1f;
        private int lastHealthShown = -1, lastHealthMaxShown = -1;
        private int lastArmorShown = -1, lastArmorMaxShown = -1;
        private float lastOverheatFraction = -1f;
        private float lastWarningThreshold01 = -1f;
        private bool lastSilenced;
        private VentOutcome lastVentOutcome = VentOutcome.None; // Detects the instant a Hit lands (UpdateVentBand).
        private float ventHitFlashHideAtTime = -1f; // Time.unscaledTime the hit flash should hide by.
        private bool lastWeaponBlocked;
        private WeaponDefinition lastWeaponDef;
        private readonly int[] lastCharges = { -1, -1, -1 };
        private readonly bool[] lastLocked = new bool[3];
        private readonly int[] lastMaxCharges = { -1, -1, -1 };
        private readonly float[] lastRecharge = { -1f, -1f, -1f };
        private readonly bool[] lastActive = { false, false, false };
        private readonly CastBlock[] lastBlock = { (CastBlock)(-1), (CastBlock)(-1), (CastBlock)(-1) };
        private float lastUltimateCharge = -1f;
        private bool lastUltimateReady;
        private bool lastUltimateRecast;
        private bool lastUltimateNone;
        private int lastGoldBalance = int.MinValue;
        private double lastGoldIncome = double.MinValue;
        private bool lastOverPowerShown;
        private bool lastOverPowerActive;
        private GameObject statusRoot;
        private TextMeshProUGUI statusText;
        private Image statusFill;
        private StatusLabel lastStatusLabel = (StatusLabel)(-1);
        private TextMeshProUGUI seenText;
        private float lastSeenAlpha = -1f;
        private float lastStatusFill = -1f;

        /// <summary>The local player's HUD, or null before it is built.</summary>
        public static PlayerHud Local { get; private set; }

        private RectTransform panelRect;
        /// <summary>The bars-and-slots panel itself (the death card keeps clear of it); null while the HUD is not built.</summary>
        public RectTransform PanelRect => panelRect;
        /// <summary>The top-centre toast's root (the death card keeps clear of it while it shows); null while the HUD is not built.</summary>
        public RectTransform ToastRect => toastGo != null ? (RectTransform)toastGo.transform : null;
        private static readonly Vector3[] cornerBuffer = new Vector3[4];

        /// <summary>The bars-and-slots panel in screen pixels (the HUD canvas is screen space overlay). False while the HUD is not built.</summary>
        public bool TryGetScreenRect(out Rect screenRect)
        {
            screenRect = default;
            if (panelRect == null) return false;
            panelRect.GetWorldCorners(cornerBuffer);
            screenRect = Rect.MinMaxRect(cornerBuffer[0].x, cornerBuffer[0].y, cornerBuffer[2].x, cornerBuffer[2].y);
            return true;
        }

        private void Awake()
        {
            // Every remote copy, and every bot body the host controls, stays permanently dormant.
            if (!BodyRole.IsLocalHuman(photonView))
            {
                enabled = false;
                return;
            }

            // A missing theme or bar sprite must not NRE through BuildUi. A theme with no sprite makes every Filled Image
            // draw full width regardless of fillAmount, so refusing to build with one is the point.
            if (theme == null)
            {
                Debug.LogError($"[PlayerHud] {name}: UiTheme is not assigned - the HUD cannot be built.");
                enabled = false;
                return;
            }
            if (theme.barSprite == null)
            {
                Debug.LogError($"[PlayerHud] {name}: UiTheme has no Bar Sprite - every filled bar would draw full width regardless of fillAmount, so the HUD is not built.");
                enabled = false;
                return;
            }

            playerHealth = GetComponent<PlayerHealth>();
            playerOverheat = GetComponent<PlayerOverheat>();
            statusEffects = GetComponent<PlayerStatusEffects>();
            weaponFiring = GetComponent<WeaponFiring>();
            abilityRunner = GetComponent<AbilityRunner>();
            ultimateCharge = GetComponent<UltimateCharge>();
            goldWallet = GetComponent<GoldWallet>();
            overPowerBuff = GetComponent<OverPowerBuff>();
            items = GetComponent<PlayerItems>();

            if (gameplayConfig == null)
                Debug.LogError($"[PlayerHud] {name}: GameplayConfig is not assigned - the overheat warning threshold and max health fall back to hardcoded numbers.");
            if (playerHealth == null || playerOverheat == null || statusEffects == null || weaponFiring == null || abilityRunner == null)
                Debug.LogError($"[PlayerHud] {name}: missing PlayerHealth/PlayerOverheat/PlayerStatusEffects/WeaponFiring/AbilityRunner on this player - the HUD cannot bind to it.");
            if (ultimateCharge == null)
                Debug.LogError($"[PlayerHud] {name}: no UltimateCharge on this player - the Ultimate slot's charge meter will read as always empty.");
            if (goldWallet == null)
                Debug.LogError($"[PlayerHud] {name}: no GoldWallet on this player - the gold readout will read as always 0.");
            if (overPowerBuff == null)
                Debug.LogWarning($"[PlayerHud] {name}: no OverPowerBuff on this player - the OVERPOWER HUD label will never show (Task 2.6 is cuttable, so this is a warning, not an error).");

            BuildUi();
            Local = this;

            if (abilityRunner != null)
                abilityRunner.SlotChanged += HandleSlotChanged;
            if (goldWallet != null)
                goldWallet.BountyReceived += HandleBountyReceived;

            RefreshWeaponSlotContent();
            for (int i = 0; i < AbilitySlotOrder.Length; i++)
                RefreshAbilitySlotContent(i);
        }

        private void OnDestroy()
        {
            if (Local == this) Local = null;
            if (abilityRunner != null)
                abilityRunner.SlotChanged -= HandleSlotChanged;
            if (goldWallet != null)
                goldWallet.BountyReceived -= HandleBountyReceived;

            // The one Material ApplyOutline clones for every HUD text; nothing else references it, so nothing else frees it.
            if (hudTextMaterial != null)
                Destroy(hudTextMaterial);
        }

        private void HandleSlotChanged(AbilitySlot slot)
        {
            for (int i = 0; i < AbilitySlotOrder.Length; i++)
            {
                if (AbilitySlotOrder[i].slot == slot)
                    RefreshAbilitySlotContent(i);
            }
        }

        private void LateUpdate()
        {
            UpdateGold();
            UpdateToast();
            UpdateOverPower();
            UpdateStatusLabel();
            UpdateSeenMark();
            UpdateHealthAndArmor();
            UpdateOverheat();
            UpdateWeaponSlot();
            UpdatePicker();
            UpdateAbilitySlots();
            UpdateOverPowerKey();
            UpdateTeammates();
        }

        // ============================================================================================
        // OverPower (GDD p.20)
        // ============================================================================================

        /// <summary>Shows theme.overPowerActiveText while the buff is active, the fainter overPowerArmedText while only
        /// armed, and hides the label otherwise; text and colour both differ so a glance tells the states apart.
        /// The text/colour write is not gated on "active changed" alone: justShown forces it on the first shown frame,
        /// or a hidden -> armed label (active still false) would show blank.</summary>
        private void UpdateOverPower()
        {
            if (overPowerBuff == null)
                return;

            bool active = overPowerBuff.IsActive;
            bool armed = overPowerBuff.IsArmed;
            bool shown = active || armed;

            bool justShown = shown && !lastOverPowerShown;
            if (shown != lastOverPowerShown)
            {
                overPowerLabel.gameObject.SetActive(shown);
                lastOverPowerShown = shown;
            }
            if (!shown)
                return;

            if (active != lastOverPowerActive || justShown)
            {
                overPowerLabel.text = active ? theme.overPowerActiveText : theme.overPowerArmedText;
                overPowerLabel.color = active ? theme.overPowerActiveColor : theme.overPowerArmedColor;
                lastOverPowerActive = active;
            }
        }

        // ============================================================================================
        // Toast
        // ============================================================================================

        /// <summary>GoldWallet.BountyReceived handler: shows "Bounty +900" through the shared toast label. The text is set
        /// once, on the trigger frame; UpdateToast only toggles the active flag, so a bounty allocates one string.</summary>
        private void HandleBountyReceived(int amount) =>
            ShowToast($"Bounty +{amount.ToString(CultureInfo.InvariantCulture)}", theme.bountyToastColor);

        /// <summary>Shows <paramref name="text"/> in the HUD's one transient toast label for bountyToastDurationSeconds
        /// (UiTheme; the name predates the toast serving other callers), unscaled. There is only ONE label: calling this
        /// while a toast shows replaces its text and restarts the duration, it does not queue.</summary>
        public void ShowToast(string text) => ShowToast(text, theme.toastColor);

        /// <summary>As ShowToast(text), in a colour of its own (the bounty's is the credits' colour).</summary>
        public void ShowToast(string text, Color colour)
        {
            toastText.color = colour;
            toastText.text = text;
            toastGo.SetActive(true);
            toastHideAtTime = Time.unscaledTime + theme.bountyToastDurationSeconds;
        }

        /// <summary>The "Two teams left" banner for every surviving player the instant three teams narrow to two. The
        /// same toast label; MatchDirector calls this rather than ShowToast because it is added at runtime with no
        /// Inspector to hold a UiTheme, and the theme stays private to this HUD.</summary>
        public void ShowTwoTeamsLeftBanner() => ShowToast(theme.twoTeamsLeftBannerText);

        /// <summary>The toast shown the instant MatchDirector.ReactToRoomState sees this client's own live edge: the
        /// ordinary three-team text, or the host-start two-team text.</summary>
        public void ShowMatchLiveToast(bool twoTeams) => ShowToast(twoTeams ? theme.matchLiveTwoTeamsToastText : theme.matchLiveToastText);

        private void UpdateToast()
        {
            if (toastHideAtTime < 0f || Time.unscaledTime < toastHideAtTime)
                return;

            toastGo.SetActive(false);
            toastHideAtTime = -1f;
        }

        // ============================================================================================
        // Gold
        // ============================================================================================

        /// <summary>The bottom-right readout next to the shop button, "Gold 1234" over "+7.7/s". Formatting (and the
        /// InvariantCulture rule) is ShopPricing.GoldHudLabel. Gated on balance AND income both unchanged, so an idle
        /// wallet never re-allocates a string or re-lays-out a text.</summary>
        private void UpdateGold()
        {
            if (goldWallet == null)
                return;

            // Dominion has no gold: the readout is not drawn at all.
            bool showGold = Overpower.Dominion.DominionTerritoryRules.ShowsGold(Overpower.Dominion.DominionMode.IsActive());
            if (goldText.gameObject.activeSelf != showGold)
                goldText.gameObject.SetActive(showGold);
            if (!showGold)
                return;

            int balance = goldWallet.Balance;
            double income = goldWallet.IncomePerSecond;
            if (balance == lastGoldBalance && income == lastGoldIncome)
                return;

            goldText.text = ShopPricing.GoldHudLabel(balance, income, theme.goldIncomeSizePercent);
            lastGoldBalance = balance;
            lastGoldIncome = income;
        }

        // ============================================================================================
        // Bars
        // ============================================================================================

        private void UpdateHealthAndArmor()
        {
            if (playerHealth == null)
                return;

            // Read live from the same asset PlayerHealth uses, so retuning it in Play Mode moves the HUD at once.
            float maxHealth = playerHealth.MaxHealth; // Plating's extra health included
            HealthArmourBar.Lengths bar = HealthArmourBar.Compute(playerHealth.Health, maxHealth, playerHealth.Armor, playerHealth.ArmorCapacity);

            float healthFraction = bar.health;
            if (!Mathf.Approximately(healthFraction, lastHealthFraction))
            {
                healthFill.fillAmount = healthFraction;
                lastHealthFraction = healthFraction;
            }
            healthLines.Layout(maxHealth, theme.barSegmentSize);
            SetBarNumber(healthNumber, ref lastHealthShown, ref lastHealthMaxShown, playerHealth.Health, maxHealth);

            // Full length at full armour whatever its size: the lines and the number say how much it holds. No armour, no bar.
            if (armorTrackRect.gameObject.activeSelf != bar.armourShown)
                armorTrackRect.gameObject.SetActive(bar.armourShown);
            float armorFraction = bar.armourOfCapacity;
            if (!Mathf.Approximately(armorFraction, lastArmorFraction))
            {
                armorFill.fillAmount = armorFraction;
                lastArmorFraction = armorFraction;
            }
            armorLines.Layout(playerHealth.ArmorCapacity, theme.barSegmentSize);
            SetBarNumber(armorNumber, ref lastArmorShown, ref lastArmorMaxShown, playerHealth.Armor, playerHealth.ArmorCapacity);

            // Both bars turn yellow together, only while PlayerHealth's clock says the immunity (not merely the armed
            // trap) is running (ShowsImmuneLook).
            bool immune = playerHealth.ShowsImmuneLook;
            if (immune != lastImmuneLook)
            {
                lastImmuneLook = immune;
                healthImmuneFrame.Apply(theme.immuneBarColor, theme.immuneBarWashAlpha);
                armorImmuneFrame.Apply(theme.immuneBarColor, theme.immuneBarWashAlpha);
                healthImmuneFrame.SetShown(immune);
                armorImmuneFrame.SetShown(immune);
            }
        }

        /// <summary>Rewrites a bar's "current/max" only when a shown whole number changed, so the per-frame update makes no string.</summary>
        private void SetBarNumber(TextMeshProUGUI number, ref int lastShown, ref int lastMaxShown, float current, float max)
        {
            int shown = BarSegments.Shown(current);
            int maxShown = BarSegments.Shown(max);
            if (shown == lastShown && maxShown == lastMaxShown)
                return;
            lastShown = shown;
            lastMaxShown = maxShown;
            number.text = BarSegments.Number(current, max);
        }

        private void UpdateOverheat()
        {
            if (playerOverheat == null)
                return;

            float fraction = playerOverheat.Normalised;
            bool silenced = playerOverheat.IsSilenced;

            // Deliberately NOT PlayerOverheat.IsWarning: that is backed by a threshold captured once at spawn. Reading
            // GameplayConfig every frame lets a designer retune it in Play Mode and see the colour move at once.
            float warningThreshold01 = gameplayConfig != null && gameplayConfig.OverheatMax > 0f
                ? gameplayConfig.OverheatWarningThreshold / gameplayConfig.OverheatMax
                : 0.8f;
            bool warning = !silenced && fraction >= warningThreshold01;

            // The tick mark moves with the same live threshold, so colour boundary and mark move together.
            if (!Mathf.Approximately(warningThreshold01, lastWarningThreshold01))
            {
                overheatTickRect.anchorMin = new Vector2(warningThreshold01, 0f);
                overheatTickRect.anchorMax = new Vector2(warningThreshold01, 1f);
                lastWarningThreshold01 = warningThreshold01;
            }

            if (!Mathf.Approximately(fraction, lastOverheatFraction))
            {
                overheatFill.fillAmount = fraction;
                lastOverheatFraction = fraction;
            }

            Color target;
            if (silenced)
            {
                target = theme.overheatSilencedColor;
            }
            else if (warning)
            {
                // A genuine pulse BETWEEN the two overheat colours (not a dim/brighten, not a flicker): it reads as the
                // same warning getting more urgent, not a second on/off state.
                target = theme.pulseAtWarning
                    ? Color.Lerp(theme.overheatColor, theme.overheatWarningColor, 0.5f + 0.5f * Mathf.Sin(Time.time * theme.pulseSpeed * Mathf.PI * 2f))
                    : theme.overheatWarningColor;
            }
            else
            {
                target = theme.overheatColor;
            }
            overheatFill.color = target;

            if (silenced != lastSilenced)
            {
                // The banner is specifically the "silenced by overheat, draining" cue, not the general block tint (also stun, death).
                silencedBanner.SetActive(silenced);
                lastSilenced = silenced;
            }

            UpdateVentBand(silenced);
        }

        /// <summary>The Vent band's live look and position; VentBandLookRule makes the dim/bright/hit/miss decision. Not
        /// change-guarded: the band's anchors move every frame the window is open, so there is no idle case to protect.</summary>
        private void UpdateVentBand(bool silenced)
        {
            bool windowOpen = playerOverheat.IsVentWindowOpen;
            VentOutcome outcome = playerOverheat.VentOutcome;
            VentBandLook look = VentBandLookRule.Determine(silenced, windowOpen, outcome, playerOverheat.VentEnabled);

            // The hit flash is the one look that expires on its own (UiTheme.ventHitFlashSeconds), unlike a miss which
            // lasts the silence: arm the countdown the instant Outcome first reads Hit, unscaled as the toast's is.
            if (outcome == VentOutcome.Hit && lastVentOutcome != VentOutcome.Hit)
                ventHitFlashHideAtTime = Time.unscaledTime + theme.ventHitFlashSeconds;
            lastVentOutcome = outcome;

            if (look == VentBandLook.Hit && Time.unscaledTime >= ventHitFlashHideAtTime)
                look = VentBandLook.Hidden; // flash ran its course - the bar itself already halved, that's the read

            // The big prompt by the player shows the same look as the band, so the two never disagree.
            ventPrompt.Apply(VentPromptRule.For(theme.ventPromptShown, look, playerOverheat.SecondsToVentWindow, theme.ventPromptLeadSeconds), theme);

            if (look == VentBandLook.Hidden)
            {
                if (ventBandImage.gameObject.activeSelf)
                    ventBandImage.gameObject.SetActive(false);
                return;
            }

            if (!ventBandImage.gameObject.activeSelf)
                ventBandImage.gameObject.SetActive(true);

            float high = Mathf.Clamp01(playerOverheat.VentBandHighFraction);
            float low = Mathf.Clamp01(playerOverheat.VentBandLowFraction);
            RectTransform bandRt = (RectTransform)ventBandImage.transform;
            bandRt.anchorMin = new Vector2(low, 0f);
            bandRt.anchorMax = new Vector2(high, 1f);

            ventBandImage.color = look switch
            {
                VentBandLook.Bright => theme.ventBandOpenColor,
                VentBandLook.Hit => theme.ventBandHitColor,
                VentBandLook.Miss => theme.ventBandMissColor,
                _ => theme.ventBandDimColor,
            };
        }

        // ============================================================================================
        // Weapon slot (icon/name only - no cooldown sweep, no charges; the fourth slot is the weapon, not an ability).
        // ============================================================================================

        private void UpdateWeaponSlot()
        {
            if (weaponFiring == null)
                return;

            WeaponDefinition current = weaponFiring.Weapon;
            if (current != lastWeaponDef)
                RefreshWeaponSlotContent();

            // Same actor-wide rule WeaponFiring.TryFire asks (CastGate.ForActor): dead, stunned or silenced all block the
            // trigger, so the slot greys out for the same reasons as the ability slots, not overheat alone.
            bool alive = playerHealth == null || playerHealth.IsAlive;
            bool stunned = statusEffects != null && statusEffects.IsStunned;
            bool silenced = playerOverheat != null && playerOverheat.IsSilenced;
            bool blocked = CastGate.ForActor(alive, stunned, silenced) != CastBlock.None;
            if (blocked != lastWeaponBlocked)
            {
                weaponSlotUi.background.color = blocked ? theme.slotBlockedColor : theme.slotReadyColor;
                lastWeaponBlocked = blocked;
            }
        }

        private void RefreshWeaponSlotContent()
        {
            WeaponDefinition def = weaponFiring != null ? weaponFiring.Weapon : null;
            ApplyIconOrFallback(weaponSlotUi, def != null ? def.Icon : null, def != null ? def.DisplayName : "");
            lastWeaponDef = def;
        }

        // ============================================================================================
        // Ability slots
        // ============================================================================================

        private void RefreshAbilitySlotContent(int index)
        {
            AbilitySlot slot = AbilitySlotOrder[index].slot;
            IAbilityStatus status = abilityRunner != null ? abilityRunner.StatusFor(slot) : null;
            AbilityDefinition def = status != null ? status.Definition : null;
            HudSlotWidget ui = abilitySlotUi[index];

            // Most abilities have no icon yet: ApplyIconOrFallback is the one place that is decided (shared with the weapon slot).
            ApplyIconOrFallback(ui, def != null ? def.Icon : null, def != null ? def.DisplayName : "");

            int maxCharges = status != null ? status.MaxCharges : 0;
            SetPips(ui, status != null ? status.ChargesAvailable : 0, maxCharges, status != null && status.ChargesLocked);

            // Force every cached value stale so the next LateUpdate redraws this slot even if the new ability's numbers match the old one's.
            lastCharges[index] = -1;
            lastLocked[index] = status != null && status.ChargesLocked;
            lastMaxCharges[index] = maxCharges;
            lastRecharge[index] = -1f;
            lastActive[index] = !status?.IsActive ?? true;
            lastBlock[index] = (CastBlock)(-1);

            if (AbilitySlotOrder[index].slot == AbilitySlot.Ultimate)
            {
                // Force the label logic to run again for the new ultimate (or the emptied slot).
                lastUltimateCharge = -1f;
                lastUltimateReady = lastUltimateRecast = lastUltimateNone = true; // an impossible combination, so the next update always redraws
            }
        }

        private void UpdateAbilitySlots()
        {
            if (abilityRunner == null)
                return;

            for (int i = 0; i < AbilitySlotOrder.Length; i++)
            {
                AbilitySlot slot = AbilitySlotOrder[i].slot;
                HudSlotWidget ui = abilitySlotUi[i];
                IAbilityStatus status = abilityRunner.StatusFor(slot);
                CastBlock block = abilityRunner.BlockFor(slot);
                if (status is ISlotIcon live && !pickerShown)
                    ShowLiveIcon(ui, live, status.Definition);

                int charges = status != null ? status.ChargesAvailable : 0;
                int maxCharges = status != null ? status.MaxCharges : 0;
                float recharge = status != null ? status.RechargeProgress : 0f;
                bool active = status != null && status.IsActive;

                // Captured before either cache is overwritten: the cover's gate needs to know whether CHARGES moved this
                // frame, not just recharge (the two move independently).
                bool locked = status != null && status.ChargesLocked;
                bool chargesChanged = charges != lastCharges[i] || maxCharges != lastMaxCharges[i];
                // The lock can flip without the count moving (running dry locks at 0 charges, which the
                // count may already show), so the marks redraw on a lock change too.
                if (chargesChanged || locked != lastLocked[i])
                {
                    SetPips(ui, charges, maxCharges, locked);
                    lastCharges[i] = charges;
                    lastMaxCharges[i] = maxCharges;
                    lastLocked[i] = locked;
                }

                if (chargesChanged || !Mathf.Approximately(recharge, lastRecharge[i]))
                {
                    // charges >= maxCharges (full, or no pool at all, see IAbilityStatus.MaxCharges) is its OWN condition,
                    // not "recharge == 0": ChargePool.RechargeProgress is 0 both when full AND the instant a charge is
                    // spent (RechargeProgressIsZeroOnAFullPool), so recharge alone cannot tell "ready" from "just spent".
                    // Without it the Ultimate's trivial pool, whose progress is 0 FOREVER, would cover the READY meter.
                    ui.cooldownCover.fillAmount = charges >= maxCharges ? 0f : Mathf.Clamp01(1f - recharge);
                    lastRecharge[i] = recharge;
                }

                if (active != lastActive[i] || block != lastBlock[i])
                {
                    // Active wins over blocked: several modules are deliberately still IsActive while blocked (Flamethrower/
                    // Invulnerability through Stunned or Silenced, Dash/ZipGun through Silenced) and every ultimate reads
                    // NotReady the instant a cast spends its meter, so checking block first hid what "active" exists to
                    // show. Dead is the one reason that still wins (SlotTintRule has the survey). The reason text is hidden
                    // while active for the same cause ("not ready" under a glowing ultimate is noise).
                    ui.background.color = SlotTintRule.BorderColor(active, block, theme.slotActiveGlowColor,
                                                                    theme.slotBlockedColor, theme.slotReadyColor);
                    ui.blockReasonText.text = SlotTintRule.ShowsBlockReason(active, block) ? BlockReasonLabel(block) : "";
                    if (ui.groundedChain != null)
                        ui.groundedChain.enabled = block == CastBlock.Grounded && ui.groundedChain.sprite != null;
                    if (ui.heldClamp != null)
                        ui.heldClamp.enabled = block == CastBlock.Held && ui.heldClamp.sprite != null;
                    lastActive[i] = active;
                    lastBlock[i] = block;
                }

                if (slot == AbilitySlot.Ultimate)
                    UpdateUltimateMeter(ui, block, status != null);
            }
        }

        /// <summary>A translucent fill over the Ultimate slot's icon tracking UltimateCharge.Normalised, and a READY label
        /// once IsFull, the same moment Space actually casts. Independent of the slot's cooldown cover, which for an
        /// ultimate reflects only the trivial always-instant pool, never the real gate.</summary>
        private void UpdateUltimateMeter(HudSlotWidget ui, CastBlock block, bool equipped)
        {
            if (ui.ultimateChargeFill == null)
                return; // Built only for the Ultimate slot (BuildSlot's isUltimate).

            float normalised = ultimateCharge != null ? ultimateCharge.Normalised : 0f;
            bool ready = ultimateCharge != null && ultimateCharge.IsFull;

            // "No ultimate" wins over the meter and READY/THROW; the meter keeps filling underneath.
            UltimateSlotState state = UltimateSlotRule.StateFor(equipped, ready, block == CastBlock.None);
            bool noUltimate = state == UltimateSlotState.NoUltimate;
            float shown = noUltimate ? 0f : normalised;

            if (!Mathf.Approximately(shown, lastUltimateCharge))
            {
                ui.ultimateChargeFill.fillAmount = shown;
                lastUltimateCharge = shown;
            }

            bool showReady = state == UltimateSlotState.Ready;
            bool recast = state == UltimateSlotState.Throw;

            if (showReady != lastUltimateReady || recast != lastUltimateRecast || noUltimate != lastUltimateNone)
            {
                ui.readyLabel.gameObject.SetActive(showReady || recast || noUltimate);
                ui.readyLabel.text = noUltimate ? theme.ultimateNoneText : recast ? RecastText() : theme.ultimateReadyText;
                lastUltimateReady = showReady;
                lastUltimateRecast = recast;
                lastUltimateNone = noUltimate;
            }

            // The fallback name sits where the label does, so it hides while a label shows (they overprinted). Set every
            // frame, not on change: a loadout swap re-enables the name via ApplyIconOrFallback and this undoes it next frame.
            ui.fallbackNameText.enabled = !ui.readyLabel.gameObject.activeSelf && !ui.icon.enabled;
        }

        // What pressing the ultimate again does: steer Charlie's Sky beam, else throw (the Heal Zone).
        private string RecastText() =>
            abilityRunner != null && abilityRunner.StatusFor(AbilitySlot.Ultimate) is SkyBeamAbility ? theme.ultimateSteerText : theme.ultimateRecastText;

        private static string BlockReasonLabel(CastBlock block)
        {
            switch (block)
            {
                case CastBlock.Dead: return "dead";
                case CastBlock.Stunned: return "stunned";
                case CastBlock.Silenced: return "silenced";
                case CastBlock.Recharging: return "recharging";
                case CastBlock.NotReady: return "not ready";
                case CastBlock.Grounded: return "grounded";
                case CastBlock.Held: return "held";
                default: return "";
            }
        }

        /// <summary>An ability whose icon changes while it runs (Tobias's shuffle): its icon of the moment, else its own.</summary>
        private static void ShowLiveIcon(HudSlotWidget ui, ISlotIcon live, AbilityDefinition def)
        {
            Sprite wanted = live.SlotIcon != null ? live.SlotIcon : def != null ? def.Icon : null;
            if (wanted == null || ui.icon.sprite == wanted)
                return;
            ui.icon.sprite = wanted;
            ui.icon.enabled = true;
            ui.fallbackNameText.enabled = false;
        }

        private static void ApplyIconOrFallback(HudSlotWidget ui, Sprite icon, string displayName) => ui.SetIconOrName(icon, displayName);

        private void SetPips(HudSlotWidget ui, int charges, int maxCharges, bool locked)
        {
            if (ui.pipRow == null)
                return; // The weapon slot has no pip row.

            if (ui.pips.Count != maxCharges)
            {
                foreach (GameObject old in ui.pipRoots)
                    Destroy(old);
                ui.pipRoots.Clear();
                ui.pips.Clear();

                for (int i = 0; i < maxCharges; i++)
                {
                    // The pip root IS the dark rim (Pip Size + twice the rim) with the coloured face inset in it: the rim is
                    // what the layout group measures, the face is its child, so no extra layout columns.
                    GameObject pip = new GameObject("Pip", typeof(RectTransform));
                    pip.transform.SetParent(ui.pipRow, false);
                    LayoutElement le = pip.AddComponent<LayoutElement>();
                    float outer = theme.hudPipSize + 2f * theme.pipOutlineWidth;
                    le.preferredWidth = outer;
                    le.preferredHeight = outer;
                    // pipRow's child control is ON (see panelLayout in BuildUi): this LayoutElement alone is the pip's size.
                    Image rim = pip.AddComponent<Image>();
                    rim.color = theme.pipOutlineColor;
                    rim.raycastTarget = false;

                    GameObject faceGo = new GameObject("Face", typeof(RectTransform));
                    faceGo.transform.SetParent(pip.transform, false);
                    RectTransform faceRt = faceGo.GetComponent<RectTransform>();
                    faceRt.anchorMin = Vector2.zero;
                    faceRt.anchorMax = Vector2.one;
                    faceRt.offsetMin = new Vector2(theme.pipOutlineWidth, theme.pipOutlineWidth);
                    faceRt.offsetMax = new Vector2(-theme.pipOutlineWidth, -theme.pipOutlineWidth);
                    Image face = faceGo.AddComponent<Image>();
                    face.raycastTarget = false;

                    ui.pipRoots.Add(pip);
                    ui.pips.Add(face);
                }
            }

            for (int i = 0; i < ui.pips.Count; i++)
                ui.pips[i].color = locked
                    ? (i < charges ? theme.pipLockedColor : theme.pipLockedSpentColor)
                    : (i < charges ? theme.pipAvailableColor : theme.pipSpentColor);
        }

        // ============================================================================================
        // UI construction - built in code, following TestRangePanel's pattern.
        // ============================================================================================

        private void BuildUi()
        {
            GameObject canvasGo = new GameObject("Player Hud Canvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // Below the F1 test panel, the death card and MatchUi's win/lose panels (UiLayers): the HUD must never cover any of
            // them. overrideSorting makes that true whatever the creation order.
            canvas.overrideSorting = true;
            canvas.sortingOrder = UiLayers.Hud;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = theme.referenceResolution;
            scaler.matchWidthOrHeight = theme.matchWidthOrHeight;
            // No GraphicRaycaster and no EventSystem: nothing on this HUD is clickable, and a second EventSystem would warn.

            HudMetrics m = theme.HudNumbers();
            blockWidth = HudLayout.SlotRowWidth(m);
            Vector2 blockSize = HudLayout.BlockSize(m);
            float panelHeight = Mathf.Max(blockSize.y, m.ultimateDiameter + m.ultimateLift);

            // The bottom bar zone: from the screen's left margin to the ultimate circle's right edge (the screen's middle + its radius). The bars and
            // slots hang from its bottom-left, the circle from its bottom-right; the death card and the bounty labels keep clear of the whole zone.
            GameObject panel = new GameObject("Hud Panel", typeof(RectTransform));
            panel.transform.SetParent(canvasGo.transform, false);
            RectTransform panelRt = panel.GetComponent<RectTransform>();
            panelRect = panelRt;
            panelRt.anchorMin = new Vector2(0f, 0f);
            panelRt.anchorMax = new Vector2(0.5f, 0f);
            panelRt.pivot = new Vector2(0f, 0f);
            panelRt.offsetMin = new Vector2(m.margin, m.margin);
            panelRt.offsetMax = new Vector2(m.ultimateDiameter / 2f, m.margin + panelHeight);

            // NO background image: a slab behind the bars and slots hid the arena. The text treatment plus each bar's track and each slot's border replace it.
            GameObject block = new GameObject("Bars And Slots", typeof(RectTransform));
            block.transform.SetParent(panel.transform, false);
            RectTransform blockRt = block.GetComponent<RectTransform>();
            blockRt.anchorMin = blockRt.anchorMax = blockRt.pivot = Vector2.zero;
            blockRt.anchoredPosition = Vector2.zero;
            blockRt.sizeDelta = blockSize;

            VerticalLayoutGroup blockLayout = block.AddComponent<VerticalLayoutGroup>();
            blockLayout.spacing = theme.hudBarGap;
            blockLayout.childAlignment = TextAnchor.UpperLeft;
            // ON, not off: with child control off, sizeDelta is what renders while LayoutElement.preferred* only positions children,
            // two numbers that drift apart. With it ON, LayoutElement.preferred* is the only number.
            blockLayout.childControlWidth = true;
            blockLayout.childControlHeight = true;
            blockLayout.childForceExpandWidth = false;
            blockLayout.childForceExpandHeight = false;

            // Top to bottom: shield, health, heat, then the slots row. A VerticalLayoutGroup lays children out in the order they are ADDED.
            armorFill = BuildArmorBar(block.transform, out armorTrackRect);
            armorLines = new BarDividers(armorFill.rectTransform, theme.hudBarSegmentLineWidth, theme.barSegmentLineColor);
            armorNumber = BuildBarNumber(armorTrackRect);
            // On the track, so it hides with it when there is no armour to hold.
            armorImmuneFrame = BuildImmuneFrame(armorTrackRect);
            healthFill = BuildBar(block.transform, "Health Bar", blockWidth, theme.hudHealthBarHeight, theme.healthColor, out _);
            healthLines = new BarDividers(healthFill.rectTransform, theme.hudBarSegmentLineWidth, theme.barSegmentLineColor);
            healthNumber = BuildBarNumber(healthFill.transform.parent);
            healthImmuneFrame = BuildImmuneFrame(healthFill.transform.parent);
            overheatFill = BuildBar(block.transform, "Overheat Bar", blockWidth, theme.hudHeatBarHeight, theme.overheatColor, out Image overheatTrack);
            overheatTickRect = BuildOverheatTick(overheatTrack.transform);
            ventBandImage = BuildVentBand(overheatTrack.transform);
            ventPrompt = VentPromptView.Build(canvasGo.transform, theme);

            GameObject slotsRow = new GameObject("Slots Row", typeof(RectTransform));
            slotsRow.transform.SetParent(block.transform, false);
            LayoutElement slotsRowLe = slotsRow.AddComponent<LayoutElement>();
            slotsRowLe.preferredWidth = blockWidth;
            slotsRowLe.preferredHeight = HudLayout.SlotRowHeight(m);
            HorizontalLayoutGroup slotsLayout = slotsRow.AddComponent<HorizontalLayoutGroup>();
            slotsLayout.spacing = theme.hudSlotGap;
            slotsLayout.childAlignment = TextAnchor.UpperLeft;
            // ON as blockLayout: each slot's LayoutElement is the one place its size lives. Force-expand OFF: a runtime AddComponent does NOT
            // run the Editor's Reset(), so the force-expand flags default to true and every slot would stretch to the row's height.
            slotsLayout.childControlWidth = slotsLayout.childControlHeight = true;
            slotsLayout.childForceExpandWidth = slotsLayout.childForceExpandHeight = false;

            weaponSlotUi = HudSlotWidget.BuildSquare(slotsRow.transform, theme, NewHudLabel, KeyIconKind.MouseLeft, theme.hudWeaponSlotSize, withCooldown: false, chargeFill: false);
            // Slot order on the row: LMB, RMB, Shift, X. Ability index 1 (the ultimate) is the circle, built below.
            abilitySlotUi[0] = HudSlotWidget.BuildSquare(slotsRow.transform, theme, NewHudLabel, AbilitySlotOrder[0].key, theme.hudSlotSize, withCooldown: true, chargeFill: false);
            abilitySlotUi[2] = HudSlotWidget.BuildSquare(slotsRow.transform, theme, NewHudLabel, AbilitySlotOrder[2].key, theme.hudSlotSize, withCooldown: true, chargeFill: false);

            BuildOverPowerKey(slotsRow.transform, canvasGo.transform);

            // Built LAST and parented to the row (not the panel): a child with ignoreLayout stretched over the row's rect
            // draws over the slots without any layout group counting it, so toggling it never shifts the row.
            silencedBanner = BuildSilencedBanner(slotsRow.transform);
            pickerTimer = BuildPickerTimer(slotsRow.transform);

            // The ultimate circle, bottom centre: the panel's right edge is the circle's right edge.
            abilitySlotUi[1] = HudSlotWidget.BuildDial(panel.transform, theme, NewHudLabel, AbilitySlotOrder[1].key, m.ultimateDiameter, theme.hudUltimateRingWidth);
            RectTransform dialRt = abilitySlotUi[1].Root;
            dialRt.anchorMin = dialRt.anchorMax = dialRt.pivot = new Vector2(1f, 0f);
            dialRt.anchoredPosition = new Vector2(0f, m.ultimateLift);
            dialUi = abilitySlotUi[1];

            // The OverPower label: persistent, hidden until UpdateOverPower's first armed/active frame, over the ultimate circle.
            overPowerLabel = AddLabel(panel.transform, "", theme.bodyTextSize, FontStyles.Bold);
            RectTransform overPowerRt = overPowerLabel.rectTransform;
            overPowerRt.anchorMin = overPowerRt.anchorMax = new Vector2(1f, 0f);
            overPowerRt.pivot = new Vector2(0.5f, 0f);
            overPowerRt.anchoredPosition = new Vector2(-m.ultimateDiameter / 2f, m.ultimateLift + m.ultimateDiameter + 6f);
            overPowerRt.sizeDelta = new Vector2(theme.barWidth, theme.bodyTextSize + 8f);
            overPowerLabel.alignment = TextAlignmentOptions.Center;
            overPowerLabel.gameObject.SetActive(false);

            teammateCards = new HudTeammateCards(canvasGo.transform, theme, NewHudLabel, photonView);
            ownTeam = GetComponent<PlayerTeam>();

            BuildGoldCorner(canvasGo.transform);
            BuildToast(canvasGo.transform);
            BuildStatusLabel(canvasGo.transform);
            BuildSeenMark(canvasGo.transform);

            // Hold Tab for the scoreboard (D12). The publisher counts this player's own numbers into their Player
            // Properties; the panel reads everyone's. Both owner-only.
            ScoreboardPublisher.Create(gameObject, gameplayConfig);
            ScoreboardPanel.Create(transform, theme, GetComponent<PlayerInputRouter>());

            BuildHitFeedbackCanvas();
        }

        /// <summary>The HUD's own text look, for pieces that build their own widgets (the slots, the teammate cards).</summary>
        internal TextMeshProUGUI NewHudLabel(Transform parent, string text, float size, FontStyles style) => AddLabel(parent, text, size, style);

        /// <summary>The thin timer across the top of the slot row while Tommy's element picker is open: it runs out from the right.</summary>
        private Image BuildPickerTimer(Transform slotsRow)
        {
            GameObject go = new GameObject("Picker Timer", typeof(RectTransform));
            go.transform.SetParent(slotsRow, false);
            go.AddComponent<LayoutElement>().ignoreLayout = true;
            RectTransform rt = (RectTransform)go.transform;
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = Vector2.zero;
            rt.sizeDelta = new Vector2(0f, theme.hudPickerTimerHeight);
            Image image = go.AddComponent<Image>();
            image.sprite = theme.barSprite; // before the type, or fillAmount is ignored
            image.type = Image.Type.Filled;
            image.fillMethod = Image.FillMethod.Horizontal;
            image.fillOrigin = (int)Image.OriginHorizontal.Left;
            image.color = theme.slotActiveGlowColor;
            image.raycastTarget = false;
            go.SetActive(false);
            return image;
        }

        // The squares Tommy's picker puts on the four slots (ISlotPicker), the key each one answers to, and the slot it covers.
        private void UpdatePicker()
        {
            ISlotPicker picker = abilityRunner != null ? abilityRunner.StatusFor(AbilitySlot.Mobility) as ISlotPicker : null;
            bool open = picker != null && picker.PickerOpen;
            if (open)
            {
                if (!pickerShown)
                    SetPickerSquares(picker, true);
                pickerTimer.fillAmount = Mathf.Clamp01(picker.PickerTimeLeft01);
            }
            else if (pickerShown)
                SetPickerSquares(picker, false);
            pickerShown = open;
            if (pickerTimer.gameObject.activeSelf != open)
                pickerTimer.gameObject.SetActive(open);
        }

        private void SetPickerSquares(ISlotPicker picker, bool on)
        {
            ApplyPickerSquare(weaponSlotUi, picker, Overpower.Combat.PickerKey.Shoot, on);
            ApplyPickerSquare(abilitySlotUi[0], picker, Overpower.Combat.PickerKey.RightClick, on);
            ApplyPickerSquare(abilitySlotUi[2], picker, Overpower.Combat.PickerKey.Shift, on);
            ApplyPickerSquare(dialUi, picker, Overpower.Combat.PickerKey.Space, on);
            if (!on)
            {
                // Each slot's own picture comes back.
                RefreshWeaponSlotContent();
                for (int i = 0; i < AbilitySlotOrder.Length; i++)
                    RefreshAbilitySlotContent(i);
            }
        }

        private static void ApplyPickerSquare(HudSlotWidget slot, ISlotPicker picker, Overpower.Combat.PickerKey key, bool on)
        {
            if (!on) { slot.SetPickerOverlay(false, "", null, Color.clear); return; }
            PickerSquare square = picker.SquareFor(key);
            slot.SetPickerOverlay(true, square.Label, square.Icon, square.Colour);
        }

        private void UpdateTeammates()
        {
            if (teammateCards == null)
                return;
            int team = ownTeam != null && ownTeam.HasTeam ? ownTeam.teamID : PlayerTeam.NoTeam;
            teammateCards.Refresh(Time.unscaledTime, team);
        }

        /// <summary>A SEPARATE overlay canvas for damage numbers and marks, below the HUD (-20 vs -10, so a number
        /// never draws over a slot or bar), with no GraphicRaycaster (a raycaster trap has bitten before, see ApplyTheme
        /// on HealthBarCanvas). Pools DamageNumberView.PoolSize labels, MarkIndicatorView.PoolSize Raybeam spike rings and
        /// diamonds, and ONE diamond for SelfMarkIndicatorView (the marked player's own) up front, so popping one never
        /// Instantiates; all marks share the theme values so a retune moves every one.</summary>
        private void BuildHitFeedbackCanvas()
        {
            GameObject canvasGo = new GameObject("Hit Feedback Canvas", typeof(RectTransform));
            canvasGo.transform.SetParent(transform, false);
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = UiLayers.HitFeedback;
            CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = theme.referenceResolution;
            scaler.matchWidthOrHeight = theme.matchWidthOrHeight;
            // No GraphicRaycaster: nothing on this canvas is ever clickable.

            hitFeedbackCanvasRect = canvasGo.GetComponent<RectTransform>();

            var labels = new TextMeshProUGUI[DamageNumberView.PoolSize];
            for (int i = 0; i < labels.Length; i++)
            {
                TextMeshProUGUI label = AddLabel(canvasGo.transform, "", theme.damageNumberTextSize, FontStyles.Bold);
                label.enableWordWrapping = false;
                RectTransform rect = label.rectTransform;
                rect.sizeDelta = new Vector2(200f, 60f);
                rect.pivot = new Vector2(0.5f, 0.5f);
                rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
                label.gameObject.SetActive(false);
                labels[i] = label;
            }

            DamageNumberView.Create(transform, theme, hitFeedbackCanvasRect, labels);

            // The spikes first, so they draw under the diamonds; their hole keeps them clear of a diamond anyway.
            var raybeamMarks = new Graphic[MarkIndicatorView.PoolSize];
            for (int i = 0; i < raybeamMarks.Length; i++)
                raybeamMarks[i] = BuildRaybeamMark(canvasGo.transform, "Raybeam Mark " + i);
            MarkIndicatorView.Create(transform, theme, hitFeedbackCanvasRect, raybeamMarks, MarkSource.Raybeam);

            var markDiamonds = new Graphic[MarkIndicatorView.PoolSize];
            for (int i = 0; i < markDiamonds.Length; i++)
                markDiamonds[i] = BuildMarkDiamond(canvasGo.transform, "Mark Diamond " + i);
            MarkIndicatorView.Create(transform, theme, hitFeedbackCanvasRect, markDiamonds, MarkSource.MarkGun);

            Image selfDiamond = BuildMarkDiamond(canvasGo.transform, "Self Mark Diamond");
            SelfMarkIndicatorView.Create(transform, playerHealth, theme, hitFeedbackCanvasRect, selfDiamond);
        }

        /// <summary>One mark diamond: the theme's bar sprite rotated 45 degrees, sized Mark Indicator Size, tinted Mark
        /// Colour (the colour a marked hit's damage number uses, so the two teach each other). Shared by the pooled
        /// enemy diamonds and the self one; built inactive and centre-anchored so LateUpdate repositions by anchoredPosition alone.</summary>
        private Image BuildMarkDiamond(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(theme.markIndicatorSize, theme.markIndicatorSize);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.localRotation = Quaternion.Euler(0f, 0f, 45f);

            Image image = go.AddComponent<Image>();
            image.sprite = theme.barSprite;
            image.color = theme.markColor;
            image.raycastTarget = false;
            go.SetActive(false);
            return image;
        }

        /// <summary>One Raybeam mark: red spikes round a hole sized from Mark Indicator Size, so on an enemy with both marks the
        /// diamond sits inside the ring and both show whole. Built inactive and centre-anchored like a diamond.</summary>
        private Graphic BuildRaybeamMark(Transform parent, string name)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rect = go.GetComponent<RectTransform>();
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);

            SpikeRingGraphic ring = go.AddComponent<SpikeRingGraphic>();
            float inner = RaybeamMarkRule.InnerRadius(theme.markIndicatorSize, theme.raybeamMarkGap, theme.raybeamMarkSpikeCount, theme.raybeamMarkSpikeWidth);
            ring.Configure(theme.raybeamMarkSpikeCount, inner, theme.raybeamMarkSpikeLength, theme.raybeamMarkSpikeWidth);
            ring.color = theme.dangerColor;
            ring.raycastTarget = false;
            go.SetActive(false);
            return ring;
        }

        /// <summary>The gold readout, bottom-right, directly above the shop button (gold and shop are tied). It
        /// lives on THIS canvas because PlayerHud holds the GoldWallet and the change caches (UpdateGold). The two canvases
        /// line up because both use an identical (1, 0)-anchored, (1, 0)-pivoted root scaled by Hud Scale, so the gap is
        /// Gold Shop Gap at every screen size (LoadoutScreen.BuildToggleButtonCanvas, Shop Corner).</summary>
        private void BuildGoldCorner(Transform canvasParent)
        {
            GameObject corner = new GameObject("Gold Corner", typeof(RectTransform));
            corner.transform.SetParent(canvasParent, false);
            RectTransform cornerRt = corner.GetComponent<RectTransform>();
            cornerRt.anchorMin = cornerRt.anchorMax = cornerRt.pivot = new Vector2(1f, 0f);
            cornerRt.anchoredPosition = Vector2.zero;
            cornerRt.sizeDelta = Vector2.zero;
            corner.transform.localScale = Vector3.one * (theme.hudScale * theme.shopCornerScale); // The same scale as LoadoutScreen's Shop Corner: the readout and the button share one panel there.

            goldText = AddLabel(corner.transform, "", theme.bodyTextSize, FontStyles.Bold);
            RectTransform goldRt = goldText.rectTransform;
            goldRt.anchorMin = goldRt.anchorMax = goldRt.pivot = new Vector2(1f, 0f);
            // Sits on top of the button: the button's own margin, plus the button, plus the gap.
            goldRt.anchoredPosition = new Vector2(
                -theme.loadoutToggleButtonMargin,
                theme.loadoutToggleButtonMargin + theme.loadoutToggleButtonHeight + theme.goldShopGap);
            // Two lines, the second smaller: the label writes its own <size> tag, so one TextMeshProUGUI serves both.
            goldRt.sizeDelta = new Vector2(theme.loadoutToggleButtonWidth, Overpower.Dominion.DominionScoreBarRules.GoldReadoutHeight(theme.bodyTextSize));
            goldText.color = theme.goldTextColor;
            goldText.alignment = TextAlignmentOptions.Right;
            goldText.enableWordWrapping = false;
        }

        /// <summary>The transient toast (ShowToast): a fixed-size label parented to the canvas, NOT Hud Panel's layout
        /// group (it must not nudge the bars when it shows), anchored top-centre clear of the Hud Panel and the F1
        /// panel's top-left. Built once, hidden until the first ShowToast. Callers toggle the ROOT (toastGo), not the label.</summary>
        private void BuildToast(Transform canvasParent)
        {
            GameObject go = new GameObject("Toast", typeof(RectTransform));
            go.transform.SetParent(canvasParent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2(0f, -theme.hudBottomOffset);
            rt.sizeDelta = new Vector2(theme.barWidth, theme.titleTextSize + 12f);

            TextMeshProUGUI text = AddLabel(go.transform, "", theme.titleTextSize, FontStyles.Bold);
            RectTransform textRt = text.rectTransform;
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = Vector2.zero;
            textRt.offsetMax = Vector2.zero;
            text.color = theme.toastColor;
            text.alignment = TextAlignmentOptions.Center;

            go.SetActive(false); // ShowToast turns this on; UpdateToast turns it off again.
            toastGo = go;
            toastText = text;
        }

        private const float StatusHudGap = 8f; // Clear air between the label's letters and the bar under them.

        /// <summary>Your own STUNNED / SLOWED label with its thin shrinking bar (D18), a little below the screen middle,
        /// parented to the canvas like the toast so showing it never moves anything. UpdateStatusLabel is the only thing that shows it.</summary>
        private void BuildStatusLabel(Transform canvasParent)
        {
            GameObject go = new GameObject("Status Label", typeof(RectTransform));
            go.transform.SetParent(canvasParent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, -theme.statusHudOffsetY);
            rt.sizeDelta = new Vector2(theme.statusHudBarSize.x, theme.bodyTextSize + 10f + StatusHudGap + theme.statusHudBarSize.y);

            TextMeshProUGUI text = AddLabel(go.transform, "", theme.bodyTextSize, FontStyles.Bold);
            RectTransform textRt = text.rectTransform;
            textRt.anchorMin = new Vector2(0f, 1f);
            textRt.anchorMax = new Vector2(1f, 1f);
            textRt.pivot = new Vector2(0.5f, 1f);
            textRt.anchoredPosition = Vector2.zero;
            textRt.sizeDelta = new Vector2(0f, theme.bodyTextSize + 10f);
            text.alignment = TextAlignmentOptions.Center;

            GameObject trackGo = new GameObject("Bar", typeof(RectTransform));
            trackGo.transform.SetParent(go.transform, false);
            RectTransform trackRt = trackGo.GetComponent<RectTransform>();
            trackRt.anchorMin = trackRt.anchorMax = new Vector2(0.5f, 0f);
            trackRt.pivot = new Vector2(0.5f, 0f);
            trackRt.anchoredPosition = Vector2.zero;
            trackRt.sizeDelta = theme.statusHudBarSize;
            Image track = trackGo.AddComponent<Image>();
            track.color = theme.barTrackColor;
            track.raycastTarget = false;

            GameObject fillGo = new GameObject("Fill", typeof(RectTransform));
            fillGo.transform.SetParent(trackGo.transform, false);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = fillRt.offsetMax = Vector2.zero;
            Image fill = fillGo.AddComponent<Image>();
            fill.sprite = theme.barSprite; // Sprite before Type - see BuildBar.
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.raycastTarget = false;

            go.SetActive(false);
            statusRoot = go;
            statusText = text;
            statusFill = fill;
        }

        /// <summary>The warning that an enemy's Motion Sight outlines you (Lazer Larry's, or Bruno's Bounce Ray), a little above the screen middle, parented to the
        /// canvas like the status label. UpdateSeenMark fades it with the outline the enemy sees.</summary>
        private void BuildSeenMark(Transform canvasParent)
        {
            GameObject go = new GameObject("Seen Mark", typeof(RectTransform));
            go.transform.SetParent(canvasParent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(0f, theme.motionSeenOffsetY);
            rt.sizeDelta = new Vector2(theme.barWidth * 2f, theme.bodyTextSize + 10f);
            seenText = AddLabel(go.transform, theme.motionSeenText, theme.bodyTextSize, FontStyles.Bold);
            RectTransform textRt = seenText.rectTransform;
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = textRt.offsetMax = Vector2.zero;
            seenText.alignment = TextAlignmentOptions.Center;
            seenText.color = theme.motionSeenColor;
            seenText.enabled = false;
        }

        private void UpdateSeenMark()
        {
            if (seenText == null)
                return;
            float alpha = Overpower.Abilities.MotionSightTracker.LocalSeenAlpha;
            if (Mathf.Abs(alpha - lastSeenAlpha) < 0.01f)
                return;
            lastSeenAlpha = alpha;
            seenText.enabled = alpha > 0f;
            seenText.color = Overpower.Abilities.VisualTint.WithAlpha(theme.motionSeenColor, theme.motionSeenColor.a * alpha);
        }

        /// <summary>Shows STUNNED or SLOWED (stun wins) with the bar shrinking over the time left, and hides both
        /// when neither runs. Text and colour are written only when the label changes, the fill only when it moves.</summary>
        private void UpdateStatusLabel()
        {
            if (statusEffects == null || statusRoot == null)
                return;

            statusEffects.TryGetStatusLabel(out StatusLabel label, out float remaining, out float total);

            if (label != lastStatusLabel)
            {
                lastStatusLabel = label;
                lastStatusFill = -1f;
                statusRoot.SetActive(label != StatusLabel.None);
                if (label != StatusLabel.None)
                {
                    StatusLabelRule.Look(label, theme.statusStunnedText, theme.statusStunnedColor, theme.statusSlowedText,
                                         theme.statusSlowedColor, out string words, out Color colour, theme.statusHeldText, theme.statusHeldColor);
                    statusText.text = words;
                    statusText.color = colour;
                    statusFill.color = colour;
                }
            }

            if (label == StatusLabel.None)
                return;

            float amount = StatusLabelRule.Fill(remaining, total);
            if (Mathf.Abs(amount - lastStatusFill) > 0.002f)
            {
                lastStatusFill = amount;
                statusFill.fillAmount = amount;
            }
        }

        /// <summary>trackImage is handed back so a caller can add to the track (the overheat bar's warning tick).
        /// BuildArmorBar builds its own track and does not call this.</summary>
        private Image BuildBar(Transform parent, string name, float width, float height, Color fillColor, out Image trackImage)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            LayoutElement le = go.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = height;
            // panelLayout's child control is ON (BuildUi): this LayoutElement alone is the bar's size.
            Image background = go.AddComponent<Image>();
            background.color = theme.barTrackColor;
            background.raycastTarget = false;
            trackImage = background;

            GameObject fillGo = new GameObject("Fill", typeof(RectTransform));
            fillGo.transform.SetParent(go.transform, false);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = new Vector2(2f, 2f);
            fillRt.offsetMax = new Vector2(-2f, -2f);
            Image fillImg = fillGo.AddComponent<Image>();
            fillImg.color = fillColor;
            // Sprite MUST be set before Type: a Filled Image with no sprite ignores fillAmount and always draws full width.
            fillImg.sprite = theme.barSprite;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImg.fillAmount = 1f;
            fillImg.raycastTarget = false;
            return fillImg;
        }

        /// <summary>The yellow immunity FRAME for ONE bar: four thin edge Images round the whole bar's rect (not the fill's
        /// 2px-inset rect), via BuildFrameStrip, plus an optional faint wash under them. One root, the LAST child of
        /// barRoot so it draws over the fills. Starts inactive; only UpdateHealthAndArmor shows it.</summary>
        private ImmuneFrame BuildImmuneFrame(Transform barRoot)
        {
            GameObject root = new GameObject("Immune Frame", typeof(RectTransform));
            root.transform.SetParent(barRoot, false);
            RectTransform rootRect = root.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;

            // Built FIRST so it sits UNDER the frame edges: a non-zero Immune Bar Wash Alpha must not paint over their crisp edge.
            GameObject washGo = new GameObject("Wash", typeof(RectTransform));
            washGo.transform.SetParent(root.transform, false);
            RectTransform washRect = washGo.GetComponent<RectTransform>();
            washRect.anchorMin = Vector2.zero;
            washRect.anchorMax = Vector2.one;
            washRect.offsetMin = Vector2.zero;
            washRect.offsetMax = Vector2.zero;
            Image wash = washGo.AddComponent<Image>();
            wash.raycastTarget = false;

            float t = theme.immuneBarFrameThickness;
            Image frameTop = BuildFrameStrip(root.transform, "Frame Top", new Vector2(0f, 1f), new Vector2(1f, 1f),
                new Vector2(0.5f, 1f), new Vector2(0f, t));
            Image frameBottom = BuildFrameStrip(root.transform, "Frame Bottom", new Vector2(0f, 0f), new Vector2(1f, 0f),
                new Vector2(0.5f, 0f), new Vector2(0f, t));
            // Left/Right inset vertically by the thickness top and bottom, as BuildSlot's: otherwise every corner
            // carries two stacked strips.
            Image frameLeft = BuildFrameStrip(root.transform, "Frame Left", new Vector2(0f, 0f), new Vector2(0f, 1f),
                new Vector2(0f, 0.5f), new Vector2(t, -2f * t));
            Image frameRight = BuildFrameStrip(root.transform, "Frame Right", new Vector2(1f, 0f), new Vector2(1f, 1f),
                new Vector2(1f, 0.5f), new Vector2(t, -2f * t));

            root.SetActive(false);
            return new ImmuneFrame(root, new SlotFrame(frameTop, frameBottom, frameLeft, frameRight), wash);
        }

        /// <summary>A thin vertical mark on the overheat track showing where the warning threshold sits. A sibling of Fill
        /// added after it (draws on top), at a placeholder position; UpdateOverheat repositions it when the live threshold changes.</summary>
        private RectTransform BuildOverheatTick(Transform trackParent)
        {
            GameObject tick = new GameObject("Warning Tick", typeof(RectTransform));
            tick.transform.SetParent(trackParent, false);
            RectTransform tickRt = tick.GetComponent<RectTransform>();
            // X is a point-anchor (min == max) slid along the track by one number; Y spans the full track height.
            tickRt.anchorMin = new Vector2(0.8f, 0f);
            tickRt.anchorMax = new Vector2(0.8f, 1f);
            tickRt.pivot = new Vector2(0.5f, 0.5f);
            tickRt.sizeDelta = new Vector2(theme.overheatTickWidth, 0f);
            tickRt.anchoredPosition = Vector2.zero;
            Image tickImg = tick.AddComponent<Image>();
            tickImg.color = theme.overheatTickColor;
            tickImg.raycastTarget = false;
            return tickRt;
        }

        /// <summary>The Vent band: a rectangle over the stretch of the overheat track the fill drains through while the
        /// vent window is open, like BuildOverheatTick but spanning a RANGE. Parented after the tick so it draws on top
        /// (the band must read clearly at the moment that matters). Starts inactive; UpdateVentBand drives it.</summary>
        private Image BuildVentBand(Transform trackParent)
        {
            GameObject band = new GameObject("Vent Band", typeof(RectTransform));
            band.transform.SetParent(trackParent, false);
            RectTransform bandRt = band.GetComponent<RectTransform>();
            // X is a RANGE anchor (min != max, unlike the tick's point anchor): UpdateVentBand moves min/max to the live
            // band fractions. Y spans the full track height.
            bandRt.anchorMin = new Vector2(0f, 0f);
            bandRt.anchorMax = new Vector2(0f, 1f);
            bandRt.sizeDelta = Vector2.zero;
            bandRt.anchoredPosition = Vector2.zero;
            Image bandImg = band.AddComponent<Image>();
            bandImg.raycastTarget = false;
            band.SetActive(false);
            return bandImg;
        }

        /// <summary>An invisible row as wide as the health bar, holding the drawn track, which UpdateHealthAndArmor switches off
        /// while the player can hold no armour. The row keeps its height then, so the HUD does not jump when armour is bought.</summary>
        private Image BuildArmorBar(Transform parent, out RectTransform trackRect)
        {
            GameObject track = new GameObject("Armor Bar", typeof(RectTransform));
            track.transform.SetParent(parent, false);
            LayoutElement le = track.AddComponent<LayoutElement>();
            le.preferredWidth = blockWidth;
            le.preferredHeight = theme.hudShieldBarHeight;
            // panelLayout's child control is ON (BuildUi): this LayoutElement alone is the row's size.

            GameObject trackGo = new GameObject("Track", typeof(RectTransform));
            trackGo.transform.SetParent(track.transform, false);
            trackRect = trackGo.GetComponent<RectTransform>();
            trackRect.anchorMin = Vector2.zero;
            trackRect.anchorMax = Vector2.one;
            trackRect.offsetMin = Vector2.zero;
            trackRect.offsetMax = Vector2.zero;
            Image background = trackGo.AddComponent<Image>();
            background.color = theme.barTrackColor;
            background.raycastTarget = false;

            GameObject fillGo = new GameObject("Fill", typeof(RectTransform));
            fillGo.transform.SetParent(trackGo.transform, false);
            RectTransform fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = new Vector2(2f, 2f);
            fillRt.offsetMax = new Vector2(-2f, -2f);
            Image fillImg = fillGo.AddComponent<Image>();
            fillImg.color = theme.shieldColor;
            // See BuildBar's comment: sprite before type, or fillAmount is ignored.
            fillImg.sprite = theme.barSprite;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillOrigin = (int)Image.OriginHorizontal.Left;
            fillImg.fillAmount = 1f;
            fillImg.raycastTarget = false;
            return fillImg;
        }

        /// <summary>Hidden until IsSilenced; a crossed-out weapon mark built from plain rectangles (no weapon-silhouette
        /// sprite yet) so full overheat silence reads as a state with an end, not a wall (PlayerOverheat records this as
        /// the condition for the harsher "silences everything" rule). Parented to slotsRow, stretched over its rect with
        /// ignoreLayout on (BuildUi): the wash, icon and label draw over the slot boxes without shifting them.</summary>
        private GameObject BuildSilencedBanner(Transform parent)
        {
            GameObject row = new GameObject("Silenced Banner", typeof(RectTransform));
            row.transform.SetParent(parent, false);
            RectTransform rowRt = row.GetComponent<RectTransform>();
            rowRt.anchorMin = Vector2.zero;
            rowRt.anchorMax = Vector2.one;
            rowRt.offsetMin = Vector2.zero;
            rowRt.offsetMax = Vector2.zero;
            LayoutElement rowLe = row.AddComponent<LayoutElement>();
            rowLe.ignoreLayout = true; // slotsRow's own HorizontalLayoutGroup must never see this as a 5th column.

            // A translucent wash across the row, behind the icon/label, so "you cannot use any of this" reads before the label does.
            Image wash = row.AddComponent<Image>();
            wash.color = new Color(theme.overheatSilencedColor.r, theme.overheatSilencedColor.g, theme.overheatSilencedColor.b, theme.silencedWashAlpha);
            wash.raycastTarget = false;

            GameObject content = new GameObject("Content", typeof(RectTransform));
            content.transform.SetParent(row.transform, false);
            RectTransform contentRt = content.GetComponent<RectTransform>();
            contentRt.anchorMin = Vector2.zero;
            contentRt.anchorMax = Vector2.one;
            contentRt.offsetMin = Vector2.zero;
            contentRt.offsetMax = Vector2.zero;
            HorizontalLayoutGroup layout = content.AddComponent<HorizontalLayoutGroup>();
            layout.childAlignment = TextAnchor.MiddleCenter;
            layout.spacing = 8f;
            // ON as panelLayout (BuildUi): the icon's and label's LayoutElements are the one place their size lives.
            // Force-expand OFF explicitly (slotsLayout in BuildUi says why): otherwise icon and text stretch to the row's height.
            layout.childControlWidth = layout.childControlHeight = true;
            layout.childForceExpandWidth = layout.childForceExpandHeight = false;

            GameObject iconGo = new GameObject("Weapon Icon", typeof(RectTransform));
            iconGo.transform.SetParent(content.transform, false);
            LayoutElement iconLe = iconGo.AddComponent<LayoutElement>();
            iconLe.preferredWidth = theme.silencedIconSize;
            iconLe.preferredHeight = theme.silencedIconSize;
            Image iconImg = iconGo.AddComponent<Image>();
            iconImg.color = theme.silencedIconColor;
            iconImg.raycastTarget = false;

            // Not a layout-group child (parented to the icon): a fixed-size rect rotated in place, keeping its own sizeDelta.
            GameObject strike = new GameObject("Strike", typeof(RectTransform));
            strike.transform.SetParent(iconGo.transform, false);
            RectTransform strikeRt = strike.GetComponent<RectTransform>();
            strikeRt.anchorMin = strikeRt.anchorMax = strikeRt.pivot = new Vector2(0.5f, 0.5f);
            strikeRt.sizeDelta = new Vector2(theme.silencedStrikeWidth, theme.silencedStrikeHeight);
            strikeRt.localRotation = Quaternion.Euler(0f, 0f, -45f);
            Image strikeImg = strike.AddComponent<Image>();
            strikeImg.color = theme.overheatSilencedColor;
            strikeImg.raycastTarget = false;

            // Body Text Size, not Small: the one HUD state that must read at a glance.
            TextMeshProUGUI text = AddLabel(content.transform, "WEAPON SILENCED", theme.bodyTextSize, FontStyles.Bold);
            LayoutElement textLe = text.gameObject.AddComponent<LayoutElement>();
            textLe.preferredHeight = 30f;
            text.color = theme.overheatSilencedColor;
            // Centred, with no pinned preferred WIDTH: a left-aligned label in a fixed box let the group centre the box
            // while the words sat at its left edge, so the banner read as off-centre. The group sizes the label to its words.
            text.alignment = TextAlignmentOptions.Center;

            row.SetActive(false);
            return row;
        }

        /// <summary>One edge strip of a border frame (SlotFrame says why four Images).</summary>
        private static Image BuildFrameStrip(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 sizeDelta) =>
            HudSlotWidget.FrameStrip(parent, name, anchorMin, anchorMax, pivot, sizeDelta);

        /// <summary>A bar's "current/max", centred over the whole bar and drawn after its fill and lines, in the HUD's outlined text.</summary>
        private TextMeshProUGUI BuildBarNumber(Transform barRoot)
        {
            TextMeshProUGUI number = AddLabel(barRoot, string.Empty, theme.hudBlockBarNumberSize, FontStyles.Bold);
            number.name = "Number";
            number.enableWordWrapping = false;
            number.overflowMode = TextOverflowModes.Overflow;
            number.color = theme.hudBarNumberColor;
            RectTransform rt = number.rectTransform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return number;
        }

        /// <summary>Same recipe as TestRangePanel.AddLabel, kept separate because the two panels have no other coupling.
        /// An instance method because it needs theme for the font, colour and outline.</summary>
        private TextMeshProUGUI AddLabel(Transform parent, string text, float fontSize, FontStyles style)
        {
            GameObject go = TMP_DefaultControls.CreateText(new TMP_DefaultControls.Resources());
            go.transform.SetParent(parent, false);
            TextMeshProUGUI tmp = go.GetComponent<TextMeshProUGUI>();
            tmp.text = text;
            // Assign the font BEFORE touching fontSharedMaterial: .font switches it to that font asset's default
            // material, the template ApplyOutline clones from.
            if (theme.font != null)
                tmp.font = theme.font;
            tmp.fontSize = fontSize;
            tmp.fontStyle = style;
            tmp.color = theme.textColor;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.enableWordWrapping = true;
            tmp.raycastTarget = false;
            ApplyOutline(tmp);
            return tmp;
        }

        /// <summary>Gives a text an outline via ONE Material shared by every HUD text. TMP_Text.outlineWidth/outlineColor
        /// each auto-clone fontSharedMaterial into a per-object instance the first time either is touched, so setting them
        /// per label would mean a material per label; one shared instance also batches into fewer draw calls. Built lazily
        /// from the first label's font (all share theme.font). The numbers live on UiTheme.ApplyHudTextStyle, shared with
        /// the loadout screen and the minimap.</summary>
        private void ApplyOutline(TextMeshProUGUI tmp)
        {
            if (hudTextMaterial == null)
            {
                hudTextMaterial = new Material(tmp.fontSharedMaterial);
                theme.ApplyHudTextStyle(hudTextMaterial);
            }
            tmp.fontSharedMaterial = hudTextMaterial;
        }
    }
}
