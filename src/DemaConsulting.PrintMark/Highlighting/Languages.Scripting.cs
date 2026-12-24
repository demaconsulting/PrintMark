using System.Collections.Frozen;
using System.Collections.Immutable;

namespace DemaConsulting.PrintMark.Highlighting;

/// <summary>
///     The definitions of the scripting and configuration languages that the generic scanner reads: shell, Python,
///     JavaScript, TypeScript, Groovy, SQL, Dockerfile, and nginx. Everything a table can say is in the tables; the little
///     that no table can say is the <see cref="Dialect"/>.
/// </summary>
internal static partial class Languages
{
    /// <summary>
    ///     Gets the definition of shell scripts (bash, sh, zsh). Comments, variables, here-documents, and options are
    ///     found by the shell dialect; the keywords and commands count only where a command starts.
    /// </summary>
    public static LanguageDefinition Shell { get; } = new(
        Dialect.Shell,
        Words(
            "if then else elif fi for while until do done case esac in function select time coproc return exit break " +
            "continue"),
        Words(
            "echo printf cd pwd export local readonly declare typeset unset set source alias unalias eval exec shift read " +
            "trap wait kill true false test ls cat grep egrep sed awk cut tr sort uniq head tail wc find xargs tee mkdir " +
            "rmdir rm cp mv ln touch chmod chown chgrp tar gzip gunzip zip unzip curl wget git docker docker-compose " +
            "podman kubectl helm make cmake npm npx yarn pnpm node python python3 pip pip3 dotnet java mvn gradle cargo " +
            "go gcc sudo su ssh scp rsync systemctl journalctl service apt apt-get dpkg yum dnf brew env date sleep ps " +
            "df du mount umount ping dig openssl jq yq basename dirname realpath readlink diff patch which type command " +
            "builtin nohup"),
        false,
        [],
        [],
        [
            new StringRule("$'", "'", '\\', false, true),
            new StringRule("\"", "\"", '\\', false, true),
            new StringRule("'", "'", '\0', false, true)
        ],
        null);

    /// <summary>
    ///     Gets the definition of Python.
    /// </summary>
    public static LanguageDefinition Python { get; } = new(
        Dialect.Python,
        Words(
            "False None True and as assert async await break class continue def del elif else except finally for from " +
            "global if import in is lambda nonlocal not or pass raise return try while with yield"),
        Words(
            "int float str bool list dict set tuple bytes bytearray object complex frozenset type range Exception " +
            "ValueError TypeError KeyError RuntimeError"),
        false,
        ["#"],
        [],
        [
            new StringRule("\"\"\"", "\"\"\"", '\\', false, true),
            new StringRule("'''", "'''", '\\', false, true),
            new StringRule("\"", "\"", '\\', false, false),
            new StringRule("'", "'", '\\', false, false)
        ],
        null);

    /// <summary>
    ///     Gets the definition of JavaScript.
    /// </summary>
    public static LanguageDefinition JavaScript { get; } = new(
        Dialect.Decorated,
        Words(
            "async await break case catch class const continue debugger default delete do else export extends finally " +
            "for function if import in instanceof let new of return static super switch this throw try typeof var void " +
            "while with yield get set from as true false null undefined"),
        Words(
            "Array Object String Number Boolean Map Set WeakMap Promise Date JSON Math Error RegExp Symbol BigInt " +
            "console document window require module process"),
        false,
        ["//"],
        [("/*", "*/")],
        [
            new StringRule("`", "`", '\\', false, true),
            new StringRule("\"", "\"", '\\', false, false),
            new StringRule("'", "'", '\\', false, false)
        ],
        null);

    /// <summary>
    ///     Gets the definition of TypeScript: JavaScript with types and declarations.
    /// </summary>
    public static LanguageDefinition TypeScript { get; } = new(
        Dialect.Decorated,
        Words(
            "abstract any as assert async await break case catch class const continue debugger declare default delete " +
            "do else enum export extends finally for from function get if implements import in infer instanceof interface " +
            "is keyof let namespace new of override private protected public readonly return satisfies set static super " +
            "switch this throw try type typeof var while with yield true false null undefined"),
        Words(
            "string number boolean void object symbol bigint unknown never Array Record Partial Required Readonly Pick " +
            "Omit Promise Map Set Date Error"),
        false,
        ["//"],
        [("/*", "*/")],
        [
            new StringRule("`", "`", '\\', false, true),
            new StringRule("\"", "\"", '\\', false, false),
            new StringRule("'", "'", '\\', false, false)
        ],
        null);

    /// <summary>
    ///     Gets the definition of Groovy, including the Jenkins pipeline words.
    /// </summary>
    public static LanguageDefinition Groovy { get; } = new(
        Dialect.Decorated,
        Words(
            "abstract as assert break case catch class const continue def default do else enum extends final finally for " +
            "goto if implements import in instanceof interface new package private protected public return static " +
            "super switch synchronized this throw throws trait try while true false null"),
        Words(
            "String int long double float boolean byte char short void Object List Map Set Integer Closure BigDecimal " +
            "BigInteger Date File pipeline agent stages stage steps script when environment post always success failure " +
            "unstable parameters options triggers tools sh bat echo node checkout git"),
        false,
        ["//"],
        [("/*", "*/")],
        [
            new StringRule("'''", "'''", '\\', false, true),
            new StringRule("\"\"\"", "\"\"\"", '\\', false, true),
            new StringRule("\"", "\"", '\\', false, false),
            new StringRule("'", "'", '\\', false, false)
        ],
        null);

    /// <summary>
    ///     Gets the definition of SQL (the common words of the standard and of the usual dialects, in any case).
    /// </summary>
    public static LanguageDefinition Sql { get; } = new(
        Dialect.Generic,
        Words(
            "add all alter and any as asc begin between by case check column commit constraint create cross database " +
            "default delete desc distinct drop else end escape except exists fetch first foreign from full grant group " +
            "having if in index inner insert intersect into is join key left like limit natural next not null offset on " +
            "only or order outer over partition primary recursive references returning revoke right rollback row rows " +
            "schema select set table then top transaction truncate union unique update use using values view when where " +
            "with true false",
            true),
        Words(
            "int integer bigint smallint tinyint decimal numeric float real double varchar char text date time timestamp " +
            "datetime boolean bool blob json uuid serial money nvarchar nchar bit binary count sum avg min max coalesce " +
            "now cast convert upper lower length substring trim concat round",
            true),
        true,
        ["--"],
        [("/*", "*/")],
        [
            new StringRule("'", "'", '\0', true, true),
            new StringRule("\"", "\"", '\0', true, false),
            new StringRule("`", "`", '\0', true, false)
        ],
        null);

    /// <summary>
    ///     Gets the definition of a Dockerfile: the keywords are the instructions, which count only as the first word of a
    ///     line (and after <c>ONBUILD</c>), and <c>AS</c> in a <c>FROM</c> line.
    /// </summary>
    public static LanguageDefinition Dockerfile { get; } = new(
        Dialect.Dockerfile,
        Words(
            "FROM RUN CMD LABEL MAINTAINER EXPOSE ENV ADD COPY ENTRYPOINT VOLUME USER WORKDIR ARG ONBUILD STOPSIGNAL " +
            "HEALTHCHECK SHELL",
            true),
        Words(string.Empty),
        true,
        [],
        [],
        [
            new StringRule("\"", "\"", '\\', false, false),
            new StringRule("'", "'", '\0', false, false)
        ],
        null);

    /// <summary>
    ///     Gets the definition of an nginx configuration: the keywords are the constant values, and the types are the
    ///     block names. A directive is whatever word starts a statement.
    /// </summary>
    public static LanguageDefinition Nginx { get; } = new(
        Dialect.Nginx,
        Words("on off"),
        Words("http server events location upstream map geo split_clients limit_except types stream mail if"),
        false,
        [],
        [],
        [
            new StringRule("\"", "\"", '\\', false, false),
            new StringRule("'", "'", '\\', false, false)
        ],
        null);

    /// <summary>
    ///     Gets the words that introduce the name of a type (the name after them is colored as a type when they stand
    ///     directly before it).
    /// </summary>
    public static FrozenSet<string> TypeIntroducers { get; } = Words(
        "class interface enum trait extends implements new type namespace instanceof");

    /// <summary>
    ///     Gets the characters that the dialects show as punctuation, by dialect; the others use the default set.
    /// </summary>
    public static ImmutableDictionary<Dialect, string> PunctuationByDialect { get; } = new Dictionary<Dialect, string>
    {
        [Dialect.Shell] = ";|&()<>{}[]!=\\",
        [Dialect.Dockerfile] = "[],=\\",
        [Dialect.Nginx] = "{};"
    }.ToImmutableDictionary();
}
