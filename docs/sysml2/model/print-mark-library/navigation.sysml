package PrintMarkLibrary_NavigationSubsystem {
    public import PrintMarkLibrary_AnchorSlug::*;
    public import PrintMarkLibrary_LinkTargets::*;
    private import SoftwareItemMetadata::*;

    part def NavigationSubsystem {
        doc /* Lets a reader move through a document and lets links written for a repository viewer work in the PDF file: GitHub-compatible heading anchors, links between the files of a document, and the knowledge of which files are inputs. Together with the parser, layout, and renderer it provides bookmarks, named destinations, numbered captions, the table of contents and lists of figures and tables, and their settled page numbers. */

        metadata info : SoftwareInfo {
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Navigation/NavigationSubsystemTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Navigation/NavigationLayoutTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Navigation/NavigationRenderingTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Navigation/CaptionDestinationTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Navigation/TocLayoutTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Navigation/TocSettlingTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Navigation/TocRenderingTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Navigation/SampleProjectTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Navigation/NavigationSubsystemAppendixTests.cs");
            designFiles = ("docs/design/print-mark-library/navigation.md");
            verificationFiles = ("docs/verification/print-mark-library/navigation.md");
            requirementFiles = ("docs/reqstream/print-mark-library/navigation.yaml");
        }

        part anchorSlug : AnchorSlug;
        part linkTargets : LinkTargets;
    }
}
