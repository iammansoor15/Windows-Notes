using System;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using ICSharpCode.AvalonEdit;
using NotesApp.Helpers;
using NotesApp.Models;
using NotesApp.Services;

namespace NotesApp;

public partial class MainWindow : Window
{
    private readonly ObservableCollection<Note> _notes = new();
    private readonly ListCollectionView _notesView;
    private readonly DispatcherTimer _autoSaveTimer;

    private Note? _selectedNote;
    private bool _isLoadingNote;

    public MainWindow()
    {
        InitializeComponent();

        Editor.PreviewMouseLeftButtonDown += Editor_PreviewMouseLeftButtonDown;
        Editor.PreviewMouseMove += Editor_PreviewMouseMove;

        _notesView = (ListCollectionView)CollectionViewSource.GetDefaultView(_notes);
        _notesView.SortDescriptions.Add(new SortDescription(nameof(Note.UpdatedAt), ListSortDirection.Descending));
        _notesView.IsLiveSorting = true;
        _notesView.LiveSortingProperties.Add(nameof(Note.UpdatedAt));
        _notesView.Filter = FilterNote;
        NotesList.ItemsSource = _notesView;

        _autoSaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
        _autoSaveTimer.Tick += (_, _) =>
        {
            _autoSaveTimer.Stop();
            var codeMode = CodeWorkspaceTab?.IsChecked == true;
            if (codeMode)
                SaveCodeWorkspace();
            else
                SaveSelectedNote();
            UpdateMeta();
            ShowSavedIndicator();
        };

        Loaded += MainWindow_Loaded;
        Closing += (_, _) =>
        {
            _autoSaveTimer.Stop();
            SaveSelectedNote();
            SaveCodeWorkspace();
        };
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        foreach (var note in App.Notes.LoadAll())
            _notes.Add(note);

        UpdateThemeChecks(App.Theme.Preference);
        UpdateSearchPlaceholder();
        UpdateNoteCount();

        if (_notes.Count > 0)
            NotesList.SelectedItem = _notesView.Cast<Note>().FirstOrDefault();

        var codeContent = App.CodeWorkspace.Load();
        CodeEditor.Text = codeContent;
        CodeEditor.TextChanged += CodeEditor_TextChanged;
        CodeEditor.PreviewMouseRightButtonDown += CodeEditor_PreviewMouseRightButtonDown;
    }

    private void CodeEditor_TextChanged(object? sender, EventArgs e)
    {
        _autoSaveTimer.Stop();
        _autoSaveTimer.Start();
    }

    private void CodeEditor_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        var contextMenu = new ContextMenu { PlacementTarget = CodeEditor };
        var deleteItem = new MenuItem { Header = "Clear" };
        deleteItem.Style = (Style)FindResource("DangerMenuItemStyle");
        deleteItem.Click += (s, args) => DeleteCodeContent();
        contextMenu.Items.Add(deleteItem);
        contextMenu.IsOpen = true;
        e.Handled = true;
    }

    private void DeleteCodeContent()
    {
        var dialog = new ConfirmationDialog(
            "Clear Code?",
            "Clear all code?\n\nThis action cannot be undone.");
        dialog.Owner = this;
        dialog.ShowDialog();

        if (!dialog.IsConfirmed) return;

        if (CodeEditor != null) CodeEditor.Text = string.Empty;
        SaveCodeWorkspace();
    }

    // ----- Window chrome -----

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void MaximizeRestore_Click(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_StateChanged(object sender, EventArgs e)
    {
        // A borderless (WindowChrome) window overlaps the screen edges by the resize
        // border when maximized; compensate so content is not clipped.
        var maximized = WindowState == WindowState.Maximized;
        RootGrid.Margin = maximized ? new Thickness(7) : new Thickness(0);
        MaxRestoreGlyph.Text = maximized ? "" : "";
    }

    // ----- Note list -----

    private bool FilterNote(object obj)
    {
        if (obj is not Note note) return false;
        var query = SearchBox.Text?.Trim();
        if (string.IsNullOrEmpty(query)) return true;

        return note.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
               || note.Content.Contains(query, StringComparison.OrdinalIgnoreCase);
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        UpdateSearchPlaceholder();
        _notesView.Refresh();
        UpdateNoteCount();
    }

    private void UpdateSearchPlaceholder()
    {
        SearchPlaceholder.Visibility = string.IsNullOrEmpty(SearchBox.Text) ? Visibility.Visible : Visibility.Collapsed;
    }

    private void UpdateNoteCount()
    {
        NoteCountText.Text = _notesView.Count.ToString();
    }

    private void NotesList_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        DependencyObject? current = e.OriginalSource as DependencyObject;
        while (current != null)
        {
            if (current is ListBoxItem item)
            {
                item.IsSelected = true;
                return;
            }
            current = VisualTreeHelper.GetParent(current);
        }
    }

    private void NotesList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        SaveSelectedNote();

        _selectedNote = NotesList.SelectedItem as Note;
        LoadNoteIntoEditor(_selectedNote);
        UpdateMainPanelVisibility();
    }

    private void LoadNoteIntoEditor(Note? note)
    {
        _isLoadingNote = true;

        if (note == null)
        {
            EmptyStatePanel.Visibility = Visibility.Visible;
            EditorPanel.Visibility = Visibility.Collapsed;
        }
        else
        {
            EmptyStatePanel.Visibility = Visibility.Collapsed;
            EditorPanel.Visibility = Visibility.Visible;
            TitleBox.Text = note.Title;

            Editor.Document = FlowDocumentMarkdownSerializer.Parse(note.Content);
            FlowDocumentMarkdownSerializer.EnableCheckBoxes(Editor.Document);

            UpdateMeta();
            UpdateEditorStats();
            AnimateEditorIn();
        }

        _isLoadingNote = false;
    }

    private void AnimateEditorIn()
    {
        var ease = new QuadraticEase { EasingMode = EasingMode.EaseOut };
        EditorPanel.BeginAnimation(OpacityProperty,
            new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
        EditorTranslate.BeginAnimation(TranslateTransform.YProperty,
            new DoubleAnimation(10, 0, TimeSpan.FromMilliseconds(240)) { EasingFunction = ease });
    }

    private void SaveSelectedNote()
    {
        if (_selectedNote == null) return;
        App.Notes.Save(_selectedNote);
    }

    // ----- New / Delete -----

    private void NewNote_Click(object sender, RoutedEventArgs e)
    {
        var note = new Note { Title = "Untitled Note", Content = string.Empty };
        App.Notes.Save(note);
        _notes.Add(note);
        SearchBox.Text = string.Empty;
        NotesList.SelectedItem = note;
        UpdateNoteCount();
        TitleBox.Focus();
        TitleBox.SelectAll();
    }

    private void DeleteNote_Click(object sender, RoutedEventArgs e) => DeleteSelectedNote();

    private void DeleteNoteContext_Click(object sender, RoutedEventArgs e) => DeleteSelectedNote();

    private void DeleteSelectedNote()
    {
        if (_selectedNote == null) return;

        // Temporarily commented out confirmation dialog as requested for fast note deletion.
        // Uncomment below block to revert back to dialog box confirmation:
        /*
        var dialog = new ConfirmationDialog(
            "Delete Note?",
            $"Delete \"{_selectedNote.Title}\"?\n\nThis action cannot be undone.");
        dialog.Owner = this;
        dialog.ShowDialog();

        if (!dialog.IsConfirmed) return;
        */

        _autoSaveTimer.Stop();
        var toDelete = _selectedNote;
        _selectedNote = null;
        App.Notes.Delete(toDelete);
        _notes.Remove(toDelete);
        UpdateNoteCount();
        UpdateMainPanelVisibility();

        if (NotesList.SelectedItem == null && _notesView.Count > 0)
            NotesList.SelectedItem = _notesView.Cast<Note>().FirstOrDefault();
    }

    // ----- Editing -----

    private void TitleBox_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isLoadingNote || _selectedNote == null) return;
        _selectedNote.Title = TitleBox.Text;
        _autoSaveTimer.Stop();
        _autoSaveTimer.Start();
    }

    private void Editor_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_isLoadingNote || _selectedNote == null) return;
        SyncEditorToNoteAndScheduleSave();
        UpdateEditorStats();
    }

    private void SyncEditorToNoteAndScheduleSave()
    {
        _selectedNote!.Content = FlowDocumentMarkdownSerializer.Serialize(Editor.Document);
        _autoSaveTimer.Stop();
        _autoSaveTimer.Start();
    }


    private void SaveCodeWorkspace()
    {
        var codeContent = CodeEditor?.Text ?? string.Empty;
        App.CodeWorkspace.Save(codeContent);
    }


    // ----- Sidebar workspace tabs (Note / Code) -----

    private void NoteWorkspaceTab_Checked(object sender, RoutedEventArgs e) => ApplySidebarWorkspace();
    private void CodeWorkspaceTab_Checked(object sender, RoutedEventArgs e) => ApplySidebarWorkspace();

    private void ApplySidebarWorkspace()
    {
        if (NotesSearchPanel == null) return;

        var codeMode = CodeWorkspaceTab.IsChecked == true;

        // Control sidebar visibility
        NotesSearchPanel.Visibility = codeMode ? Visibility.Collapsed : Visibility.Visible;
        NotesHeaderPanel.Visibility = codeMode ? Visibility.Collapsed : Visibility.Visible;
        NotesList.Visibility = codeMode ? Visibility.Collapsed : Visibility.Visible;

        // Update main panel based on mode and selection
        UpdateMainPanelVisibility();

        // Focus appropriate editor
        if (codeMode && CodeEditor != null)
        {
            CodeEditor.Focus();
        }
        else if (Editor != null && _selectedNote != null)
        {
            Editor.Focus();
        }
    }

    private void UpdateMainPanelVisibility()
    {
        var codeMode = CodeWorkspaceTab?.IsChecked == true;
        var noteSelected = _selectedNote != null;

        if (codeMode)
        {
            // Code mode: show code editor, hide everything else
            CodeEditorPanel.Visibility = Visibility.Visible;
            EditorPanel.Visibility = Visibility.Collapsed;
            EmptyStatePanel.Visibility = Visibility.Collapsed;
        }
        else
        {
            // Note mode: show editor if selected, otherwise show empty state
            CodeEditorPanel.Visibility = Visibility.Collapsed;
            EditorPanel.Visibility = noteSelected ? Visibility.Visible : Visibility.Collapsed;
            EmptyStatePanel.Visibility = noteSelected ? Visibility.Collapsed : Visibility.Visible;
        }
    }

    private void OpenCodeWindow(Paragraph? target)
    {
        var window = new CodeSnippetWindow(Editor, target) { Owner = this };
        window.ShowDialog();
        Editor.Focus();
    }

    // ----- Status bar -----

    private void UpdateMeta()
    {
        if (_selectedNote == null) return;
        MetaText.Text = $"Edited {_selectedNote.UpdatedAt:MMM d, yyyy · h:mm tt}";
    }

    private void UpdateEditorStats()
    {
        var text = new TextRange(Editor.Document.ContentStart, Editor.Document.ContentEnd).Text;
        var words = text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;
        var chars = text.Count(c => !char.IsControl(c));
        WordCountText.Text = words == 0
            ? "Empty note"
            : $"{words} {(words == 1 ? "word" : "words")} · {chars} characters";
    }

    private void ShowSavedIndicator()
    {
        var anim = new DoubleAnimationUsingKeyFrames();
        anim.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(150))));
        anim.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(1500))));
        anim.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(2000))));
        SavedIndicator.BeginAnimation(OpacityProperty, anim);
    }

    // ----- Checklist checkbox interaction -----
    // WPF forces IsEnabled=false on UIElements embedded in a RichTextBox's FlowDocument, so the
    // checkbox's own Click/MouseDown events never fire. Hit-test manually instead.

    private void Editor_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        var checkBox = HitTestCheckBox(e.GetPosition(Editor));
        if (checkBox == null) return;

        checkBox.IsChecked = checkBox.IsChecked != true;
        e.Handled = true;

        if (!_isLoadingNote && _selectedNote != null)
            SyncEditorToNoteAndScheduleSave();
    }

    private void Editor_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        var checkBox = HitTestCheckBox(e.GetPosition(Editor));
        Editor.Cursor = checkBox != null ? Cursors.Hand : Cursors.IBeam;
    }

    private CheckBox? HitTestCheckBox(Point position)
    {
        var result = VisualTreeHelper.HitTest(Editor, position);
        DependencyObject? current = result?.VisualHit;
        while (current != null)
        {
            if (current is CheckBox checkBox) return checkBox;
            current = VisualTreeHelper.GetParent(current);
        }
        return null;
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);

        if (Keyboard.Modifiers != ModifierKeys.Control) return;

        switch (e.Key)
        {
            case Key.N:
                NewNote_Click(this, new RoutedEventArgs());
                e.Handled = true;
                return;
            case Key.F:
                SearchBox.Focus();
                SearchBox.SelectAll();
                e.Handled = true;
                return;
        }

        if (!Editor.IsFocused) return;

        switch (e.Key)
        {
            case Key.B:
                RichTextEditingHelper.ToggleBold(Editor);
                e.Handled = true;
                break;
            case Key.I:
                RichTextEditingHelper.ToggleItalic(Editor);
                e.Handled = true;
                break;
        }
    }

    // ----- Toolbar -----

    private void Bold_Click(object sender, RoutedEventArgs e) => RichTextEditingHelper.ToggleBold(Editor);
    private void Italic_Click(object sender, RoutedEventArgs e) => RichTextEditingHelper.ToggleItalic(Editor);
    private void Heading1_Click(object sender, RoutedEventArgs e) => RichTextEditingHelper.ApplyHeading(Editor, 1);
    private void Heading2_Click(object sender, RoutedEventArgs e) => RichTextEditingHelper.ApplyHeading(Editor, 2);
    private void Bullet_Click(object sender, RoutedEventArgs e) => RichTextEditingHelper.ToggleBullets(Editor);
    private void Numbered_Click(object sender, RoutedEventArgs e) => RichTextEditingHelper.ToggleNumbering(Editor);
    private void Checklist_Click(object sender, RoutedEventArgs e) => RichTextEditingHelper.InsertChecklistItem(Editor);
    private void Quote_Click(object sender, RoutedEventArgs e) => RichTextEditingHelper.ApplyQuote(Editor);
    private void Code_Click(object sender, RoutedEventArgs e) => OpenCodeWindow(null);
    private void Link_Click(object sender, RoutedEventArgs e) => RichTextEditingHelper.InsertLink(Editor);

    // ----- Theme -----

    private void ThemeButton_Click(object sender, RoutedEventArgs e)
    {
        ThemePopup.IsOpen = true;
    }

    private void ThemeOption_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button button) return;

        var theme = button.Tag switch
        {
            "Light" => AppTheme.Light,
            "Dark" => AppTheme.Dark,
            _ => AppTheme.Auto
        };

        App.Theme.Apply(theme);
        App.Settings.Save(new AppSettings { Theme = theme });
        UpdateThemeChecks(theme);
        ThemePopup.IsOpen = false;
    }

    private void UpdateThemeChecks(AppTheme theme)
    {
        ThemeAutoCheck.Visibility = theme == AppTheme.Auto ? Visibility.Visible : Visibility.Collapsed;
        ThemeLightCheck.Visibility = theme == AppTheme.Light ? Visibility.Visible : Visibility.Collapsed;
        ThemeDarkCheck.Visibility = theme == AppTheme.Dark ? Visibility.Visible : Visibility.Collapsed;
    }
}
