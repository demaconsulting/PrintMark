package PrintMarkLibrary_LinkTargets {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    part def LinkTargets {
        doc /* Knows which files make up the document, so that a link from one of them to another can become a jump inside the PDF file: finds an input by its real path or normalized name, makes the web address of a file outside the document by resolving its path against the base address as a relative reference (so ../ steps up from the base, and no file is opened), and carries the base address, root folder, and strict-mode setting that decide what a link to a missing target does. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Navigation/LinkTargets.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Navigation/LinkTargetsTests.cs");
            designFiles = ("docs/design/print-mark-library/navigation/link-targets.md");
            verificationFiles = ("docs/verification/print-mark-library/navigation/link-targets.md");
            requirementFiles = ("docs/reqstream/print-mark-library/navigation/link-targets.yaml");
        }

        // The base address for links to files outside the document; absent for none
        attribute baseUrl : String [0..1];
        // The folder that the paths appended to the base address are relative to; empty for the base folder of the scope
        attribute rootFolder : String;
        // Whether a link whose target is missing is an error instead of a warning
        attribute strict : Boolean;

        // The names of the inputs are the sources of the compiler, and paths are compared by their real path through the
        // file scope
        dependency LinkTargets to PrintMarkLibrary_Compiler::Compiler;
        dependency LinkTargets to SharedPackages::FileScope;
    }
}
