package OtsDependencies {
    private import SoftwareItemMetadata::*;

    doc /* Runtime off-the-shelf (OTS) items that ship with PrintMarkLibrary. */

    part def Markdig {
        doc /* Runtime OTS: Markdig, the Markdown parser that turns Markdown text into a typed syntax tree. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/markdig.md");
            verificationFiles = ("docs/verification/ots/markdig.md");
            requirementFiles = ("docs/reqstream/ots/markdig.yaml");
        }
    }

    part def LiberationFonts {
        doc /* Runtime OTS: the Liberation Fonts (Sans, Serif, and Mono in four styles), bundled unmodified and embedded in the compiled documents. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/liberation-fonts.md");
            verificationFiles = ("docs/verification/ots/liberation-fonts.md");
            requirementFiles = ("docs/reqstream/ots/liberation-fonts.yaml");
        }
    }
}
