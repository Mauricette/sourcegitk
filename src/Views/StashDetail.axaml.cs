using System.IO;

using Avalonia.Controls;

namespace SourceGit.Views
{
    public partial class StashDetail : UserControl
    {
        public StashDetail()
        {
            InitializeComponent();
        }

        private void OnChangeContextRequested(object sender, ContextRequestedEventArgs e)
        {
            e.Handled = true;

            if (DataContext is not ViewModels.StashDetail vm)
                return;

            if (vm.ChangeSelection is not { Count: 1, HasFolder: false } selection)
                return;

            var change = selection.Changes[0];
            var fullPath = vm.GetAbsPath(change.Path);

            var openWithMerger = new MenuItem();
            openWithMerger.Header = App.Text("OpenInExternalMergeTool");
            openWithMerger.Icon = this.CreateMenuIcon("Icons.OpenWith");
            openWithMerger.Click += (_, ev) =>
            {
                vm.OpenChangeWithExternalDiffTool(change);
                ev.Handled = true;
            };

            var explore = new MenuItem();
            explore.Header = App.Text("RevealFile");
            explore.Icon = this.CreateMenuIcon("Icons.Explore");
            explore.IsEnabled = File.Exists(fullPath);
            explore.Click += (_, ev) =>
            {
                Native.OS.OpenInFileManager(fullPath);
                ev.Handled = true;
            };

            var copyPath = new MenuItem();
            copyPath.Header = App.Text("CopyPath");
            copyPath.Icon = this.CreateMenuIcon("Icons.Copy");
            copyPath.Click += async (_, ev) =>
            {
                await this.CopyTextAsync(change.Path);
                ev.Handled = true;
            };

            var copyFullPath = new MenuItem();
            copyFullPath.Header = App.Text("CopyFullPath");
            copyFullPath.Icon = this.CreateMenuIcon("Icons.Copy");
            copyFullPath.Click += async (_, ev) =>
            {
                await this.CopyTextAsync(fullPath);
                ev.Handled = true;
            };

            var menu = new ContextMenu();
            menu.Items.Add(openWithMerger);
            menu.Items.Add(explore);
            menu.Items.Add(new MenuItem { Header = "-" });
            menu.Items.Add(copyPath);
            menu.Items.Add(copyFullPath);
            menu.Open(sender as Control);
        }
    }
}
