using System.Collections.Generic;
using Overpower.Data;
using Overpower.Lobby;
using Overpower.Match;
using Overpower.Net;
using Photon.Pun;
using Photon.Realtime;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Overpower.UI
{
    /// <summary>
    /// The kit screen (card B0): one card per kit with its name, role, picture and the four abilities in one line each. Opens by itself
    /// on the warm-up's first frame, when the host starts the match (the pick countdown shows here, its last seconds tick) and for a
    /// late joiner without a kit; between those a button in the bottom-right corner, just above the shop corner, reopens it. A kit a teammate holds is greyed with their
    /// name; a kit not built yet is greyed as coming. Clicks go through KitClaims (a room check-and-set); PlayerLoadout equips the kit
    /// on the echo. It also runs the default pick (KitRules.AutoPickDue) and, on the master, frees claims of players who left.
    /// Scene-level like the warm-up bar (a spectator seat never sees it), built in code from UiTheme (LobbyUiKit).
    /// </summary>
    public sealed class KitScreen : MonoBehaviour
    {
        /// <summary>With the shop: above the HUD. It never covers the bottom-right column (FitToCanvas keeps clear of it), so End warm-up stays clickable.</summary>
        public const int SortingOrder = UiLayers.Shop;

        private const float RefreshSeconds = 0.1f;
        private const float SweepSeconds = 1f;
        private const float AutoPickRetrySeconds = 1f;

        private static readonly AbilitySlot[] SlotOrder = { AbilitySlot.Primary, AbilitySlot.Attachment, AbilitySlot.Mobility, AbilitySlot.Ultimate };

        private sealed class LineParts
        {
            public LayoutElement Row, Text;
            public TextMeshProUGUI Key, Line;
        }

        private sealed class Card
        {
            public int KitId;
            public float FixedHeight;
            public readonly List<LineParts> Lines = new List<LineParts>();
            public LobbyBox Box;
            public Button Button;
            public CanvasGroup Group;
            public TextMeshProUGUI Status;
            public KitCardState Shown = (KitCardState)(-1);
            public string ShownStatus;
        }

        /// <summary>True while the local player's kit screen is open (the Escape pop-up leaves the key to it).</summary>
        public static bool IsOpen { get; private set; }

        private LobbyUiKit kit;
        private UiTheme theme;
        private GameObject panel;
        private GameObject chip;
        private LobbyButton chipButton;
        private RectTransform cardGrid;
        private GridLayoutGroup cardGridLayout;
        private TextMeshProUGUI timerLabel, infoLabel;
        private readonly List<Card> cards = new List<Card>();
        private KitCatalogue builtFor;
        private bool measured;
        private float bodyPadTop, bodyPadBottom, bodyGap, textWidth;

        private bool open;
        private bool openedForWarmup, openedForCountdown, openedForLateJoin;
        private bool sawCountdown;
        private float liveWithoutKitSince = -1f;
        private float nextAutoPickAt, nextSweepAt, nextRefreshAt;
        private PlayerInputRouter claimedRouter;

        public bool PanelShowing => panel != null && panel.activeSelf;
        public bool ChipShowing => chip != null && chip.activeSelf;
        public string TimerText => timerLabel != null ? timerLabel.text : "";
        public string InfoText => infoLabel != null ? infoLabel.text : "";

        public static KitScreen Create(Transform canvas, LobbyUiKit kit)
        {
            var go = new GameObject("Kit Screen", typeof(RectTransform));
            go.transform.SetParent(canvas, false);
            LobbyUiKit.Stretch((RectTransform)go.transform);
            Canvas own = go.AddComponent<Canvas>();
            own.overrideSorting = true;
            own.sortingOrder = SortingOrder;
            go.AddComponent<GraphicRaycaster>();
            KitScreen screen = go.AddComponent<KitScreen>();
            screen.kit = kit;
            screen.theme = kit.Theme;
            screen.BuildFrame();
            return screen;
        }

        /// <summary>Opens the screen the way the button does (what checks and drivers call).</summary>
        public void Open()
        {
            open = true;
            nextRefreshAt = 0f;
        }

        public void Close() => open = false;

        /// <summary>Clicks a kit's card the way a click does. False when the rules refuse it here.</summary>
        public bool Pick(int kitId) => KitClaims.TryPick(Catalogue(), kitId);

        private static KitCatalogue Catalogue() => MatchDirector.CountdownConfig()?.Kits;

        private void OnDisable() => ReleaseFocus();

        private void OnDestroy()
        {
            ReleaseFocus();
            IsOpen = false;
        }

        // ---- the frame: panel, heading, timer, the button ------------------------------------------

        private void BuildFrame()
        {
            LobbyBox box = kit.Box(transform, "Panel", theme.lobbyDarkColor, theme.lobbyCardRadius, theme.lobbyCardBorderColor, theme.lobbyBorderWidth);
            panel = box.Outer.gameObject;
            RectTransform rect = box.Outer;
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -theme.kitScreenTopOffset);
            ContentSizeFitter fit = panel.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            VerticalLayoutGroup column = panel.AddComponent<VerticalLayoutGroup>();
            column.padding = LobbyUiKit.Pad(theme.kitScreenPadding.x, theme.kitScreenPadding.x, theme.kitScreenPadding.y, theme.kitScreenPadding.x);
            column.spacing = theme.kitScreenPadding.y * 0.5f;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;

            HorizontalLayoutGroup head = LobbyUiKit.HGroup(panel.transform, "Heading", theme.kitScreenCardGap);
            TextMeshProUGUI title = kit.Text(head.transform, "Title", theme.kitScreenTitleText, kit.Display, theme.kitScreenTitleSize, theme.lobbyOffWhiteColor);
            LobbyUiKit.Size(title.gameObject, -1f, theme.kitScreenTitleSize * 1.5f);
            LobbyUiKit.Spacer(head.transform);
            timerLabel = kit.Text(head.transform, "Timer", "", kit.Display, theme.kitScreenTitleSize, theme.lobbyOffWhiteColor, TextAlignmentOptions.MidlineRight);
            LobbyUiKit.Size(timerLabel.gameObject, theme.kitScreenCardSize.x * 1.5f, theme.kitScreenTitleSize * 1.5f);
            timerLabel.overflowMode = TextOverflowModes.Overflow;
            timerLabel.rectTransform.pivot = new Vector2(1f, 0.5f); // the tick's pulse grows to the left, away from the close button
            LobbyButton close = kit.MakeButton(head.transform, "Close", "X", kit.Bold, theme.kitScreenRoleSize, theme.lobbyOffWhiteColor,
                theme.lobbyPanelColor, theme.lobbyCornerRadius, theme.lobbyBorderColor, theme.lobbyBorderWidth);
            LobbyUiKit.Size(close.Root, theme.kitScreenTitleSize * 1.2f, theme.kitScreenTitleSize * 1.2f);
            close.Button.onClick.AddListener(Close);

            infoLabel = kit.Text(panel.transform, "Info", "", kit.Body, theme.kitScreenRoleSize, theme.lobbyMutedColor);
            LobbyUiKit.Size(infoLabel.gameObject, -1f, theme.kitScreenRoleSize * 1.6f);

            var gridGo = new GameObject("Cards", typeof(RectTransform));
            gridGo.transform.SetParent(panel.transform, false);
            cardGrid = (RectTransform)gridGo.transform;
            GridLayoutGroup grid = gridGo.AddComponent<GridLayoutGroup>();
            cardGridLayout = grid;
            grid.cellSize = theme.kitScreenCardSize;
            grid.spacing = new Vector2(theme.kitScreenCardGap, theme.kitScreenCardGap);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = Mathf.Max(1, theme.kitScreenColumns);
            int columns = Mathf.Max(1, theme.kitScreenColumns);
            LobbyUiKit.Size(gridGo, columns * theme.kitScreenCardSize.x + (columns - 1) * theme.kitScreenCardGap);
            panel.SetActive(false);

            chipButton = kit.MakeButton(transform, "Kit Button", theme.kitScreenChipNoneText, kit.Display, theme.kitScreenChipTextSize,
                theme.lobbyOffWhiteColor, theme.lobbyPurpleColor, theme.lobbyCornerRadius, theme.lobbyPurpleColor, 0f);
            chip = chipButton.Root;
            RectTransform chipRect = chipButton.Rect;
            chipRect.anchorMin = chipRect.anchorMax = chipRect.pivot = new Vector2(1f, 0f);
            chipButton.Label.enableAutoSizing = true;
            chipButton.Label.fontSizeMin = theme.kitScreenChipTextSize * 0.6f;
            chipButton.Label.fontSizeMax = theme.kitScreenChipTextSize;
            PlaceChip();
            chipButton.Button.onClick.AddListener(Open);
            chip.SetActive(false);
        }

        // ---- the cards ----------------------------------------------------------------------------------

        private void BuildCards(KitCatalogue catalogue)
        {
            foreach (Card old in cards)
                if (old.Box != null) Destroy(old.Box.Outer.gameObject);
            cards.Clear();
            builtFor = catalogue;
            foreach (KitDefinition def in catalogue.Kits)
                if (def != null)
                    cards.Add(BuildCard(def));
            measured = false;
        }

        /// <summary>Gives every line the height its wrapped text takes and the grid the tallest card's height. Needs the labels enabled (a label
        /// of a hidden panel measures as nothing), so it runs on the first frame the panel shows after the cards are built.</summary>
        private void MeasureCards()
        {
            measured = true;
            var heights = new List<float>();
            foreach (Card card in cards)
            {
                var children = new List<float> { card.FixedHeight, 0f, theme.kitScreenRoleSize * 1.4f };
                foreach (LineParts parts in card.Lines)
                {
                    float keyHeight = LobbyUiKit.WrappedHeight(parts.Key, parts.Key.text, theme.kitScreenLineSize, theme.kitScreenKeyWidth * 4f);
                    float rowHeight = KitCardLayout.RowHeight(keyHeight, LobbyUiKit.WrappedHeight(parts.Line, parts.Line.text, theme.kitScreenLineSize, textWidth));
                    parts.Row.preferredHeight = parts.Row.minHeight = rowHeight;
                    parts.Text.preferredHeight = parts.Text.minHeight = rowHeight;
                    children.Add(rowHeight);
                }
                heights.Add(KitCardLayout.CardHeight(bodyPadTop, bodyPadBottom, bodyGap, children));
            }
            cardGridLayout.cellSize = new Vector2(theme.kitScreenCardSize.x, KitCardLayout.CellHeight(heights, theme.kitScreenCardSize.y));
            LayoutRebuilder.ForceRebuildLayoutImmediate((RectTransform)panel.transform);
        }

        private Card BuildCard(KitDefinition def)
        {
            LobbyBox box = kit.Box(cardGrid, "Kit " + def.Id, theme.kitScreenCardColor, theme.lobbyCornerRadius, theme.lobbyBorderColor, theme.kitScreenBorderWidth);
            CanvasGroup group = box.Outer.gameObject.AddComponent<CanvasGroup>();
            Button button = box.Outer.gameObject.AddComponent<Button>();
            button.targetGraphic = box.Fill;
            button.navigation = new Navigation { mode = Navigation.Mode.None };
            ColorBlock colours = ColorBlock.defaultColorBlock;
            colours.highlightedColor = new Color(0.85f, 0.85f, 0.85f, 1f);
            colours.disabledColor = Color.white; // greyed through the card's alpha instead, so text and picture grey together
            button.colors = colours;
            int kitId = def.Id;
            button.onClick.AddListener(() => Pick(kitId));

            float pad = theme.kitScreenPadding.y, bodyGap = pad * 0.3f, rowGap = pad * 0.4f;
            RectOffset bodyPad = LobbyUiKit.Pad(pad, pad, pad * 0.8f, pad * 0.6f);
            VerticalLayoutGroup body = LobbyUiKit.VGroup(box.Outer, "Body", bodyGap, TextAnchor.UpperLeft, bodyPad);
            LobbyUiKit.Stretch((RectTransform)body.transform);

            HorizontalLayoutGroup top = LobbyUiKit.HGroup(body.transform, "Top", theme.kitScreenPadding.y * 0.6f);
            var iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconGo.transform.SetParent(top.transform, false);
            Image icon = iconGo.GetComponent<Image>();
            icon.sprite = def.Icon;
            icon.preserveAspect = true;
            icon.raycastTarget = false;
            icon.enabled = def.Icon != null;
            LobbyUiKit.Size(iconGo, theme.kitScreenIconSize, theme.kitScreenIconSize);
            VerticalLayoutGroup names = LobbyUiKit.VGroup(top.transform, "Names", 0f, TextAnchor.MiddleLeft);
            LobbyUiKit.Size(names.gameObject, -1f, -1f, 1f);
            TextMeshProUGUI name = kit.Text(names.transform, "Name", def.DisplayName, kit.Display, theme.kitScreenNameSize, theme.lobbyOffWhiteColor);
            // Min heights too: a card whose lines wrap long squeezes its rows, and the display font shows no line below 1.5 x its size.
            LobbyUiKit.Size(name.gameObject, -1f, theme.kitScreenNameSize * 1.6f).minHeight = theme.kitScreenNameSize * 1.6f;
            TextMeshProUGUI role = kit.Text(names.transform, "Role", def.Role, kit.Body, theme.kitScreenRoleSize, theme.lobbyMutedColor);
            LobbyUiKit.Size(role.gameObject, -1f, theme.kitScreenRoleSize * 1.4f).minHeight = theme.kitScreenRoleSize * 1.4f;
            var lines = new List<LineParts>();
            bodyPadTop = bodyPad.top;
            bodyPadBottom = bodyPad.bottom;
            this.bodyGap = bodyGap;
            textWidth = KitCardLayout.TextWidth(theme.kitScreenCardSize.x, bodyPad.left, bodyPad.right, theme.kitScreenKeyWidth, rowGap);

            for (int i = 0; i < SlotOrder.Length; i++)
            {
                HorizontalLayoutGroup row = LobbyUiKit.HGroup(body.transform, "Line " + SlotOrder[i], theme.kitScreenPadding.y * 0.4f, TextAnchor.UpperLeft);
                string key = theme.kitScreenSlotKeys != null && i < theme.kitScreenSlotKeys.Length ? theme.kitScreenSlotKeys[i] : SlotOrder[i].ToString();
                TextMeshProUGUI keyLabel = kit.Text(row.transform, "Key", key, kit.Bold, theme.kitScreenLineSize, theme.lobbyCyanColor, TextAlignmentOptions.TopLeft);
                LobbyUiKit.Size(keyLabel.gameObject, theme.kitScreenKeyWidth).minWidth = theme.kitScreenKeyWidth;
                TextMeshProUGUI line = kit.Text(row.transform, "Text", def.LineFor(SlotOrder[i]), kit.Body, theme.kitScreenLineSize, theme.lobbyOffWhiteColor,
                    TextAlignmentOptions.TopLeft, 0f, wrap: true);
                LobbyUiKit.Size(line.gameObject, -1f, -1f, 1f);
                lines.Add(new LineParts { Row = LobbyUiKit.Size(row.gameObject), Text = LobbyUiKit.Size(line.gameObject), Key = keyLabel, Line = line });
            }

            LobbyUiKit.Spacer(body.transform).GetComponent<LayoutElement>().flexibleHeight = 1f;
            // A teammate's name is drawn as typed, never read for markup.
            TextMeshProUGUI status = kit.Text(body.transform, "Status", "", kit.Bold, theme.kitScreenRoleSize, theme.lobbyYellowColor,
                TextAlignmentOptions.MidlineRight, 0f, false, richText: false);
            LobbyUiKit.Size(status.gameObject, -1f, theme.kitScreenRoleSize * 1.4f).minHeight = theme.kitScreenRoleSize * 1.4f;

            var card = new Card { KitId = def.Id, FixedHeight = Mathf.Max(theme.kitScreenIconSize, theme.kitScreenNameSize * 1.6f + theme.kitScreenRoleSize * 1.4f), Box = box, Button = button, Group = group, Status = status };
            card.Lines.AddRange(lines);
            return card;
        }

        // ---- every frame ---------------------------------------------------------------------------------

        private void Update()
        {
            KitCatalogue catalogue = Catalogue();
            MatchDirector director = MatchDirector.Instance;
            int stage = MatchDirector.LobbyStageNow;
            if (catalogue == null || director == null || !PhotonNetwork.InRoom || stage < LobbySeatRules.LobbyWarmup || director.Phase == MatchPhase.Over)
            {
                if (!PhotonNetwork.InRoom) ResetMemory();
                Show(false, false);
                return;
            }

            if (Time.unscaledTime >= nextSweepAt)
            {
                nextSweepAt = Time.unscaledTime + SweepSeconds;
                KitClaims.MasterSweep();
            }

            Player me = PhotonNetwork.LocalPlayer;
            bool teamPlayer = Teams.TryGetPlayingTeam(me, out int team);
            KitDefinition held = KitClaims.KitDefinitionOf(me, catalogue);
            bool hasKit = held != null;
            StartState state = director.State;
            bool live = state == StartState.Live;

            if (state == StartState.CountingDown) sawCountdown = true;
            if (live && !hasKit) { if (liveWithoutKitSince < 0f) liveWithoutKitSince = Time.unscaledTime; }
            else liveWithoutKitSince = -1f;
            float secondsLiveWithoutKit = liveWithoutKitSince < 0f ? 0f : Time.unscaledTime - liveWithoutKitSince;
            bool countdownReached = state == StartState.CountingDown && PhotonNetwork.ServerTimestamp != 0
                && MatchStartRules.HasReached(PhotonNetwork.ServerTimestamp, director.LiveAtMs);

            if (KitRules.AutoPickDue(teamPlayer, hasKit, state, countdownReached, sawCountdown, secondsLiveWithoutKit, catalogue.PickSeconds)
                && Time.unscaledTime >= nextAutoPickAt)
            {
                nextAutoPickAt = Time.unscaledTime + AutoPickRetrySeconds;
                KitClaims.TryAutoPick(catalogue);
            }

            bool mayChoose = teamPlayer && KitRules.MayChoose(live, hasKit);
            if (!mayChoose)
            {
                open = false;
                Show(false, false);
                return;
            }

            // Opens by itself once per moment that asks for a pick; closing it is the player's choice after that.
            if (state == StartState.Warmup && !openedForWarmup) { openedForWarmup = true; if (!hasKit) Open(); }
            if (state == StartState.CountingDown && !openedForCountdown) { openedForCountdown = true; Open(); }
            if (live && !openedForLateJoin) { openedForLateJoin = true; if (!sawCountdown) Open(); }

            if (open && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                open = false;

            if (builtFor != catalogue) BuildCards(catalogue);
            Show(open, !open);
            if (open)
            {
                if (!measured) MeasureCards();
                FitToCanvas();
                if (Time.unscaledTime >= nextRefreshAt)
                {
                    nextRefreshAt = Time.unscaledTime + RefreshSeconds;
                    RefreshCards(catalogue, team, me.ActorNumber, held, live);
                }
                RefreshTimer(director, state, catalogue, secondsLiveWithoutKit, sawCountdown);
            }
            else
            {
                chipButton.Label.text = hasKit ? Format(theme.kitScreenChipFormat, held.DisplayName) : theme.kitScreenChipNoneText;
                PlaceChip();
            }
        }

        private void RefreshCards(KitCatalogue catalogue, int team, int me, KitDefinition held, bool live)
        {
            bool anyPlayable = false;
            foreach (Card card in cards)
            {
                KitDefinition def = catalogue.Resolve(card.KitId);
                bool playable = def != null && def.Playable;
                anyPlayable |= playable;
                int taker = KitClaims.TakerOf(team, card.KitId);
                KitCardState cardState = KitRules.CardState(playable, taker, me);
                string status = cardState == KitCardState.Mine ? theme.kitScreenMineText
                    : cardState == KitCardState.Coming ? theme.kitScreenComingText
                    : cardState == KitCardState.TakenByTeammate ? Format(theme.kitScreenTakenFormat, NameOf(taker)) : "";
                if (cardState == card.Shown && status == card.ShownStatus) continue;

                card.Shown = cardState;
                card.ShownStatus = status;
                card.Status.text = status;
                card.Status.color = cardState == KitCardState.Mine ? theme.lobbyOffWhiteColor : theme.lobbyYellowColor;
                bool grey = cardState == KitCardState.Coming || cardState == KitCardState.TakenByTeammate;
                card.Group.alpha = grey ? theme.kitScreenGreyAlpha : 1f;
                card.Button.interactable = cardState == KitCardState.Free;
                card.Box.Border.color = cardState == KitCardState.Mine ? theme.kitScreenMineColor : theme.lobbyBorderColor;
                float border = cardState == KitCardState.Mine ? theme.kitScreenBorderWidth * 2f : theme.kitScreenBorderWidth;
                card.Box.Inner.offsetMin = new Vector2(border, border);
                card.Box.Inner.offsetMax = new Vector2(-border, -border);
            }

            infoLabel.text = held != null ? Format(live ? theme.kitScreenLockedFormat : theme.kitScreenHeldFormat, held.DisplayName)
                : anyPlayable ? theme.kitScreenPickInfoText : theme.kitScreenNoneReadyText;
        }

        private void RefreshTimer(MatchDirector director, StartState state, KitCatalogue catalogue, float secondsLiveWithoutKit, bool sawCountdown)
        {
            int seconds = 0;
            float intoSecond = 0f;
            if (state == StartState.CountingDown)
            {
                seconds = director.CountdownSecondsShown;
                int msLeft = PhotonNetwork.ServerTimestamp != 0 ? unchecked(director.LiveAtMs - PhotonNetwork.ServerTimestamp) : 0;
                intoSecond = msLeft > 0 ? (msLeft % 1000) / 1000f : 0f;
                timerLabel.text = Format(theme.matchCountdownText, seconds);
            }
            else if (state == StartState.Live && !sawCountdown)
            {
                float left = Mathf.Max(0f, catalogue.PickSeconds - secondsLiveWithoutKit);
                seconds = Mathf.Max(1, Mathf.CeilToInt(left));
                intoSecond = left - Mathf.Floor(left);
                timerLabel.text = Format(theme.kitScreenLateJoinTimerFormat, seconds);
            }
            else
            {
                timerLabel.text = state == StartState.Warmup ? theme.kitScreenWarmupTimerText : "";
            }

            bool ticking = state != StartState.Warmup && KitRules.Ticks(seconds, catalogue.TickSeconds);
            timerLabel.color = ticking ? theme.lobbyYellowColor : theme.lobbyOffWhiteColor;
            float scale = ticking ? 1f + (theme.kitScreenTickPulse - 1f) * intoSecond : 1f;
            timerLabel.rectTransform.localScale = new Vector3(scale, scale, 1f);
        }

        /// <summary>Scales the panel down evenly when the window is shorter than it or too narrow to leave the bottom-right column free, never up.</summary>
        private void FitToCanvas()
        {
            RectTransform own = (RectTransform)transform;
            RectTransform rect = (RectTransform)panel.transform;
            float width = rect.rect.width, height = rect.rect.height;
            if (width <= 0f || height <= 0f) return;
            float roomAcross = ShopCornerRules.WidthBesideColumn(own.rect.width, theme.ShopCornerRightInset(), theme.ShopCornerWidth(), theme.cornerColumnGap);
            float scale = Mathf.Min(1f, Mathf.Max(0.1f, roomAcross) / width, Mathf.Max(0.1f, own.rect.height - theme.kitScreenTopOffset) / height);
            if (!Mathf.Approximately(rect.localScale.x, scale))
                rect.localScale = new Vector3(scale, scale, 1f);
        }

        /// <summary>The kit button stands just above the shop corner, as wide as it (the bottom of the corner column).</summary>
        private void PlaceChip()
        {
            RectTransform chipRect = chipButton.Rect;
            Vector2 at = new Vector2(-theme.ShopCornerRightInset(), ShopCornerRules.StackBottom(theme.ShopCornerTop(), theme.cornerColumnGap, 0f, false));
            Vector2 size = new Vector2(theme.ShopCornerWidth(), theme.kitScreenChipHeight);
            if (chipRect.anchoredPosition != at) chipRect.anchoredPosition = at;
            if (chipRect.sizeDelta != size) chipRect.sizeDelta = size;
        }

        private void Show(bool panelOn, bool chipOn)
        {
            if (panel != null && panel.activeSelf != panelOn) panel.SetActive(panelOn);
            if (chip != null && chip.activeSelf != chipOn) chip.SetActive(chipOn);
            IsOpen = panelOn;
            if (panelOn) ClaimFocus();
            else ReleaseFocus();
            if (!panelOn)
                foreach (Card card in cards) card.Shown = (KitCardState)(-1);
        }

        /// <summary>While the screen is open a click on it must not also fire the gun (the shop's way: the body's tool focus).</summary>
        private void ClaimFocus()
        {
            PhotonView view = PhotonNetwork.LocalPlayer != null ? PlayerLookup.GetPhotonViewFor(PhotonNetwork.LocalPlayer.ActorNumber) : null;
            PlayerInputRouter router = view != null ? view.GetComponentInChildren<PlayerInputRouter>(true) : null;
            if (router == claimedRouter) return;
            ReleaseFocus();
            claimedRouter = router;
            claimedRouter?.SetToolFocus(this, true);
        }

        private void ReleaseFocus()
        {
            if (claimedRouter != null) claimedRouter.SetToolFocus(this, false);
            claimedRouter = null;
        }

        /// <summary>Leaving the room forgets which moments already opened the screen, so the next lobby starts fresh.</summary>
        private void ResetMemory()
        {
            open = openedForWarmup = openedForCountdown = openedForLateJoin = sawCountdown = false;
            liveWithoutKitSince = -1f;
        }

        private static string NameOf(int actor)
        {
            Player player = PhotonNetwork.CurrentRoom?.GetPlayer(actor);
            return player != null && !string.IsNullOrEmpty(player.NickName) ? player.NickName : "#" + actor;
        }

        private static string Format(string format, object argument)
        {
            try { return string.Format(format, argument); }
            catch (System.FormatException) { return format; }
        }
    }
}
