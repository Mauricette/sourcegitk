using System;
using System.Collections.Generic;
using System.Globalization;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace SourceGit.Views
{
    public class CommitGraph : Control, Models.IAvatarHost
    {
        public static readonly DirectProperty<CommitGraph, Models.CommitGraph> GraphProperty =
            AvaloniaProperty.RegisterDirect<CommitGraph, Models.CommitGraph>(
                nameof(Graph),
                static o => o.Graph,
                static (o, v) => o.Graph = v);

        public Models.CommitGraph Graph
        {
            get => _graph;
            set => SetAndRaise(GraphProperty, ref _graph, value);
        }

        public static readonly DirectProperty<CommitGraph, Models.CommitGraphLayout> LayoutProperty =
            AvaloniaProperty.RegisterDirect<CommitGraph, Models.CommitGraphLayout>(
                nameof(Layout),
                static o => o.Layout,
                static (o, v) => o.Layout = v);

        public Models.CommitGraphLayout Layout
        {
            get => _layout;
            set => SetAndRaise(LayoutProperty, ref _layout, value);
        }

        public static readonly StyledProperty<IBrush> DotBrushProperty =
            AvaloniaProperty.Register<CommitGraph, IBrush>(nameof(DotBrush), Brushes.Transparent);

        public IBrush DotBrush
        {
            get => GetValue(DotBrushProperty);
            set => SetValue(DotBrushProperty, value);
        }

        public override void Render(DrawingContext context)
        {
            base.Render(context);

            if (_graph == null || _layout == null)
                return;

            var startY = _layout.StartY;
            var clipWidth = _layout.ClipWidth;
            var clipHeight = Bounds.Height;
            var rowHeight = _layout.RowHeight;
            var endY = startY + clipHeight + 28;

            using (context.PushClip(new Rect(0, 0, clipWidth, clipHeight)))
            using (context.PushTransform(Matrix.CreateTranslation(0, -startY)))
            {
                DrawCurves(context, _graph, startY, endY, rowHeight);
                DrawAnchors(context, _graph, startY, endY, rowHeight);
            }
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == GraphProperty ||
                change.Property == LayoutProperty ||
                change.Property == DotBrushProperty)
                InvalidateVisual();
        }

        private void DrawCurves(DrawingContext context, Models.CommitGraph graph, double top, double bottom, double rowHeight)
        {
            var grayedPen = new Pen(new SolidColorBrush(Colors.Gray, 0.4), Models.CommitGraph.GetPen(0).Thickness);

            foreach (var link in graph.Links)
            {
                var startY = link.Start.Y * rowHeight;
                var endY = link.End.Y * rowHeight;

                if (endY < top)
                    continue;
                if (startY > bottom)
                    break;

                var geo = new StreamGeometry();
                using (var ctx = geo.Open())
                {
                    ctx.BeginFigure(new Point(link.Start.X, startY), false);
                    ctx.QuadraticBezierTo(new Point(link.Control.X, link.Control.Y * rowHeight), new Point(link.End.X, endY));
                }

                var pen = link.IsHighlighted ? Models.CommitGraph.GetPen(link.Color) : grayedPen;
                context.DrawGeometry(null, pen, geo);
            }

            foreach (var line in graph.Paths)
            {
                var last = new Point(line.Points[0].X, line.Points[0].Y * rowHeight);
                var size = line.Points.Count;
                var endY = line.Points[size - 1].Y * rowHeight;

                if (endY < top)
                    continue;
                if (last.Y > bottom)
                    break;

                var geo = new StreamGeometry();
                var pen = line.IsHighlighted ? Models.CommitGraph.GetPen(line.Color) : grayedPen;

                using (var ctx = geo.Open())
                {
                    var started = false;
                    var ended = false;
                    for (int i = 1; i < size; i++)
                    {
                        var cur = new Point(line.Points[i].X, line.Points[i].Y * rowHeight);
                        if (cur.Y < top)
                        {
                            last = cur;
                            continue;
                        }

                        if (!started)
                        {
                            ctx.BeginFigure(last, false);
                            started = true;
                        }

                        if (cur.Y > bottom)
                        {
                            cur = new Point(cur.X, bottom);
                            ended = true;
                        }

                        if (cur.X > last.X)
                        {
                            ctx.QuadraticBezierTo(new Point(cur.X, last.Y), cur);
                        }
                        else if (cur.X < last.X)
                        {
                            if (i < size - 1)
                            {
                                var midY = (last.Y + cur.Y) / 2;
                                ctx.CubicBezierTo(new Point(last.X, midY + 4), new Point(cur.X, midY - 4), cur);
                            }
                            else
                            {
                                ctx.QuadraticBezierTo(new Point(last.X, cur.Y), cur);
                            }
                        }
                        else
                        {
                            ctx.LineTo(cur);
                        }

                        if (ended)
                            break;
                        last = cur;
                    }
                }

                context.DrawGeometry(null, pen, geo);
            }
        }

        private void DrawAnchors(DrawingContext context, Models.CommitGraph graph, double top, double bottom, double rowHeight)
        {
            var background = DotBrush;
            var grayedPen = new Pen(Brushes.Gray, Models.CommitGraph.GetPen(0).Thickness);

            foreach (var dot in graph.Dots)
            {
                var center = new Point(dot.Center.X, dot.Center.Y * rowHeight);

                if (center.Y < top - BUBBLE_RADIUS)
                    continue;
                if (center.Y > bottom)
                    break;

                var pen = dot.IsHighlighted ? Models.CommitGraph.GetPen(dot.Color) : grayedPen;

                // Merge commits stay discreet: a small plain dot instead of an avatar.
                if (dot.Type == Models.CommitGraph.DotType.Merge)
                {
                    context.DrawEllipse(pen.Brush, null, center, MERGE_RADIUS, MERGE_RADIUS);
                    continue;
                }

                if (dot.IsHighlighted)
                {
                    DrawAvatarBubble(context, dot, center, pen, background);
                }
                else
                {
                    using (context.PushOpacity(0.4))
                        DrawAvatarBubble(context, dot, center, pen, background);
                }
            }
        }

        private void DrawAvatarBubble(DrawingContext context, Models.CommitGraph.Dot dot, Point center, Pen pen, IBrush background)
        {
            var color = GetPenColor(pen);
            var isHead = dot.Type == Models.CommitGraph.DotType.Head;

            // Bubble content: the author's avatar, or their initials if no avatar is available.
            var contentRadius = BUBBLE_RADIUS - 1;
            var contentRect = new Rect(center.X - contentRadius, center.Y - contentRadius, contentRadius * 2, contentRadius * 2);
            context.DrawEllipse(background, null, center, contentRadius, contentRadius);

            var avatar = GetAvatar(dot.Author);
            if (avatar != null)
            {
                using (context.PushGeometryClip(new EllipseGeometry(contentRect)))
                    context.DrawImage(avatar, contentRect);
            }
            else
            {
                // No avatar: a disc filled with the lane color, with the author's initials on it.
                context.DrawEllipse(pen.Brush, null, center, BUBBLE_RADIUS, BUBBLE_RADIUS);
                DrawInitials(context, dot.Author, center, GetInitialsColor(color));
            }

            // Colored ring, in the color of the branch lane.
            var ringPen = new Pen(pen.Brush, isHead ? 3 : 2);
            context.DrawEllipse(null, ringPen, center, BUBBLE_RADIUS, BUBBLE_RADIUS);
        }

        private static void DrawInitials(DrawingContext context, Models.User author, Point center, Color textColor)
        {
            var initials = GetInitials(author?.Name);
            var label = new FormattedText(
                initials,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                new Typeface("fonts:Inter#Inter", FontStyle.Normal, FontWeight.Bold),
                9,
                new SolidColorBrush(textColor));

            var origin = new Point(center.X - label.Width * 0.5, center.Y - label.Height * 0.5);
            context.DrawText(label, origin);
        }

        private static string GetInitials(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return "?";

            var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            var first = char.ToUpperInvariant(parts[0][0]);
            if (parts.Length == 1)
                return first.ToString();

            var last = char.ToUpperInvariant(parts[^1][0]);
            return $"{first}{last}";
        }

        private static Color GetInitialsColor(Color fill)
        {
            // Dark text on light lane colors (yellow, green, mint), white text on the others.
            var luminance = (0.299 * fill.R + 0.587 * fill.G + 0.114 * fill.B) / 255;
            if (luminance > 0.55)
                return Color.FromRgb(0x1B, 0x1D, 0x23);

            return Colors.White;
        }

        private static Color GetPenColor(Pen pen)
        {
            if (pen.Brush is ISolidColorBrush solid)
                return solid.Color;

            return Colors.Gray;
        }

        private Bitmap GetAvatar(Models.User author)
        {
            if (author == null || string.IsNullOrEmpty(author.Email))
                return null;

            // Ask the avatar manager only once per email: it may hit the disk.
            // A null entry means "requested, not available yet"; OnAvatarResourceChanged fills it later.
            if (_avatars.TryGetValue(author.Email, out var cached))
                return cached;

            var avatar = Models.AvatarManager.Instance.Request(author.Email, false);
            _avatars[author.Email] = avatar;
            return avatar;
        }

        public void OnAvatarResourceChanged(string email, Bitmap image)
        {
            if (!_avatars.ContainsKey(email))
                return;

            _avatars[email] = image;
            InvalidateVisual();
        }

        protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnAttachedToVisualTree(e);
            Models.AvatarManager.Instance.Subscribe(this);
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            base.OnDetachedFromVisualTree(e);
            Models.AvatarManager.Instance.Unsubscribe(this);
        }

        private const double BUBBLE_RADIUS = 10;
        private const double MERGE_RADIUS = 4;

        private readonly Dictionary<string, Bitmap> _avatars = new Dictionary<string, Bitmap>();
        private Models.CommitGraph _graph = null;
        private Models.CommitGraphLayout _layout = null;
    }
}
