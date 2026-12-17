package OtsDependencies {
    private import SoftwareItemMetadata::*;

    doc /* Runtime off-the-shelf (OTS) items that ship with the PrintMark packages (the library and the tool). */

    part def Markdig {
        doc /* Runtime OTS: Markdig, the Markdown parser that turns Markdown text into a typed syntax tree. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/markdig.md");
            verificationFiles = ("docs/verification/ots/markdig.md");
            requirementFiles = ("docs/reqstream/ots/markdig.yaml");
        }
    }

    part def YamlDotNet {
        doc /* Runtime OTS: YamlDotNet, the YAML library whose pull parser the project reader builds its tree from. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/yaml-dot-net.md");
            verificationFiles = ("docs/verification/ots/yaml-dot-net.md");
            requirementFiles = ("docs/reqstream/ots/yaml-dot-net.yaml");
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

    part def HelpCards {
        doc /* Runtime OTS: DemaConsulting.HelpCards, which serves the help cards of the library and the help command of the tool from the help cards embedded in their assemblies. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/help-cards.md");
            verificationFiles = ("docs/verification/ots/help-cards.md");
            requirementFiles = ("docs/reqstream/ots/help-cards.yaml");
        }
    }

    part def TestResults {
        doc /* Runtime OTS: DemaConsulting.TestResults, which writes the self-validation results of the tool as TRX or JUnit XML. */

        metadata info : SoftwareInfo {
            designFiles = ("docs/design/ots/test-results.md");
            verificationFiles = ("docs/verification/ots/test-results.md");
            requirementFiles = ("docs/reqstream/ots/test-results.yaml");
        }
    }
}
