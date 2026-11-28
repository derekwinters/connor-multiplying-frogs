using System;
using System.Collections.Generic;
using Frogs.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Frogs.Unity.UI
{
    /// <summary>
    /// One pile, drawn as a card, face down — docs/specs/ui/shared-components.md
    /// § Pile card, PC-1 to PC-4, and its mockup <c>pile-card.html</c> (#405).
    ///
    /// The back is a little pond: the water tile over <c>PondWater</c>, two
    /// lily pads with their notches facing apart, a white die picture on each
    /// pad showing the two faces that reach this pile, and a log carved with
    /// the pile's name. Everything is clipped to the inside of the card's
    /// <c>Ink</c> outline, which is what makes the tops of the pads look as if
    /// they run under the card's edge.
    ///
    /// **It is told which pile it is, and works nothing else out.** Which two
    /// faces reach a pile is Core's rule (<see cref="Roll.PileForFace"/>), and
    /// this card asks Core rather than keeping a second copy of the mapping.
    /// The pads' turns are fixed per pile (<see cref="PadTurnFor"/>), never
    /// random, so a card looks the same every time.
    ///
    /// It takes no input: the roll picks the card, never the player. The
    /// front, the pick-up and the turn-over (PC-5 to PC-7) are #406's.
    ///
    /// **Every number is in card units, measured from the card's outer
    /// edge, outline included**, the way the spec measures them.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class PileCard : MonoBehaviour
    {
        // shared-components.md § Pile card — The card and its proportions.
        public const float PileCardShortSide = 200f;
        public const float PileCardLongSide = 360f;
        public const float PileCardGap = 24f;
        public const float PileCardRadius = 26f;
        public const float PileCardBorderWidth = 6f;
        public const float ShadowPileCard = 10f;

        // shared-components.md § Pile card — The back.
        public const float PileCardWaterTileSize = 256f;
        public const float PileCardPadSize = 114f;
        public const float PileCardPadGap = 36f;
        public const float PileCardPadLeft = 48f;
        public const float PileCardPadTop = 2f;
        public const float PileCardPadOutline = 3f;
        public const float ShadowPileCardPad = 6f;
        public const float PileCardDieFaceSize = 56f;
        public const float PileCardDieFaceGap = 94f;
        public const float PileCardDieFaceRadius = 11f;
        public const float PileCardDieFaceOutline = 4f;
        public const float PileCardDiePipDiameter = 10f;
        public const float PileCardDiePipPitch = 12f;
        public const float PileCardLogWidth = 228f;
        public const float PileCardLogHeight = 52f;
        public const float PileCardLogBottom = 16f;
        public const float PileCardLogRadius = 20f;
        public const float PileCardLogOutline = 5f;
        public const float PileCardLogEndWidth = 30f;
        public const float ShadowPileCardLog = 6f;
        public const float PileCardNameSize = 34f;
        public const float PileCardNameOutline = 6f;

        // `PileCardPadTurn`, per pile. The spec writes turns clockwise-
        // positive; Unity's Z is anticlockwise-positive, so these are the
        // spec's own "+15, −20, +30".
        const float EasyPadTurn = 15f;
        const float MediumPadTurn = -20f;
        const float HardPadTurn = 30f;

        // The left pad is render A turned a half turn more than the right, so
        // the two notches face away from each other (PC-2).
        const float LeftPadHalfTurn = 180f;

        // `PileCardLogEndWidth`'s row: the cut end stands 4 past the log's
        // right end, "so the log starts 64 from the card's left edge and the
        // pair is centred". Named here because the row gives it no name of
        // its own.
        const float LogEndOverhang = 4f;

        // `PileCardNameSize`'s row: 0.03 em of letter spacing.
        const float NameTrackingEm = 0.03f;

        // The shadows' strengths, from the same rows: `Ink` at 35 % under the
        // card, 30 % under the pads and the log.
        const float CardShadowOpacity = 0.35f;
        const float PadShadowOpacity = 0.30f;
        const float LogShadowOpacity = 0.30f;

        // The committed art, for Resources.Load: the documentation images the
        // spec names (docs/specs/ui/images/pile-card/), copied unchanged to
        // Assets/Art/PileCard/Resources/PileCard/ the way the board's water
        // tile sits under Assets/Art/Water/Resources/Water/.
        const string WaterResource = "PileCard/water";
        const string PadAResource = "PileCard/lily-pad-a";
        const string PadBResource = "PileCard/lily-pad-b";
        const string BarkResource = "PileCard/log-bark";

        // log-bark.jpg is 440 × 152. Its shape, not read off the imported
        // texture, because an importer that rescales a non-power-of-two image
        // changes the texture's width and height but not the picture's.
        const float BarkArtWidth = 440f;
        const float BarkArtHeight = 152f;

        // A circle, drawn unsliced and stretched, is an ellipse: the log's cut
        // end. Its radius is only the texture's resolution.
        const int EllipseSpriteRadius = 32;

        // The words on the log are exactly these (PC-4's invariant).
        const string EasyName = "Easy";
        const string MediumName = "Medium";
        const string HardName = "Hard";

        const string BuiltinLabelFontName = "LegacyRuntime.ttf";

        // style-guide.md's palette.
        static readonly Color InkColor = new Color32(0x1A, 0x26, 0x14, 0xFF); // `Ink`
        static readonly Color WhiteColor = Color.white; // `White`
        static readonly Color LogCarveColor = new Color32(0xF4, 0xDD, 0xB8, 0xFF); // `LogCarve`
        static readonly Color LogEndColor = new Color32(0xD9, 0x8A, 0x2B, 0xFF); // `LogEnd`

        static readonly Dictionary<int, Sprite> s_roundedSprites = new Dictionary<int, Sprite>();
        static Sprite s_ellipseSprite;
        static Texture2D s_water;
        static Texture2D s_padA;
        static Texture2D s_padB;
        static Texture2D s_bark;

        RectTransform _rect;
        RectTransform _content;
        RawImage _water;
        RectTransform _leftPadSlot;
        RectTransform _rightPadSlot;
        RawImage _leftPad;
        RawImage _rightPad;
        RawImage _leftPadShadow;
        RawImage _rightPadShadow;
        RectTransform _leftDieRect;
        RectTransform _rightDieRect;
        readonly List<Image> _leftPips = new List<Image>();
        readonly List<Image> _rightPips = new List<Image>();
        RectTransform _logRect;
        RectTransform _logEndRect;
        Text _nameText;

        bool _initialized;
        Pile _pile;
        int _leftFace;
        int _rightFace;

        /// <summary>The card's own rect, <see cref="PileCardLongSide"/> × <see cref="PileCardShortSide"/>.</summary>
        public RectTransform RectTransform
        {
            get
            {
                EnsureInitialized();
                return _rect;
            }
        }

        /// <summary>Which pile this card is.</summary>
        public Pile Pile
        {
            get
            {
                EnsureInitialized();
                return _pile;
            }
        }

        /// <summary>
        /// True while the card shows its back. Every card is face down in
        /// Ready and Rolling; turning one over is #406's.
        /// </summary>
        public bool IsFaceDown
        {
            get { return true; }
        }

        /// <summary>The water: the pond-water tile over <c>PondWater</c>.</summary>
        public RawImage Water
        {
            get
            {
                EnsureInitialized();
                return _water;
            }
        }

        /// <summary>Where the left pad sits, unturned: <see cref="PileCardPadSize"/> square.</summary>
        public RectTransform LeftPadSlot
        {
            get
            {
                EnsureInitialized();
                return _leftPadSlot;
            }
        }

        /// <summary>Where the right pad sits, unturned.</summary>
        public RectTransform RightPadSlot
        {
            get
            {
                EnsureInitialized();
                return _rightPadSlot;
            }
        }

        /// <summary>The left pad: render A, turned 180° plus the pile's pad turn.</summary>
        public RawImage LeftPad
        {
            get
            {
                EnsureInitialized();
                return _leftPad;
            }
        }

        /// <summary>The right pad: render B, turned by the pile's pad turn.</summary>
        public RawImage RightPad
        {
            get
            {
                EnsureInitialized();
                return _rightPad;
            }
        }

        /// <summary>The die picture on the left pad.</summary>
        public RectTransform LeftDieRect
        {
            get
            {
                EnsureInitialized();
                return _leftDieRect;
            }
        }

        /// <summary>The die picture on the right pad.</summary>
        public RectTransform RightDieRect
        {
            get
            {
                EnsureInitialized();
                return _rightDieRect;
            }
        }

        /// <summary>The lower of the pile's two faces, on the left pad.</summary>
        public int LeftFace
        {
            get
            {
                EnsureInitialized();
                return _leftFace;
            }
        }

        /// <summary>The higher of the pile's two faces, on the right pad.</summary>
        public int RightFace
        {
            get
            {
                EnsureInitialized();
                return _rightFace;
            }
        }

        /// <summary>Every pip place on the left die picture, shown or not.</summary>
        public IReadOnlyList<Image> LeftPips
        {
            get
            {
                EnsureInitialized();
                return _leftPips;
            }
        }

        /// <summary>Every pip place on the right die picture, shown or not.</summary>
        public IReadOnlyList<Image> RightPips
        {
            get
            {
                EnsureInitialized();
                return _rightPips;
            }
        }

        /// <summary>The log's body, <see cref="PileCardLogWidth"/> × <see cref="PileCardLogHeight"/>.</summary>
        public RectTransform LogRect
        {
            get
            {
                EnsureInitialized();
                return _logRect;
            }
        }

        /// <summary>The log's cut end, at its right.</summary>
        public RectTransform LogEndRect
        {
            get
            {
                EnsureInitialized();
                return _logEndRect;
            }
        }

        /// <summary>The pile's name, carved on the log.</summary>
        public Text NameText
        {
            get
            {
                EnsureInitialized();
                return _nameText;
            }
        }

        /// <summary>
        /// The pile's pad turn, in Unity's anticlockwise-positive degrees —
        /// `PileCardPadTurn`: Easy 15° anticlockwise, Medium 20° clockwise,
        /// Hard 30° anticlockwise.
        /// </summary>
        public static float PadTurnFor(Pile pile)
        {
            switch (pile)
            {
                case Pile.Easy:
                    return EasyPadTurn;
                case Pile.Medium:
                    return MediumPadTurn;
                case Pile.Hard:
                    return HardPadTurn;
                default:
                    throw new ArgumentOutOfRangeException(nameof(pile), pile, "unhandled pile.");
            }
        }

        void Awake()
        {
            EnsureInitialized();
        }

        /// <summary>Makes this card the card for <paramref name="pile"/>.</summary>
        public void SetPile(Pile pile)
        {
            EnsureInitialized();

            _pile = pile;
            _nameText.text = NameFor(pile);

            var faces = FacesFor(pile);
            _leftFace = faces[0];
            _rightFace = faces[1];
            ShowFace(_leftPips, _leftFace);
            ShowFace(_rightPips, _rightFace);

            var turn = PadTurnFor(pile);
            Turn(_rightPad, turn);
            Turn(_rightPadShadow, turn);
            Turn(_leftPad, turn + LeftPadHalfTurn);
            Turn(_leftPadShadow, turn + LeftPadHalfTurn);
        }

        // Unity does not run Awake() on AddComponent outside play mode — the
        // same guard every shared component here has.
        void EnsureInitialized()
        {
            if (_initialized)
            {
                return;
            }

            _initialized = true;

            BuildHierarchy();
            SetPile(Pile.Easy);
        }

        void BuildHierarchy()
        {
            _rect = GetComponent<RectTransform>();
            _rect.sizeDelta = new Vector2(PileCardLongSide, PileCardShortSide);

            // PC-1: the shadow, then the outline, then everything else clipped
            // to the inside of the outline. Drawing the outline as the shape
            // underneath and clipping inside it looks the same as an outline
            // drawn on top, and needs no hollow sprite.
            var shadow = AddImage("Shadow", _rect, RoundedSprite(PileCardRadius), WithOpacity(InkColor, CardShadowOpacity));
            Fill(shadow.rectTransform, 0f);
            shadow.rectTransform.anchoredPosition = new Vector2(0f, -ShadowPileCard);

            var border = AddImage("Outline", _rect, RoundedSprite(PileCardRadius), InkColor);
            Fill(border.rectTransform, 0f);

            var inside = AddImage("Inside", _rect, RoundedSprite(PileCardRadius - PileCardBorderWidth), WhiteColor);
            Fill(inside.rectTransform, PileCardBorderWidth);
            var mask = inside.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            // Everything inside is placed in card units from the card's outer
            // top-left corner, outline included.
            var contentGO = new GameObject("Content", typeof(RectTransform));
            _content = (RectTransform)contentGO.transform;
            _content.SetParent(inside.rectTransform, worldPositionStays: false);
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(0f, 1f);
            _content.pivot = new Vector2(0f, 1f);
            _content.sizeDelta = new Vector2(PileCardLongSide, PileCardShortSide);
            _content.anchoredPosition = new Vector2(-PileCardBorderWidth, PileCardBorderWidth);

            BuildWater();
            BuildPads();
            BuildDice();
            BuildLog();
        }

        void BuildWater()
        {
            var fill = AddImage("PondWater", _content, null, BoardColours.PondWater);
            Fill(fill.rectTransform, 0f);

            _water = AddRawImage("Water", _content, Load(ref s_water, WaterResource), WhiteColor);
            Fill(_water.rectTransform, 0f);

            // One tile PileCardWaterTileSize across, from the card's top-left
            // corner: the top of the uv window sits on a tile's top edge.
            var across = PileCardLongSide / PileCardWaterTileSize;
            var down = PileCardShortSide / PileCardWaterTileSize;
            _water.uvRect = new Rect(0f, 1f - down, across, down);
        }

        void BuildPads()
        {
            var rightPadLeft = PileCardPadLeft + PileCardPadSize + PileCardPadGap;

            _leftPadSlot = Place("LeftPad", _content, PileCardPadLeft, PileCardPadTop, PileCardPadSize, PileCardPadSize);
            _rightPadSlot = Place("RightPad", _content, rightPadLeft, PileCardPadTop, PileCardPadSize, PileCardPadSize);

            BuildPad(_leftPadSlot, Load(ref s_padA, PadAResource), out _leftPadShadow, out _leftPad);
            BuildPad(_rightPadSlot, Load(ref s_padB, PadBResource), out _rightPadShadow, out _rightPad);
        }

        // PC-2: a pad, its Ink outline round its own shape, and a shadow
        // straight down on screen whatever the pad's turn. The slot is never
        // turned, so the shadow's offset is always down; the pad and its
        // shadow are turned inside it.
        static void BuildPad(RectTransform slot, Texture2D art, out RawImage shadow, out RawImage pad)
        {
            // The shadow is of the outlined pad, so it is the pad grown by
            // the outline on every side.
            var grown = (PileCardPadSize + (2f * PileCardPadOutline)) / PileCardPadSize;

            shadow = AddRawImage("PadShadow", slot, art, WithOpacity(InkColor, PadShadowOpacity));
            Fill(shadow.rectTransform, 0f);
            shadow.rectTransform.anchoredPosition = new Vector2(0f, -ShadowPileCardPad);
            shadow.rectTransform.localScale = new Vector3(grown, grown, 1f);

            pad = AddRawImage("Pad", slot, art, WhiteColor);
            Fill(pad.rectTransform, 0f);

            // The outline: copies of the pad's own silhouette in Ink, a ring
            // of them PileCardPadOutline out, drawn under it — the same mesh
            // effect the title sign uses for the ink round its letters.
            var outline = pad.gameObject.AddComponent<LetteringEffect>();
            outline.Configure(0f, PileCardPadOutline, InkColor);
        }

        void BuildDice()
        {
            _leftDieRect = BuildDie("LeftDie", _leftPadSlot, _leftPips);
            _rightDieRect = BuildDie("RightDie", _rightPadSlot, _rightPips);
        }

        // PC-3: a white die picture, centred on its pad, outlined in Ink, with
        // a pip at every place of the three-by-three grid, shown or hidden per
        // face.
        //
        // The lattice is centred on the picture, so the pitch alone places
        // every pip: "the outer pips' centres are 16 from the die picture's
        // edge, so 16 + 12 + 12 + 16 = 56".
        RectTransform BuildDie(string name, RectTransform padSlot, List<Image> pips)
        {
            // Centred on its pad: "29 in from the pad's edge".
            var padCentre = padSlot.anchoredPosition + new Vector2(PileCardPadSize / 2f, -PileCardPadSize / 2f);

            var border = AddImage(name, _content, RoundedSprite(PileCardDieFaceRadius), InkColor);
            var rect = border.rectTransform;
            rect.anchorMin = new Vector2(0f, 1f);
            rect.anchorMax = new Vector2(0f, 1f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(PileCardDieFaceSize, PileCardDieFaceSize);
            rect.anchoredPosition = padCentre;

            var face = AddImage("Face", rect, RoundedSprite(PileCardDieFaceRadius - PileCardDieFaceOutline), WhiteColor);
            Fill(face.rectTransform, PileCardDieFaceOutline);

            for (var place = 0; place < DieFacePips.Places; place++)
            {
                var pip = AddImage("Pip", rect, RoundedSprite(PileCardDiePipDiameter / 2f), InkColor);
                var pipRect = pip.rectTransform;
                pipRect.anchorMin = new Vector2(0.5f, 0.5f);
                pipRect.anchorMax = new Vector2(0.5f, 0.5f);
                pipRect.pivot = new Vector2(0.5f, 0.5f);
                pipRect.sizeDelta = new Vector2(PileCardDiePipDiameter, PileCardDiePipDiameter);
                pipRect.anchoredPosition = new Vector2(
                    (DieFacePips.ColumnOf(place) - 1) * PileCardDiePipPitch,
                    (1 - DieFacePips.RowOf(place)) * PileCardDiePipPitch);
                pips.Add(pip);
            }

            return rect;
        }

        // PC-4: the log, its cut end standing LogEndOverhang past its right
        // end, the two together centred across the card, PileCardLogBottom
        // up from its bottom.
        void BuildLog()
        {
            var pairWidth = PileCardLogWidth + LogEndOverhang;
            var left = Mathf.Floor((PileCardLongSide - pairWidth) / 2f);
            var top = PileCardShortSide - PileCardLogBottom - PileCardLogHeight;

            var shadow = AddImage("LogShadow", _content, RoundedSprite(PileCardLogRadius), WithOpacity(InkColor, LogShadowOpacity));
            var shadowRect = shadow.rectTransform;
            PlaceRect(shadowRect, left, top + ShadowPileCardLog, PileCardLogWidth, PileCardLogHeight);

            var border = AddImage("Log", _content, RoundedSprite(PileCardLogRadius), InkColor);
            _logRect = border.rectTransform;
            PlaceRect(_logRect, left, top, PileCardLogWidth, PileCardLogHeight);

            var inside = AddImage("Bark", _logRect, RoundedSprite(PileCardLogRadius - PileCardLogOutline), WhiteColor);
            Fill(inside.rectTransform, PileCardLogOutline);
            var mask = inside.gameObject.AddComponent<Mask>();
            mask.showMaskGraphic = false;

            // The bark, tiled along the log at the height of its inside.
            var bark = AddRawImage("BarkTile", inside.rectTransform, Load(ref s_bark, BarkResource), WhiteColor);
            Fill(bark.rectTransform, 0f);
            var insideHeight = PileCardLogHeight - (2f * PileCardLogOutline);
            var tileWidth = insideHeight * BarkArtWidth / BarkArtHeight;
            bark.uvRect = new Rect(0f, 0f, (PileCardLogWidth - (2f * PileCardLogOutline)) / tileWidth, 1f);

            // The cut end: an Ink ellipse as tall as the log, filled LogEnd.
            var end = AddImage("LogEnd", _content, EllipseSprite, InkColor);
            end.type = Image.Type.Simple;
            _logEndRect = end.rectTransform;
            PlaceRect(_logEndRect, left + pairWidth - PileCardLogEndWidth, top, PileCardLogEndWidth, PileCardLogHeight);

            var endFill = AddImage("LogEndFill", _logEndRect, EllipseSprite, LogEndColor);
            endFill.type = Image.Type.Simple;
            Fill(endFill.rectTransform, PileCardLogOutline);

            // The name, on the body, over the end: LogCarve with an Ink
            // stroke PileCardNameOutline wide drawn behind it, so half of it
            // shows outside the letters.
            var nameGO = new GameObject("Name", typeof(RectTransform), typeof(Text));
            _nameText = nameGO.GetComponent<Text>();
            _nameText.font = Resources.GetBuiltinResource<Font>(BuiltinLabelFontName);
            _nameText.fontSize = (int)PileCardNameSize;
            _nameText.fontStyle = FontStyle.Bold;
            _nameText.color = LogCarveColor;
            _nameText.alignment = TextAnchor.MiddleCenter;
            _nameText.horizontalOverflow = HorizontalWrapMode.Overflow;
            _nameText.verticalOverflow = VerticalWrapMode.Overflow;
            _nameText.raycastTarget = false;
            _nameText.rectTransform.SetParent(_logRect, worldPositionStays: false);
            Fill(_nameText.rectTransform, 0f);

            var lettering = nameGO.AddComponent<LetteringEffect>();
            lettering.Configure(NameTrackingEm * PileCardNameSize, PileCardNameOutline / 2f, InkColor);
        }

        // Which two faces reach this pile, asked of Core's own mapping in
        // face order, so the lower is on the left pad.
        static int[] FacesFor(Pile pile)
        {
            var faces = new List<int>();

            for (var face = Roll.MinimumFace; face <= Roll.MaximumFace; face++)
            {
                if (Roll.PileForFace(face) == pile)
                {
                    faces.Add(face);
                }
            }

            return faces.ToArray();
        }

        static string NameFor(Pile pile)
        {
            switch (pile)
            {
                case Pile.Easy:
                    return EasyName;
                case Pile.Medium:
                    return MediumName;
                case Pile.Hard:
                    return HardName;
                default:
                    throw new ArgumentOutOfRangeException(nameof(pile), pile, "unhandled pile.");
            }
        }

        static void ShowFace(List<Image> pips, int face)
        {
            for (var place = 0; place < pips.Count; place++)
            {
                pips[place].gameObject.SetActive(DieFacePips.Shows(face, place));
            }
        }

        static void Turn(Graphic graphic, float degrees)
        {
            graphic.rectTransform.localEulerAngles = new Vector3(0f, 0f, degrees);
        }

        static Color WithOpacity(Color colour, float opacity)
        {
            colour.a = opacity;
            return colour;
        }

        static Texture2D Load(ref Texture2D cache, string resource)
        {
            if (cache == null)
            {
                cache = Resources.Load<Texture2D>(resource);

                if (cache == null)
                {
                    throw new InvalidOperationException($"The pile card's art is missing: expected Resources/{resource}.");
                }
            }

            return cache;
        }

        static Sprite RoundedSprite(float radius)
        {
            var key = Mathf.RoundToInt(radius);

            if (!s_roundedSprites.TryGetValue(key, out var sprite) || sprite == null)
            {
                sprite = RoundedRectSprite.CreateRoundedRect(key);
                s_roundedSprites[key] = sprite;
            }

            return sprite;
        }

        static Sprite EllipseSprite
        {
            get
            {
                if (s_ellipseSprite == null)
                {
                    s_ellipseSprite = RoundedRectSprite.CreateRoundedRect(EllipseSpriteRadius);
                }

                return s_ellipseSprite;
            }
        }

        static Image AddImage(string name, RectTransform parent, Sprite sprite, Color colour)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            image.color = colour;
            image.raycastTarget = false;
            image.rectTransform.SetParent(parent, worldPositionStays: false);
            return image;
        }

        static RawImage AddRawImage(string name, RectTransform parent, Texture texture, Color colour)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
            var image = go.GetComponent<RawImage>();
            image.texture = texture;
            image.color = colour;
            image.raycastTarget = false;
            image.rectTransform.SetParent(parent, worldPositionStays: false);
            return image;
        }

        static RectTransform Place(string name, RectTransform parent, float left, float top, float width, float height)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, worldPositionStays: false);
            PlaceRect(rect, left, top, width, height);
            return rect;
        }

        // Top-left anchored, measured from the parent's top-left corner.
        static void PlaceRect(RectTransform rect, float left, float top, float width, float height)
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
