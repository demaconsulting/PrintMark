package PrintMarkLibrary_SignatoryModel {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    attribute def Signer {
        doc /* One person who signs: the group, the number in the document, the place in the group, and the values the metadata gives for the person. */
        attribute group : String;
        attribute number : Integer;
        attribute index : Integer;
        // The heading of the group, the value of the row field group
        attribute groupHeading : String;
        attribute fields_key : String [0..*];
        attribute fields_value : String [0..*];
    }

    attribute def SignerGroup {
        doc /* A group of signers with the definition of the group in the theme: its identifier, the metadata key of its list, its heading, the text for an empty group, and whether it is shown when empty. */
        attribute groupId : String;
        attribute metadataKey : String;
        attribute heading : String;
        attribute emptyText : String;
        attribute showEmpty : Boolean;
        attribute signers : Signer [0..*];
    }

    part def SignatoryModel {
        doc /* Reads the signers of a document from its metadata into the groups of the theme, numbers them once over all groups, selects groups for a surface, expands the anchor and field name patterns of a signer, gives the built-in row fields group (the heading), index, and n of a signer (a key of the signer wins), and lists the keys that signers have. */

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Layout/SignatoryModel.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Layout/SignatoryModelTests.cs");
            designFiles = ("docs/design/print-mark-library/layout/signatory-model.md");
            verificationFiles = ("docs/verification/print-mark-library/layout/signatory-model.md");
            requirementFiles = ("docs/reqstream/print-mark-library/layout/signatory-model.yaml");
        }

        // The groups come from the signatory style of the theme, the signers from the metadata tree, and the warnings
        // for unusable entries use the diagnostics of the compiler
        dependency SignatoryModel to PrintMarkLibrary_Theme::Theme;
        dependency SignatoryModel to PrintMarkLibrary_DocumentMetadata::DocumentMetadata;
        dependency SignatoryModel to PrintMarkLibrary_Compiler::Compiler;
    }
}
