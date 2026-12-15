using System.Collections.Generic;

using CommunityToolkit.Mvvm.ComponentModel;

namespace SourceGit.Models
{
    // How many files are modified, added and deleted in the working copy, staged or not.
    public class LocalChangesSummary : ObservableObject
    {
        // Every change that is neither an addition nor a deletion: renamed files and conflicts count as modified.
        public int Modified
        {
            get => _modified;
            private set => SetProperty(ref _modified, value);
        }

        public int Added
        {
            get => _added;
            private set => SetProperty(ref _added, value);
        }

        public int Deleted
        {
            get => _deleted;
            private set => SetProperty(ref _deleted, value);
        }

        public void Update(List<Change> changes)
        {
            var added = 0;
            var deleted = 0;
            foreach (var change in changes)
            {
                if (change.Index == ChangeState.Added || change.WorkTree is ChangeState.Added or ChangeState.Untracked)
                    added++;
                else if (change.Index == ChangeState.Deleted || change.WorkTree == ChangeState.Deleted)
                    deleted++;
            }

            Added = added;
            Deleted = deleted;
            Modified = changes.Count - added - deleted;
        }

        private int _modified = 0;
        private int _added = 0;
        private int _deleted = 0;
    }
}
