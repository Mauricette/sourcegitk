using System;
using System.Collections.Generic;

using Avalonia;
using Avalonia.Media;

namespace SourceGit.Models
{
    // Where the history list shows the graph. The columns can be resized and reordered, so every
    // horizontal position is measured from the left edge of the list.
    public record CommitGraphLayout(
        double StartY,
        double RowHeight,
        double GraphX,
        double GraphWidth,
        double RowWidth,
        double DateLabelsRight,
        bool AreRefsLinkedToGraph);

    public enum CommitGraphHighlighting
    {
        All = 0,
        CurrentBranchOnly,
        SelectedCommitsOnly,
        CurrentBranchAndSelectedCommits,
        SelectedCommitsOnlyFirstParent,
    }

    // GitKraken-like graph: every branch keeps its own column from its first commit to its last one (no line
    // ever moves sideways), a freed column is reused, and each column has its own color. Lines are made of
    // straight segments: a merge goes horizontally to the column of the merged commit, then down to it; a
    // branch goes down its column to the row of the commit it starts from, then horizontally to it. The local
    // changes, when there are some, are the first row: a dashed line goes down from them to HEAD. Each stash is a
    // row too, with a dashed line down to the commit it was made on.
    // Heights are counted in rows (the dot of row N is at N + 0.5): Views.CommitGraph multiplies them by the
    // row height.
    public class CommitGraph
    {
        public static void SetDefaultPens(double thickness = 2)
        {
            SetPens(s_defaultPenColors, thickness);
        }

        public static void SetPens(List<Color> colors, double thickness)
        {
            var pens = new Pen[colors.Count];
            for (var i = 0; i < colors.Count; i++)
                pens[i] = new Pen(colors[i].ToUInt32(), thickness);

            s_pens = pens;
            s_penCount = colors.Count;
        }

        public static Pen GetPen(int color)
        {
            var pens = s_pens;
            if (pens.Length == 0)
                return s_fallbackPen;

            return pens[(uint)color < (uint)pens.Length ? color : 0];
        }

        // A line made of vertical and horizontal segments between its points.
        public class Path(int color, bool isHighlighted, bool isDashed = false)
        {
            public List<Point> Points { get; } = [];
            public int Color { get; } = color;
            public bool IsHighlighted { get; } = isHighlighted;
            public bool IsDashed { get; } = isDashed;
        }

        public enum DotType
        {
            Default,
            Head,
            Merge,
            WorkInProgress,
            Stash,
        }

        public class Dot
        {
            public DotType Type;
            public Point Center;
            public int Color;
            public bool IsHighlighted;
            public Commit Commit;
        }

        public List<Path> Paths { get; } = [];
        public List<Dot> Dots { get; } = [];

        public static CommitGraph Generate(List<Commit> commits, bool firstParentOnlyEnabled, CommitGraphHighlighting highlighting, HashSet<string> highlightExtraCommits)
        {
            var graph = new CommitGraph();
            var columns = new List<Lane>(); // The lane in each column, null for a free column.
            var defHighlighting = highlighting == CommitGraphHighlighting.All;

            for (var row = 0; row < commits.Count; row++)
            {
                var commit = commits[row];
                var y = row + HALF_ROW;

                // The commit goes on one of the lanes that come down to it, the others end on it.
                var waitingLanes = FindLanesWaitingFor(columns, commit.SHA);
                var lane = ChooseLane(waitingLanes);
                var isHighlighted = defHighlighting;
                if (lane != null)
                    isHighlighted = lane.IsHighlighted;

                foreach (var other in waitingLanes)
                {
                    if (other == lane)
                        continue;

                    other.EndOn(new Point(lane.X, y));
                    columns[other.Column] = null;

                    if (other.IsHighlighted)
                        isHighlighted = true;
                }

                // Calculate highlighted state
                if (!isHighlighted)
                {
                    switch (highlighting)
                    {
                        case CommitGraphHighlighting.CurrentBranchOnly:
                            isHighlighted = commit.IsMerged;
                            break;
                        case CommitGraphHighlighting.SelectedCommitsOnly:
                        case CommitGraphHighlighting.SelectedCommitsOnlyFirstParent:
                            if (highlightExtraCommits.Remove(commit.SHA))
                            {
                                isHighlighted = true;
                                // Highlight first parent, other parents are dealt with later
                                if (commit.Parents.Count > 0)
                                    highlightExtraCommits.Add(commit.Parents[0]);
                            }
                            break;
                        default: // CommitGraphHighlighting.CurrentBranchAndSelectedCommits
                            if (commit.IsMerged)
                            {
                                isHighlighted = true;
                            }
                            else if (highlightExtraCommits.Remove(commit.SHA))
                            {
                                isHighlighted = true;
                                // Highlight first parent, other parents are dealt with later
                                if (commit.Parents.Count > 0)
                                    highlightExtraCommits.Add(commit.Parents[0]);
                            }
                            break;
                    }
                }
                commit.IsHighlightedInGraph = isHighlighted;

                int column;
                if (lane != null)
                {
                    column = lane.Column;

                    if (commit.Parents.Count > 0)
                        UpdateLaneStyle(graph, lane, y, isHighlighted);
                }
                else
                {
                    // No lane comes down to this commit: it is the head of a branch.
                    column = FindFreeColumn(columns);

                    if (commit.Parents.Count > 0)
                    {
                        lane = new Lane(column, row, isHighlighted, new Point(ColumnX(column), y), commit.IsWorkInProgress || commit.IsStash);
                        columns[column] = lane;
                        graph.Paths.Add(lane.Path);
                    }
                }

                var position = new Point(ColumnX(column), y);
                var dot = new Dot() { Center = position, Color = ColorOf(column), IsHighlighted = isHighlighted, Commit = commit };
                if (commit.IsWorkInProgress)
                    dot.Type = DotType.WorkInProgress;
                else if (commit.IsStash)
                    dot.Type = DotType.Stash;
                else if (commit.IsCurrentHead)
                    dot.Type = DotType.Head;
                else if (commit.Parents.Count > 1)
                    dot.Type = DotType.Merge;
                else
                    dot.Type = DotType.Default;
                graph.Dots.Add(dot);

                // Colors (used by Views.Histories).
                commit.Color = dot.Color;

                // The lane goes on to the first parent, or ends on a commit without parents.
                if (lane != null)
                {
                    if (commit.Parents.Count > 0)
                    {
                        lane.Next = commit.Parents[0];
                        lane.HasCommits = true;
                        lane.IsFromStash = commit.IsStash;
                    }
                    else
                    {
                        lane.EndOn(position);
                        columns[column] = null;
                    }
                }

                // Deal with other parents (the first parent has been processed)
                if (!firstParentOnlyEnabled)
                {
                    if (highlighting == CommitGraphHighlighting.SelectedCommitsOnlyFirstParent)
                        isHighlighted = false;

                    for (var i = 1; i < commit.Parents.Count; i++)
                        AddMergeLine(graph, columns, row, position, commit.Parents[i], isHighlighted);
                }
            }

            // Lanes still waiting for a commit that is not in the list go down to the bottom of the last row.
            var bottom = (double)commits.Count;
            var lastRowY = bottom - HALF_ROW;
            foreach (var lane in columns)
            {
                if (lane == null)
                    continue;

                // No line under a branch head on the last row.
                var points = lane.Path.Points;
                if (points.Count == 1 && points[0].Y >= lastRowY)
                    continue;

                lane.GoDownTo(bottom);
            }

            return graph;
        }

        // The line from a merge commit to one of its merged parents: horizontally to the column of that parent,
        // then down. It joins the lane that already comes down to that parent, or opens one in a free column.
        private static void AddMergeLine(CommitGraph graph, List<Lane> columns, int row, Point mergeDot, string parent, bool isHighlighted)
        {
            var target = ChooseLane(FindLanesWaitingFor(columns, parent));
            if (target == null)
            {
                var column = FindFreeColumn(columns);
                var lane = new Lane(column, row, isHighlighted, mergeDot);
                lane.Path.Points.Add(new Point(lane.X, mergeDot.Y));
                lane.Next = parent;
                columns[column] = lane;
                graph.Paths.Add(lane.Path);
                return;
            }

            // The line joins the lane half a row below the merge commit.
            var joinY = mergeDot.Y + HALF_ROW;
            UpdateLaneStyle(graph, target, joinY, isHighlighted);

            var line = new Path(target.Path.Color, isHighlighted);
            line.Points.Add(mergeDot);
            line.Points.Add(new Point(target.X, mergeDot.Y));
            line.Points.Add(new Point(target.X, joinY));
            graph.Paths.Add(line);
        }

        // From the given height on, the line of a lane is highlighted when a highlighted commit or line reaches it,
        // and solid even if it comes from the local changes or a stash.
        private static void UpdateLaneStyle(CommitGraph graph, Lane lane, double y, bool isHighlighted)
        {
            var becomesHighlighted = isHighlighted && !lane.IsHighlighted;
            if (!becomesHighlighted && !lane.Path.IsDashed)
                return;

            lane.StartNewPath(y, isHighlighted || lane.IsHighlighted);
            graph.Paths.Add(lane.Path);
        }

        private static List<Lane> FindLanesWaitingFor(List<Lane> columns, string sha)
        {
            var lanes = new List<Lane>();
            foreach (var lane in columns)
            {
                if (lane != null && string.Equals(lane.Next, sha, StringComparison.Ordinal))
                    lanes.Add(lane);
            }

            return lanes;
        }

        // The lane a commit goes on, among the lanes that come down to it. The line of a merge that has not
        // reached any commit yet wins: the merge then goes straight down to the merged commit. Otherwise the
        // oldest lane wins, so that long-lived branches stay straight. The line of a stash is taken only when no
        // other lane comes down: the branch below a stash keeps its own column.
        private static Lane ChooseLane(List<Lane> lanes)
        {
            Lane oldest = null;
            Lane oldestFromStash = null;
            foreach (var lane in lanes)
            {
                if (lane.IsFromStash)
                {
                    if (oldestFromStash == null || lane.StartRow < oldestFromStash.StartRow)
                        oldestFromStash = lane;

                    continue;
                }

                if (!lane.HasCommits)
                    return lane;

                if (oldest == null || lane.StartRow < oldest.StartRow)
                    oldest = lane;
            }

            return oldest ?? oldestFromStash;
        }

        // The leftmost free column, or a new one on the right when all of them are taken.
        private static int FindFreeColumn(List<Lane> columns)
        {
            var column = columns.IndexOf(null);
            if (column >= 0)
                return column;

            columns.Add(null);
            return columns.Count - 1;
        }

        private static double ColumnX(int column)
        {
            return FIRST_COLUMN_X + column * COLUMN_WIDTH;
        }

        private static int ColorOf(int column)
        {
            if (s_penCount == 0)
                return 0;

            return column % s_penCount;
        }

        // A column of the graph, from the commit (or the merge) that opens it to the commit it ends on.
        private class Lane
        {
            public Lane(int column, int startRow, bool isHighlighted, Point start, bool isDashed = false)
            {
                Column = column;
                X = ColumnX(column);
                StartRow = startRow;
                Path = new Path(ColorOf(column), isHighlighted, isDashed);
                Path.Points.Add(start);
            }

            public int Column { get; }
            public double X { get; }
            public int StartRow { get; }

            // The commit the lane comes down to.
            public string Next { get; set; } = string.Empty;

            // False for the line of a merge that has not reached the merged commit yet.
            public bool HasCommits { get; set; } = false;

            // True for the line that goes down from a stash to the commit it was made on.
            public bool IsFromStash { get; set; } = false;

            public Path Path { get; private set; }
            public bool IsHighlighted { get => Path.IsHighlighted; }

            // Ends the line at the given height and goes on from there with a new one.
            public void StartNewPath(double y, bool isHighlighted)
            {
                var start = new Point(X, y);
                Path.Points.Add(start);

                Path = new Path(Path.Color, isHighlighted);
                Path.Points.Add(start);
            }

            // Down to the row of the given dot, then horizontally to it.
            public void EndOn(Point dot)
            {
                Path.Points.Add(new Point(X, dot.Y));

                if (dot.X != X)
                    Path.Points.Add(dot);
            }

            public void GoDownTo(double y)
            {
                Path.Points.Add(new Point(X, y));
            }
        }

        // Columns are wide enough to hold an avatar bubble (see Views.CommitGraph).
        private const double COLUMN_WIDTH = 22;
        // A 4px margin, then the middle of the first column.
        private const double FIRST_COLUMN_X = 4 + COLUMN_WIDTH / 2;
        private const double HALF_ROW = 0.5;

        private static int s_penCount = 0;
        private static Pen[] s_pens = [];
        private static readonly Pen s_fallbackPen = new Pen(Brushes.Gray, 2);
        // Vivid but flat palette, tuned for a dark background. In GitKraken's order: column N gets color N.
        private static readonly List<Color> s_defaultPenColors = [
            Color.Parse("#15A0BF"), // teal
            Color.Parse("#0669F7"), // blue
            Color.Parse("#8E00C2"), // purple
            Color.Parse("#C517B6"), // magenta
            Color.Parse("#D90171"), // pink
            Color.Parse("#CD0101"), // red
            Color.Parse("#F25D2E"), // orange
            Color.Parse("#F2CA33"), // yellow
            Color.Parse("#7BD938"), // green
            Color.Parse("#2ECE9D"), // mint
        ];
    }
}
