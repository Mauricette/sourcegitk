using System.Collections.Generic;
using System.Threading.Tasks;

using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;

namespace SourceGit.ViewModels
{
    // The details of a stash selected in the history: its files, and the diff of the one chosen, shown in place of
    // the commit list.
    public class StashDetail : ObservableObject
    {
        public Models.Stash Stash
        {
            get;
        }

        public List<Models.Change> Changes
        {
            get => _changes;
            private set => SetProperty(ref _changes, value);
        }

        public ChangeSelection ChangeSelection
        {
            get => _changeSelection;
            set
            {
                if (SetProperty(ref _changeSelection, value))
                    DiffContext = CreateDiffContext(value);
            }
        }

        public DiffContext DiffContext
        {
            get => _diffContext;
            private set => SetProperty(ref _diffContext, value);
        }

        public StashDetail(Repository repo, Models.Stash stash)
        {
            _repo = repo;
            Stash = stash;
            LoadChanges();
        }

        public void ClearSelection()
        {
            ChangeSelection = new(null);
        }

        public void Apply()
        {
            if (_repo.CanCreatePopup())
                _repo.ShowPopup(new ApplyStash(_repo, Stash));
        }

        // Applies the stash, then drops it.
        public void Pop()
        {
            if (_repo.CanCreatePopup())
                _repo.ShowPopup(new ApplyStash(_repo, Stash) { DropAfterApply = true });
        }

        public void Drop()
        {
            if (_repo.CanCreatePopup())
                _repo.ShowPopup(new DropStash(_repo, Stash));
        }

        public string GetAbsPath(string path)
        {
            return Native.OS.GetAbsPath(_repo.FullPath, path);
        }

        public void OpenChangeWithExternalDiffTool(Models.Change change)
        {
            new Commands.DiffTool(_repo.FullPath, CreateDiffOption(change)).Open();
        }

        // The changes of the tracked files, then the untracked files saved with the stash (git stash -u).
        private void LoadChanges()
        {
            Task.Run(async () =>
            {
                var changes = await new Commands.CompareRevisions(_repo.FullPath, $"{Stash.SHA}^", Stash.SHA)
                    .ReadAsync()
                    .ConfigureAwait(false);

                var untracked = new List<Models.Change>();
                if (Stash.Parents.Count == 3)
                {
                    untracked = await new Commands.CompareRevisions(_repo.FullPath, Stash.UntrackedParent, Stash.Parents[2])
                        .ReadAsync()
                        .ConfigureAwait(false);

                    changes.AddRange(untracked);
                    changes.Sort((l, r) => Models.NumericSort.Compare(l.Path, r.Path));
                }

                Dispatcher.UIThread.Post(() =>
                {
                    _untracked = untracked;
                    Changes = changes;
                });
            });
        }

        private DiffContext CreateDiffContext(ChangeSelection selection)
        {
            if (selection is not { Count: 1, HasFolder: false })
                return null;

            return new DiffContext(_repo.FullPath, CreateDiffOption(selection.Changes[0]), _diffContext);
        }

        private Models.DiffOption CreateDiffOption(Models.Change change)
        {
            if (_untracked.Contains(change))
                return new Models.DiffOption(Stash.UntrackedParent, Stash.Parents[2], change);

            return new Models.DiffOption(Stash.Parents[0], Stash.SHA, change);
        }

        private readonly Repository _repo;
        private List<Models.Change> _changes = null;
        private List<Models.Change> _untracked = [];
        private ChangeSelection _changeSelection = new(null);
        private DiffContext _diffContext = null;
    }
}
