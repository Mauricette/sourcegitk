using System;

using CommunityToolkit.Mvvm.ComponentModel;

namespace SourceGit.ViewModels
{
    /// <summary>
    ///     The to-do lists of a repository: the tasks kept on this computer, and the ones shared with the team through
    ///     a TODO.md file to commit.
    /// </summary>
    public class TodoPanel : ObservableObject
    {
        public Models.TodoList Local
        {
            get;
        }

        public Models.TodoList Shared
        {
            get;
        }

        public bool IsOpen
        {
            get => _isOpen;
            set
            {
                if (SetProperty(ref _isOpen, value) && value)
                    Reload();
            }
        }

        public string NewTask
        {
            get => _newTask;
            set => SetProperty(ref _newTask, value);
        }

        public int RemainingCount
        {
            get => _remainingCount;
            private set => SetProperty(ref _remainingCount, value);
        }

        public TodoPanel(Repository repo, string gitCommonDir)
        {
            _repo = repo;

            // Not in `sourcegit.settings`: SourceGit would remove the tasks when it opens the same repository.
            Local = new Models.TodoList(gitCommonDir, "sourcegitk.todo.md", false);
            Shared = new Models.TodoList(repo.FullPath, "TODO.md", true);
            Reload();
        }

        public void Reload()
        {
            try
            {
                Local.Reload();
                Shared.Reload();
            }
            catch
            {
                // Ignore read errors here: they are reported when the user changes the list.
            }

            UpdateRemainingCount();
        }

        public void AddTask()
        {
            if (string.IsNullOrWhiteSpace(_newTask))
                return;

            if (TryChange(() => Local.Add(_newTask.Trim(), false)))
                NewTask = string.Empty;
        }

        public void SaveDoneState(Models.TodoItem task)
        {
            TryChange(task.List.Save);
        }

        public void SaveEditedText(Models.TodoItem task)
        {
            task.StopEditing();

            if (string.IsNullOrWhiteSpace(task.EditedText))
                return;

            var newText = task.EditedText.Trim();
            if (newText.Equals(task.Text, StringComparison.Ordinal))
                return;

            task.Text = newText;
            TryChange(task.List.Save);
        }

        public void ToggleShared(Models.TodoItem task)
        {
            var otherList = task.List.IsShared ? Local : Shared;

            TryChange(() =>
            {
                otherList.Add(task.Text, task.IsDone);
                task.List.Remove(task);
            });
        }

        public void Remove(Models.TodoItem task)
        {
            TryChange(() => task.List.Remove(task));
        }

        public void RemoveDone(Models.TodoList list)
        {
            TryChange(list.RemoveDone);
        }

        private bool TryChange(Action change)
        {
            try
            {
                change();
                return true;
            }
            catch (Exception e)
            {
                _repo.SendNotification($"Failed to save the to-do list. Reason: {e.Message}", true);
                return false;
            }
            finally
            {
                UpdateRemainingCount();
            }
        }

        private void UpdateRemainingCount()
        {
            RemainingCount = Local.RemainingCount + Shared.RemainingCount;
        }

        private readonly Repository _repo;
        private bool _isOpen = false;
        private string _newTask = string.Empty;
        private int _remainingCount = 0;
    }
}
