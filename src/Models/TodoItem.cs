using System.Text.RegularExpressions;

using CommunityToolkit.Mvvm.ComponentModel;

namespace SourceGit.Models
{
    /// <summary>
    ///     A task of a to-do list, written as a Markdown line: `- [ ] Update the dependencies`.
    /// </summary>
    public partial class TodoItem : ObservableObject
    {
        public TodoList List
        {
            get;
            private init;
        }

        public bool IsDone
        {
            get => _isDone;
            set => SetProperty(ref _isDone, value);
        }

        public string Text
        {
            get => _text;
            set => SetProperty(ref _text, value);
        }

        public bool IsEditing
        {
            get => _isEditing;
            private set => SetProperty(ref _isEditing, value);
        }

        public string EditedText
        {
            get => _editedText;
            set => SetProperty(ref _editedText, value);
        }

        /// <summary>
        ///     Reads a line, with its line break. Returns null when it is not a task.
        /// </summary>
        public static TodoItem Parse(string line, TodoList list)
        {
            var match = REG_TASK().Match(line);
            if (!match.Success)
                return null;

            var mark = match.Groups["mark"].Value;
            var isDone = mark != UNDONE_MARK;

            return new TodoItem()
            {
                List = list,
                _beforeMark = match.Groups["beforeMark"].Value,
                _doneMark = isDone ? mark : DEFAULT_DONE_MARK,
                _isDone = isDone,
                _beforeText = match.Groups["beforeText"].Value,
                _text = match.Groups["text"].Value,
                _afterText = match.Groups["afterText"].Value,
            };
        }

        public void StartEditing()
        {
            EditedText = _text;
            IsEditing = true;
        }

        public void StopEditing()
        {
            IsEditing = false;
        }

        /// <summary>
        ///     The line of the task: apart from its mark and its text, it stays as it was read.
        /// </summary>
        public override string ToString()
        {
            var mark = _isDone ? _doneMark : UNDONE_MARK;
            return $"{_beforeMark}{mark}{_beforeText}{_text}{_afterText}";
        }

        [GeneratedRegex(@"^(?<beforeMark>\s*(?:[-*+]|\d+[.)])\s+\[)(?<mark>[ xX])(?<beforeText>\]\s+)(?<text>\S.*?)(?<afterText>\s*)$")]
        private static partial Regex REG_TASK();

        private const string UNDONE_MARK = " ";
        private const string DEFAULT_DONE_MARK = "x";

        private string _beforeMark;
        private string _doneMark;
        private bool _isDone;
        private string _beforeText;
        private string _text;
        private string _afterText;
        private bool _isEditing;
        private string _editedText;
    }
}
