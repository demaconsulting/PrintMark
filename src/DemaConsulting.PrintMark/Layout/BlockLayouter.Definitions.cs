using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     The part of the block layouter that sets definition lists: each term above its definitions, which are indented.
/// </summary>
/// <remarks>
///     The structure follows the list structure of tagged PDF so that assistive technology reads a definition list as a
///     list: one <c>L</c> for the list, one <c>LI</c> for each definition, the term (or terms) in the <c>Lbl</c> of the
///     first <c>LI</c> of an entry, and each definition in an <c>LBody</c>. A further definition of the same term has an
///     <c>LI</c> with an <c>LBody</c> only, so that no <c>LI</c> holds two bodies.
/// </remarks>
internal sealed partial class BlockLayouter
{
    /// <summary>
    ///     Lays out a definition list: for each entry the terms in the style of the terms, then the definitions indented.
    /// </summary>
    /// <remarks>
    ///     An outermost list is set apart from its neighbors by the spacing of the definition style; a list inside a list
    ///     item or a definition is spaced by the content that holds it. A definition of one block is laid out like the text
    ///     of a tight list item, so the gap to the term is the term gap and no paragraph space opens up; a definition of
    ///     several blocks keeps the spacing of its blocks.
    /// </remarks>
    /// <param name="list">The definition list.</param>
    /// <param name="frame">Where the list is placed.</param>
    /// <param name="parent">The enclosing structure element.</param>
    private void LayoutDefinitionList(DefinitionList list, Frame frame, StructureNode? parent)
    {
        var style = _theme.Markdown.Definitions;
        var listNode = new StructureNode(StructureKind.List, parent);
        var outermost = frame.ListDepth == 0;
        if (outermost)
        {
            _pending = Math.Max(_pending, style.SpaceBefore);
        }

        for (var i = 0; i < list.Items.Count; i++)
        {
            if (i > 0)
            {
                _pending = Math.Max(_pending, style.ItemSpacing);
            }

            LayoutDefinitionItem(list, list.Items[i], listNode, frame);
        }

        // Spacing that the last definition left is replaced by the space below the list (or dropped for a nested list)
        _pending = outermost ? style.SpaceAfter : 0;
    }

    /// <summary>
    ///     Lays out one entry of a definition list: its terms and every definition of them.
    /// </summary>
    /// <param name="list">The list, for the source and line of the diagnostics.</param>
    /// <param name="item">The entry.</param>
    /// <param name="listNode">The structure element of the list.</param>
    /// <param name="frame">The frame of the list.</param>
    private void LayoutDefinitionItem(DefinitionList list, DefinitionItem item, StructureNode listNode, Frame frame)
    {
        var style = _theme.Markdown.Definitions;
        var termStyle = new BlockStyle(_theme.GetDefinitionTerm(), 0, 0, TextAlignment.Left, KeepWithNext: true);
        var definitionFrame = Indent(frame, style.Indent, false, frame.TextColor, frame.ListDepth + 1, out _);

        // The first item of the entry carries the terms; they stay on the page of the first line of the definition
        var firstItem = new StructureNode(StructureKind.ListItem, listNode);
        if (item.Terms.Count > 0)
        {
            var labelNode = new StructureNode(StructureKind.Label, firstItem);
            for (var t = 0; t < item.Terms.Count; t++)
            {
                var run = CreateRunStyle(termStyle.Text, frame.TextColor);
                var items = new List<IInlineItem>();
                Flatten(item.Terms[t].Content, run, labelNode, list, items);

                // The gap to the definition follows the last term; several terms follow each other directly
                var after = t == item.Terms.Count - 1 ? style.TermGap : 0;
                AppendText(labelNode, items, termStyle, frame, 0, after, true);
            }
        }

        for (var d = 0; d < item.Definitions.Count; d++)
        {
            // A further definition of the same term is an item of its own, without a label
            var itemNode = d == 0 ? firstItem : new StructureNode(StructureKind.ListItem, listNode);
            if (d > 0)
            {
                _pending = Math.Max(_pending, style.TermGap);
            }

            var body = item.Definitions[d];
            var bodyNode = new StructureNode(StructureKind.ListBody, itemNode);
            var bodyFrame = body.Blocks.Count == 1 ? definitionFrame with { Tight = true } : definitionFrame;
            LayoutBlocks(body.Blocks, bodyFrame, bodyNode);

            // The space after the last block of a definition is not part of the list: the next entry sets its own
            _pending = 0;
        }
    }
}
