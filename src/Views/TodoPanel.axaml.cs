using System;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace SourceGit.Views
{
    public partial class TodoPanel : UserControl
    {
        public TodoPanel()
        {
            InitializeComponent();
        }

        protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
        {
            base.OnPropertyChanged(change);

            if (change.Property != IsVisibleProperty)
                return;

            if (IsVisible)
            {
                _previousFocus = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
                Dispatcher.UIThread.Post(() => NewTaskBox.Focus(), DispatcherPriority.Background);
            }
            else
            {
                _previousFocus?.Focus();
                _previousFocus = null;
            }
        }

        private void OnBackgroundPressed(object sender, PointerPressedEventArgs e)
        {
            var isBesidePanel = e.Source == sender;
            if (isBesidePanel && DataContext is ViewModels.TodoPanel vm)
                vm.IsOpen = false;
            else
                NewTaskBox.Focus();

            e.Handled = true;
        }

        private void OnNewTaskKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter && DataContext is ViewModels.TodoPanel vm)
            {
                vm.AddTask();
                TasksScrollViewer.ScrollToHome();
                e.Handled = true;
            }
        }

        private void OnToggleDone(object sender, RoutedEventArgs e)
        {
            if (sender is not CheckBox { DataContext: Models.TodoItem task } checkBox)
                return;

            if (DataContext is ViewModels.TodoPanel vm)
                vm.SaveDoneState(task);

            // After a click, the next text typed must be a new task: in the check box, each space would toggle it again.
            var isUsingKeyboard = checkBox.Classes.Contains(":focus-visible");
            if (!isUsingKeyboard)
                NewTaskBox.Focus();

            e.Handled = true;
        }

        private void OnEdit(object sender, RoutedEventArgs e)
        {
            if (sender is Control { DataContext: Models.TodoItem task })
                task.StartEditing();

            e.Handled = true;
        }

        private void OnEditorPropertyChanged(object sender, AvaloniaPropertyChangedEventArgs e)
        {
            if (e.Property == IsVisibleProperty && sender is TextBox { IsVisible: true } editor)
            {
                editor.Focus();
                editor.CaretIndex = editor.Text?.Length ?? 0;
            }
        }

        private void OnEditorKeyDown(object sender, KeyEventArgs e)
        {
            if (sender is not TextBox { DataContext: Models.TodoItem task })
                return;

            if (e.Key == Key.Escape)
                task.StopEditing();
            else if (e.Key == Key.Enter && DataContext is ViewModels.TodoPanel vm)
                vm.SaveEditedText(task);
            else
                return;

            NewTaskBox.Focus();
            e.Handled = true;
        }

        private void OnEditorLostFocus(object sender, RoutedEventArgs e)
        {
            if (sender is not TextBox { DataContext: Models.TodoItem { IsEditing: true } task } editor)
                return;

            // The context menu takes the focus, but the text is still being edited.
            if (editor.ContextFlyout is { IsOpen: true } contextMenu)
                FocusWhenClosed(contextMenu, editor);
            else if (DataContext is ViewModels.TodoPanel vm)
                vm.SaveEditedText(task);
        }

        private static void FocusWhenClosed(FlyoutBase contextMenu, TextBox editor)
        {
            contextMenu.Closed += OnClosed;

            void OnClosed(object sender, EventArgs e)
            {
                contextMenu.Closed -= OnClosed;
                editor.Focus();
            }
        }

        private void OnToggleShared(object sender, RoutedEventArgs e)
        {
            if (sender is Control { DataContext: Models.TodoItem task } && DataContext is ViewModels.TodoPanel vm)
                vm.ToggleShared(task);

            NewTaskBox.Focus();
            e.Handled = true;
        }

        private void OnRemove(object sender, RoutedEventArgs e)
        {
            if (sender is Control { DataContext: Models.TodoItem task } && DataContext is ViewModels.TodoPanel vm)
                vm.Remove(task);

            NewTaskBox.Focus();
            e.Handled = true;
        }

        private void OnRemoveDone(object sender, RoutedEventArgs e)
        {
            if (sender is Control { DataContext: Models.TodoList list } && DataContext is ViewModels.TodoPanel vm)
                vm.RemoveDone(list);

            NewTaskBox.Focus();
            e.Handled = true;
        }

        private IInputElement _previousFocus = null;
    }
}
