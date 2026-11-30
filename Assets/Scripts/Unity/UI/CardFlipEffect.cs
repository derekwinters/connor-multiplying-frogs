using System.Collections.Generic;
using Frogs.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Frogs.Unity.UI
{
    /// <summary>
    /// Draws one graphic of a flipping card in the card's perspective — the
    /// pile card's flip, docs/specs/ui/shared-components.md § Pile card,
    /// PC-7 and <c>PileCardFlipPerspective</c> (#542).
    ///
    /// The app's canvas is an overlay canvas, which draws flat, so the
    /// perspective is put into the mesh instead: every vertex the graphic
    /// generates is taken into its <see cref="Frame"/>'s space, moved to where
    /// <see cref="CardFlipPerspective"/> says the flip draws it, and brought
    /// back. Every graphic of the card carries one of these with the same
    /// frame and angle, so the water, the pads, the dice, the log and the
    /// text are one trapezoid together and nothing lags or stays flat. It is
    /// the same kind of mesh effect as <see cref="LetteringEffect"/> and uGUI's
    /// own <see cref="Shadow"/>, and it is added after any of those, so an
    /// outline is turned with its letters.
    ///
    /// **A trapezoid needs more triangles than a rectangle.** A canvas
    /// interpolates a texture straight across each triangle, which is right
    /// for a flat card and wrong for a tilted one: a quad split into two
    /// triangles would show a bend along its diagonal. So each triangle is
    /// cut into pieces no longer than <see cref="MaximumPieceLength"/> before
    /// it is moved, which keeps the bend under a pixel.
    ///
    /// Unflipped, it leaves the mesh exactly as it was.
    ///
    /// Configured from code at run time; it has no serialized state.
    /// </summary>
    [RequireComponent(typeof(Graphic))]
    public sealed class CardFlipEffect : BaseMeshEffect
    {
        /// <summary>The longest edge of a piece a triangle is cut into, in the frame's units.</summary>
        public const float MaximumPieceLength = 32f;

        // The most pieces along one edge: 64 pieces for a triangle the size
        // of the whole card, so the biggest mesh on it stays small.
        const int MaximumCuts = 8;

        readonly List<UIVertex> _stream = new List<UIVertex>();
        readonly List<UIVertex> _output = new List<UIVertex>();

        /// <summary>
        /// The rect whose own space the flip is in: its pivot is on the flip
        /// axis, which is its own y axis. For everything on the pile card this
        /// is the card's body.
        /// </summary>
        public RectTransform Frame { get; private set; }

        /// <summary>The flip, in degrees: 0 as the card started, 180 turned over.</summary>
        public float FlipDegrees { get; private set; }

        /// <summary>How far in front of the canvas the card is seen from, in canvas pixels.</summary>
        public float Perspective { get; private set; }

        public void Configure(RectTransform frame, float perspective)
        {
            Frame = frame;
            Perspective = perspective;
            Redraw();
        }

        /// <summary>Turns the graphic to <paramref name="flipDegrees"/>, redrawing it only when that changes what is drawn.</summary>
        public void SetFlip(float flipDegrees)
        {
            var wasTilted = IsTilted;
            var unchanged = flipDegrees == FlipDegrees;
            FlipDegrees = flipDegrees;

            // The card's size can change while the angle stays put, so a
            // tilted graphic is redrawn every time it is told.
            if (unchanged && !wasTilted)
            {
                return;
            }

            Redraw();
        }

        public override void ModifyMesh(VertexHelper vh)
        {
            if (!IsActive() || !IsTilted)
            {
                return;
            }

            var view = new CardFlipPerspective(FlipDegrees, Perspective);

            // From the graphic into the frame and back. The frame's units
            // are canvas pixels times its scale on the canvas.
            var toFrame = Frame.worldToLocalMatrix * graphic.rectTransform.localToWorldMatrix;
            var fromFrame = toFrame.inverse;
            var pixelsPerUnit = PixelsPerFrameUnit();

            _stream.Clear();
            vh.GetUIVertexStream(_stream);

            _output.Clear();

            for (var index = 0; index + 2 < _stream.Count; index += 3)
            {
                Cut(_stream[index], _stream[index + 1], _stream[index + 2], toFrame, _output);
            }

            for (var index = 0; index < _output.Count; index++)
            {
                var vertex = _output[index];
                var inFrame = toFrame.MultiplyPoint3x4(vertex.position);

                view.Project(inFrame.x * pixelsPerUnit, inFrame.y * pixelsPerUnit, out var x, out var y);
                inFrame.x = x / pixelsPerUnit;
                inFrame.y = y / pixelsPerUnit;

                vertex.position = fromFrame.MultiplyPoint3x4(inFrame);
                _output[index] = vertex;
            }

            vh.Clear();
            vh.AddUIVertexTriangleStream(_output);
        }

        // Whether this graphic is drawn anywhere but where it lies.
        bool IsTilted
        {
            get { return Frame != null && !new CardFlipPerspective(FlipDegrees, Perspective).IsFlat; }
        }

        // The frame's scale on the canvas: the canvas's own scale, which the
        // canvas scaler sets to fit the screen, taken out, so the distance is
        // in the 1920 × 1200 canvas's pixels whatever the screen is.
        float PixelsPerFrameUnit()
        {
            var frameScale = Frame.lossyScale.x;
            var canvas = graphic.canvas;

            if (canvas != null)
            {
                frameScale /= canvas.rootCanvas.transform.lossyScale.x;
            }

            return frameScale;
        }

        void Redraw()
        {
            if (graphic != null)
            {
                graphic.SetVerticesDirty();
            }
        }

        // Cuts the triangle a, b, c into n² pieces, n chosen from its longest
        // edge in the frame, every vertex's attributes blended across it.
        static void Cut(UIVertex a, UIVertex b, UIVertex c, Matrix4x4 toFrame, List<UIVertex> output)
        {
            var pa = (Vector2)toFrame.MultiplyPoint3x4(a.position);
            var pb = (Vector2)toFrame.MultiplyPoint3x4(b.position);
            var pc = (Vector2)toFrame.MultiplyPoint3x4(c.position);
            var longest = Mathf.Max((pb - pa).magnitude, Mathf.Max((pc - pb).magnitude, (pa - pc).magnitude));
            var cuts = Mathf.Clamp(Mathf.CeilToInt(longest / MaximumPieceLength), 1, MaximumCuts);

            if (cuts == 1)
            {
                output.Add(a);
                output.Add(b);
                output.Add(c);
                return;
            }

            for (var row = 0; row < cuts; row++)
            {
                for (var column = 0; column < cuts - row; column++)
                {
                    // The upright piece at (row, column)…
                    output.Add(At(a, b, c, row, column, cuts));
                    output.Add(At(a, b, c, row, column + 1, cuts));
                    output.Add(At(a, b, c, row + 1, column, cuts));

                    // …and the inverted one beside it, where there is room.
                    if (column + row + 1 < cuts)
                    {
                        output.Add(At(a, b, c, row, column + 1, cuts));
                        output.Add(At(a, b, c, row + 1, column + 1, cuts));
                        output.Add(At(a, b, c, row + 1, column, cuts));
                    }
                }
            }
        }

        // The point `column` cuts towards b and `row` cuts towards c from a.
        static UIVertex At(UIVertex a, UIVertex b, UIVertex c, int row, int column, int cuts)
        {
            var wb = (float)column / cuts;
            var wc = (float)row / cuts;
            var wa = 1f - wb - wc;

            var vertex = a;
            vertex.position = (wa * a.position) + (wb * b.position) + (wc * c.position);
            vertex.normal = (wa * a.normal) + (wb * b.normal) + (wc * c.normal);
            vertex.tangent = (wa * a.tangent) + (wb * b.tangent) + (wc * c.tangent);
            vertex.color = (Color32)(((Color)a.color * wa) + ((Color)b.color * wb) + ((Color)c.color * wc));
            vertex.uv0 = (wa * a.uv0) + (wb * b.uv0) + (wc * c.uv0);
            vertex.uv1 = (wa * a.uv1) + (wb * b.uv1) + (wc * c.uv1);
            vertex.uv2 = (wa * a.uv2) + (wb * b.uv2) + (wc * c.uv2);
            vertex.uv3 = (wa * a.uv3) + (wb * b.uv3) + (wc * c.uv3);
            return vertex;
        }
    }
}
