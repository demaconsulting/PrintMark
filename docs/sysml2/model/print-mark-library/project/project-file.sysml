package PrintMarkLibrary_ProjectFile {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    enum def PartKind {
        doc /* The kind of a part of a document; the kind decides which keys of the part are valid. */
        enum Content;
        enum Cover;
        enum BackCover;
        enum Toc;
        enum ListOfFigures;
        enum ListOfTables;
        enum Signatories;
        enum Revisions;
    }

    enum def PartStart {
        doc /* Where a part may start. */
        enum Any;
        enum Next;
        enum Recto;
        enum Verso;
    }

    enum def PageNumberStyle {
        doc /* The numbering style of a page run. */
        enum Arabic;
        enum LowerRoman;
        enum UpperRoman;
        enum LowerAlpha;
        enum UpperAlpha;
    }

    attribute def PartSpec {
        doc /* One part of a document: its kind, templates, start rule, page run, files, and the settings of the generated kinds (a revisions part may say show-empty: false to be left out when the document has no revisions). */
        attribute id : String;
        attribute kind : PartKind;
        attribute template : String [0..1];
        attribute firstTemplate : String [0..1];
        attribute start : PartStart;
        attribute run : String;
        attribute restart : Boolean;
        attribute sources : String [0..*];
        attribute eachFile : Boolean;
        attribute numbered : Boolean;
        // Whether the headings of a content part are appendices (appendix: true), lettered A, B, C
        attribute appendix : Boolean;
        attribute title : String [0..1];
        attribute depth : Integer [0..1];
        attribute groups : String [0..*];
        attribute anchors : Boolean [0..1];
        attribute signatureFields : Boolean [0..1];
        // Whether a revisions part is kept when the document has no revisions (show-empty; false leaves the part out)
        attribute showEmpty : Boolean;
    }

    attribute def RunSpec {
        doc /* A page run: pages that are numbered together, with a style, a first number, whether inserted blank pages count, and an optional prefix. */
        attribute style : PageNumberStyle;
        attribute start : Integer;
        attribute countsBlankPages : Boolean;
        attribute prefix : String [0..1];
    }

    attribute def AttachmentEntry {
        doc /* One extra file of the attachments key: a path, and optionally a name (a relative name, checked when the project file is read), a description, a media type, and a relationship. */
        attribute path : String;
        attribute name : String [0..1];
        attribute description : String [0..1];
        attribute mediaType : String [0..1];
        attribute relationship : String [0..1];
    }

    attribute def AttachmentSpec {
        doc /* The attachments key of a project: whether the sources and the project files are embedded, the relationship, and the extra files. */
        attribute sources : Boolean;
        attribute projectFiles : Boolean;
        attribute files : AttachmentEntry [0..*];
        attribute relationship : String;
    }

    attribute def AttachmentFile {
        doc /* A file that was read to be embedded in the PDF file: its name (relative to the folder of the project file, or to the common folder of the inputs when there is no project file), bytes, media type, description, and relationship. */
        attribute name : String;
        attribute mediaType : String;
        attribute description : String [0..1];
        attribute relationship : String;
    }

    attribute def ProjectFileModel {
        doc /* The contents of a native project file with every path resolved: the one model that the loader works from. */
        attribute path : String;
        attribute folder : String;
        attribute output : String [0..1];
        attribute language : String [0..1];
        attribute metadataFiles : String [0..*];
        attribute themeFiles : String [0..*];
        attribute resourcePath : String [0..*];
        attribute numberHeadings : Boolean;
        attribute headingDepth : Integer [0..1];
        attribute firstPageSide : String [0..1];
        attribute strict : Boolean;
        attribute hasPageRuns : Boolean;
        attribute tocDepth : Integer [0..1];
        attribute tocTitle : String [0..1];
        attribute linkBaseUrl : String [0..1];
        attribute linkRootFolder : String;
        attribute pandocInputFiles : String [0..*];
        attribute pandocHintFolder : String [0..1];
        attribute pdfA : String [0..1];
        attribute parts : PartSpec [0..*];
        attribute runs : RunSpec [0..*];
        attribute attachments : AttachmentSpec [0..1];
    }

    part def ProjectFile {
        doc /* Binds a native project file to the model of the project (parts, page runs, heading numbers and depth, table of contents defaults, link base address, PDF/A level, and attachments with their names checked), resolves the paths in it, and reports what is wrong or unknown; a project without usable content, an empty part identifier, and an unsafe attachment name are errors. In frame mode (the x-printmark key of a Pandoc defaults file) the text ${input-files} is a valid file entry and a map without files and parts has one body part; elsewhere the token is an error. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/Project/ProjectFile.cs",
                "src/DemaConsulting.PrintMark/Project/DocumentSpec.cs",
                "src/DemaConsulting.PrintMark/Project/AttachmentFile.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Project/ProjectFileTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Project/ProjectFileAppendixTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Project/PandocFrameTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Project/TocPartTests.cs");
            designFiles = ("docs/design/print-mark-library/project/project-file.md");
            verificationFiles = ("docs/verification/print-mark-library/project/project-file.md");
            requirementFiles = ("docs/reqstream/print-mark-library/project/project-file.yaml");
        }

        // The model is bound from the tree of the reader, the inline metadata is a metadata tree, a link base address is checked by the link targets, and the problems use the diagnostic types of the compiler
        dependency ProjectFile to PrintMarkLibrary_YamlReader::YamlReader;
        dependency ProjectFile to PrintMarkLibrary_DocumentMetadata::DocumentMetadata;
        dependency ProjectFile to PrintMarkLibrary_LinkTargets::LinkTargets;
        dependency ProjectFile to PrintMarkLibrary_Compiler::Compiler;

        // The relationship of an attachment is a type of the PDF library, and paths are normalized by the file scope package
        dependency ProjectFile to SharedPackages::PdfKit;
        dependency ProjectFile to SharedPackages::FileScope;
    }
}
