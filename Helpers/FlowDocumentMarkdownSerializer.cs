using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using Markdig;
using Markdig.Wpf;

namespace NotesApp.Helpers
{
    /// <summary>
    /// Bridges the single-pane rich-text editor and plain markdown storage:
    /// parses markdown into an editable FlowDocument, and serializes an edited
    /// FlowDocument back into markdown text for saving.
    /// </summary>
    public static class FlowDocumentMarkdownSerializer
    {
        private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().UseSupportedExtensions().Build();
        private static readonly Dictionary<ComponentResourceKey, Style> StyleCache = new();

        public static Style HeadingStyle(int level) => level switch
        {
            1 => GetStyle(Markdig.Wpf.Styles.Heading1StyleKey),
            2 => GetStyle(Markdig.Wpf.Styles.Heading2StyleKey),
            _ => GetStyle(Markdig.Wpf.Styles.Heading1StyleKey)
        };

        public static Style QuoteStyle => GetStyle(Markdig.Wpf.Styles.QuoteBlockStyleKey);

        public static Style CodeBlockStyle => GetStyle(Markdig.Wpf.Styles.CodeBlockStyleKey);

        private static Style GetStyle(ComponentResourceKey key)
        {
            if (!StyleCache.TryGetValue(key, out var style))
            {
                style = (Style)Application.Current.FindResource(key);
                StyleCache[key] = style;
            }
            return style;
        }

        public static FlowDocument Parse(string markdown)
        {
            var renderer = new Markdig.Renderers.WpfRenderer(new FlowDocument());
            return Markdig.Wpf.Markdown.ToFlowDocument(markdown ?? string.Empty, Pipeline, renderer);
        }

        public static readonly string ChecklistCheckBoxStyleKey = "ChecklistCheckBoxStyle";

        /// <summary>
        /// WPF forces IsEnabled=false on any UIElement embedded in a RichTextBox's FlowDocument, so
        /// Markdig.Wpf's task-list checkboxes (and our own toolbar-inserted ones) can never receive a real
        /// Click event here. Give them the click-independent visual style; MainWindow's mouse hit-testing
        /// on the RichTextBox handles the actual toggling.
        /// </summary>
        public static void EnableCheckBoxes(FlowDocument document)
        {
            var checkBoxes = new List<CheckBox>();
            CollectCheckBoxes(document, checkBoxes);
            var style = (Style)Application.Current.FindResource(ChecklistCheckBoxStyleKey);
            foreach (var checkBox in checkBoxes)
                checkBox.Style = style;
        }

        private static void CollectCheckBoxes(DependencyObject parent, List<CheckBox> result)
        {
            if (parent is CheckBox checkBox) result.Add(checkBox);

            foreach (var child in LogicalTreeHelper.GetChildren(parent))
            {
                if (child is DependencyObject childElement)
                    CollectCheckBoxes(childElement, result);
            }
        }

        public static string Serialize(FlowDocument document)
        {
            var sb = new StringBuilder();
            var blocks = document.Blocks.ToList();
            for (int i = 0; i < blocks.Count; i++)
            {
                WriteBlock(blocks[i], sb);
                if (i < blocks.Count - 1) sb.Append("\n\n");
            }
            return sb.ToString();
        }

        private static void WriteBlock(Block block, StringBuilder sb)
        {
            switch (block)
            {
                case Paragraph p when p.Style == HeadingStyle(1):
                    sb.Append("# ").Append(GetInlineText(p));
                    break;
                case Paragraph p when p.Style == HeadingStyle(2):
                    sb.Append("## ").Append(GetInlineText(p));
                    break;
                case Paragraph p when p.Style == CodeBlockStyle:
                    sb.Append("```\n").Append(GetPlainText(p)).Append("\n```");
                    break;
                case Paragraph p when p.Style == QuoteStyle:
                    sb.Append("> ").Append(GetInlineText(p));
                    break;
                case Section section when section.Style == QuoteStyle:
                    var lines = section.Blocks.OfType<Paragraph>().Select(p => GetInlineText(p));
                    sb.Append(string.Join("\n", lines.Select(l => "> " + l)));
                    break;
                case List list:
                    WriteList(list, sb);
                    break;
                case Paragraph p:
                    sb.Append(GetInlineText(p));
                    break;
                case Section section:
                    var subBlocks = section.Blocks.ToList();
                    for (int i = 0; i < subBlocks.Count; i++)
                    {
                        WriteBlock(subBlocks[i], sb);
                        if (i < subBlocks.Count - 1) sb.Append("\n\n");
                    }
                    break;
            }
        }

        private static void WriteList(List list, StringBuilder sb)
        {
            bool isOrdered = list.MarkerStyle == TextMarkerStyle.Decimal;
            int index = list.StartIndex;
            var items = list.ListItems.ToList();

            for (int i = 0; i < items.Count; i++)
            {
                var firstPara = items[i].Blocks.OfType<Paragraph>().FirstOrDefault();
                var checkBox = firstPara != null ? FindFirstCheckBox(firstPara) : null;

                string prefix;
                string text;
                if (checkBox != null)
                {
                    prefix = checkBox.IsChecked == true ? "- [x] " : "- [ ] ";
                    text = firstPara != null ? GetInlineText(firstPara, skipLeadingUiContainer: true) : string.Empty;
                }
                else if (isOrdered)
                {
                    prefix = $"{index}. ";
                    text = firstPara != null ? GetInlineText(firstPara) : string.Empty;
                }
                else
                {
                    prefix = "- ";
                    text = firstPara != null ? GetInlineText(firstPara) : string.Empty;
                }

                sb.Append(prefix).Append(text);
                if (i < items.Count - 1) sb.Append('\n');
                index++;
            }
        }

        private static CheckBox? FindFirstCheckBox(Paragraph p)
        {
            foreach (var inline in p.Inlines)
                if (inline is InlineUIContainer { Child: CheckBox checkBox }) return checkBox;
            return null;
        }

        private static string GetInlineText(Paragraph p, bool skipLeadingUiContainer = false)
        {
            var sb = new StringBuilder();
            bool first = true;
            foreach (var inline in p.Inlines)
            {
                if (first && skipLeadingUiContainer && inline is InlineUIContainer) { first = false; continue; }
                first = false;
                WriteInline(inline, sb);
            }
            return sb.ToString().Trim();
        }

        private static void WriteInline(Inline inline, StringBuilder sb)
        {
            switch (inline)
            {
                case Run run:
                    sb.Append(EscapeMarkdown(run.Text));
                    break;
                case Bold bold:
                    sb.Append("**");
                    foreach (var c in bold.Inlines) WriteInline(c, sb);
                    sb.Append("**");
                    break;
                case Italic italic:
                    sb.Append('*');
                    foreach (var c in italic.Inlines) WriteInline(c, sb);
                    sb.Append('*');
                    break;
                case Hyperlink link:
                    sb.Append('[');
                    foreach (var c in link.Inlines) WriteInline(c, sb);
                    sb.Append("](").Append(link.NavigateUri?.ToString() ?? string.Empty).Append(')');
                    break;
                case LineBreak:
                    sb.Append("  \n");
                    break;
                case Span span:
                    foreach (var c in span.Inlines) WriteInline(c, sb);
                    break;
            }
        }

        private static string GetPlainText(Paragraph p)
        {
            var range = new TextRange(p.ContentStart, p.ContentEnd);
            return range.Text.TrimEnd('\r', '\n');
        }

        private static string EscapeMarkdown(string text)
        {
            var sb = new StringBuilder(text.Length);
            foreach (var c in text)
            {
                if (c is '\\' or '*' or '_' or '`' or '[' or ']')
                    sb.Append('\\');
                sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
