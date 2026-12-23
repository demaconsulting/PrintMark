package PrintMarkLibrary_PandocImport {
    private import SoftwareItemMetadata::*;

    part def PandocImport {
        doc /* Reads a Pandoc defaults file into the project model so that documentation built with Pandoc today builds from the same definition, and reports what PrintMark does not honor (the keys that only steer Pandoc or its templates, the template included, as information that never fails a strict build, and unknown keys as warnings). The test of the table of contents part is in a second test file. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Project/PandocImport.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Project/PandocImportTests.cs",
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
