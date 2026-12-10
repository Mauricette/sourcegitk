using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

using Avalonia.Collections;
using CommunityToolkit.Mvvm.ComponentModel;

namespace SourceGit.Models
{
    /// <summary>
    ///     A to-do list saved in a Markdown file. Lines that are not tasks (titles, notes...) are never changed.
    /// </summary>
    public partial class TodoList : ObservableObject
    {
        public bool IsShared
        {
            get;
        }

        public AvaloniaList<TodoItem> Tasks
        {
            get;
        } = [];

        public int RemainingCount
        {
            get => _remainingCount;
            private set => SetProperty(ref _remainingCount, value);
        }

        public bool HasDoneTasks
        {
            get => _hasDoneTasks;
            private set => SetProperty(ref _hasDoneTasks, value);
        }

        public TodoList(string folder, string fileName, bool isShared)
        {
            _folder = folder;
            _fileName = fileName;
            IsShared = isShared;
        }

        /// <summary>
        ///     Reads the file again if something else changed it: a pull, a checkout, a text editor...
        /// </summary>
        public void Reload()
        {
            var content = ReadFile();
            if (!content.Equals(_content, StringComparison.Ordinal))
                Load(content);
        }

        /// <summary>
        ///     Adds a task above the others, written like them (same bullet and indentation).
        /// </summary>
        public void Add(string text, bool isDone)
        {
            Reload();

            var firstTask = Tasks.FirstOrDefault();
            var model = firstTask?.ToString() ?? $"- [ ] {text}{_lineBreak}";
            var task = TodoItem.Parse(model, this);
            task.Text = text;
            task.IsDone = isDone;

            if (firstTask != null)
            {
                _lines.Insert(_lines.IndexOf(firstTask), task);
            }
            else
            {
                var isBelowText = _lines.Count > 0 && !string.IsNullOrWhiteSpace(_lines[^1].ToString());
                if (isBelowText)
                    _lines.Add(_lineBreak);

                _lines.Add(task);
            }

            Tasks.Insert(0, task);
            Save();
        }

        public void Remove(TodoItem task)
        {
            _lines.Remove(task);
            Tasks.Remove(task);
            Save();
        }

        public void RemoveDone()
        {
            _lines.RemoveAll(line => line is TodoItem { IsDone: true });
            Tasks.RemoveAll(Tasks.Where(task => task.IsDone).ToList());
            Save();
        }

        /// <summary>
        ///     Saves the changes made to the tasks. They are dropped if something else changed the file in the
        ///     meantime (its new content is displayed instead of being overwritten) or if it can't be written.
        /// </summary>
        public void Save()
        {
            try
            {
                var contentOnDisk = ReadFile();
                if (!contentOnDisk.Equals(_content, StringComparison.Ordinal))
                {
                    Load(contentOnDisk);
                    return;
                }

                WriteFile(string.Concat(_lines));
                UpdateCounts();
            }
            catch
            {
                Load(_content);
                throw;
            }
        }

        private void Load(string content)
        {
            _content = content;
            _lineBreak = content.Contains("\r\n", StringComparison.Ordinal) ? "\r\n" : "\n";

            // The last line may have no line break: it needs one before a task can be added below.
            if (content.Length > 0 && !content.EndsWith('\n'))
                content += _lineBreak;

            _lines.Clear();
            foreach (Match match in REG_LINE().Matches(content))
            {
                var line = match.Value;
                var task = TodoItem.Parse(line, this);
                _lines.Add(task != null ? task : line);
            }

            Tasks.Clear();
            Tasks.AddRange(_lines.OfType<TodoItem>());
            UpdateCounts();
        }

        private void UpdateCounts()
        {
            RemainingCount = Tasks.Count(task => !task.IsDone);
            HasDoneTasks = RemainingCount < Tasks.Count;
        }

        private string ReadFile()
        {
            var file = new FileInfo(FindFile());
            if (file.Exists && file.ResolveLinkTarget(returnFinalTarget: true) is FileInfo target)
                file = target;

            // Also skips a link to a device such as /dev/tty, which would freeze the app: its length is 0.
            if (!file.Exists || file.Length == 0)
                return string.Empty;

            return _encoding.GetString(File.ReadAllBytes(file.FullName));
        }

        private void WriteFile(string content)
        {
            // Nothing left in the list: don't leave an empty file behind.
            if (string.IsNullOrWhiteSpace(content))
            {
                File.Delete(FindFile());
                Load(string.Empty);
                return;
            }

            File.WriteAllBytes(FindFile(), _encoding.GetBytes(content));
            _content = content;
        }

        /// <summary>
        ///     The file may already exist with another case, such as `todo.md`.
        /// </summary>
        private string FindFile()
        {
            var ignoreCase = new EnumerationOptions() { MatchCasing = MatchCasing.CaseInsensitive };
            var existingFile = Directory.EnumerateFiles(_folder, _fileName, ignoreCase).FirstOrDefault();
            return existingFile ?? Path.Combine(_folder, _fileName);
        }

        [GeneratedRegex(@"[^\n]*\n")]
        private static partial Regex REG_LINE();

        // Fails on a file that is not in UTF-8, instead of damaging its accents when saving it.
        private static readonly UTF8Encoding _encoding = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

        private readonly string _folder;
        private readonly string _fileName;

        // The file as it was last read or written, and its lines: a TodoItem for a task, a string for anything else.
        private string _content = string.Empty;
        private readonly List<object> _lines = [];
        private string _lineBreak = "\n";

        private int _remainingCount;
        private bool _hasDoneTasks;
    }
}
