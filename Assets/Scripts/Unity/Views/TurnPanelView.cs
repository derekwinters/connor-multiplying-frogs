using System;
using System.Collections.Generic;
using Frogs.Core;
using UnityEngine;
using UnityEngine.UI;
// UnityEngine.UI also declares a Button type — the same collision
// WorkingOutGridView.cs and GameBoardScreenView.cs work around — so the
// shared components are pulled in by explicit alias, and a bare `Button`,
// `DialogPanel`, `PileCard` or `PlayerChip` in this file always means the
// shared component's.
using Button = Frogs.Unity.UI.Button;
using ButtonKind = Frogs.Unity.UI.ButtonKind;
using CardFlipEffect = Frogs.Unity.UI.CardFlipEffect;
using DialogPanel = Frogs.Unity.UI.DialogPanel;
using DieFacePips = Frogs.Unity.UI.DieFacePips;
using FrogColours = Frogs.Unity.UI.FrogColours;
using PileCard = Frogs.Unity.UI.PileCard;
using PlayerChip = Frogs.Unity.UI.PlayerChip;
using PlayerChipState = Frogs.Unity.UI.PlayerChipState;
using RoundedRectSprite = Frogs.Unity.UI.RoundedRectSprite;

namespace Frogs.Unity.Views
{
    /// <summary>
    /// The turn panel, all three phases — docs/specs/ui/turn-panel.md and its
    /// mockups <c>turn-panel-ready-piles-beside.html</c>,
    /// <c>turn-panel-rolling.html</c> and <c>turn-panel-solving.html</c>
    /// (#405, #406).
    ///
    /// **Ready**: the three piles face down, the die resting on 1, and the
    /// panel's own `Roll`. **Rolling**: `Roll` asks Core to roll, and only
    /// then does anything move. `Roll` fades out, the hint fades in, the die
    /// plays the faces Core handed back one <see cref="DieTumbleStepDuration"/>
    /// each, jiggling, lands unturned on the rolled face and rests there for
    /// <see cref="DieSettleHold"/> while the drawn pile glows.
    ///
    /// **Solving**: the panel steps Core's <see cref="TurnPanel"/> to Solving
    /// and asks the turn to begin answering, which hands back the card. The
    /// drawn card is picked up and turned over onto the three piles, the two
    /// undrawn cards staying exactly where they are underneath it; then, over
    /// <see cref="PhaseRevealDuration"/>, the die fades out, the working-out
    /// grid and keypad fade in, and the words become `Work it out`. The card
    /// stays on screen until the answer is checked. The grid is
    /// <see cref="WorkingOutGridView"/>, a child of this panel.
    ///
    /// **It is a readout, never a source.** There is no generator here. The
    /// face, the pile and every face of the tumble come from the
    /// <see cref="ITurnPanelTurn"/>, which reads them out of Core after Core
    /// has rolled. The phase is Core's <see cref="TurnPanel"/>, which only
    /// ever steps forward.
    ///
    /// **One clock.** Everything that moves is drawn from how long it has
    /// been since `Roll` was pressed, advanced by <see cref="Advance"/>. A
    /// tap anywhere to skip is that clock jumping to the end.
    ///
    /// **Back is inert, and that is why there is no handler for it.** The
    /// router already does nothing on back for
    /// <see cref="Frogs.Core.Dialog.TurnPanel"/>, and no button here is
    /// nominated as the least destructive, which is what would otherwise turn
    /// a back press into a press of it.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class TurnPanelView : MonoBehaviour
    {
        // docs/specs/ui/turn-panel.md#named-constants — the rows Ready and
        // Rolling use, under the identical names.

        // The panel.
        public const float TurnPanelWidth = DialogPanel.DialogMaxWidth;
        public const float TurnPanelHeight = DialogPanel.DialogMaxHeight;
        public const float TurnPanelPileTop = WorkingOutGridView.KeypadTop;

        // The die.
        public const float DieFaceSize = 260f;
        public const float DieCornerRadius = 52f;
        public const float DieBorderWidth = 7f;
        public const float DiePipInset = 36f;
        public const float DiePipDiameter = 46f;
        public const float ShadowDie = 12f;
        public const float TurnPanelDieRollGap = 100f;

        // The `Roll` button.
        public const float TurnPanelRollButtonWidth = 420f;
        public const float TurnPanelRollButtonHeight = WorkingOutGridView.CheckButtonHeight;
        public const float TurnPanelRollLabelSize = 60f;
        public const float TurnPanelRollFadeDuration = 0.2f;

        // The glow.
        public const float PileGlowWidth = 10f;
        public const float PileGlowGap = 4f;
        public const float PileGlowRadius = 36f;
        public const float PileGlowFade = 0.15f;

        /// <summary>`PileGlowOffDelay`: 0.245 s into the turn-over, which is 35 % of <c>PileCardRevealDuration</c>.</summary>
        public const float PileGlowOffDelay = 0.245f;

        // The hint.
        public const float TurnPanelSkipHintSize = 28f;
        public const float TurnPanelSkipHintBottom = 32f;
        public const float TurnPanelSkipHintFade = 0.2f;

        // The timing.
        public const int DieTumbleFaceCount = 30;
        public const float DieTumbleStepDuration = 0.04f;
        public const float DieTumbleJiggle = 8f;
        public const float DieSettleHold = 0.35f;
        public const float PhaseRevealDuration = 0.25f;

        // Easy, Medium, Hard: one card for each pile, in a column.
        const int PileCount = 3;

        // The face the die rests on in Ready (turn-panel.md § The die).
        const int ReadyFace = 1;

        // ShadowDie's strength: `Ink` at 35 %.
        const float DieShadowOpacity = 0.35f;

        // A face index is the elapsed time over DieTumbleStepDuration, rounded
        // down. Elapsed time is summed from frame deltas, so a sum that should
        // land exactly on a step can fall a hair short of it; this much is
        // forgiven so that the step is not shown a frame late.
        const float StepTolerance = 0.0001f;

        const string PromptLabel = "Roll the die";
        const string SolvingPromptLabel = "Work it out";
        const string RollLabel = "Roll";
        const string SkipHintLabel = "Tap anywhere to skip";

        const string BuiltinLabelFontName = "LegacyRuntime.ttf";

        // style-guide.md's palette.
        static readonly Color InkColor = new Color32(0x1A, 0x26, 0x14, 0xFF); // `Ink`
        static readonly Color InkSoftColor = new Color32(0x3B, 0x4A, 0x33, 0xFF); // `InkSoft`
        static readonly Color ReedColor = new Color32(0x6B, 0x7A, 0x62, 0xFF); // `Reed`
        static readonly Color LimeColor = new Color32(0x87, 0xBD, 0x01, 0xFF); // `Lime`
        static readonly Color WhiteColor = Color.white; // `White`

        static Sprite s_dieSprite;
        static Sprite s_dieFaceSprite;
        static Sprite s_pipSprite;
        static Sprite s_glowSprite;

        RectTransform _rect;
        DialogPanel _dialog;
        TurnPanelSkipCatcher _scrimSkipCatcher;
        TurnPanelSkipCatcher _panelSkipCatcher;

        PlayerChip _whoseChip;
        Text _promptText;

        RectTransform _pilesRect;
        readonly List<PileCard> _pileCards = new List<PileCard>();
        Image _glow;
        CardFlipEffect _glowFlip;
        CanvasGroup _glowFade;

        RectTransform _dieRect;
        CanvasGroup _dieFade;
        Image _dieShadow;
        Image _dieBorder;
        Image _dieFaceImage;
        readonly List<Image> _pips = new List<Image>();
        readonly List<Image> _visiblePips = new List<Image>();

        CanvasGroup _rollFade;
        Button _rollButton;

        Text _skipHintText;
        CanvasGroup _skipHintFade;

        WorkingOutGridView _grid;
        CanvasGroup _gridFade;

        bool _initialized;
        ITurnPanelTurn _turn;
        ScreenRouter _router;
        TurnPanel _panel = new TurnPanel();
        IReadOnlyList<int> _tumble;
        float _rollingElapsed;
        float _solvingElapsed;
        bool _settled;
        int _dieFace = ReadyFace;
        PileCard _drawnCard;
        Vector2 _drawnCardRest;

        /// <summary>
        /// The panel has moved to Solving, by its own clock or by a tap to
        /// skip: the turn has begun answering and the card is about to be
        /// turned over. Raised once per turn.
        /// </summary>
        public event Action SolvingReached;

        /// <summary>The view's own <see cref="RectTransform"/> — the full canvas the panel covers.</summary>
        public RectTransform RectTransform
        {
            get
            {
                EnsureInitialized();
                return _rect;
            }
        }

        /// <summary>The shared Dialog this is built on, at <see cref="TurnPanelWidth"/> × <see cref="TurnPanelHeight"/>.</summary>
        public DialogPanel Dialog
        {
            get
            {
                EnsureInitialized();
                return _dialog;
            }
        }

        /// <summary>Which phase the panel is in — Core's <see cref="TurnPanel"/>, read through.</summary>
        public TurnPanelPhase Phase
        {
            get
            {
                EnsureInitialized();
                return _panel.Phase;
            }
        }

        /// <summary>A tap on the dimmed board round the panel.</summary>
        public TurnPanelSkipCatcher ScrimSkipCatcher
        {
            get
            {
                EnsureInitialized();
                return _scrimSkipCatcher;
            }
        }

        /// <summary>A tap on the panel itself.</summary>
        public TurnPanelSkipCatcher PanelSkipCatcher
        {
            get
            {
                EnsureInitialized();
                return _panelSkipCatcher;
            }
        }

        /// <summary>The active player chip in the header.</summary>
        public PlayerChip WhoseChip
        {
            get
            {
                EnsureInitialized();
                return _whoseChip;
            }
        }

        /// <summary>`Roll the die`, beside the chip.</summary>
        public Text PromptText
        {
            get
            {
                EnsureInitialized();
                return _promptText;
            }
        }

        /// <summary>`piles`: the column the three cards sit in.</summary>
        public RectTransform PilesRect
        {
            get
            {
                EnsureInitialized();
                return _pilesRect;
            }
        }

        /// <summary>The three pile cards, Easy, Medium and Hard, top to bottom.</summary>
        public IReadOnlyList<PileCard> PileCards
        {
            get
            {
                EnsureInitialized();
                return _pileCards;
            }
        }

        /// <summary>The `Lime` ring round the drawn pile's card.</summary>
        public RectTransform GlowRect
        {
            get
            {
                EnsureInitialized();
                return _glow.rectTransform;
            }
        }

        /// <summary>The glow's fade, in over <see cref="PileGlowFade"/> when the die lands.</summary>
        public CanvasGroup GlowFade
        {
            get
            {
                EnsureInitialized();
                return _glowFade;
            }
        }

        /// <summary>`die`: turned about its centre as it jiggles.</summary>
        public RectTransform DieRect
        {
            get
            {
                EnsureInitialized();
                return _dieRect;
            }
        }

        /// <summary>The die's shadow, <see cref="ShadowDie"/> straight down.</summary>
        public Image DieShadow
        {
            get
            {
                EnsureInitialized();
                return _dieShadow;
            }
        }

        /// <summary>The die's outline.</summary>
        public Image DieBorder
        {
            get
            {
                EnsureInitialized();
                return _dieBorder;
            }
        }

        /// <summary>The die's white face, inside its outline. The pips sit on this.</summary>
        public Image DieFaceImage
        {
            get
            {
                EnsureInitialized();
                return _dieFaceImage;
            }
        }

        /// <summary>Every pip place on the die, shown or not.</summary>
        public IReadOnlyList<Image> Pips
        {
            get
            {
                EnsureInitialized();
                return _pips;
            }
        }

        /// <summary>The pips the die is showing now.</summary>
        public IReadOnlyList<Image> VisiblePips
        {
            get
            {
                EnsureInitialized();
                return _visiblePips;
            }
        }

        /// <summary>The face the die is showing now.</summary>
        public int DieFace
        {
            get
            {
                EnsureInitialized();
                return _dieFace;
            }
        }

        /// <summary>The die's fade, out over <see cref="PhaseRevealDuration"/> as the grid comes in.</summary>
        public CanvasGroup DieFade
        {
            get
            {
                EnsureInitialized();
                return _dieFade;
            }
        }

        /// <summary>The card turned over in Solving, or null before then.</summary>
        public PileCard DrawnCard
        {
            get
            {
                EnsureInitialized();
                return _drawnCard;
            }
        }

        /// <summary>
        /// True once the move into Solving is over, by the clock or by a skip:
        /// the card turned over, the die gone, the grid and keypad in and live.
        /// </summary>
        public bool IsSettled
        {
            get
            {
                EnsureInitialized();
                return _settled;
            }
        }

        /// <summary>
        /// Solving's grid, keypad, `Check it` and `Help me`: the
        /// [working-out grid](docs/specs/ui/working-out-grid.md), a child of
        /// this panel and the same size as it.
        /// </summary>
        public WorkingOutGridView WorkingOutGrid
        {
            get
            {
                EnsureInitialized();
                return _grid;
            }
        }

        /// <summary>The grid's fade, in over <see cref="PhaseRevealDuration"/>. It takes no tap until the panel has settled.</summary>
        public CanvasGroup WorkingOutGridFade
        {
            get
            {
                EnsureInitialized();
                return _gridFade;
            }
        }

        /// <summary>The panel's own `Roll`, a primary button.</summary>
        public Button RollButton
        {
            get
            {
                EnsureInitialized();
                return _rollButton;
            }
        }

        /// <summary>`Roll`'s fade, out over <see cref="TurnPanelRollFadeDuration"/> once it is pressed.</summary>
        public CanvasGroup RollFade
        {
            get
            {
                EnsureInitialized();
                return _rollFade;
            }
        }

        /// <summary>`Tap anywhere to skip`.</summary>
        public Text SkipHintText
        {
            get
            {
                EnsureInitialized();
                return _skipHintText;
            }
        }

        /// <summary>The hint's fade, in over <see cref="TurnPanelSkipHintFade"/> as the tumble begins.</summary>
        public CanvasGroup SkipHintFade
        {
            get
            {
                EnsureInitialized();
                return _skipHintFade;
            }
        }

        void Awake()
        {
            EnsureInitialized();
        }

        void Update()
        {
            if (_turn == null)
            {
                return;
            }

            Advance(Time.deltaTime);
        }

        /// <summary>
        /// Opens the panel in Ready for <paramref name="turn"/>, which has not
        /// rolled yet: the three piles face down, the die on 1, `Roll` live,
        /// and no grid. Nothing about the roll is read here, because nothing
        /// has been rolled. The router is the one `Check it` navigates
        /// through, handed on to the grid; a test that only cares what the
        /// panel draws need not give one.
        /// </summary>
        /// <exception cref="ArgumentNullException"><paramref name="turn"/> is null.</exception>
        public void Initialize(ITurnPanelTurn turn, ScreenRouter router = null)
        {
            EnsureInitialized();

            _turn = turn ?? throw new ArgumentNullException(nameof(turn));
            _router = router;
            _panel = new TurnPanel();
            _tumble = null;
            _rollingElapsed = 0f;
            _solvingElapsed = 0f;
            _settled = false;
            _drawnCard = null;

            SetPrompt(PromptLabel);
            LayPilesFaceDown();

            _whoseChip.SetFrog(FrogColours.For(turn.Frog), turn.FrogName);
            _whoseChip.SetState(PlayerChipState.Active);

            _rollButton.SetDisabled(false);
            SetFade(_rollFade, 1f, interactive: true);
            SetFade(_skipHintFade, 0f, interactive: false);
            SetFade(_glowFade, 0f, interactive: false);
            SetFade(_dieFade, 1f, interactive: false);
            SetFade(_gridFade, 0f, interactive: false);

            ShowDie(ReadyFace, 0f);

            _dialog.Open();
        }

        /// <summary>
        /// Advances the panel's clock by <paramref name="deltaSeconds"/>: the
        /// shared Dialog's fade; in Rolling the fades, the tumble, the settle
        /// and the glow; and in Solving, until it settles, the pick-up, the
        /// turn-over and the phase reveal. Public so an EditMode test can drive time
        /// directly, the same reasoning as <c>TitleScreenView.AdvanceFade</c>.
        /// </summary>
        public void Advance(float deltaSeconds)
        {
            EnsureInitialized();

            var delta = Mathf.Max(deltaSeconds, 0f);
            _dialog.AdvanceFade(delta);

            if (_panel.Phase == TurnPanelPhase.Rolling)
            {
                _rollingElapsed += delta;
                ApplyRolling();

                var rollingDuration = TumbleDuration() + DieSettleHold;

                if (_rollingElapsed < rollingDuration)
                {
                    return;
                }

                // Whatever of this step is left over belongs to Solving, so
                // one long step lands where the clock says rather than a step
                // behind it.
                delta = _rollingElapsed - rollingDuration;
                EnterSolving();
            }

            if (_panel.Phase != TurnPanelPhase.Solving || _settled)
            {
                return;
            }

            _solvingElapsed += delta;

            if (_solvingElapsed >= SolvingRevealDuration())
            {
                Settle();
                return;
            }

            ApplySolving();
        }

        /// <summary>
        /// TP-8: jumps from wherever the animation has got to straight to the
        /// settled Solving state: the die gone, the drawn card turned over in
        /// its final place, the other two where they always were, the glow
        /// off, the grid and keypad in, the words `Work it out`, the hint
        /// gone. Does nothing before `Roll`, when there is nothing to skip,
        /// and nothing once settled, when there is nothing left.
        /// </summary>
        public void Skip()
        {
            EnsureInitialized();

            if (_panel.Phase == TurnPanelPhase.Ready || _settled)
            {
                return;
            }

            if (_panel.Phase == TurnPanelPhase.Rolling)
            {
                EnterSolving();
            }

            Settle();
        }

        // Unity does not run Awake() on AddComponent outside play mode — the
        // same guard every view here has.
        void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;

            BuildHierarchy();
        }

        void BuildHierarchy()
        {
            _rect = GetComponent<RectTransform>();
            if (_rect == null)
            {
                _rect = gameObject.AddComponent<RectTransform>();
            }

            _dialog = GetComponent<DialogPanel>();
            if (_dialog == null)
            {
                _dialog = gameObject.AddComponent<DialogPanel>();
            }

            _dialog.SetSize(TurnPanelWidth, TurnPanelHeight);

            _scrimSkipCatcher = AddSkipCatcher(_dialog.Scrim.gameObject);
            _panelSkipCatcher = AddSkipCatcher(_dialog.PanelRect.gameObject);

            BuildHeader();
            BuildPiles();
            BuildStage();
            BuildHint();
            BuildGrid();

            ShowDie(ReadyFace, 0f);
        }

        TurnPanelSkipCatcher AddSkipCatcher(GameObject target)
        {
            var catcher = target.GetComponent<TurnPanelSkipCatcher>();
            if (catcher == null)
            {
                catcher = target.AddComponent<TurnPanelSkipCatcher>();
            }

            catcher.Tapped += Skip;
            return catcher;
        }

        // `header`: the working-out grid's header band, unchanged — the chip
        // at the content's left edge GridHeaderTop down, the words
        // GridHeaderGap after it.
        void BuildHeader()
        {
            var headerGO = new GameObject("Header", typeof(RectTransform));
            var headerRect = (RectTransform)headerGO.transform;
            headerRect.SetParent(_dialog.PanelRect, worldPositionStays: false);
            PlaceTopLeft(headerRect, DialogPanel.DialogPadding, WorkingOutGridView.GridHeaderTop, ContentWidth(), PlayerChip.PlayerChipHeight);

            var chipGO = new GameObject("WhoseChip", typeof(RectTransform));
            var chipRect = (RectTransform)chipGO.transform;
            chipRect.SetParent(headerRect, worldPositionStays: false);
            chipRect.anchorMin = new Vector2(0f, 0.5f);
            chipRect.anchorMax = new Vector2(0f, 0.5f);
            chipRect.pivot = new Vector2(0f, 0.5f);
            chipRect.anchoredPosition = Vector2.zero;
            _whoseChip = chipGO.AddComponent<PlayerChip>();

            // Unity does not run Awake() on AddComponent outside play mode,
            // and the chip sizes itself when it builds. Touch its rect so it
            // builds now.
            chipRect = _whoseChip.RectTransform;

            _promptText = BuildText("Prompt", headerRect, WorkingOutGridView.GridPromptSize, InkSoftColor, TextAnchor.MiddleLeft);

            var promptRect = _promptText.rectTransform;
            promptRect.anchorMin = new Vector2(0f, 0.5f);
            promptRect.anchorMax = new Vector2(0f, 0.5f);
            promptRect.pivot = new Vector2(0f, 0.5f);
            promptRect.anchoredPosition = new Vector2(PlayerChip.PlayerChipWidth + WorkingOutGridView.GridHeaderGap, 0f);

            SetPrompt(PromptLabel);
        }

        // The words are as wide as they need, GridHeaderGap after the chip.
        void SetPrompt(string words)
        {
            _promptText.text = words;
            _promptText.rectTransform.sizeDelta = new Vector2(_promptText.preferredWidth, WorkingOutGridView.GridPromptSize);
        }

        // `piles`: pinned to the content's left edge, TurnPanelPileTop down,
        // a column PileCardLongSide wide holding Easy, Medium and Hard
        // PileCardGap apart. The glow is built first so the cards lie on it.
        void BuildPiles()
        {
            var pilesGO = new GameObject("Piles", typeof(RectTransform));
            _pilesRect = (RectTransform)pilesGO.transform;
            _pilesRect.SetParent(_dialog.PanelRect, worldPositionStays: false);
            PlaceTopLeft(_pilesRect, DialogPanel.DialogPadding, TurnPanelPileTop, PileCard.PileCardLongSide, PileColumnHeight());

            BuildGlow();

            var piles = new[] { Pile.Easy, Pile.Medium, Pile.Hard };

            for (var index = 0; index < piles.Length; index++)
            {
                var cardGO = new GameObject(piles[index] + "Pile", typeof(RectTransform));
                var cardRect = (RectTransform)cardGO.transform;
                cardRect.SetParent(_pilesRect, worldPositionStays: false);

                var card = cardGO.AddComponent<PileCard>();
                card.SetPile(piles[index]);

                _pileCards.Add(card);
            }

            LayPilesFaceDown();
        }

        // Every card face down where it lies, Easy at the top, PileCardGap
        // apart, in Easy-Medium-Hard order over the glow: how every turn
        // starts, the last turn's drawn card included.
        void LayPilesFaceDown()
        {
            _glow.rectTransform.SetAsFirstSibling();
            _glow.rectTransform.localRotation = Quaternion.identity;
            _glow.rectTransform.localScale = Vector3.one;
            _glowFlip.SetFlip(0f);

            for (var index = 0; index < _pileCards.Count; index++)
            {
                var card = _pileCards[index];
                card.LieFaceDown();
                card.RectTransform.SetAsLastSibling();

                PlaceTopLeft(
                    card.RectTransform,
                    0f,
                    PileTop(index),
                    PileCard.PileCardLongSide,
                    PileCard.PileCardShortSide);
            }

            PlaceGlowRound(0);
        }

        static float PileTop(int index)
        {
            return index * (PileCard.PileCardShortSide + PileCard.PileCardGap);
        }

        // The glow: a Lime ring PileGlowWidth wide, PileGlowGap clear of the
        // card's edge, its outer corner PileGlowRadius. Placed round the
        // drawn card once there is one.
        void BuildGlow()
        {
            var glowGO = new GameObject("Glow", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            _glow = glowGO.GetComponent<Image>();
            _glow.sprite = GlowSprite;
            _glow.type = Image.Type.Sliced;
            _glow.color = LimeColor;
            _glow.raycastTarget = false;
            _glow.rectTransform.SetParent(_pilesRect, worldPositionStays: false);

            _glowFade = glowGO.GetComponent<CanvasGroup>();

            // It flips with the card, in the card's perspective, about its own
            // centre, which is the card's.
            _glowFlip = glowGO.AddComponent<CardFlipEffect>();
            _glowFlip.Configure(_glow.rectTransform, PileCard.PileCardFlipPerspective);

            PlaceGlowRound(0);
        }

        // The ring's pivot is the card's centre, so it can grow and turn with
        // the card as the card is picked up and turned over.
        void PlaceGlowRound(int cardIndex)
        {
            var reach = PileGlowGap + PileGlowWidth;
            var glow = _glow.rectTransform;

            glow.anchorMin = new Vector2(0f, 1f);
            glow.anchorMax = new Vector2(0f, 1f);
            glow.pivot = new Vector2(0.5f, 0.5f);
            glow.sizeDelta = new Vector2(
                PileCard.PileCardLongSide + (2f * reach),
                PileCard.PileCardShortSide + (2f * reach));
            glow.anchoredPosition = new Vector2(
                PileCard.PileCardLongSide / 2f,
                -(PileTop(cardIndex) + (PileCard.PileCardShortSide / 2f)));
        }

        // The stage: from the right edge of `piles` to the content's right
        // edge. The die and `Roll` are centred in it across, one above the
        // other TurnPanelDieRollGap apart, and the pair is centred down the
        // pile column. An odd pixel goes right, or down.
        void BuildStage()
        {
            var stageLeft = DialogPanel.DialogPadding + PileCard.PileCardLongSide;
            var stageWidth = ContentWidth() - PileCard.PileCardLongSide;
            var groupHeight = DieFaceSize + TurnPanelDieRollGap + TurnPanelRollButtonHeight;
            var dieTop = TurnPanelPileTop + Mathf.Floor((PileColumnHeight() - groupHeight) / 2f);

            BuildDie(stageLeft + Mathf.Floor((stageWidth - DieFaceSize) / 2f), dieTop);
            BuildRoll(
                stageLeft + Mathf.Floor((stageWidth - TurnPanelRollButtonWidth) / 2f),
                dieTop + DieFaceSize + TurnPanelDieRollGap);
        }

        // `die`: a White square with an Ink outline and an Ink shadow straight
        // down, pips on a three-by-three grid DiePipInset in from the inside
        // of the outline. Its pivot is its centre, so it jiggles in place.
        void BuildDie(float left, float top)
        {
            var dieGO = new GameObject("Die", typeof(RectTransform), typeof(CanvasGroup));
            _dieRect = (RectTransform)dieGO.transform;
            _dieFade = dieGO.GetComponent<CanvasGroup>();
            _dieRect.SetParent(_dialog.PanelRect, worldPositionStays: false);
            _dieRect.anchorMin = new Vector2(0f, 1f);
            _dieRect.anchorMax = new Vector2(0f, 1f);
            _dieRect.pivot = new Vector2(0.5f, 0.5f);
            _dieRect.sizeDelta = new Vector2(DieFaceSize, DieFaceSize);
            _dieRect.anchoredPosition = new Vector2(left + (DieFaceSize / 2f), -(top + (DieFaceSize / 2f)));

            var shadowColour = InkColor;
            shadowColour.a = DieShadowOpacity;
            _dieShadow = AddImage("Shadow", _dieRect, DieSprite, shadowColour);
            Fill(_dieShadow.rectTransform, 0f);
            _dieShadow.rectTransform.anchoredPosition = new Vector2(0f, -ShadowDie);

            _dieBorder = AddImage("Outline", _dieRect, DieSprite, InkColor);
            Fill(_dieBorder.rectTransform, 0f);

            _dieFaceImage = AddImage("Face", _dieRect, DieFaceSprite, WhiteColor);
            Fill(_dieFaceImage.rectTransform, DieBorderWidth);

            var cell = (DieFaceSize - (2f * DieBorderWidth) - (2f * DiePipInset)) / DieFacePips.Across;

            for (var place = 0; place < DieFacePips.Places; place++)
            {
                var pip = AddImage("Pip", _dieFaceImage.rectTransform, PipSprite, InkColor);
                var pipRect = pip.rectTransform;
                pipRect.anchorMin = new Vector2(0.5f, 0.5f);
                pipRect.anchorMax = new Vector2(0.5f, 0.5f);
                pipRect.pivot = new Vector2(0.5f, 0.5f);
                pipRect.sizeDelta = new Vector2(DiePipDiameter, DiePipDiameter);
                pipRect.anchoredPosition = new Vector2(
                    (DieFacePips.ColumnOf(place) - 1) * cell,
                    (1 - DieFacePips.RowOf(place)) * cell);
                _pips.Add(pip);
            }
        }

        // `roll`: the shared primary Button at TurnPanelRollButtonWidth ×
        // TurnPanelRollButtonHeight, its label TurnPanelRollLabelSize, inside
        // a holder whose fade is TurnPanelRollFadeDuration. Not nominated as
        // the least destructive button: back is inert here.
        void BuildRoll(float left, float top)
        {
            var holderGO = new GameObject("Roll", typeof(RectTransform), typeof(CanvasGroup));
            var holder = (RectTransform)holderGO.transform;
            holder.SetParent(_dialog.PanelRect, worldPositionStays: false);
            PlaceTopLeft(holder, left, top, TurnPanelRollButtonWidth, TurnPanelRollButtonHeight);
            _rollFade = holderGO.GetComponent<CanvasGroup>();

            var buttonGO = new GameObject(RollLabel, typeof(RectTransform));
            var buttonRect = (RectTransform)buttonGO.transform;
            buttonRect.SetParent(holder, worldPositionStays: false);
            buttonRect.anchorMin = new Vector2(0.5f, 0.5f);
            buttonRect.anchorMax = new Vector2(0.5f, 0.5f);
            buttonRect.pivot = new Vector2(0.5f, 0.5f);
            buttonRect.anchoredPosition = Vector2.zero;

            _rollButton = buttonGO.AddComponent<Button>();
            _rollButton.SetKind(ButtonKind.Primary);
            _rollButton.SetLabelText(RollLabel);
            _rollButton.SetLabelSize(TurnPanelRollLabelSize);
            _rollButton.SetSize(TurnPanelRollButtonWidth, TurnPanelRollButtonHeight);
            _rollButton.Clicked += HandleRollClicked;
        }

        // `hint`: its right edge on the content's, its bottom
        // TurnPanelSkipHintBottom above the panel's bottom edge.
        void BuildHint()
        {
            _skipHintText = BuildText("SkipHint", _dialog.PanelRect, TurnPanelSkipHintSize, ReedColor, TextAnchor.LowerRight);
            _skipHintText.fontStyle = FontStyle.Bold;
            _skipHintText.text = SkipHintLabel;

            var hintRect = _skipHintText.rectTransform;
            hintRect.anchorMin = new Vector2(1f, 0f);
            hintRect.anchorMax = new Vector2(1f, 0f);
            hintRect.pivot = new Vector2(1f, 0f);
            hintRect.sizeDelta = new Vector2(ContentWidth(), TurnPanelSkipHintSize);
            hintRect.anchoredPosition = new Vector2(-DialogPanel.DialogPadding, TurnPanelSkipHintBottom);

            _skipHintFade = _skipHintText.gameObject.AddComponent<CanvasGroup>();
        }

        // `grid` and `keypad`, with `Help me` in the header band: the
        // working-out grid, laid over the whole panel so it measures its
        // regions from the panel's edges as the spec does, drawn last, and
        // faded out until Solving. It draws nothing of its own where the card
        // lies, so the card shows beside it.
        void BuildGrid()
        {
            var gridGO = new GameObject("WorkingOutGrid", typeof(RectTransform), typeof(CanvasGroup));
            var gridRect = (RectTransform)gridGO.transform;
            gridRect.SetParent(_dialog.PanelRect, worldPositionStays: false);
            _gridFade = gridGO.GetComponent<CanvasGroup>();

            _grid = gridGO.AddComponent<WorkingOutGridView>();

            // Unity does not run Awake() on AddComponent outside play mode;
            // reading its rect is what makes it build.
            gridRect = _grid.RectTransform;

            SetFade(_gridFade, 0f, interactive: false);
        }

        // TP-2: `Roll` rolls in Core, and only then does anything move.
        void HandleRollClicked()
        {
            if (_turn == null || _panel.Phase != TurnPanelPhase.Ready)
            {
                return;
            }

            _turn.Roll(DieTumbleFaceCount);
            _tumble = _turn.TumbleFaces;

            _panel.MoveTo(TurnPanelPhase.Rolling);

            _rollButton.SetDisabled(true);
            _rollFade.interactable = false;
            _rollFade.blocksRaycasts = false;

            PlaceGlowRound(_pileCards.FindIndex(card => card.Pile == _turn.Pile));

            _rollingElapsed = 0f;
            ApplyRolling();
        }

        // Rolling, drawn at whatever moment it has reached.
        void ApplyRolling()
        {
            _rollFade.alpha = 1f - Mathf.Clamp01(_rollingElapsed / TurnPanelRollFadeDuration);
            _skipHintFade.alpha = Mathf.Clamp01(_rollingElapsed / TurnPanelSkipHintFade);

            var last = _tumble.Count - 1;
            var index = Mathf.Min(Mathf.FloorToInt((_rollingElapsed + StepTolerance) / DieTumbleStepDuration), last);

            // TP-4: clockwise on the first face, anticlockwise on the second,
            // and so on; unturned on the last. Unity's Z is anticlockwise-
            // positive, so clockwise is negative.
            var jiggle = index == last ? 0f : (index % 2 == 0 ? -DieTumbleJiggle : DieTumbleJiggle);
            ShowDie(_tumble[index], jiggle);

            // TP-5: the glow fades in as the last face's step ends and the die
            // starts to rest.
            _glowFade.alpha = Mathf.Clamp01((_rollingElapsed - TumbleDuration()) / PileGlowFade);
        }

        // Rolling -> Solving, the one step Core's panel allows: the die on the
        // rolled face, unturned, and the turn told to begin answering, which
        // hands back the card. The card's front is written before it can be
        // seen, the grid is dealt that card behind its fade, and the drawn
        // card is lifted above the other two, with the glow just under it.
        void EnterSolving()
        {
            ShowDie(_turn.Face, 0f);
            SetFade(_rollFade, 0f, interactive: false);

            _panel.MoveTo(TurnPanelPhase.Solving);
            _solvingElapsed = 0f;

            var answering = _turn.BeginAnswering();

            _drawnCard = _pileCards.Find(card => card.Pile == _turn.Pile);
            _drawnCardRest = _drawnCard.RectTransform.anchoredPosition;
            _drawnCard.ShowProblem(answering.Card);

            _glow.rectTransform.SetAsLastSibling();
            _drawnCard.RectTransform.SetAsLastSibling();

            _grid.Initialize(answering, _router);

            var handler = SolvingReached;
            if (handler != null)
            {
                handler();
            }
        }

        // Solving, drawn at whatever moment the move into it has reached
        // (turn-panel.md § The timing, from 1.55 s): the pick-up, the hold,
        // the turn-over with the glow going PileGlowOffDelay into it, then
        // the phase reveal.
        void ApplySolving()
        {
            var time = _solvingElapsed;
            var turnOverStart = PileCard.PileCardLiftDuration + PileCard.PileCardLiftHold;
            var phaseRevealStart = turnOverStart + PileCard.PileCardRevealDuration;

            if (time < turnOverStart)
            {
                _drawnCard.PickUp(time / PileCard.PileCardLiftDuration);
            }
            else
            {
                _drawnCard.TurnOver((time - turnOverStart) / PileCard.PileCardRevealDuration, _drawnCardRest, Landing());
            }

            _glowFade.alpha = 1f - Mathf.Clamp01((time - turnOverStart - PileGlowOffDelay) / PileGlowFade);
            FollowGlow();

            if (time < phaseRevealStart)
            {
                return;
            }

            // TP-7: the words change as the fade starts; the die goes and the
            // grid comes in where they stand; the hint fades out.
            SetPrompt(SolvingPromptLabel);

            var revealed = Mathf.Clamp01((time - phaseRevealStart) / PhaseRevealDuration);
            _dieFade.alpha = 1f - revealed;
            _gridFade.alpha = revealed;
            _skipHintFade.alpha = 1f - Mathf.Clamp01((time - phaseRevealStart) / TurnPanelSkipHintFade);
        }

        // The settled Solving state (TP-8), reached by the clock or by a skip,
        // and only then does the grid take a tap: the tap that skips does
        // not reach the grid underneath.
        void Settle()
        {
            _settled = true;
            _solvingElapsed = SolvingRevealDuration();

            _drawnCard.TurnOver(1f, _drawnCardRest, Landing());

            ShowDie(_turn.Face, 0f);
            SetPrompt(SolvingPromptLabel);

            SetFade(_rollFade, 0f, interactive: false);
            SetFade(_skipHintFade, 0f, interactive: false);
            SetFade(_glowFade, 0f, interactive: false);
            SetFade(_dieFade, 0f, interactive: false);
            SetFade(_gridFade, 1f, interactive: true);
        }

        // Where the drawn card's own rect sits when its centre is on the
        // centre of the three piles' footprint: the middle card's place. The
        // card moves by PileCardShortSide + PileCardGap, down for Easy, not at
        // all for Medium, up for Hard.
        static Vector2 Landing()
        {
            return new Vector2(0f, -PileTop(PileCount / 2));
        }

        // The glow goes with the card: centred on it, grown, turned and
        // flipped as it is.
        void FollowGlow()
        {
            var card = _drawnCard.RectTransform;
            var follower = _glow.rectTransform;
            follower.anchoredPosition = card.anchoredPosition
                + new Vector2(PileCard.PileCardLongSide / 2f, -PileCard.PileCardShortSide / 2f);
            follower.localRotation = _drawnCard.BodyRect.localRotation;
            follower.localScale = _drawnCard.BodyRect.localScale;
            _glowFlip.SetFlip(_drawnCard.Flip);
        }

        // From the move into Solving to settled: pick-up, hold, turn-over and
        // the phase reveal. 1.4 s.
        static float SolvingRevealDuration()
        {
            return PileCard.PileCardLiftDuration
                + PileCard.PileCardLiftHold
                + PileCard.PileCardRevealDuration
                + PhaseRevealDuration;
        }

        // Every face is held for DieTumbleStepDuration, the last included:
        // 30 faces is 1.2 s.
        float TumbleDuration()
        {
            return _tumble.Count * DieTumbleStepDuration;
        }

        void ShowDie(int face, float turn)
        {
            _dieFace = face;
            _dieRect.localEulerAngles = new Vector3(0f, 0f, turn);

            _visiblePips.Clear();

            for (var place = 0; place < _pips.Count; place++)
            {
                var shows = DieFacePips.Shows(face, place);
                _pips[place].gameObject.SetActive(shows);

                if (shows)
                {
                    _visiblePips.Add(_pips[place]);
                }
            }
        }

        static void SetFade(CanvasGroup group, float alpha, bool interactive)
        {
            group.alpha = alpha;
            group.interactable = interactive;
            group.blocksRaycasts = interactive;
        }

        static float ContentWidth()
        {
            return TurnPanelWidth - (2f * DialogPanel.DialogPadding);
        }

        static float PileColumnHeight()
        {
            return (PileCount * PileCard.PileCardShortSide) + ((PileCount - 1) * PileCard.PileCardGap);
        }

        static Sprite DieSprite
        {
            get
            {
                if (s_dieSprite == null)
                {
                    s_dieSprite = RoundedRectSprite.CreateRoundedRect(Mathf.RoundToInt(DieCornerRadius));
                }

                return s_dieSprite;
            }
        }

        // The face's corner is the outline's inner edge: DieCornerRadius less
        // DieBorderWidth.
        static Sprite DieFaceSprite
        {
            get
            {
                if (s_dieFaceSprite == null)
                {
                    s_dieFaceSprite = RoundedRectSprite.CreateRoundedRect(Mathf.RoundToInt(DieCornerRadius - DieBorderWidth));
                }

                return s_dieFaceSprite;
            }
        }

        // A rounded rect whose radius is half its size is a circle.
        static Sprite PipSprite
        {
            get
            {
                if (s_pipSprite == null)
                {
                    s_pipSprite = RoundedRectSprite.CreateRoundedRect(Mathf.RoundToInt(DiePipDiameter / 2f));
                }

                return s_pipSprite;
            }
        }

        static Sprite GlowSprite
        {
            get
            {
                if (s_glowSprite == null)
                {
                    s_glowSprite = RoundedRectSprite.CreateRoundedRing(
                        Mathf.RoundToInt(PileGlowRadius),
                        Mathf.RoundToInt(PileGlowWidth));
                }

                return s_glowSprite;
            }
        }

        static Image AddImage(string name, RectTransform parent, Sprite sprite, Color colour)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.type = Image.Type.Sliced;
            image.color = colour;
            image.raycastTarget = false;
            image.rectTransform.SetParent(parent, worldPositionStays: false);
            return image;
        }

        static Text BuildText(string name, RectTransform parent, float size, Color colour, TextAnchor alignment)
        {
            var textGO = new GameObject(name, typeof(RectTransform), typeof(Text));
            var text = textGO.GetComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>(BuiltinLabelFontName);
            text.fontSize = (int)size;
            text.color = colour;
            text.alignment = alignment;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.rectTransform.SetParent(parent, worldPositionStays: false);
            return text;
        }

        // Top-left anchored, measured from the parent's top-left corner: the
        // way the spec measures every position on the panel.
        static void PlaceTopLeft(RectTransform rect, float left, float top, float width, float height)
        {
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0f, 1f);
            rect.sizeDelta = new Vector2(width, height);
            rect.anchoredPosition = new Vector2(left, -top);
        }

        static void Fill(RectTransform rect, float inset)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.offsetMin = new Vector2(inset, inset);
            rect.offsetMax = new Vector2(-inset, -inset);
        }
    }
}
