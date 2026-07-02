using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;

namespace NotesApp.Helpers
{
    /// <summary>
    /// Toolbar actions for the single-pane rich-text markdown editor. Bold/Italic/Bullets/Numbering
    /// use WPF's native RichTextBox editing commands; headings/quote/code apply Markdig-matching
    /// styles directly so <see cref="FlowDocumentMarkdownSerializer"/> can recognize them on save.
    /// </summary>
    public static class RichTextEditingHelper
    {
        public static void ToggleBold(RichTextBox box) => EditingCommands.ToggleBold.Execute(null, box);
        public static void ToggleItalic(RichTextBox box) => EditingCommands.ToggleItalic.Execute(null, box);
        public static void ToggleBullets(RichTextBox box) => EditingCommands.ToggleBullets.Execute(null, box);
        public static void ToggleNumbering(RichTextBox box) => EditingCommands.ToggleNumbering.Execute(null, box);

        public static void ApplyHeading(RichTextBox box, int level)
        {
            foreach (var paragraph in ParagraphsInSelection(box))
                paragraph.Style = FlowDocumentMarkdownSerializer.HeadingStyle(level);
        }

        public static void ApplyQuote(RichTextBox box)
        {
            foreach (var paragraph in ParagraphsInSelection(box))
                paragraph.Style = FlowDocumentMarkdownSerializer.QuoteStyle;
        }

        public static void ApplyCodeBlock(RichTextBox box)
        {
            foreach (var paragraph in ParagraphsInSelection(box))
                paragraph.Style = FlowDocumentMarkdownSerializer.CodeBlockStyle;
        }

        public static void InsertLink(RichTextBox box)
        {
            var selection = box.Selection;
            string text = string.IsNullOrEmpty(selection.Text) ? "link text" : selection.Text;
            var start = selection.Start;
            selection.Text = string.Empty;

            var run = new Run(text);
            var hyperlink = new Hyperlink(run, start) { NavigateUri = new Uri("https://") };

            box.Selection.Select(run.ContentStart, run.ContentEnd);
            box.Focus();
        }

        public static void InsertChecklistItem(RichTextBox box)
        {
            var caret = box.CaretPosition;
            var currentParagraph = caret.Paragraph;

            var newItem = new ListItem(BuildChecklistParagraph(string.Empty));

            if (currentParagraph?.Parent is ListItem siblingItem && siblingItem.Parent is List parentList)
            {
                parentList.ListItems.InsertAfter(siblingItem, newItem);
            }
            else if (currentParagraph?.Parent is FlowDocument)
            {
                var list = new List(newItem) { MarkerStyle = TextMarkerStyle.Disc };
                box.Document.Blocks.InsertAfter(currentParagraph, list);
            }
            else
            {
                var list = new List(newItem) { MarkerStyle = TextMarkerStyle.Disc };
                box.Document.Blocks.Add(list);
            }

            var newParagraph = newItem.Blocks.OfType<Paragraph>().First();
            box.CaretPosition = newParagraph.ContentEnd;
            box.Focus();
        }

        private static Paragraph BuildChecklistParagraph(string text)
        {
            var paragraph = new Paragraph { Margin = new Thickness(0) };
            var checkBox = new CheckBox
            {
                Style = (Style)Application.Current.FindResource(FlowDocumentMarkdownSerializer.ChecklistCheckBoxStyleKey)
            };

            paragraph.Inlines.Add(new InlineUIContainer(checkBox));
            paragraph.Inlines.Add(new Run(text));
            return paragraph;
        }

        private static System.Collections.Generic.IEnumerable<Paragraph> ParagraphsInSelection(RichTextBox box)
        {
            var start = box.Selection.Start.Paragraph;
            var end = box.Selection.End.Paragraph;

            if (start == null) yield break;

            if (end == null || start == end)
            {
                yield return start;
                yield break;
            }

            var current = start;
            while (current != null)
            {
                yield return current;
                if (current == end) yield break;
                current = current.NextBlock as Paragraph;
            }
        }
    }
}
