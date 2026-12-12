using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DynamicIsland.Services;

namespace DynamicIsland
{
    /// <summary>The Notes tab: one notepad that saves by itself, and a to-do list. Reminders are in MainWindow.Reminders.cs.</summary>
    public partial class MainWindow
    {
        DispatcherTimer _notesSave;

        void InitNotes()
        {
            _notesSave = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
            _notesSave.Tick += (_, _) => FlushNotes();

            NotesText.Text = _settings.Notes;
            WireField(NotesText, NotesBox, NotesHint);
            NotesText.TextChanged += (_, _) =>
            {
                _settings.Notes = NotesText.Text;
                _notesSave.Stop();
                _notesSave.Start();
            };

            WireField(TodoInput, TodoBox, TodoHint, onEnter: AddTodo);
            BtnTodoAdd.Click += (_, _) => AddTodo();
            BtnTodoClear.Click += (_, _) => { _settings.Todos.RemoveAll(t => t.Done); TodosChanged(); };
            RenderTodos();
        }

        void FlushNotes()
        {
            if (_notesSave?.IsEnabled != true) return;
            _notesSave.Stop();
            _settings.Save();
        }

        void AddTodo()
        {
            string text = TodoInput.Text.Trim();
            if (text.Length == 0) return;
            var item = new TodoItem { Text = text };
            if (Typed() is { Past: false } w) { item.Text = w.Rest; item.Remind(w.At, w.Repeat); }
            // New ones go above the finished ones, at the end of what is still open.
            int at = _settings.Todos.FindIndex(t => t.Done);
            _settings.Todos.Insert(at < 0 ? _settings.Todos.Count : at, item);
            TodoInput.Text = "";
            TodosChanged();
        }

        /// <summary>The page has come up: now you have seen the reminders that closed by themselves.</summary>
        void ShowTodos()
        {
            if (_unseen.Count > 0) { _unseen.Clear(); CloseReminderEditor(); }
            RenderTodos(); // "Tomorrow" may have become today
        }

        void RenderTodos()
        {
            TodoList.Children.Clear();
            foreach (var t in _settings.Todos) TodoList.Children.Add(MakeTodoRow(t));
            int all = _settings.Todos.Count, done = _settings.Todos.Count(t => t.Done);
            TodoEmpty.Visibility = all == 0 ? Visibility.Visible : Visibility.Collapsed;
            TodoFooter.Visibility = all == 0 ? Visibility.Collapsed : Visibility.Visible;
            TodoCount.Text = done == all ? "All done" : $"{done} of {all} done";
            BtnTodoClear.Visibility = done > 0 ? Visibility.Visible : Visibility.Hidden;
        }

        FrameworkElement MakeTodoRow(TodoItem item)
        {
            var mark = new Border
            {
                Width = 16, Height = 16, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1.5), VerticalAlignment = VerticalAlignment.Center,
                BorderBrush = (Brush)FindResource(item.Done ? "Green" : "Tertiary"), Background = item.Done ? (Brush)FindResource("Green") : Brushes.Transparent,
                Child = item.Done ? new TextBlock
                {
                    Text = "", FontFamily = (FontFamily)FindResource("Icons"), FontSize = 8.5, FontWeight = FontWeights.Bold, Foreground = Brushes.Black,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                } : null,
            };
            var text = new TextBlock
            {
                Text = item.Text, FontSize = 12.5, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(9, 0, 6, 0),
                Foreground = item.Done ? (Brush)FindResource("Secondary") : Brushes.White, TextDecorations = item.Done ? TextDecorations.Strikethrough : null,
            };
            var remove = new Button
            {
                Style = (Style)FindResource("IconButton"), Width = 20, Height = 20, FontSize = 8, Content = "", Foreground = (Brush)FindResource("Secondary"),
                Visibility = Visibility.Hidden, ToolTip = "Remove",
            };
            remove.Click += (_, _) => { _settings.Todos.Remove(item); TodosChanged(item); };

            // The bell, or the time once there is one. Both open the page where you pick it.
            Button remind = null;
            if (!item.Done)
            {
                bool has = item.RemindAt != null;
                string label = has ? RowTime(item) : null;
                remind = new Button
                {
                    Style = (Style)FindResource(has ? "PillButton" : "IconButton"), Height = 20, FontSize = has ? 11 : 12, Background = Brushes.Transparent, FlowDirection = FlowDirection.LeftToRight,
                    Foreground = (Brush)FindResource(label == "Late" ? "Orange" : "Secondary"), Visibility = has ? Visibility.Visible : Visibility.Hidden,
                    ToolTip = !has ? "Remind me" : (label == "Late" ? "Was due " : "") + WhenText(item.Due.Value, item.Repeat),
                };
                if (has)
                {
                    remind.Padding = new Thickness(6, 0, 4, 0);
                    var say = new TextBlock();
                    if (item.Repeat != null) say.Inlines.Add(new System.Windows.Documents.Run("\uE8EE") { FontFamily = (FontFamily)FindResource("Icons"), FontSize = 9.5 });
                    say.Inlines.Add(item.Repeat != null ? "  " + label : label);
                    remind.Content = say;
                }
                else { remind.Width = 20; remind.Content = "\uEA8F"; }
                remind.Click += (_, _) => OpenReminderEditor(item);
            }

            var dock = new DockPanel { FlowDirection = IsRtl(item.Text) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight };
            DockPanel.SetDock(mark, Dock.Left);
            DockPanel.SetDock(remove, Dock.Right);
            dock.Children.Add(mark);
            dock.Children.Add(remove);
            if (remind != null) { DockPanel.SetDock(remind, Dock.Right); dock.Children.Add(remind); }
            dock.Children.Add(text);
            var row = new Border { Height = 28, CornerRadius = new CornerRadius(9), Padding = new Thickness(7, 0, 4, 0), Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = dock };
            if (item.Text.Length > (item.RemindAt != null ? 20 : 26)) row.ToolTip = item.Text;
            void Hover(bool on)
            {
                row.Background = on ? (Brush)FindResource("Fill2") : Brushes.Transparent;
                remove.Visibility = on ? Visibility.Visible : Visibility.Hidden;
                if (remind != null && item.RemindAt == null) remind.Visibility = remove.Visibility;
            }
            row.MouseEnter += (_, _) => Hover(true);
            row.MouseLeave += (_, _) => Hover(false);
            row.MouseLeftButtonUp += (_, e) =>
            {
                e.Handled = true;
                FinishTodo(item);
            };
            return row;
        }
    }
}
