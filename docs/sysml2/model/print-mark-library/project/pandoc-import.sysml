package PrintMarkLibrary_PandocImport {
    private import SoftwareItemMetadata::*;

    part def PandocImport {
        doc /* Reads a Pandoc defaults file into the project model so that documentation built with Pandoc today builds from the same definition, and reports what PrintMark does not honor (the keys that only steer Pandoc or its templates, the template included, as information that never fails a strict build, and unknown keys as warnings). It resolves paths against the working folder or, when chosen by the host or the x-printmark base key, the folder of the defaults file, and reads the x-printmark frame (native project keys, or a project file that it names, to whose input part the typed files of the frame are added after the input files) and its anchors setting, and merges it with the Pandoc keys by fixed rules. The test of the table of contents part is in a second test file; the frame has its own. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/Project/PandocImport.cs",
                "src/DemaConsulting.PrintMark/Project/PandocImport.Frame.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Project/PandocImportTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Project/PandocFrameTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Project/TocPartTests.cs");
            designFiles = ("docs/design/print-mark-library/project/pandoc-import.md");
            verificationFiles = ("docs/verification/print-mark-library/project/pandoc-import.md");
            requirementFiles = ("docs/reqstream/print-mark-library/project/pandoc-import.yaml");
        }

        // The defaults are read with the binder of the reader into the model of the project file, and the metadata keys become metadata trees
        dependency PandocImport to PrintMarkLibrary_YamlReader::YamlReader;
        dependency PandocImport to PrintMarkLibrary_ProjectFile::ProjectFile;
        dependency PandocImport to PrintMarkLibrary_DocumentMetadata::DocumentMetadata;
        dependency PandocImport to PrintMarkLibrary_Compiler::Compiler;
    }
}
