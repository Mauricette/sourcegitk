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

        public static readonly StyledProperty<IBrush> DateSeparatorBrushProperty =
            AvaloniaProperty.Register<CommitGraph, IBrush>(nameof(DateSeparatorBrush), Brushes.Gray);

        public IBrush DateSeparatorBrush
        {
            get => GetValue(DateSeparatorBrushProperty);
            set => SetValue(DateSeparatorBrushProperty, value);
        }

        public static readonly StyledProperty<IBrush> DateLabelForegroundProperty =
            AvaloniaProperty.Register<CommitGraph, IBrush>(nameof(DateLabelForeground), Brushes.White);

        public IBrush DateLabelForeground
        {
            get => GetValue(DateLabelForegroundProperty);
            set => SetValue(DateLabelForegroundProperty, value);
        }

        public static readonly StyledProperty<bool> ShowTagsProperty =
            AvaloniaProperty.Register<CommitGraph, bool>(nameof(ShowTags), true);

        public bool ShowTags
        {
            get => GetValue(ShowTagsProperty);
            set => SetValue(ShowTagsProperty, value);
        }

        public static readonly StyledProperty<FontFamily> FontFamilyProperty =
            TextBlock.FontFamilyProperty.AddOwner<CommitGraph>();

        // The font of the dates and of the authors' initials: the app's one, as inherited.
        public FontFamily FontFamily
        {
            get => GetValue(FontFamilyProperty);
            set => SetValue(FontFamilyProperty, value);
        }

        public CommitGraph()
        {
            // Avatars are decoded 128px wide: shrunk into a bubble, they need a smooth filter (like Views.Avatar),
            // otherwise they look pixelated.
            RenderOptions.SetBitmapInterpolationMode(this, BitmapInterpolationMode.HighQuality);
        }

        // The color of the line that links the branch and tag labels of a commit to its dot.
        // CommitRefsPresenter draws the part of this line that crosses the labels' column.
        public static IBrush GetRefLinkBrush(int color, bool isHighlighted)
        {
            if (isHighlighted)
                return Models.CommitGraph.GetPen(color).Brush;

            return s_grayedRefLinkBrush;
        }

        public override void Render(DrawingContext context)
        {
            base.Render(context);

            if (_graph == null || _layout == null)
                return;

            var layout = _layout;
            var startY = layout.StartY;
            var rowHeight = layout.RowHeight;
            var height = Bounds.Height;
            var endY = startY + height + 28;
            var dateGroups = FindDateGroupStarts(_graph, startY, endY, rowHeight);

            // The date separators cross the whole row...
            using (context.PushTransform(Matrix.CreateTranslation(0, -startY)))
                DrawDateSeparators(context, dateGroups, layout.RowWidth);

            // ... the graph stays in its own column...
            using (context.PushClip(new Rect(layout.GraphX, 0, layout.GraphWidth, height)))
            using (context.PushTransform(Matrix.CreateTranslation(layout.GraphX, -startY)))
            {
                DrawRowBands(context, _graph, startY, endY, rowHeight, layout.GraphWidth);

                if (layout.AreRefsLinkedToGraph)
                    DrawRefLinks(context, _graph, startY, endY, rowHeight);

                DrawLines(context, _graph, startY, endY, rowHeight);
                DrawAnchors(context, _graph, startY, endY, rowHeight);
            }

            // ... and the date labels end with the commit message column.
            using (context.PushTransform(Matrix.CreateTranslation(0, -startY)))
                DrawDateLabels(context, dateGroups, startY, layout.DateLabelsRight);
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == GraphProperty ||
                change.Property == LayoutProperty ||
                change.Property == DotBrushProperty ||
                change.Property == DateSeparatorBrushProperty ||
                change.Property == DateLabelForegroundProperty ||
                change.Property == ShowTagsProperty ||
                change.Property == FontFamilyProperty)
                InvalidateVisual();
        }

        // A translucent band in the lane color, from the commit dot to the right edge of the graph column,
        // ended by a solid bar: the bars of all the rows line up (GitKraken-like). The local changes stand out
        // with a stronger band, without bar.
        private static void DrawRowBands(DrawingContext context, Models.CommitGraph graph, double top, double bottom, double rowHeight, double bandEnd)
        {
            foreach (var dot in graph.Dots)
            {
                var centerY = dot.Center.Y * rowHeight;

                if (centerY < top - rowHeight)
                    continue;
                if (centerY > bottom)
                    break;

                var bandStart = dot.Center.X;
                if (bandEnd <= bandStart)
                    continue;

                var color = dot.IsHighlighted ? GetPenColor(Models.CommitGraph.GetPen(dot.Color)) : Colors.Gray;
                var bandTop = centerY - rowHeight * 0.5 + 1;
                var bandHeight = rowHeight - 2;

                var band = new Rect(bandStart, bandTop, bandEnd - bandStart, bandHeight);
                if (dot.Type == Models.CommitGraph.DotType.WorkInProgress)
                {
                    context.FillRectangle(new SolidColorBrush(color, WORK_IN_PROGRESS_BAND_OPACITY), band);
                    continue;
                }

                context.FillRectangle(new SolidColorBrush(color, BAND_OPACITY), band);

                var bar = new Rect(bandEnd - BAND_BAR_WIDTH, bandTop, BAND_BAR_WIDTH, bandHeight);
                context.FillRectangle(new SolidColorBrush(color), bar);
            }
        }

        // The end of the line that links the branch and tag labels (in the column just before the graph)
        // to the commit dot: from the left edge of the graph column to the dot.
        private void DrawRefLinks(DrawingContext context, Models.CommitGraph graph, double top, double bottom, double rowHeight)
        {
            var showTags = ShowTags;

            foreach (var dot in graph.Dots)
            {
                var centerY = dot.Center.Y * rowHeight;

                if (centerY < top - rowHeight)
                    continue;
                if (centerY > bottom)
                    break;

                if (!HasVisibleRefs(dot.Commit, showTags))
                    continue;

                var dotRadius = dot.Type == Models.CommitGraph.DotType.Merge ? MERGE_RADIUS : BUBBLE_RADIUS;
                var lineEnd = dot.Center.X - dotRadius;
                if (lineEnd <= 0)
                    continue;

                // Half a pixel down: a sharp 1px line, at the height used by CommitRefsPresenter.
                var lineY = centerY + 0.5;
                var pen = new Pen(GetRefLinkBrush(dot.Color, dot.IsHighlighted), REF_LINK_THICKNESS);
                context.DrawLine(pen, new Point(0, lineY), new Point(lineEnd, lineY));
            }
        }

        private static bool HasVisibleRefs(Models.Commit commit, bool showTags)
        {
            foreach (var decorator in commit.Decorators)
            {
                if (showTags || decorator.Type != Models.DecoratorType.Tag)
                    return true;
            }

            return false;
        }

        // Rows that start a new date group ("Today", "Yesterday", "3 days ago"...), among the visible ones.
        // Dots are in commit order and the dot of row N is centered at N + 0.5.
        private static List<DateGroupStart> FindDateGroupStarts(Models.CommitGraph graph, double top, double bottom, double rowHeight)
        {
            var starts = new List<DateGroupStart>();
            var dots = graph.Dots;
            if (dots.Count == 0 || rowHeight <= 0)
                return starts;

            var firstVisibleRow = Math.Max(0, (int)(top / rowHeight));
            var previousLabel = firstVisibleRow > 0 && firstVisibleRow <= dots.Count
                ? GetDateGroupLabel(dots[firstVisibleRow - 1].Commit)
                : null;

            for (var row = firstVisibleRow; row < dots.Count; row++)
            {
                var rowTop = row * rowHeight;
                if (rowTop > bottom)
                    break;

                var label = GetDateGroupLabel(dots[row].Commit);
                if (label != previousLabel)
                    starts.Add(new DateGroupStart(row, rowTop, label));

                previousLabel = label;
            }

            return starts;
        }

        private static string GetDateGroupLabel(Models.Commit commit)
        {
            if (commit.IsWorkInProgress)
                return App.Text("Period.Today");

            var date = DateTime.UnixEpoch.AddSeconds(commit.CommitterTime).ToLocalTime().Date;
            var today = DateTime.Today;
            var days = (today - date).Days;
            var months = (today.Year - date.Year) * 12 + today.Month - date.Month;

            if (days <= 0)
                return App.Text("Period.Today");

            if (days == 1)
                return App.Text("Period.Yesterday");

            if (days < 28 || months == 0)
                return App.Text("Period.DaysAgo", days);

            if (months == 1)
                return App.Text("Period.LastMonth");

            if (months < 12)
                return App.Text("Period.MonthsAgo", months);

            var years = today.Year - date.Year;
            if (years <= 1)
                return App.Text("Period.LastYear");

            return App.Text("Period.YearsAgo", years);
        }

        private void DrawDateSeparators(DrawingContext context, List<DateGroupStart> groupStarts, double width)
        {
            var pen = new Pen(DateSeparatorBrush, 1);
            foreach (var start in groupStarts)
            {
                // No line above the very first commit.
                if (start.Row == 0)
                    continue;

                context.DrawLine(pen, new Point(0, start.Y), new Point(width, start.Y));
            }
        }

        // The group label sits on the right, centered on its separator line
        // (kept below the top edge so that it is never cut off).
        private void DrawDateLabels(DrawingContext context, List<DateGroupStart> groupStarts, double top, double right)
        {
            var typeface = new Typeface(FontFamily);
            foreach (var start in groupStarts)
            {
                var label = new FormattedText(
                    start.Label,
                    CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,
                    typeface,
                    10,
                    DateLabelForeground);

                var labelWidth = label.Width + DATE_LABEL_PADDING * 2;
                var labelHeight = label.Height + 2;
                var x = right - labelWidth - DATE_LABEL_RIGHT_MARGIN;
                var y = Math.Max(start.Y - labelHeight * 0.5, top + 1);

                var background = new RoundedRect(new Rect(x, y, labelWidth, labelHeight), 3);
                context.DrawRectangle(DateSeparatorBrush, null, background);
                context.DrawText(label, new Point(x + DATE_LABEL_PADDING, y + 1));
            }
        }

        // The lines of the graph: vertical and horizontal segments joined by small rounded corners (GitKraken-like).
        private static void DrawLines(DrawingContext context, Models.CommitGraph graph, double top, double bottom, double rowHeight)
        {
            var grayedPen = new Pen(new SolidColorBrush(Colors.Gray, 0.4), Models.CommitGraph.GetPen(0).Thickness);

            foreach (var line in graph.Paths)
            {
                var points = line.Points;
                if (points.Count < 2)
                    continue;

                // Lines are in the order of their first row, and only go down.
                if (points[^1].Y * rowHeight < top)
                    continue;
                if (points[0].Y * rowHeight > bottom)
                    break;

                var pen = line.IsHighlighted ? Models.CommitGraph.GetPen(line.Color) : grayedPen;
                if (line.IsDashed)
                    pen = new Pen(pen.Brush, pen.Thickness, s_dashedLineStyle);

                context.DrawGeometry(null, pen, CreateRoundedLine(points, rowHeight));
            }
        }

        private static StreamGeometry CreateRoundedLine(List<Point> points, double rowHeight)
        {
            // In pixels, without repeated points.
            var corners = new List<Point>();
            foreach (var point in points)
            {
                var pixel = new Point(point.X, point.Y * rowHeight);
                if (corners.Count == 0 || corners[^1] != pixel)
                    corners.Add(pixel);
            }

            var geometry = new StreamGeometry();
            using (var ctx = geometry.Open())
            {
                ctx.BeginFigure(corners[0], false);

                for (var i = 1; i < corners.Count - 1; i++)
                {
                    var previous = corners[i - 1];
                    var corner = corners[i];
                    var next = corners[i + 1];

                    // A segment may have a corner at both ends: each corner takes at most half of it.
                    var radius = Math.Min(CORNER_RADIUS, Math.Min(Point.Distance(previous, corner), Point.Distance(corner, next)) * 0.5);
                    ctx.LineTo(MoveTowards(corner, previous, radius));
                    ctx.QuadraticBezierTo(corner, MoveTowards(corner, next, radius));
                }

                ctx.LineTo(corners[^1]);
            }

            return geometry;
        }

        private static Point MoveTowards(Point from, Point to, double distance)
        {
            Vector direction = to - from;
            return from + direction * (distance / direction.Length);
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

                if (dot.Type == Models.CommitGraph.DotType.WorkInProgress)
                {
                    DrawWorkInProgressBubble(context, center, pen.Brush, background);
                    continue;
                }

                if (dot.Type == Models.CommitGraph.DotType.Stash)
                {
                    DrawStashBubble(context, center, pen.Brush, background);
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

        // The local changes: an empty bubble, with a dashed ring. Its background goes past the ring, so that the dashes
        // stand out when the row is selected.
        private static void DrawWorkInProgressBubble(DrawingContext context, Point center, IBrush ringBrush, IBrush background)
        {
            var backgroundRadius = BUBBLE_RADIUS + WORK_IN_PROGRESS_RING_THICKNESS;
            context.DrawEllipse(background, null, center, backgroundRadius, backgroundRadius);

            var ringPen = new Pen(ringBrush, WORK_IN_PROGRESS_RING_THICKNESS, s_dashedRingStyle);
            context.DrawEllipse(null, ringPen, center, BUBBLE_RADIUS, BUBBLE_RADIUS);
        }

        // A stash: its icon in a square with a dashed border, like a box put aside.
        private void DrawStashBubble(DrawingContext context, Point center, IBrush brush, IBrush background)
        {
            var square = new Rect(center.X - BUBBLE_RADIUS, center.Y - BUBBLE_RADIUS, BUBBLE_RADIUS * 2, BUBBLE_RADIUS * 2);
            context.DrawRectangle(background, null, square.Inflate(WORK_IN_PROGRESS_RING_THICKNESS), STASH_CORNER_RADIUS, STASH_CORNER_RADIUS);

            var borderPen = new Pen(brush, WORK_IN_PROGRESS_RING_THICKNESS, s_dashedSquareStyle);
            context.DrawRectangle(null, borderPen, square, STASH_CORNER_RADIUS, STASH_CORNER_RADIUS);

            _stashIcon ??= Application.Current?.FindResource("Icons.Stashes") as StreamGeometry;
            if (_stashIcon == null)
                return;

            // The icon is drawn in a 1024x1024 box.
            var scale = STASH_ICON_SIZE / 1024;
            var offset = new Vector(center.X - STASH_ICON_SIZE / 2, center.Y - STASH_ICON_SIZE / 2);
            using (context.PushTransform(Matrix.CreateScale(scale, scale) * Matrix.CreateTranslation(offset)))
                context.DrawGeometry(brush, null, _stashIcon);
        }

        private void DrawAvatarBubble(DrawingContext context, Models.CommitGraph.Dot dot, Point center, Pen pen, IBrush background)
        {
            var color = GetPenColor(pen);
            var isHead = dot.Type == Models.CommitGraph.DotType.Head;

            // Bubble content: the author's avatar, or their initials if no avatar is available.
            var contentRadius = BUBBLE_RADIUS - 1;
            var contentRect = new Rect(center.X - contentRadius, center.Y - contentRadius, contentRadius * 2, contentRadius * 2);
            context.DrawEllipse(background, null, center, contentRadius, contentRadius);

            var avatar = GetAvatar(dot.Commit.Author);
            if (avatar != null)
            {
                using (context.PushGeometryClip(new EllipseGeometry(contentRect)))
                    context.DrawImage(avatar, contentRect);
            }
            else
            {
                // No avatar: a disc filled with the lane color, with the author's initials on it.
                context.DrawEllipse(pen.Brush, null, center, BUBBLE_RADIUS, BUBBLE_RADIUS);
                DrawInitials(context, dot.Commit.Author, center, GetTextColorOn(color));
            }

            // Colored ring, in the color of the branch lane.
            var ringPen = new Pen(pen.Brush, isHead ? 3 : 2);
            context.DrawEllipse(null, ringPen, center, BUBBLE_RADIUS, BUBBLE_RADIUS);
        }

        private void DrawInitials(DrawingContext context, Models.User author, Point center, Color textColor)
        {
            var initials = GetInitials(author?.Name);
            var label = new FormattedText(
                initials,
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                new Typeface(FontFamily, FontStyle.Normal, FontWeight.Bold),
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

        // Text drawn on a lane color (bubble initials, label of the current branch): dark on light lane colors
        // (yellow, green, mint), white on the others.
        public static Color GetTextColorOn(Color fill)
        {
            var luminance = (0.299 * fill.R + 0.587 * fill.G + 0.114 * fill.B) / 255;
            if (luminance > 0.55)
                return Color.FromRgb(0x1B, 0x1D, 0x23);

            return Colors.White;
        }

        // Dashes spread evenly around the ring of the local changes. Their lengths are in multiples of the ring's
        // thickness.
        private static DashStyle CreateDashedRingStyle()
        {
            var ringLength = 2 * Math.PI * BUBBLE_RADIUS / WORK_IN_PROGRESS_RING_THICKNESS;
            var dashAndGap = ringLength / WORK_IN_PROGRESS_RING_DASHES;
            return new DashStyle([dashAndGap * 0.6, dashAndGap * 0.4], 0);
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

        private record DateGroupStart(int Row, double Y, string Label);

        private const double BUBBLE_RADIUS = 10;
        private const double MERGE_RADIUS = 4;
        private const double CORNER_RADIUS = 5;
        private const double BAND_OPACITY = 0.18;
        private const double BAND_BAR_WIDTH = 3;
        private const double WORK_IN_PROGRESS_BAND_OPACITY = 0.5;
        private const double WORK_IN_PROGRESS_RING_THICKNESS = 2;
        private const int WORK_IN_PROGRESS_RING_DASHES = 12;
        private const double STASH_CORNER_RADIUS = 4;
        private const double STASH_ICON_SIZE = 12;
        private const double DATE_LABEL_PADDING = 6;
        private const double DATE_LABEL_RIGHT_MARGIN = 16;
        private const double REF_LINK_THICKNESS = 1;

        private static readonly IBrush s_grayedRefLinkBrush = new SolidColorBrush(Colors.Gray, 0.4);
        private static readonly DashStyle s_dashedLineStyle = new DashStyle([2, 1], 0);
        private static readonly DashStyle s_dashedRingStyle = CreateDashedRingStyle();
        private static readonly DashStyle s_dashedSquareStyle = new DashStyle([2, 1.5], 0);

        private readonly Dictionary<string, Bitmap> _avatars = new Dictionary<string, Bitmap>();
        private Models.CommitGraph _graph = null;
        private StreamGeometry _stashIcon = null;
        private Models.CommitGraphLayout _layout = null;
    }
}
