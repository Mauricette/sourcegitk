using System;
using System.Collections.Generic;
using System.Globalization;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace SourceGit.Views
{
    public class CommitRefsIconCache
    {
        public static CommitRefsIconCache Instance
        {
            get
            {
                if (_instance == null)
                    _instance = new CommitRefsIconCache();
                return _instance;
            }
        }

        public Geometry Head { get; }
        public Geometry Local { get; }
        public Geometry Remote { get; }
        public Geometry Tag { get; }

        public CommitRefsIconCache()
        {
            Head = LoadIcon("Icons.Head");
            Local = LoadIcon("Icons.Local");
            Remote = LoadIcon("Icons.Remote");
            Tag = LoadIcon("Icons.Tag");
        }

        private Geometry LoadIcon(string resourceKey)
        {
            var geo = App.Current.FindResource(resourceKey) as StreamGeometry;
            var drawGeo = geo!.Clone();
            var iconBounds = drawGeo.Bounds;
            var translation = Matrix.CreateTranslation(-(Vector)iconBounds.Position);
            var scale = Math.Min(10.0 / iconBounds.Width, 10.0 / iconBounds.Height);
            var transform = translation * Matrix.CreateScale(scale, scale);
            if (drawGeo.Transform == null || drawGeo.Transform.Value == Matrix.Identity)
                drawGeo.Transform = new MatrixTransform(transform);
            else
                drawGeo.Transform = new MatrixTransform(drawGeo.Transform.Value * transform);

            return drawGeo;
        }

        private static CommitRefsIconCache _instance = null;
    }

    // Branch and tag labels, GitKraken-like: filled with the lane color, the name, then icons telling where the
    // branch is (on this computer, on a remote) or that it is a tag. The current branch has a check mark.
    public class CommitRefsPresenter : Control
    {
        // An icon after the name, with the remote's name as caption when the repository has several remotes.
        public class LabelIcon
        {
            public Geometry Icon { get; set; } = null;
            public FormattedText Caption { get; set; } = null;
        }

        public class RenderItem
        {
            public Models.Decorator Decorator { get; set; } = null;
            public FormattedText Label { get; set; } = null;
            public IBrush Fill { get; set; } = null;
            public double FillOpacity { get; set; } = 1.0;
            public IBrush IconBrush { get; set; } = null;
            public bool IsHead { get; set; } = false;
            public List<LabelIcon> Icons { get; set; } = [];
            public double Width { get; set; } = 0.0;
        }

        public static readonly StyledProperty<FontFamily> FontFamilyProperty =
            TextBlock.FontFamilyProperty.AddOwner<CommitRefsPresenter>();

        public FontFamily FontFamily
        {
            get => GetValue(FontFamilyProperty);
            set => SetValue(FontFamilyProperty, value);
        }

        public static readonly StyledProperty<double> FontSizeProperty =
           TextBlock.FontSizeProperty.AddOwner<CommitRefsPresenter>();

        public double FontSize
        {
            get => GetValue(FontSizeProperty);
            set => SetValue(FontSizeProperty, value);
        }

        public static readonly StyledProperty<IBrush> BackgroundProperty =
            AvaloniaProperty.Register<CommitRefsPresenter, IBrush>(nameof(Background), Brushes.Transparent);

        public IBrush Background
        {
            get => GetValue(BackgroundProperty);
            set => SetValue(BackgroundProperty, value);
        }

        public static readonly StyledProperty<IBrush> ForegroundProperty =
            AvaloniaProperty.Register<CommitRefsPresenter, IBrush>(nameof(Foreground), Brushes.White);

        public IBrush Foreground
        {
            get => GetValue(ForegroundProperty);
            set => SetValue(ForegroundProperty, value);
        }

        public static readonly StyledProperty<bool> UseCompactBranchNamesProperty =
            AvaloniaProperty.Register<CommitRefsPresenter, bool>(nameof(UseCompactBranchNames));

        public bool UseCompactBranchNames
        {
            get => GetValue(UseCompactBranchNamesProperty);
            set => SetValue(UseCompactBranchNamesProperty, value);
        }

        public static readonly StyledProperty<bool> HasSingleRemoteProperty =
            AvaloniaProperty.Register<CommitRefsPresenter, bool>(nameof(HasSingleRemote));

        public bool HasSingleRemote
        {
            get => GetValue(HasSingleRemoteProperty);
            set => SetValue(HasSingleRemoteProperty, value);
        }

        public static readonly StyledProperty<bool> UseGraphColorProperty =
            AvaloniaProperty.Register<CommitRefsPresenter, bool>(nameof(UseGraphColor));

        public bool UseGraphColor
        {
            get => GetValue(UseGraphColorProperty);
            set => SetValue(UseGraphColorProperty, value);
        }

        public static readonly StyledProperty<int> GraphColorProperty =
            AvaloniaProperty.Register<CommitRefsPresenter, int>(nameof(GraphColor));

        // The lane color of the commit in the graph: it changes when its lane moves to another column.
        public int GraphColor
        {
            get => GetValue(GraphColorProperty);
            set => SetValue(GraphColorProperty, value);
        }

        public static readonly StyledProperty<bool> AllowWrapProperty =
            AvaloniaProperty.Register<CommitRefsPresenter, bool>(nameof(AllowWrap));

        public bool AllowWrap
        {
            get => GetValue(AllowWrapProperty);
            set => SetValue(AllowWrapProperty, value);
        }

        public static readonly StyledProperty<bool> ShowTagsProperty =
            AvaloniaProperty.Register<CommitRefsPresenter, bool>(nameof(ShowTags), true);

        public bool ShowTags
        {
            get => GetValue(ShowTagsProperty);
            set => SetValue(ShowTagsProperty, value);
        }

        public static readonly StyledProperty<bool> ShowOnlyFirstLabelProperty =
            AvaloniaProperty.Register<CommitRefsPresenter, bool>(nameof(ShowOnlyFirstLabel));

        // GitKraken-like: the first label only, followed by a "+N" badge counting the others. The label is shortened
        // (with an ellipsis) when both do not fit in the width.
        public bool ShowOnlyFirstLabel
        {
            get => GetValue(ShowOnlyFirstLabelProperty);
            set => SetValue(ShowOnlyFirstLabelProperty, value);
        }

        public static readonly StyledProperty<bool> IsStackedProperty =
            AvaloniaProperty.Register<CommitRefsPresenter, bool>(nameof(IsStacked));

        // One label below the other, each at its full width.
        public bool IsStacked
        {
            get => GetValue(IsStackedProperty);
            set => SetValue(IsStackedProperty, value);
        }

        // True when ShowOnlyFirstLabel left labels out, or had to shorten the first one.
        public bool HasHiddenLabels
        {
            get => _hasHiddenLabels;
        }

        public static readonly StyledProperty<bool> ShowLinkToGraphProperty =
            AvaloniaProperty.Register<CommitRefsPresenter, bool>(nameof(ShowLinkToGraph));

        // Draws a line from the last label to the right edge, where CommitGraph continues it to the commit dot.
        public bool ShowLinkToGraph
        {
            get => GetValue(ShowLinkToGraphProperty);
            set => SetValue(ShowLinkToGraphProperty, value);
        }

        public Models.Decorator DecoratorAt(Point point)
        {
            var rects = GetLabelRects();
            for (var i = 0; i < _items.Count; i++)
            {
                if (rects[i].Contains(point))
                    return _items[i].Decorator;
            }

            return null;
        }

        // Is the point on a label or on the "+N" badge (rather than in the empty space after them)?
        public bool HasLabelAt(Point point)
        {
            foreach (var rect in GetLabelRects())
            {
                if (rect.Contains(point))
                    return true;
            }

            return false;
        }

        public override void Render(DrawingContext context)
        {
            if (_items.Count == 0)
                return;

            // Transparent background: the whole control reacts to the pointer.
            context.FillRectangle(Brushes.Transparent, new Rect(Bounds.Size));

            var rects = GetLabelRects();
            var background = Background;
            var headIcon = CommitRefsIconCache.Instance.Head;

            for (var i = 0; i < _items.Count; i++)
                DrawLabel(context, _items[i], rects[i], background, headIcon);

            if (ShowLinkToGraph && !AllowWrap)
            {
                // From the last label to the right edge, where CommitGraph continues the line to the commit dot.
                // Half a pixel down: a sharp 1px line, at the height used by CommitGraph.
                var lineStart = rects[^1].Right;
                var lineY = rects[^1].Center.Y + 0.5;
                if (lineStart < Bounds.Width)
                {
                    var pen = new Pen(CommitGraph.GetRefLinkBrush(GraphColor, UseGraphColor), 1);
                    context.DrawLine(pen, new Point(lineStart, lineY), new Point(Bounds.Width, lineY));
                }
            }
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property == FontFamilyProperty ||
                change.Property == FontSizeProperty ||
                change.Property == ForegroundProperty ||
                change.Property == UseGraphColorProperty ||
                change.Property == GraphColorProperty ||
                change.Property == UseCompactBranchNamesProperty ||
                change.Property == HasSingleRemoteProperty ||
                change.Property == BackgroundProperty ||
                change.Property == ShowTagsProperty ||
                change.Property == ShowOnlyFirstLabelProperty ||
                change.Property == IsStackedProperty)
                InvalidateMeasure();
            else if (change.Property == ShowLinkToGraphProperty)
                InvalidateVisual();
        }

        protected override void OnDataContextChanged(EventArgs e)
        {
            base.OnDataContextChanged(e);
            InvalidateMeasure();
        }

        protected override Size MeasureOverride(Size availableSize)
        {
            _items.Clear();
            _hasHiddenLabels = false;

            if (DataContext is Models.Commit commit)
                CreateLabels(commit);

            InvalidateVisual();

            if (_items.Count == 0)
                return new Size(0, 0);

            if (IsStacked)
                return MeasureStacked();

            if (ShowOnlyFirstLabel && !double.IsInfinity(availableSize.Width))
                return MeasureFirstLabelOnly(availableSize.Width);

            return MeasureInRows(availableSize.Width);
        }

        // A label for each branch and tag of the commit, in its order: the current branch first, then the other local
        // branches, the detached HEAD, the remote branches and the tags.
        private void CreateLabels(Models.Commit commit)
        {
            var refs = commit.Decorators.ToArray();
            var count = refs.Length;
            var useCompactBranchNames = UseCompactBranchNames;
            var hasSingleRemote = HasSingleRemote;
            var useGraphColor = UseGraphColor;
            var showTags = ShowTags;
            var typeface = new Typeface(FontFamily);
            var remoteTypeface = new Typeface(FontFamily, FontStyle.Italic);
            var fontSize = FontSize;
            var foreground = Foreground;
            var icons = CommitRefsIconCache.Instance;

            // The labels are lightly filled with the lane color (gray when the commit is not highlighted). The label of
            // the current branch is filled with it entirely, with a text color that stands out on it.
            var fill = useGraphColor ? Models.CommitGraph.GetPen(GraphColor).Brush : Brushes.Gray;
            var headForeground = useGraphColor ? GetForegroundOn(fill) : foreground;

            var skippedIdx = new HashSet<int>();

            for (var i = 0; i < count; i++)
            {
                if (skippedIdx.Contains(i))
                    continue;

                var decorator = refs[i];
                if (!showTags && decorator.Type == Models.DecoratorType.Tag)
                    continue;

                var isHead = decorator.Type is Models.DecoratorType.CurrentBranchHead or Models.DecoratorType.CurrentCommitHead;
                var itemForeground = isHead ? headForeground : foreground;
                var item = new RenderItem()
                {
                    Decorator = decorator,
                    Fill = fill,
                    FillOpacity = isHead && useGraphColor ? 1.0 : LABEL_FILL_OPACITY,
                    IconBrush = itemForeground,
                    IsHead = isHead,
                };

                var name = decorator.Name;
                if (decorator.Type is Models.DecoratorType.CurrentBranchHead or Models.DecoratorType.LocalBranchHead)
                {
                    item.Icons.Add(new LabelIcon() { Icon = icons.Local });

                    // The same branch on the remotes: a cloud icon in this label, rather than labels of their own.
                    if (useCompactBranchNames)
                    {
                        for (var j = i + 1; j < count; j++)
                        {
                            var test = refs[j];
                            if (test.Type != Models.DecoratorType.RemoteBranchHead)
                                continue;

                            var idxOfSlash = test.Name.IndexOf('/');
                            if (idxOfSlash < 1 || idxOfSlash == test.Name.Length - 1)
                                continue;

                            if (!decorator.Name.Equals(test.Name.Substring(idxOfSlash + 1), StringComparison.Ordinal))
                                continue;

                            var remoteIcon = new LabelIcon() { Icon = icons.Remote };
                            if (!hasSingleRemote)
                            {
                                remoteIcon.Caption = new FormattedText(
                                    test.Name.Substring(0, idxOfSlash),
                                    CultureInfo.CurrentCulture,
                                    FlowDirection.LeftToRight,
                                    remoteTypeface,
                                    fontSize,
                                    itemForeground);
                            }

                            item.Icons.Add(remoteIcon);
                            skippedIdx.Add(j);
                        }
                    }
                }
                else if (decorator.Type == Models.DecoratorType.RemoteBranchHead)
                {
                    item.Icons.Add(new LabelIcon() { Icon = icons.Remote });

                    // With a single remote, its name adds nothing to the cloud icon.
                    if (hasSingleRemote)
                        name = GetNameWithoutRemote(name);
                }
                else if (decorator.Type == Models.DecoratorType.Tag)
                {
                    item.Icons.Add(new LabelIcon() { Icon = icons.Tag });
                }

                item.Label = new FormattedText(
                    name,
                    CultureInfo.CurrentCulture,
                    FlowDirection.LeftToRight,
                    typeface,
                    fontSize,
                    itemForeground);

                item.Width = item.Label.Width + GetDecorationsWidth(item);
                _items.Add(item);
            }
        }

        // The first label, then a "+N" badge counting the others. Without room for both, the label is shortened, and
        // left out too if it still does not fit.
        private Size MeasureFirstLabelOnly(double maxWidth)
        {
            var label = _items[0];
            var hiddenCount = _items.Count - 1;
            _items.Clear();
            _hasHiddenLabels = hiddenCount > 0;

            RenderItem badge = null;
            var labelMaxWidth = maxWidth;
            if (hiddenCount > 0)
            {
                badge = CreateBadge(label, hiddenCount);
                labelMaxWidth -= badge.Width + LABEL_SPACING;
            }

            if (label.Width <= labelMaxWidth)
            {
                _items.Add(label);
            }
            else
            {
                _hasHiddenLabels = true;
                if (FitLabel(label, labelMaxWidth, true))
                    _items.Add(label);
            }

            if (badge != null)
                _items.Add(badge);

            if (_items.Count == 0)
                return new Size(0, 0);

            var width = 0.0;
            foreach (var item in _items)
                width += item.Width + LABEL_SPACING;

            return new Size(width - LABEL_SPACING, LABEL_HEIGHT);
        }

        // "+2" after a label: two more branches or tags. Filled with the same color as the labels.
        private RenderItem CreateBadge(RenderItem label, int hiddenCount)
        {
            var badge = new RenderItem()
            {
                Fill = label.Fill,
                FillOpacity = LABEL_FILL_OPACITY,
                IconBrush = Foreground,
            };

            badge.Label = new FormattedText(
                $"+{hiddenCount}",
                CultureInfo.CurrentCulture,
                FlowDirection.LeftToRight,
                new Typeface(FontFamily),
                FontSize,
                Foreground);

            badge.Width = badge.Label.Width + GetDecorationsWidth(badge);
            return badge;
        }

        private Size MeasureStacked()
        {
            var width = 0.0;
            foreach (var item in _items)
                width = Math.Max(width, item.Width);

            var height = _items.Count * (LABEL_HEIGHT + STACKED_LABEL_SPACING) - STACKED_LABEL_SPACING;
            return new Size(width, height);
        }

        // On a single row, or on several when wrapping is allowed.
        private Size MeasureInRows(double maxWidth)
        {
            var allowWrap = AllowWrap;
            var x = 0.0;
            var height = LABEL_HEIGHT;

            foreach (var item in _items)
            {
                if (allowWrap && x > 0 && x + item.Width > maxWidth)
                {
                    x = 0;
                    height += LABEL_HEIGHT + LABEL_SPACING;
                }

                x += item.Width + LABEL_SPACING;
            }

            if (height > LABEL_HEIGHT)
                return new Size(maxWidth, height);

            return new Size(x - LABEL_SPACING, height);
        }

        // Where the labels go, as MeasureOverride lays them out: on a single row, on several when wrapping is allowed,
        // or one below the other.
        private List<Rect> GetLabelRects()
        {
            var rects = new List<Rect>();
            var isStacked = IsStacked;
            var allowWrap = AllowWrap && !isStacked && !ShowOnlyFirstLabel;
            var x = 0.0;
            var y = 0.0;

            foreach (var item in _items)
            {
                if (allowWrap && x > 0 && x + item.Width > Bounds.Width)
                {
                    x = 0;
                    y += LABEL_HEIGHT + LABEL_SPACING;
                }

                rects.Add(new Rect(x, y, item.Width, LABEL_HEIGHT));

                if (isStacked)
                    y += LABEL_HEIGHT + STACKED_LABEL_SPACING;
                else
                    x += item.Width + LABEL_SPACING;
            }

            return rects;
        }

        private static void DrawLabel(DrawingContext context, RenderItem item, Rect rect, IBrush background, Geometry headIcon)
        {
            var shape = new RoundedRect(rect, new CornerRadius(LABEL_CORNER_RADIUS));
            if (background != null)
                context.DrawRectangle(background, null, shape);

            using (context.PushOpacity(item.FillOpacity))
                context.DrawRectangle(item.Fill, null, shape);

            var x = rect.X + LABEL_PADDING;
            if (item.IsHead)
            {
                DrawIcon(context, headIcon, item.IconBrush, x, rect);
                x += ICON_SIZE + ICON_SPACING;
            }

            DrawText(context, item.Label, x, rect);
            x += item.Label.Width;

            foreach (var icon in item.Icons)
            {
                x += ICON_SPACING;
                DrawIcon(context, icon.Icon, item.IconBrush, x, rect);
                x += ICON_SIZE;

                if (icon.Caption != null)
                {
                    x += CAPTION_SPACING;
                    DrawText(context, icon.Caption, x, rect);
                    x += icon.Caption.Width;
                }
            }
        }

        // Icons and texts are centered vertically in the label.
        private static void DrawIcon(DrawingContext context, Geometry icon, IBrush brush, double x, Rect label)
        {
            var y = label.Y + (label.Height - ICON_SIZE) * 0.5;
            using (context.PushTransform(Matrix.CreateTranslation(x, y)))
                context.DrawGeometry(brush, null, icon);
        }

        private static void DrawText(DrawingContext context, FormattedText text, double x, Rect label)
        {
            var y = label.Y + (label.Height - text.Height) * 0.5;
            context.DrawText(text, new Point(x, y));
        }

        // Shortens a label to the given width: first without the remotes' names, then with an ellipsis in its name.
        // The first label of the row also gives up its icons rather than its name. Returns false if it cannot fit.
        private static bool FitLabel(RenderItem item, double maxWidth, bool isFirstLabel)
        {
            foreach (var icon in item.Icons)
                icon.Caption = null;

            var decorationsWidth = GetDecorationsWidth(item);
            if (isFirstLabel && maxWidth - decorationsWidth < MIN_SHORTENED_LABEL_WIDTH)
            {
                item.Icons.Clear();
                decorationsWidth = GetDecorationsWidth(item);
            }

            var labelMaxWidth = maxWidth - decorationsWidth;
            if (labelMaxWidth < MIN_SHORTENED_LABEL_WIDTH)
                return false;

            if (item.Label.Width > labelMaxWidth)
            {
                item.Label.MaxTextWidth = labelMaxWidth;
                item.Label.MaxLineCount = 1;
                item.Label.Trimming = TextTrimming.CharacterEllipsis;
            }

            item.Width = item.Label.Width + decorationsWidth;
            return true;
        }

        // Everything in a label but its name: padding, check mark, icons and their captions.
        private static double GetDecorationsWidth(RenderItem item)
        {
            var width = LABEL_PADDING * 2;
            if (item.IsHead)
                width += ICON_SIZE + ICON_SPACING;

            foreach (var icon in item.Icons)
            {
                width += ICON_SPACING + ICON_SIZE;
                if (icon.Caption != null)
                    width += CAPTION_SPACING + icon.Caption.Width;
            }

            return width;
        }

        private static IBrush GetForegroundOn(IBrush fill)
        {
            if (fill is ISolidColorBrush solid)
                return new SolidColorBrush(CommitGraph.GetTextColorOn(solid.Color));

            return Brushes.White;
        }

        // "origin/feature/login" -> "feature/login".
        private static string GetNameWithoutRemote(string name)
        {
            var idxOfSlash = name.IndexOf('/');
            if (idxOfSlash < 1 || idxOfSlash == name.Length - 1)
                return name;

            return name.Substring(idxOfSlash + 1);
        }

        private const double LABEL_HEIGHT = 20;
        private const double LABEL_CORNER_RADIUS = 3;
        private const double LABEL_PADDING = 6;
        private const double LABEL_SPACING = 4;
        private const double STACKED_LABEL_SPACING = 3;
        private const double LABEL_FILL_OPACITY = 0.35;
        private const double ICON_SIZE = 10; // CommitRefsIconCache scales the icons to fit in this square.
        private const double ICON_SPACING = 5;
        private const double CAPTION_SPACING = 3;
        private const double MIN_SHORTENED_LABEL_WIDTH = 16;

        private List<RenderItem> _items = new List<RenderItem>();
        private bool _hasHiddenLabels = false;
    }
}
