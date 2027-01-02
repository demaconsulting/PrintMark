package PrintMarkLibrary_DocumentMetadata {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    attribute def MetaValue {
        doc /* A node of the metadata tree: a text, a list, or a map. Each node remembers the file and line where it was written (or the command-line option that gave it), and the place stays with the node when the levels of the metadata are layered. */
    }

    attribute def MetaScalar :> MetaValue {
        doc /* A text value, with the file in which it was written (none for the command line). */
        attribute text : String;
        attribute origin : String [0..1];
    }

    attribute def MetaList :> MetaValue {
        doc /* A list of values. */
        attribute items : MetaValue [0..*];
    }

    attribute def MetaMap :> MetaValue {
        doc /* A map of values; the root of the metadata is always a map. The map is modeled as parallel key and value lists, in the order the keys were first added; the order is a guarantee of the type, kept by an ordered collection and not by a hash table. */
        attribute entries_key : String [0..*];
        attribute entries_value : MetaValue [0..*];
    }

    attribute def PdfInfo {
        doc /* The PDF document information that the metadata maps to. */
        attribute title : String [0..1];
        attribute author : String [0..1];
        attribute 'subject' : String [0..1];
        attribute keywords : String [0..*];
        attribute language : String [0..1];
        // The title, author, subject, and keywords that the pdf-title, pdf-author, pdf-subject, and pdf-keywords templates expanded to
        attribute pdfTitle : String [0..1];
        attribute pdfAuthor : String [0..1];
        attribute pdfSubject : String [0..1];
        attribute pdfKeywords : String [0..*];
    }

    attribute def ResolvedProperties {
        doc /* The custom properties of a document after they were read, checked, and ordered: the namespace and the prefix that they are written under, the facts for the XMP packet (every one valid, in ordinal order of the name), and the copies for the information dictionary (a subset of the facts, in the same order). */
        attribute xmpNamespace : String;
        attribute xmpPrefix : String;
        attribute fact_name : String [0..*];
        attribute fact_value : String [0..*];
        attribute infoEntry_name : String [0..*];
        attribute infoEntry_value : String [0..*];
    }

    part def DocumentMetadata {
        doc /* Holds the metadata of a document as a tree read and set by dotted path, layers several trees with a fixed precedence, and maps the result to the PDF document information. Setting a value by a path with a list index sets an item of a list, appends an item at the index equal to the length, or creates a one-item list at index 0 where no key exists, and a number that names a key a map already has is just that map key; any other index is refused with a reason and the tree is unchanged. The metadata value types are part of this unit, and so is the reading of the custom properties: the custom-properties block (namespace, prefix, info, and the facts under values) and the facts of the host are checked (names as XML names without a colon of at most 127 UTF-8 bytes, values without control characters or lone surrogates and of at most 4,096 characters, a namespace that is an absolute URI and not managed by the PDF library, a prefix that is an XML name that does not start with xml and is not managed, at most 256 facts), the values of the content are expanded as field templates against the static metadata and the constants of the theme, the host wins fact by fact (a name of the host that is not valid still reserves the name), a namespace or prefix that is not usable gives no fact, and the facts are ordered by the ordinal order of the name. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/Project/DocumentMetadata.cs",
                "src/DemaConsulting.PrintMark/Project/DocumentProperties.cs",
                "src/DemaConsulting.PrintMark/MetaValue.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Project/DocumentMetadataTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Project/DocumentMetadataPdfPropertiesTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Project/DocumentPropertiesTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/FieldTemplateLocationTests.cs");
            designFiles = ("docs/design/print-mark-library/project/document-metadata.md");
            verificationFiles = ("docs/verification/print-mark-library/project/document-metadata.md");
            requirementFiles = ("docs/reqstream/print-mark-library/project/document-metadata.yaml");
        }

        // The metadata is converted from the tree of the reader, and the problems use the diagnostic types of the compiler
        dependency DocumentMetadata to PrintMarkLibrary_YamlReader::YamlReader;
        dependency DocumentMetadata to PrintMarkLibrary_Compiler::Compiler;
    }
}
