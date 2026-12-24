using System.Text;
using System.Xml;

namespace DemaConsulting.PrintMark.Layout;

/// <summary>
///     The style sheet of <see cref="SvgTranslator"/>: the <c>style</c> elements of a picture, read by a small bounded reader of
///     the part of CSS that pictures use, and applied to the elements as presentation properties.
/// </summary>
/// <remarks>
///     <para>
///         Pictures that editors and plotting libraries write put the look of the shapes in a <c>style</c> element with class
///         selectors (<c>.b{fill:#cde;stroke:#036}</c>), which the pixel route of the library draws and which the vector drawing
///         must resolve to stay a vector drawing. The reader understands the rules a drawing needs and nothing else: selectors
///         that are a type (<c>rect</c>), a class (<c>.b</c>), an id (<c>#top</c>), or <c>*</c>, or several of those written
///         together without a space (<c>rect.b</c>), and lists of them separated by commas. Everything else that CSS can say
///         about which elements a rule is for (combinators, pseudo-classes and pseudo-elements, attribute selectors, namespaces)
///         and every <c>@</c>-rule (<c>@import</c>, <c>@font-face</c>, <c>@media</c>, <c>@keyframes</c>) cannot be reproduced
///         exactly, so the picture is refused with a reason that names the construct and is drawn as pixels.
///     </para>
///     <para>
///         The cascade is the one of CSS for what an SVG can state: a presentation attribute is the weakest, a rule beats it,
///         among rules the one of higher specificity wins (an id beats a class beats a type), of equal specificity the later one
///         wins, the <c>style</c> attribute of the element beats every rule, and <c>!important</c> beats what is not important.
///         The reading is bounded in the length of the sheet, the number of rules and of declarations, and the length of a
///         selector, and a sheet that is longer or larger is refused, so a hostile sheet costs a bounded amount of work and never
///         makes the translator throw. Rules are looked up by the id, class, or type that they name, so an element does not
///         test every rule.
///     </para>
/// </remarks>
internal sealed partial class SvgTranslator
{
    /// <summary>
    ///     The most characters of style sheet (all <c>style</c> elements together) that are read.
    /// </summary>
    internal const int MaxStyleSheetLength = 262_144;

    /// <summary>
    ///     The most rules (one for each selector of a list) that the style sheet may have.
    /// </summary>
    internal const int MaxStyleRules = 2_000;

    /// <summary>
    ///     The most declarations that the style sheet may have.
    /// </summary>
    internal const int MaxStyleDeclarations = 20_000;

    /// <summary>
    ///     The most <c>style</c> elements that one SVG may have.
    /// </summary>
    private const int MaxStyleElements = 64;

    /// <summary>
    ///     The most characters one selector may have.
    /// </summary>
    private const int MaxSelectorLength = 256;

    /// <summary>
    ///     The weight of an id, a class, and a type in the specificity of a selector: an id beats any number of classes (up to
    ///     the length of a selector), and a class beats any number of types.
    /// </summary>
    private const int IdWeight = 1_000_000;

    /// <summary>
    ///     The weight of a class in the specificity of a selector.
    /// </summary>
    private const int ClassWeight = 1_000;

    /// <summary>
    ///     One rule of the style sheet: one selector and the declarations of its block.
    /// </summary>
    /// <param name="Specificity">The specificity of the selector (an id, a class, and a type weigh in that order).</param>
    /// <param name="Order">The position of the rule in the sheet, which decides between rules of equal specificity.</param>
    /// <param name="Type">The element name that the selector requires, or <see langword="null"/> for any.</param>
    /// <param name="Classes">The classes that the element must all have.</param>
    /// <param name="Id">The id that the element must have, or <see langword="null"/> for any.</param>
    /// <param name="Declarations">The declarations in order: the property name in lower case, the value, and whether it is <c>!important</c>.</param>
    private sealed record StyleRule(
        int Specificity,
        int Order,
        string? Type,
        IReadOnlyList<string> Classes,
        string? Id,
        IReadOnlyList<(string Name, string Value, bool Important)> Declarations);

    /// <summary>
    ///     The rules of a picture, indexed by the id, the first class, or the type that they require, so that the rules that
    ///     may select an element are found without testing every rule.
    /// </summary>
    private sealed class StyleSheet
    {
        /// <summary>
        ///     The rules that name no id, class, or type.
        /// </summary>
        private readonly List<StyleRule> _universal = [];

        /// <summary>
        ///     The rules that name an element type and no id or class, by that type.
        /// </summary>
        private readonly Dictionary<string, List<StyleRule>> _byType = new(StringComparer.Ordinal);

        /// <summary>
        ///     The rules that name an id, by that id.
        /// </summary>
        private readonly Dictionary<string, List<StyleRule>> _byId = new(StringComparer.Ordinal);

        /// <summary>
        ///     The rules that name a class and no id, by their first class.
        /// </summary>
        private readonly Dictionary<string, List<StyleRule>> _byClass = new(StringComparer.Ordinal);

        /// <summary>
        ///     Adds a rule to the index.
        /// </summary>
        /// <param name="rule">The rule.</param>
        public void Add(StyleRule rule)
        {
            if (rule.Id is not null)
            {
                Bucket(_byId, rule.Id).Add(rule);
            }
            else if (rule.Classes.Count > 0)
            {
                Bucket(_byClass, rule.Classes[0]).Add(rule);
            }
            else if (rule.Type is not null)
            {
                Bucket(_byType, rule.Type).Add(rule);
            }
            else
            {
                _universal.Add(rule);
            }
        }

        /// <summary>
        ///     Finds the rules that select an element, in the order in which they apply (the least specific first).
        /// </summary>
        /// <param name="localName">The local name of the element.</param>
        /// <param name="props">The attributes of the element (the <c>id</c> and the <c>class</c> are read from them).</param>
        /// <returns>The rules, or <see langword="null"/> when no rule selects the element.</returns>
        public List<StyleRule>? Select(string localName, Dictionary<string, string> props)
        {
            List<StyleRule>? selected = null;
            // The classes of the element as a set, so that every test of a rule is one lookup however many classes there are
            HashSet<string> classes = props.TryGetValue("class", out var classText)
                ? new HashSet<string>(classText.Split([' ', '\t', '\r', '\n', '\f'], StringSplitOptions.RemoveEmptyEntries), StringComparer.Ordinal)
                : [];
            Collect(_universal, localName, props, classes, ref selected);
            if (_byType.TryGetValue(localName, out var typed))
            {
                Collect(typed, localName, props, classes, ref selected);
            }

            if (props.TryGetValue("id", out var id) && _byId.TryGetValue(id, out var identified))
            {
                Collect(identified, localName, props, classes, ref selected);
            }

            // A class that the element names twice is in the set once, so its rules are selected once
            foreach (var name in classes)
            {
                if (_byClass.TryGetValue(name, out var named))
                {
                    Collect(named, localName, props, classes, ref selected);
                }
            }

            selected?.Sort(static (a, b) => a.Specificity != b.Specificity ? a.Specificity.CompareTo(b.Specificity) : a.Order.CompareTo(b.Order));
            return selected;
        }

        /// <summary>
        ///     Gets the list of an index entry, making it when it is the first.
        /// </summary>
        /// <param name="index">The index.</param>
        /// <param name="key">The key.</param>
        /// <returns>The list.</returns>
        private static List<StyleRule> Bucket(Dictionary<string, List<StyleRule>> index, string key)
        {
            if (!index.TryGetValue(key, out var list))
            {
                list = [];
                index[key] = list;
            }

            return list;
        }

        /// <summary>
        ///     Adds the rules of a candidate list that really select the element.
        /// </summary>
        /// <param name="candidates">The candidate rules.</param>
        /// <param name="localName">The local name of the element.</param>
        /// <param name="props">The attributes of the element.</param>
        /// <param name="classes">The classes of the element.</param>
        /// <param name="selected">The rules that select the element so far; made when the first one is added.</param>
        private static void Collect(List<StyleRule> candidates, string localName, Dictionary<string, string> props, HashSet<string> classes, ref List<StyleRule>? selected)
        {
            foreach (var rule in candidates)
            {
                if ((rule.Type is null || rule.Type == localName)
                    && (rule.Id is null || (props.TryGetValue("id", out var id) && id == rule.Id))
                    && rule.Classes.All(classes.Contains))
                {
                    (selected ??= []).Add(rule);
                }
            }
        }
    }

    /// <summary>
    ///     Reads the document once, before anything is defined or drawn, for what has to be known first: the style sheets (they
    ///     change how every element is read) and the ids that <c>use</c> elements refer to (so that only the elements that are
    ///     used are copied).
    /// </summary>
    /// <param name="svg">The SVG text.</param>
    /// <param name="styles">Whether the text may have a <c>style</c> element.</param>
    /// <param name="uses">Whether the text may have a <c>use</c> element.</param>
    /// <exception cref="SvgUnsupportedException">Thrown for a style sheet that cannot be applied exactly, a <c>style</c> element of another type, a document nested too deeply, or too many elements used.</exception>
    private void ScanDocument(string svg, bool styles, bool uses)
    {
        using var stringReader = new StringReader(svg);
        using var reader = XmlReader.Create(stringReader, CreateReaderSettings());
        var rules = new List<StyleRule>();
        var sheetLength = 0;
        var elements = 0;
        var declarations = 0;
        while (reader.Read())
        {
            if (reader.NodeType != XmlNodeType.Element)
            {
                continue;
            }

            if (reader.Depth > MaxDepth)
            {
                throw new SvgUnsupportedException("the SVG is nested too deeply");
            }

            if (reader.NamespaceURI != SvgNamespace)
            {
                continue;
            }

            if (styles && reader.LocalName == "style")
            {
                if (++elements > MaxStyleElements)
                {
                    throw new SvgUnsupportedException("the SVG has too many style elements");
                }

                CheckStyleElement(reader);
                var text = ReadElementText(reader);
                sheetLength += text.Length;
                if (sheetLength > MaxStyleSheetLength)
                {
                    throw new SvgUnsupportedException($"the SVG style sheet is longer than {MaxStyleSheetLength} characters");
                }

                ParseStyleSheet(text, rules, ref declarations);
            }
            else if (uses && reader.LocalName == "use")
            {
                var reference = (reader.GetAttribute("href") ?? reader.GetAttribute("href", XLinkNamespace))?.Trim();
                if (reference is { Length: > 1 } && reference[0] == '#' && _useIds.Add(reference[1..]) && _useIds.Count > MaxDefinitions)
                {
                    throw new SvgUnsupportedException("the SVG uses too many different elements by reference");
                }
            }
        }

        if (rules.Count > 0)
        {
            var sheet = new StyleSheet();
            foreach (var rule in rules)
            {
                sheet.Add(rule);
            }

            _sheet = sheet;
        }
    }

    /// <summary>
    ///     Checks the attributes of a <c>style</c> element: a style sheet is CSS, for every medium.
    /// </summary>
    /// <param name="reader">The reader, on the <c>style</c> element.</param>
    /// <exception cref="SvgUnsupportedException">Thrown for a type other than <c>text/css</c> and a medium other than <c>all</c>.</exception>
    private static void CheckStyleElement(XmlReader reader)
    {
        var type = reader.GetAttribute("type")?.Trim();
        if (!string.IsNullOrEmpty(type) && !type.Equals("text/css", StringComparison.OrdinalIgnoreCase))
        {
            throw new SvgUnsupportedException($"the SVG has a style element of the type '{Shorten(type)}'");
        }

        var media = reader.GetAttribute("media")?.Trim();
        if (!string.IsNullOrEmpty(media) && !media.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            throw new SvgUnsupportedException($"the SVG has a style element for the medium '{Shorten(media)}'");
        }
    }

    /// <summary>
    ///     Reads the text of the element the reader is on (the text and CDATA sections, child elements ignored) and leaves the
    ///     reader on its end tag.
    /// </summary>
    /// <param name="reader">The reader, on a start element.</param>
    /// <returns>The text, at most one more than the limit of a style sheet in length (a longer text is cut, which the caller refuses).</returns>
    private static string ReadElementText(XmlReader reader)
    {
        var text = new StringBuilder();
        using var subtree = reader.ReadSubtree();
        while (subtree.Read())
        {
            if (subtree.NodeType is XmlNodeType.Text or XmlNodeType.CDATA or XmlNodeType.Whitespace or XmlNodeType.SignificantWhitespace
                && text.Length <= MaxStyleSheetLength)
            {
                text.Append(subtree.Value);
            }
        }

        return text.ToString();
    }

    /// <summary>
    ///     Reads the rules of one style sheet and adds them to the list.
    /// </summary>
    /// <param name="css">The text of the sheet.</param>
    /// <param name="rules">The rules so far; the rules of this sheet are added, numbered after them.</param>
    /// <param name="declarationCount">The declarations so far in all sheets; increased by those of this sheet.</param>
    /// <exception cref="SvgUnsupportedException">Thrown for anything that cannot be applied exactly (an @-rule, a combinator, a pseudo-class, an attribute selector, text that is not a rule) and for a sheet that is larger than the limits.</exception>
    private static void ParseStyleSheet(string css, List<StyleRule> rules, ref int declarationCount)
    {
        var text = StripComments(css);
        var position = 0;
        while (true)
        {
            while (position < text.Length && (char.IsWhiteSpace(text[position])))
            {
                position++;
            }

            if (position >= text.Length)
            {
                return;
            }

            // The markers that old documents put around a sheet to hide it from programs that do not know it
            if (string.CompareOrdinal(text, position, "<!--", 0, 4) == 0)
            {
                position += 4;
                continue;
            }

            if (string.CompareOrdinal(text, position, "-->", 0, 3) == 0)
            {
                position += 3;
                continue;
            }

            if (text[position] == '@')
            {
                throw new SvgUnsupportedException($"the SVG style sheet uses the @-rule '{AtRuleName(text, position)}'");
            }

            var open = text.IndexOf('{', position);
            if (open < 0)
            {
                throw new SvgUnsupportedException("the SVG style sheet has text that is not a rule");
            }

            var selectors = ParseSelectors(text[position..open]);
            var close = FindBlockEnd(text, open + 1);
            var declarations = ParseDeclarations(text[(open + 1)..close], ref declarationCount);
            foreach (var selector in selectors)
            {
                if (rules.Count >= MaxStyleRules)
                {
                    throw new SvgUnsupportedException($"the SVG style sheet has more than {MaxStyleRules} rules");
                }

                rules.Add(selector with { Order = rules.Count, Declarations = declarations });
            }

            position = close + 1;
        }
    }

    /// <summary>
    ///     Removes the comments of a style sheet.
    /// </summary>
    /// <param name="css">The text of the sheet.</param>
    /// <returns>The text without comments (each is replaced by a space, so that two words around it stay two words).</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for a comment that is not closed.</exception>
    private static string StripComments(string css)
    {
        if (!css.Contains("/*", StringComparison.Ordinal))
        {
            return css;
        }

        var text = new StringBuilder(css.Length);
        var position = 0;
        while (position < css.Length)
        {
            var start = css.IndexOf("/*", position, StringComparison.Ordinal);
            if (start < 0)
            {
                text.Append(css, position, css.Length - position);
                break;
            }

            var end = css.IndexOf("*/", start + 2, StringComparison.Ordinal);
            if (end < 0)
            {
                throw new SvgUnsupportedException("the SVG style sheet has a comment that is not closed");
            }

            text.Append(css, position, start - position).Append(' ');
            position = end + 2;
        }

        return text.ToString();
    }

    /// <summary>
    ///     Gets the name of an @-rule for the reason.
    /// </summary>
    /// <param name="text">The text of the sheet.</param>
    /// <param name="position">The position of the at sign.</param>
    /// <returns>The at sign and the name after it.</returns>
    private static string AtRuleName(string text, int position)
    {
        var end = position + 1;
        while (end < text.Length && end - position < 24 && (char.IsLetterOrDigit(text[end]) || text[end] == '-'))
        {
            end++;
        }

        return text[position..end];
    }

    /// <summary>
    ///     Reads a list of selectors separated by commas.
    /// </summary>
    /// <param name="text">The text before the block.</param>
    /// <returns>One rule for each selector, without its declarations and its order yet.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for a selector that is not a type, class, id, or <c>*</c> alone or written together.</exception>
    private static List<StyleRule> ParseSelectors(string text)
    {
        var rules = new List<StyleRule>();
        foreach (var part in text.Split(','))
        {
            rules.Add(ParseSelector(part.Trim()));
        }

        return rules;
    }

    /// <summary>
    ///     Reads one selector: an optional type (or <c>*</c>) followed by any number of classes and one id, with no space.
    /// </summary>
    /// <param name="selector">The trimmed text of the selector.</param>
    /// <returns>The rule, without declarations and order.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for anything else, with the construct that it uses named.</exception>
    private static StyleRule ParseSelector(string selector)
    {
        if (selector.Length == 0)
        {
            throw new SvgUnsupportedException("the SVG style sheet has a rule without a selector");
        }

        if (selector.Length > MaxSelectorLength)
        {
            throw new SvgUnsupportedException($"the SVG style sheet has a selector longer than {MaxSelectorLength} characters");
        }

        // What the selector uses beyond the plain kinds is named, so that the author knows what to change
        foreach (var character in selector)
        {
            var construct = character switch
            {
                '>' or '+' or '~' => $"the combinator '{character}'",
                '[' => "an attribute selector",
                ':' => "a pseudo-class or pseudo-element",
                '|' => "a namespace selector",
                '\\' => "an escape",
                _ when char.IsWhiteSpace(character) => "a descendant combinator",
                _ => null
            };
            if (construct is not null)
            {
                throw new SvgUnsupportedException($"the SVG style sheet uses {construct} in the selector '{Shorten(selector)}'");
            }
        }

        var position = 0;
        string? type = null;
        if (selector[0] == '*')
        {
            position = 1;
        }
        else if (IsIdentifierCharacter(selector[0]) && selector[0] is not '.' and not '#')
        {
            type = ReadIdentifier(selector, ref position);
        }

        var classes = new List<string>();
        string? id = null;
        while (position < selector.Length)
        {
            var kind = selector[position++];
            var name = kind is '.' or '#' ? ReadIdentifier(selector, ref position) : string.Empty;
            if (name.Length == 0 || (kind == '#' && id is not null))
            {
                throw new SvgUnsupportedException($"the SVG style sheet has the selector '{Shorten(selector)}', which is not understood");
            }

            if (kind == '#')
            {
                id = name;
            }
            else
            {
                classes.Add(name);
            }
        }

        var specificity = ((id is null ? 0 : 1) * IdWeight) + (classes.Count * ClassWeight) + (type is null ? 0 : 1);
        return new StyleRule(specificity, 0, type, classes, id, []);
    }

    /// <summary>
    ///     Tells whether a character may be part of the name of an element, a class, or an id.
    /// </summary>
    /// <param name="character">The character.</param>
    /// <returns><see langword="true"/> for a letter, a digit, a hyphen, an underscore, and any character beyond ASCII.</returns>
    private static bool IsIdentifierCharacter(char character) =>
        char.IsAsciiLetterOrDigit(character) || character is '-' or '_' || character > 127;

    /// <summary>
    ///     Reads a name.
    /// </summary>
    /// <param name="text">The text.</param>
    /// <param name="position">Where the name starts; after it afterwards.</param>
    /// <returns>The name (empty when the character at the position cannot start one).</returns>
    private static string ReadIdentifier(string text, ref int position)
    {
        var start = position;
        while (position < text.Length && IsIdentifierCharacter(text[position]))
        {
            position++;
        }

        return text[start..position];
    }

    /// <summary>
    ///     Finds the end of the block that starts after an opening brace.
    /// </summary>
    /// <param name="text">The text of the sheet.</param>
    /// <param name="start">The position after the opening brace.</param>
    /// <returns>The position of the closing brace.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for a block that is not closed and for a block inside a block (nesting).</exception>
    private static int FindBlockEnd(string text, int start)
    {
        var quote = '\0';
        var parentheses = 0;
        var i = start;
        while (i < text.Length)
        {
            var character = text[i++];
            if (quote != '\0')
            {
                if (character == '\\')
                {
                    // An escaped character is never the end of the string
                    i++;
                }
                else if (character == quote)
                {
                    quote = '\0';
                }

                continue;
            }

            switch (character)
            {
                case '"' or '\'':
                    quote = character;
                    break;
                case '(':
                    parentheses++;
                    break;
                case ')' when parentheses > 0:
                    parentheses--;
                    break;
                case '{':
                    throw new SvgUnsupportedException("the SVG style sheet has a rule inside a rule");
                case '}' when parentheses == 0:
                    return i - 1;
            }
        }

        throw new SvgUnsupportedException("the SVG style sheet has a block that is not closed");
    }

    /// <summary>
    ///     Reads the declarations of a block (<c>name: value; name: value</c>).
    /// </summary>
    /// <param name="block">The text between the braces.</param>
    /// <param name="declarationCount">The declarations so far in all sheets; increased by those of the block.</param>
    /// <returns>The declarations in order.</returns>
    /// <exception cref="SvgUnsupportedException">Thrown for a declaration without a name, a colon, or a value, for a value with an exclamation mark that is not the trailing <c>!important</c>, and for more declarations than the limit.</exception>
    private static List<(string Name, string Value, bool Important)> ParseDeclarations(string block, ref int declarationCount)
    {
        var declarations = new List<(string, string, bool)>();
        var quote = '\0';
        var parentheses = 0;
        var start = 0;
        var i = 0;
        while (i <= block.Length)
        {
            // The end of the block ends the last declaration like a semicolon
            var character = i < block.Length ? block[i] : ';';
            i++;
            if (quote != '\0')
            {
                if (character == '\\')
                {
                    // An escaped character is never the end of the string
                    i++;
                }
                else if (character == quote)
                {
                    quote = '\0';
                }

                continue;
            }

            if (character is '"' or '\'')
            {
                quote = character;
            }
            else if (character == '(')
            {
                parentheses++;
            }
            else if (character == ')' && parentheses > 0)
            {
                parentheses--;
            }
            else if (character == ';' && parentheses == 0)
            {
                AddDeclaration(block[start..Math.Min(i - 1, block.Length)], declarations, ref declarationCount);
                start = i;
            }
        }

        if (quote != '\0')
        {
            throw new SvgUnsupportedException("the SVG style sheet has a string that is not closed");
        }

        return declarations;
    }

    /// <summary>
    ///     Reads one declaration and adds it to the list.
    /// </summary>
    /// <param name="piece">The text of the declaration.</param>
    /// <param name="declarations">The declarations so far.</param>
    /// <param name="declarationCount">The declarations so far in all sheets; increased by one for a declaration.</param>
    /// <exception cref="SvgUnsupportedException">Thrown for a declaration that is not understood or beyond the limit.</exception>
    private static void AddDeclaration(string piece, List<(string, string, bool)> declarations, ref int declarationCount)
    {
        var trimmed = piece.Trim();
        if (trimmed.Length == 0)
        {
            return;
        }

        var colon = trimmed.IndexOf(':', StringComparison.Ordinal);
        if (colon <= 0)
        {
            throw new SvgUnsupportedException($"the SVG style sheet has the declaration '{Shorten(trimmed)}', which is not understood");
        }

        var value = StripImportant(trimmed[(colon + 1)..].Trim(), out var important);
        if (value.Length == 0 || value.Contains('!', StringComparison.Ordinal))
        {
            throw new SvgUnsupportedException($"the SVG style sheet has the declaration '{Shorten(trimmed)}', which is not understood");
        }

        if (++declarationCount > MaxStyleDeclarations)
        {
            throw new SvgUnsupportedException($"the SVG style sheet has more than {MaxStyleDeclarations} declarations");
        }

        declarations.Add((trimmed[..colon].Trim().ToLowerInvariant(), value, important));
    }
}
