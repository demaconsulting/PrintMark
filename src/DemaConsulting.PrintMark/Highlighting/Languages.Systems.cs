namespace DemaConsulting.PrintMark.Highlighting;

/// <summary>
///     The definitions of the systems and hardware languages that the generic scanner reads: C, C++, and VHDL.
/// </summary>
internal static partial class Languages
{
    /// <summary>
    ///     Gets the definition of C: the keywords of C99 to C23, the fixed-width types, and the preprocessor lines.
    /// </summary>
    public static LanguageDefinition C { get; } = new(
        Dialect.Generic,
        Words(
            "alignas alignof auto bool break case const constexpr continue default do else enum extern false for goto if " +
            "inline nullptr register restrict return sizeof static static_assert struct switch thread_local true typedef " +
            "typeof union volatile while _Alignas _Alignof _Atomic _Bool _Complex _Generic _Imaginary _Noreturn " +
            "_Static_assert _Thread_local"),
        Words(
            "void char short int long float double signed unsigned size_t ssize_t ptrdiff_t intptr_t uintptr_t wchar_t " +
            "int8_t int16_t int32_t int64_t uint8_t uint16_t uint32_t uint64_t FILE NULL va_list"),
        false,
        ["//"],
        [("/*", "*/")],
        [
            new StringRule("\"", "\"", '\\', false, false),
            new StringRule("'", "'", '\\', false, false)
        ],
        '#');

    /// <summary>
    ///     Gets the definition of C++: the keywords of C++20 and the common types of the standard library.
    /// </summary>
    public static LanguageDefinition Cpp { get; } = new(
        Dialect.Generic,
        Words(
            "alignas alignof and and_eq asm auto bitand bitor bool break case catch class compl concept const consteval " +
            "constexpr constinit const_cast continue co_await co_return co_yield decltype default delete do dynamic_cast " +
            "else enum explicit export extern false final for friend goto if inline mutable namespace new noexcept not " +
            "not_eq nullptr operator or or_eq override private protected public register reinterpret_cast requires return " +
            "sizeof static static_assert static_cast struct switch template this thread_local throw true try typedef " +
            "typeid typename union using virtual volatile while xor xor_eq"),
        Words(
            "void char char8_t char16_t char32_t wchar_t short int long float double signed unsigned size_t ssize_t " +
            "ptrdiff_t int8_t int16_t int32_t int64_t uint8_t uint16_t uint32_t uint64_t std string string_view wstring " +
            "vector map unordered_map set unordered_set list deque array pair tuple optional variant unique_ptr " +
            "shared_ptr weak_ptr function span"),
        false,
        ["//"],
        [("/*", "*/")],
        [
            new StringRule("R\"(", ")\"", '\0', false, true),
            new StringRule("\"", "\"", '\\', false, false),
            new StringRule("'", "'", '\\', false, false)
        ],
        '#');

    /// <summary>
    ///     Gets the definition of VHDL (any case): the reserved words of VHDL-2008, the predefined types, line comments with
    ///     <c>--</c>, block comments, and strings with a doubled quote. Character literals are found by the VHDL dialect.
    /// </summary>
    public static LanguageDefinition Vhdl { get; } = new(
        Dialect.Vhdl,
        Words(
            "abs access after alias all and architecture array assert assume attribute begin block body buffer bus case " +
            "component configuration constant context cover default disconnect downto else elsif end entity exit fairness " +
            "file for force function generate generic group guarded if impure in inertial inout is label library linkage " +
            "literal loop map mod nand new next nor not null of on open or others out package parameter port postponed " +
            "procedure process property protected pure range record register reject release rem report restrict return " +
            "rol ror select sequence severity shared signal sla sll sra srl strong subtype then to transport type " +
            "unaffected units until use variable vmode vprop vunit wait when while with xnor xor",
            true),
        Words(
            "bit bit_vector boolean character delay_length integer line natural positive real severity_level signed string " +
            "std_logic std_logic_vector std_ulogic std_ulogic_vector text time unsigned",
            true),
        true,
        ["--"],
        [("/*", "*/")],
        [new StringRule("\"", "\"", '\0', true, false)],
        null);
}
