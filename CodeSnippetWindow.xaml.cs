using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using NotesApp.Helpers;

namespace NotesApp;

public partial class CodeSnippetWindow : Window
{
    public class SnippetItem
    {
        public required Paragraph Paragraph { get; init; }
        public required string Title { get; init; }
        public required string Preview { get; init; }
    }

    private readonly RichTextBox _noteEditor;
    private readonly TextPointer _insertPosition;
    private readonly ObservableCollection<SnippetItem> _snippets = new();
    private Paragraph? _current;
    private bool _suppressSelection;

    public CodeSnippetWindow(RichTextBox noteEditor, Paragraph? target)
    {
        InitializeComponent();
        _noteEditor = noteEditor;
        _insertPosition = noteEditor.CaretPosition;

        var codeStyle = FlowDocumentMarkdownSerializer.CodeBlockStyle;
        int index = 1;
        foreach (var block in noteEditor.Document.Blocks)
        {
            if (block is Paragraph paragraph && paragraph.Style == codeStyle)
            {
                _snippets.Add(new SnippetItem
                {
                    Paragraph = paragraph,
                    Title = $"Snippet {index}",
                    Preview = FirstLine(GetText(paragraph))
                });
                index++;
            }
        }
        SnippetsList.ItemsSource = _snippets;
        SnippetCountText.Text = _snippets.Count.ToString();

        var targetItem = target == null ? null : _snippets.FirstOrDefault(s => s.Paragraph == target);
        if (targetItem != null)
            SnippetsList.SelectedItem = targetItem;
        else
            StartNewSnippet();

        Loaded += (_, _) => CodeBox.Focus();
    }

    private static string GetText(Paragraph paragraph) =>
        new TextRange(paragraph.ContentStart, paragraph.ContentEnd).Text
            .Replace("\r\n", "\n").TrimEnd('\n');

    private static string FirstLine(string text)
    {
        var line = text.Split('\n').FirstOrDefault(l => l.Trim().Length > 0);
        return string.IsNullOrEmpty(line) ? "(empty)" : line.Trim();
    }

    private void StartNewSnippet()
    {
        _suppressSelection = true;
        SnippetsList.SelectedItem = null;
        _suppressSelection = false;

        _current = null;
        CodeBox.Text = string.Empty;
        SaveButton.Content = "Insert into note";
        DeleteButton.Visibility = Visibility.Collapsed;
        CodeBox.Focus();
    }

    private void SnippetsList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressSelection) return;
        if (SnippetsList.SelectedItem is not SnippetItem item) return;

        _current = item.Paragraph;
        CodeBox.Text = GetText(item.Paragraph);
        SaveButton.Content = "Update";
        DeleteButton.Visibility = Visibility.Visible;
        CodeBox.Focus();
    }

    private void NewSnippet_Click(object sender, RoutedEventArgs e) => StartNewSnippet();

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        var text = CodeBox.Text.Replace("\r\n", "\n").TrimEnd('\n', ' ');
        if (string.IsNullOrWhiteSpace(text))
        {
            Close();
            return;
        }

        if (_current == null)
        {
            var paragraph = new Paragraph { Style = FlowDocumentMarkdownSerializer.CodeBlockStyle };
            FillParagraph(paragraph, text);

            var anchor = GetDocumentLevelBlock(_insertPosition.Paragraph);
            if (anchor != null)
                _noteEditor.Document.Blocks.InsertAfter(anchor, paragraph);
            else
                _noteEditor.Document.Blocks.Add(paragraph);
        }
        else
        {
            FillParagraph(_current, text);
        }

        Close();
    }

    private void Delete_Click(object sender, RoutedEventArgs e)
    {
        if (_current?.Parent is FlowDocument document)
            document.Blocks.Remove(_current);
        Close();
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => Close();

    private static void FillParagraph(Paragraph paragraph, string text)
    {
        paragraph.Inlines.Clear();
        var lines = text.Split('\n');
        for (int i = 0; i < lines.Length; i++)
        {
            paragraph.Inlines.Add(new Run(lines[i]));
            if (i < lines.Length - 1)
                paragraph.Inlines.Add(new LineBreak());
        }
    }

    private static Block? GetDocumentLevelBlock(TextElement? element)
    {
        TextElement? current = element;
        while (current != null && current.Parent is TextElement parent)
            current = parent;
        return current as Block;
    }
}
