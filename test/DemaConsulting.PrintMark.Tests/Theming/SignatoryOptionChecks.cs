using DemaConsulting.PrintMark.Project;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Shared checks of the tests for one option of the <c>signatories</c> section of a theme: the default, the accepted
///     values, the precedence of layers, and the recovery from each wrong value with its file and line.
/// </summary>
internal static class SignatoryOptionChecks
{
    /// <summary>
    ///     The place in the template of an option where the value is written.
    /// </summary>
    public const string ValuePlaceholder = "{VALUE}";

    /// <summary>
    ///     Binds theme layers, lowest first, on top of the built-in theme, the way theme files and overrides are layered:
    ///     the layers are merged key by key before the values are read. Each layer is read under its own file name
    ///     (<c>layer1.yaml</c>, <c>layer2.yaml</c>, and so on), and its first line is the version line.
    /// </summary>
    /// <param name="layers">The text of the layers, without the <c>printmark-theme</c> header.</param>
    /// <param name="diagnostics">Receives the problems of reading and binding.</param>
    /// <returns>The bound theme.</returns>
    public static Theme BindLayers(string[] layers, List<Diagnostic> diagnostics)
    {
        var trees = new List<YamlMap?> { ThemeLayers.BuiltIn() };
        for (var index = 0; index < layers.Length; index++)
        {
            trees.Add(ThemeLayers.FromText("printmark-theme: 1\n" + layers[index], $"layer{index + 1}.yaml", diagnostics));
        }

        return ThemeBinder.Bind(ThemeLayers.Layer(trees), diagnostics);
    }

    /// <summary>
    ///     Checks one option: a theme that says nothing has the default, every accepted value is read without a problem,
    ///     a higher layer wins over a lower one while a layer that does not write the option keeps it, and every wrong
    ///     value is one error (PM0012) with the file and the line of the value after which no value of the layers below
    ///     is used and the default applies.
    /// </summary>
    /// <param name="template">
    ///     The text of a theme layer that writes the option on its third line (after the version line and the
    ///     <c>signatories</c> or section line), with <see cref="ValuePlaceholder"/> where the value goes.
    /// </param>
    /// <param name="read">Reads the option from a bound theme.</param>
    /// <param name="defaultValue">The value that a theme that does not write the option has.</param>
    /// <param name="accepted">At least two accepted values as written, each with the value that is read.</param>
    /// <param name="invalid">The wrong values as written.</param>
    public static void Check(string template, Func<Theme, object?> read, object? defaultValue, (string Value, object? Read)[] accepted, string[] invalid)
    {
        // Act / Assert: the default
        var plainProblems = new List<Diagnostic>();
        var plain = BindLayers(["name: Plain\n"], plainProblems);
        Assert.Empty(plainProblems);
        AssertSame(defaultValue, read(plain), "default");

        // Act / Assert: every accepted value is read without a problem
        foreach (var (value, expected) in accepted)
        {
            var problems = new List<Diagnostic>();
            var theme = BindLayers([template.Replace(ValuePlaceholder, value, StringComparison.Ordinal)], problems);
            Assert.Empty(problems);
            AssertSame(expected, read(theme), value);
        }

        // Act / Assert: the higher layer wins, and a layer that does not write the option keeps the lower value
        var first = template.Replace(ValuePlaceholder, accepted[0].Value, StringComparison.Ordinal);
        var second = template.Replace(ValuePlaceholder, accepted[1].Value, StringComparison.Ordinal);
        var layerProblems = new List<Diagnostic>();
        AssertSame(accepted[1].Read, read(BindLayers([first, second], layerProblems)), "higher layer");
        AssertSame(accepted[0].Read, read(BindLayers([first, "name: Other\n"], layerProblems)), "silent higher layer");
        Assert.Empty(layerProblems);

        // Act / Assert: every wrong value is one error at its own file and line, and the default applies
        foreach (var value in invalid)
        {
            var written = template.Replace(ValuePlaceholder, value, StringComparison.Ordinal);
            var problems = new List<Diagnostic>();
            var theme = BindLayers([written], problems);
            var error = Assert.Single(problems);
            Assert.Equal((DiagnosticSeverity.Error, DiagnosticCodes.ProjectFileProblem, "layer1.yaml", 3), (error.Severity, error.Code, error.Source, error.Line ?? 0));
            AssertSame(defaultValue, read(theme), value);

            var upperProblems = new List<Diagnostic>();
            var upper = BindLayers([first, written], upperProblems);
            var upperError = Assert.Single(upperProblems);
            Assert.Equal((DiagnosticCodes.ProjectFileProblem, "layer2.yaml", 3), (upperError.Code, upperError.Source, upperError.Line ?? 0));
            AssertSame(defaultValue, read(upper), value);
        }
    }

    /// <summary>
    ///     Compares an expected with an actual value: lengths within a millionth, lists by content, everything else by equality.
    /// </summary>
    /// <param name="expected">The expected value.</param>
    /// <param name="actual">The actual value.</param>
    /// <param name="context">Names the case when it fails.</param>
    private static void AssertSame(object? expected, object? actual, string context)
    {
        switch (expected)
        {
            case double length:
                var measured = Assert.IsType<double>(actual);
                Assert.True(Math.Abs(length - measured) < 1e-6, $"{context}: expected {length} but was {measured}");
                break;
            case ValueTuple<double, double> pair:
                var found = Assert.IsType<ValueTuple<double, double>>(actual);
                Assert.Equal(pair.Item1, found.Item1, 6);
                Assert.Equal(pair.Item2, found.Item2, 6);
                break;
            case IEnumerable<string> list:
                Assert.Equal(list, Assert.IsAssignableFrom<IEnumerable<string>>(actual));
                break;
            default:
                Assert.Equal(expected, actual);
                break;
        }
    }
}
