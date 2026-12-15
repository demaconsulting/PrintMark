using System.Globalization;
using System.Xml.Linq;
using DemaConsulting.TestResults;
using DemaConsulting.TestResults.IO;

using TestResult = DemaConsulting.TestResults.TestResult;
using TestRun = DemaConsulting.TestResults.TestResults;

namespace OtsSoftwareTests;

/// <summary>
///     Integration tests that prove the features of the DemaConsulting.TestResults package that PrintMark relies on to
///     write the self-validation results of the tool: well-formed TRX and JUnit documents that preserve the name,
///     outcome, and duration of every test. The tests use the package directly (not through the tool) and read the
///     documents back both as XML and with the deserializers of the package.
/// </summary>
public class TestResultsTests
{
    /// <summary>
    ///     Builds a result collection with a passed test, a failed test with a message, and a passed test with no
    ///     measurable duration.
    /// </summary>
    /// <returns>The collection.</returns>
    private static TestRun CreateResults()
    {
        var results = new TestRun { Name = "PrintMark self-validation" };
        results.Results.Add(new TestResult
        {
            Name = "PrintMark_VersionDisplay",
            ClassName = "Validation",
            Outcome = TestOutcome.Passed,
            Duration = TimeSpan.FromMilliseconds(1500)
        });
        results.Results.Add(new TestResult
        {
            Name = "PrintMark_CompileSample",
            ClassName = "Validation",
            Outcome = TestOutcome.Failed,
            Duration = TimeSpan.FromMilliseconds(250),
            ErrorMessage = "The output was not a PDF file."
        });
        results.Results.Add(new TestResult
        {
            Name = "PrintMark_HelpDisplay",
            ClassName = "Validation",
            Outcome = TestOutcome.Passed,
            Duration = TimeSpan.Zero
        });
        return results;
    }

    /// <summary>
    ///     Proves that the TRX serializer writes a well-formed document with a test run root element and exactly one
    ///     result element for each test.
    /// </summary>
    [Fact]
    public void TestResults_Trx_Serialize_WritesWellFormedRunWithOneResultPerTest()
    {
        // Arrange
        var results = CreateResults();

        // Act: serialize and parse as XML
        var text = TrxSerializer.Serialize(results);
        var document = XDocument.Parse(text);

        // Assert: a test run root element and one result element for each of the three tests
        Assert.Equal("TestRun", document.Root?.Name.LocalName);
        Assert.Equal(3, document.Descendants().Count(element => element.Name.LocalName == "UnitTestResult"));
    }

    /// <summary>
    ///     Proves that the TRX serializer writes a well-formed document with a test run root element and a result for
    ///     every test, and that each result keeps its name, outcome (Passed or Failed, the outcomes of a self-validation
    ///     run), and duration.
    /// </summary>
    [Fact]
    public void TestResults_Trx_Serialize_WritesWellFormedRunWithNamesOutcomesAndDurations()
    {
        // Arrange
        var results = CreateResults();

        // Act: serialize, parse as XML, and read back with the deserializer of the package
        var text = TrxSerializer.Serialize(results);
        var document = XDocument.Parse(text);
        var roundTrip = TrxSerializer.Deserialize(text);

        // Assert: the root element and one result element per test with the outcome written as TRX words
        Assert.Equal("TestRun", document.Root?.Name.LocalName);
        var written = document.Descendants().Where(element => element.Name.LocalName == "UnitTestResult").ToList();
        Assert.Equal(3, written.Count);
        Assert.Equal(["Passed", "Failed", "Passed"], written.Select(element => (string?)element.Attribute("outcome")));
        Assert.Equal(
            results.Results.Select(result => result.Name),
            written.Select(element => (string?)element.Attribute("testName")));
        Assert.Equal(
            [TimeSpan.FromMilliseconds(1500), TimeSpan.FromMilliseconds(250), TimeSpan.Zero],
            written.Select(element => TimeSpan.Parse((string)element.Attribute("duration")!, CultureInfo.InvariantCulture)));

        // Assert: the deserializer returns the same names, outcomes, and durations, in the same order
        Assert.Equal(results.Results.Select(result => result.Name), roundTrip.Results.Select(result => result.Name));
        Assert.Equal(results.Results.Select(result => result.Outcome), roundTrip.Results.Select(result => result.Outcome));
        Assert.Equal(results.Results.Select(result => result.Duration), roundTrip.Results.Select(result => result.Duration));
        Assert.Equal("The output was not a PDF file.", roundTrip.Results[1].ErrorMessage);
    }

    /// <summary>
    ///     Proves that the JUnit serializer writes a well-formed document with a test suites root element and exactly one
    ///     test case for each test.
    /// </summary>
    [Fact]
    public void TestResults_JUnit_Serialize_WritesWellFormedSuitesWithOneCasePerTest()
    {
        // Arrange
        var results = CreateResults();

        // Act: serialize and parse as XML
        var text = JUnitSerializer.Serialize(results);
        var document = XDocument.Parse(text);

        // Assert: a test suites root element and one test case for each of the three tests
        Assert.Equal("testsuites", document.Root?.Name.LocalName);
        Assert.Equal(3, document.Descendants("testcase").Count());
    }

    /// <summary>
    ///     Proves that a failed test is written with a failure element, that no error element is written for it (the
    ///     error element is the outcome of an aborted or timed-out test), and that the passed tests have neither.
    /// </summary>
    [Fact]
    public void TestResults_JUnit_Serialize_FailedTest_WritesFailureElementAndNoErrorElement()
    {
        // Arrange
        var results = CreateResults();

        // Act: serialize and parse as XML
        var document = XDocument.Parse(JUnitSerializer.Serialize(results));

        // Assert: only the failed test has a failure element, with its message, and no element is an error
        var cases = document.Descendants("testcase").ToList();
        Assert.Equal([0, 1, 0], cases.Select(element => element.Elements("failure").Count()));
        Assert.Empty(document.Descendants("error"));
        var failure = Assert.Single(cases[1].Elements("failure"));
        Assert.Contains("The output was not a PDF file.", failure.ToString(), StringComparison.Ordinal);
    }

    /// <summary>
    ///     Proves that the JUnit serializer writes a well-formed document with a test suites root element and a test
    ///     case for every test, with a failure element on the failed test only, and that each test keeps its name,
    ///     outcome (Passed or Failed, the outcomes of a self-validation run), and duration.
    /// </summary>
    [Fact]
    public void TestResults_JUnit_Serialize_WritesWellFormedSuitesWithNamesOutcomesAndDurations()
    {
        // Arrange
        var results = CreateResults();

        // Act: serialize, parse as XML, and read back with the deserializer of the package
        var text = JUnitSerializer.Serialize(results);
        var document = XDocument.Parse(text);
        var roundTrip = JUnitSerializer.Deserialize(text);

        // Assert: the root element, one test case per test, a failure element only on the failed test, and no error element
        Assert.Equal("testsuites", document.Root?.Name.LocalName);
        var cases = document.Descendants("testcase").ToList();
        Assert.Equal(3, cases.Count);
        Assert.Equal(
            results.Results.Select(result => result.Name),
            cases.Select(element => (string?)element.Attribute("name")));
        Assert.Equal([false, true, false], cases.Select(element => element.Elements("failure").Any()));
        Assert.DoesNotContain(cases, element => element.Elements("error").Any());
        Assert.Equal(
            [1.5, 0.25, 0.0],
            cases.Select(element => double.Parse((string)element.Attribute("time")!, CultureInfo.InvariantCulture)));

        // Assert: the deserializer returns the same names, outcomes, and durations, in the same order
        Assert.Equal(results.Results.Select(result => result.Name), roundTrip.Results.Select(result => result.Name));
        Assert.Equal(
            [TestOutcome.Passed, TestOutcome.Failed, TestOutcome.Passed],
            roundTrip.Results.Select(result => result.Outcome));
        Assert.Equal(results.Results.Select(result => result.Duration), roundTrip.Results.Select(result => result.Duration));
    }
}
