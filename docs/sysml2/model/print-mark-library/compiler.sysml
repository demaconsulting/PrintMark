package PrintMarkLibrary_Compiler {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    enum def PageSize {
        doc /* The paper sizes the library lays a document out on. */
        enum Letter;
        enum A4;
    }

    enum def PdfALevel {
        doc /* The PDF/A-3 conformance level that a compilation identifies the PDF file with. */
        enum None;
        enum A3a;
        enum A3b;
        enum A3u;
    }

    enum def AttachmentRelationship {
        doc /* How a file that is embedded in the PDF file relates to the document: the relationship of a PDF/A-3 associated file. */
        enum Unspecified;
        enum Source;
        enum Data;
        enum Alternative;
        enum Supplement;
    }

    enum def DiagnosticSeverity {
        doc /* How serious a diagnostic is, from least to most serious. */
        enum Info;
        enum Warning;
        enum Error;
    }

    attribute def MarkdownSource {
        doc /* A named piece of Markdown text that forms all or part of one document; the name is not empty and unique within one compilation, and is the location that the pictures of the text are looked for next to. */
        attribute name : String;
        attribute text : String;
    }

    attribute def ThemeSource {
        doc /* A theme given as text instead of as a theme file: the YAML of a theme file under a name that every diagnostic of the theme carries as its source; the base folder is the folder of the resolver that the fonts and images of the theme are looked for in (empty by default, the base folder of the scope), and the resolver of the theme is where its fonts, images, and templates are read when the theme brings its own (otherwise the content resolver of the compilation). A theme made from a file that the invoker chose (a host file) is read through a host scope, with the fonts and images of each of its files read only from the folder of that file. */
        attribute name : String;
        attribute text : String;
        attribute baseFolder : String;
        attribute resources : SharedPackages::FileScope [0..1];
    }

    attribute def AttachmentSource {
        doc /* A file that the host holds in memory and that is embedded in the PDF file as an associated file of PDF/A-3: a name that is not empty (as given, the source of the diagnostics about it), a private copy of the bytes (so that a change of the host's array has no effect and the value is safe to share between threads), a media type (absent by default: taken from the extension of the name), a description (absent by default), and a relationship (Supplement by default). The bytes are read when the value is made, from a stream or through a scope (which keeps the identity of the file for the read log), so that a compilation does no input or output and gives the same bytes for the same input. A name that is not a relative path of names, a media type that is not type/subtype, or a name that an earlier attachment has is reported by the compilation as PM0058 and the entry is left out. */
        attribute name : String;
        attribute content : String;
        attribute mediaType : String [0..1];
        attribute description : String [0..1];
        attribute relationship : AttachmentRelationship;
    }

    attribute def FontSource {
        doc /* A font that the host holds in memory and offers as a fallback font for the characters that no bundled font and no fallback font of the theme has: a name that is not empty (the source of the diagnostics about it), and a private copy of the bytes of the font file (so that a change of the host's array has no effect and the value is safe to share between threads). The bytes are read when the value is made, from a stream or through a scope of the host (which keeps the identity of the file for the read log), so that a compilation does no input or output and gives the same bytes for the same input. The content scope never reads a host font and no name selects it. A font that cannot be used (empty, a collection, damaged, a license that forbids embedding, over the size limit) is reported by the compilation as PM0018 and left out. */
        attribute name : String;
        attribute content : String;
    }

    attribute def ResourceLimits {
        doc /* The limits that apply to every resource read through the content resolver: the most bytes of one resource (16 MiB by default) and, when set, the most distinct resources of one compilation; a negative limit is refused when the compiler is created. */
        attribute maxBytes : Integer;
        attribute maxCount : Integer [0..1];
    }

    attribute def CompileOptions {
        doc /* The choices a caller makes when compiling; every one is optional and has a default (language en-US and compressed streams; the paper size, justification, heading numbers, PDF/A level, and attaching of the sources follow the theme or the project when not given; no content resolver; no themes given as text; installed fonts off). A language or keyword list that is set, also en-US or an empty list, takes the place of the project's value. */
        attribute title : String [0..1];
        attribute author : String [0..1];
        attribute 'subject' : String [0..1];
        attribute keywords : String [0..*];
        attribute language : String;
        attribute pageSize : PageSize [0..1];
        attribute justify : Boolean [0..1];
        attribute numberHeadings : Boolean [0..1];
        // The creation date as an ISO 8601 date and time; absent by default so that the output is reproducible
        attribute creationDate : String [0..1];
        // The modification date as an ISO 8601 date and time; absent by default, which writes the effective creation date
        attribute modificationDate : String [0..1];
        // The permanent part of the file identifier, exactly 32 hexadecimal digits; absent by default, which leaves both
        // parts to the PDF library (derived from the content); checked when a compiler is created
        attribute documentId : String [0..1];
        attribute compressStreams : Boolean;
        attribute pdfA : PdfALevel [0..1];
        attribute attachSources : Boolean [0..1];
        // Whether the fonts installed on the machine are the last resort for a character that no bundled and no theme font
        // has; off by default, so that the output does not depend on the machine; applies to sources and to a project alike
        // and is not a key of a project file
        attribute useSystemFonts : Boolean;
        // The base address that links to files outside the document are made absolute with; it must be an absolute
        // http or https address, which a compiler checks when it is created
        attribute linkBaseUrl : String [0..1];
        // The content resolver of FileScope (a scope, files held in memory, an overlay of the two, or a resolver of the
        // caller) through which the pictures named in the Markdown, the files that the pictures name, and the fonts and
        // images of themes are read; absent by default, so that a compilation reads no file and reports each file that the
        // document names as not found
        attribute resources : SharedPackages::FileScope [0..1];
        // The limits that apply to every resource read through the content resolver
        attribute resourceLimits : ResourceLimits [0..1];
        // The older scope for the pictures, superseded by the content resolver, which wins when both are set
        attribute imageScope : SharedPackages::FileScope [0..1];
        // The themes given as text for a compilation of Markdown sources, layered in list order above the built-in theme
        // and below the page size, justification, and heading number options; a project compilation does not use them
        attribute themes : ThemeSource [0..*];
        // The files held in memory that are embedded as associated files, in list order after the Markdown sources and the
        // files of the project; a non-empty list is embedded also when the sources are not; applies to a compilation of
        // sources and of a project alike; the first name wins and an entry that cannot be embedded is left out as PM0058
        attribute attachments : AttachmentSource [0..*];
        // The fonts held in memory that draw the characters that no bundled font and no fallback font of the theme has, in
        // list order after the fallback fonts of the theme and before the installed fonts; loaded once by the compiler;
        // applies to a compilation of sources and of a project alike; never read through the content resolver, and not a
        // family that a name selects; a font that cannot be used is left out as PM0018
        attribute fallbackFonts : FontSource [0..*];
        // The named facts that are written to the XMP packet of the file (and, when asked, to the information dictionary) as
        // custom properties, modeled as parallel name and value lists; a copy of the dictionary that was set, whose values are
        // literal (never expanded); the host wins over the custom-properties block of the content fact by fact, and a name
        // that is not valid still reserves the name; a null name or value is refused when the option is set
        attribute customProperty_name : String [0..*];
        attribute customProperty_value : String [0..*];
        // The namespace and the prefix of the custom properties in the XMP packet (absent: the block of the content, else the
        // default namespace of PrintMark and the prefix printmark), and whether the facts are also copied to the information
        // dictionary (absent: the info key of the block, off by default)
        attribute customPropertyNamespace : String [0..1];
        attribute customPropertyPrefix : String [0..1];
        attribute customPropertiesInInfo : Boolean [0..1];
        // The severities that replace the severity of the diagnostics of the named codes, modeled as parallel code and
        // severity lists; the top layer of the severity overrides (above the severity key of the project file and the
        // overrides of the project); it beats strict mode for its codes in both directions, also below what the stage
        // or strict mode gives, because it is the host's choice (the project file may only raise), and is also applied
        // to the diagnostics of loading; a
        // code that the catalog does not define is refused when a compiler is created
        attribute severityOverride_code : String [0..*];
        attribute severityOverride_severity : DiagnosticSeverity [0..*];
        // The log that receives the identity of every file that the compilation reads (includes, pictures, diagram data,
        // fonts, and the sources of a file overload), so that a host can refuse to replace one of them; absent by default
        attribute readLog : FileReadLog [0..1];
    }

    attribute def FileReadLog {
        doc /* The set of the files that a load and a compilation read, kept by file identity (so that a link, a hard link, or a letter-case variant of a file is that file): files read through a scope are added as they are read, files read through a resolver are recorded by a watching decorator, and a host asks whether the existing file at an output path is one of them before it replaces the path. Thread-safe. */
        attribute identities : String [0..*];
    }

    attribute def ProjectOverrides {
        doc /* Values that override what a project file says, each of which counts only when given: the settings of the command line. The metadata values are a dictionary, modeled as parallel key and value lists, applied in order; a key with a list index sets, appends, or creates a list item (a number that names a key of an existing map is that key), and any other index is reported as PM0037 and ignored. */
        attribute title : String [0..1];
        attribute author : String [0..1];
        attribute meta_key : String [0..*];
        attribute meta_value : String [0..*];
        attribute strict : Boolean [0..1];
        // The severities that replace the severity of the diagnostics of the named codes, modeled as parallel code and
        // severity lists; above the severity key of the project file, which is content and can only raise a code, never
        // lower it below the level that the stage gives it, with or without strict mode (an
        // entry that was refused is reported as PM0057); an error of loading is never lowered, and a load
        // warning raised to an error means that the project is not compiled; checked when a project is loaded
        attribute severityOverride_code : String [0..*];
        attribute severityOverride_severity : DiagnosticSeverity [0..*];
        attribute output : String [0..1];
        // The folder of the output file; the file name is made from the output template of the project, which must have one; not with output
        attribute outputDirectory : String [0..1];
        attribute themeFiles : String [0..*];
        // The themes given as text for a project, layered after the theme files; in-memory themes are not attached
        attribute themes : ThemeSource [0..*];
        // The log that receives the identity of every file that loading the project reads (the project, the projects it
        // imports, the Markdown, metadata, theme, and attachment files, the fonts and images of the themes); absent by
        // default, so that the project keeps a log of its own
        attribute readLog : FileReadLog [0..1];
    }

    attribute def PrintMarkProject {
        doc /* A loaded project: the input files, the layered metadata, the resolved output path, and the diagnostics of loading; a project with errors cannot be compiled. */
        attribute inputFiles : String [0..*];
        attribute resolvedOutputPath : String [0..1];
        attribute hasErrors : Boolean;
        attribute diagnostics : Diagnostic [0..*];
    }

    attribute def Diagnostic {
        doc /* One problem or note reported while compiling, with a stable code of the form PM and four digits; the source (never empty) and the line (at least 1) are optional. The invariants are enforced when a diagnostic is created or changed. */
        attribute severity : DiagnosticSeverity;
        attribute code : String;
        attribute 'message' : String;
        attribute source : String [0..1];
        attribute line : Integer [0..1];
    }

    attribute def DiagnosticInfo {
        doc /* The description of one diagnostic code, listed by the public DiagnosticCatalog (an immutable list with one entry for each constant of the public DiagnosticCodes, retired codes included, in ordinal order; a lookup by code never throws). A code is never renumbered, never reused for another kind of problem, and never removed; a retired code stays defined and marked obsolete. */
        attribute code : String;
        // The name of the constant of DiagnosticCodes that holds the code
        attribute 'name' : String;
        attribute defaultSeverity : DiagnosticSeverity;
        // True when a warning of the code is an error in strict mode
        attribute escalatesInStrict : Boolean;
        // One line of at most 100 characters
        attribute summary : String;
        attribute isRetired : Boolean;
    }

    enum def CompilePhase {
        doc /* The phase of a compilation that a progress report is about, in the order in which a compilation reports them: parsing once, the layout of each part, the pagination of each page (both repeat when the layout runs again), the rendering of each page, the checking of the finished file once, and the writing once (only by the overloads that write a file or a stream). */
        enum Parsing;
        enum Layout;
        enum Pagination;
        enum Rendering;
        enum Checking;
        enum Writing;
    }

    attribute def CompileProgress {
        doc /* One report of the progress of a compilation, made synchronously on the thread that compiles, at the boundary that it describes, to the callback that the host passes to the call: the phase, and the identifier, number, and count of the part and the number and count of the pages that it is about. A field that does not apply is 0 (no identifier), and a count that is not known yet is 0. */
        attribute phase : CompilePhase;
        attribute partId : String [0..1];
        attribute partNumber : Integer;
        attribute partCount : Integer;
        attribute pageNumber : Integer;
        attribute pageCount : Integer;
    }

    attribute def CompileResult {
        doc /* What a compilation reports besides the PDF file: the diagnostics in the order of the stages and the number of pages (at least 1). */
        attribute diagnostics : Diagnostic [0..*];
        attribute pageCount : Integer;
        // True when no diagnostic has the severity Error
        attribute success : Boolean;
    }

    part def Compiler {
        doc /* The public entry point of the library: validates sources and options, compiles Markdown sources or a loaded project through the stages of the pipeline, combines the options with the settings of the project, turns TeX math off (the dollar signs stay text, in every place, and nothing is reported) when the metadata key canvasnet-math says false, gives the bookmarks and the title of the document the TeX source of math as typed without a diagnostic, identifies the file as PDF/A and embeds attachments when asked, writes the custom properties (the custom-properties block of the metadata and the named facts of the host, merged by the DocumentMetadata unit with the host winning) with the rest of the metadata, collects the diagnostics, checks the finished file for accessibility and PDF/A problems (a finding about a table names the source file and line of the table when the finding can be assigned to it unambiguously), and delivers the PDF file. The public supporting types (MarkdownSource, ThemeSource, AttachmentSource, AttachmentRelationship, FontSource, CompileOptions, CompileResult, CompilePhase, CompileProgress, Diagnostic, DiagnosticSeverity, DiagnosticInfo, DiagnosticCatalog, DiagnosticCodes, PageSize, PdfALevel, PrintMarkProject, ProjectOverrides, FileReadLog), the stable diagnostic codes (public constants that are never renumbered, reused, or removed, described one by one in the catalog; among them PM0045 for TeX math that is shown as its source, an error in strict mode, and PM0046 for an installed font that was used, a note, and PM0052 for a weight or slant that a style of the theme asks for and a font family has no face of, naming the style, an error in strict mode, never reported for the text of a picture, and PM0053 for a fenced code block that includes a file and cannot be shown as asked, an error in strict mode, and PM0055 for a text input that is not valid UTF-8 (invalid bytes, a NUL or control character, mixed encodings), an error in strict mode, and PM0056 for a UTF-16 or UTF-32 file with a byte order mark that was converted, a note, and PM0057 for an entry of the severity key of a project file that asked to lower a code below the level that it has (or an error of loading), which was refused, a note that strict mode never escalates, and PM0058 for an entry of the attachments of the host that cannot be embedded (a bad name or media type, or a name that is already used), which is left out, an error by default, and PM0059 for a custom property or a setting of the custom-properties block that is not valid (a name, a value, a template, the namespace, the prefix, the info key, or the count), whose fact is left out, an error by default, and PM0060 for a custom property that cannot be copied to the information dictionary (a standard key, or PDF/A-4), a warning that strict mode makes an error), and the generation of the revision history and signatories parts (a revisions part whose project entry says show-empty: false is left out of the document when there are no revisions) are part of this unit. The source of a code, text, or picture file of a project carries its listing or figure (not public), the files of fenced includes are read through the content resolver with the resource limits of the options, and the sources that are embedded with the attachments are the text of the Markdown, code, and text files and never a picture. Every text input (Markdown, front matter, metadata, project, and theme files, the files of includes, and the code and text files of a project) is decoded by the one TextDecoder, which reads UTF-8 with or without a byte order mark, converts UTF-16 and UTF-32 with a byte order mark, and reports the line and byte offset of the first byte that is invalid, a NUL or control character, or part of a mixed encoding, with a hint; a build-time list of banned calls keeps any read site from bypassing it, and the factories of the sources keep the finding for the compilation to report. The Compile overloads take an optional progress callback and a cancellation token (the loading of a project takes the token): a token that is cancelled before the call or while it runs ends the call with an OperationCanceledException (never a diagnostic) at the next boundary of a part, a page, a block, a file, or a picture, a callback that cancels takes effect at its own boundary when it is a synchronous IProgress implementation (a Progress of T posts its handler to the context that it captured, so its cancellation is cooperative, is seen at a later boundary, and after the writing report may be too late to stop the write), and a cancelled compilation writes nothing (no stream byte, no file, no temporary file, an existing file untouched; the last check is made when the writing is reported, and a write that has started is not interrupted). */

        attribute options : CompileOptions;

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/PrintMarkCompiler.cs",
                "src/DemaConsulting.PrintMark/CompileOptions.cs",
                "src/DemaConsulting.PrintMark/CompileResult.cs",
                "src/DemaConsulting.PrintMark/MarkdownSource.cs",
                "src/DemaConsulting.PrintMark/SourceContent.cs",
                "src/DemaConsulting.PrintMark/ThemeSource.cs",
                "src/DemaConsulting.PrintMark/AttachmentSource.cs",
                "src/DemaConsulting.PrintMark/AttachmentRelationship.cs",
                "src/DemaConsulting.PrintMark/FontSource.cs",
                "src/DemaConsulting.PrintMark/PageSize.cs",
                "src/DemaConsulting.PrintMark/Diagnostic.cs",
                "src/DemaConsulting.PrintMark/DiagnosticSeverity.cs",
                "src/DemaConsulting.PrintMark/DiagnosticCodes.cs",
                "src/DemaConsulting.PrintMark/DiagnosticInfo.cs",
                "src/DemaConsulting.PrintMark/DiagnosticCatalog.cs",
                "src/DemaConsulting.PrintMark/SeverityPolicy.cs",
                "src/DemaConsulting.PrintMark/TextDecoder.cs",
                "src/DemaConsulting.PrintMark/PdfALevel.cs",
                "src/DemaConsulting.PrintMark/PrintMarkProject.cs",
                "src/DemaConsulting.PrintMark/ProjectOverrides.cs",
                "src/DemaConsulting.PrintMark/FileReadLog.cs",
                "src/DemaConsulting.PrintMark/GeneratedParts.cs",
                "src/DemaConsulting.PrintMark/CompilePhase.cs",
                "src/DemaConsulting.PrintMark/CompileProgress.cs",
                "src/DemaConsulting.PrintMark/CompileControl.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerTests.cs",
                "test/DemaConsulting.PrintMark.Tests/FileReadLogTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerReadLogTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerTypedSourcesTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerThemeTests.cs",
                "test/DemaConsulting.PrintMark.Tests/ApiExampleTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerProjectTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerPdfPropertiesTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/FieldTemplateLocationTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerFileAccessTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerVectorScopeTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerAccessibilityTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerResourcesTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerFormatTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerPictureOptionsTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerMathTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerMathContextTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerSystemFontTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerThemeFallbackFontTests.cs",
                "test/DemaConsulting.PrintMark.Tests/AttachmentSourceTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerAttachmentTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerCustomPropertiesTests.cs",
                "test/DemaConsulting.PrintMark.Tests/FontSourceTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerHostFallbackFontTests.cs",
                "test/DemaConsulting.PrintMark.Tests/CompileControlTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerCancellationTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerBinaryCompatibilityTests.cs",
                "test/DemaConsulting.PrintMark.Tests/DiagnosticCatalogTests.cs",
                "test/DemaConsulting.PrintMark.Tests/SeverityPolicyTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerSeverityTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerDeterminismTests.cs",
                "test/DemaConsulting.PrintMark.Tests/TextDecoderTests.cs",
                "test/DemaConsulting.PrintMark.Tests/PrintMarkCompilerTextEncodingTests.cs",
                "test/DemaConsulting.PrintMark.Tests/CancellationTestSupport.cs",
                "test/DemaConsulting.PrintMark.Tests/Rendering/PdfAAttachmentTests.cs");
            designFiles = ("docs/design/print-mark-library/compiler.md");
            verificationFiles = ("docs/verification/print-mark-library/compiler.md");
            requirementFiles = ("docs/reqstream/print-mark-library/compiler.yaml");
        }

        // The compiler drives the stages in order: load the project, parse, theme, layout, render; the accessibility and
        // PDF/A checks of the finished file use PdfKit directly, and the files that it reads and writes (Markdown files and
        // the PDF file through the FileScope scope of the caller, and the pictures, the files that they name, and the
        // fonts and images of themes through the content resolver of the options) go through FileScope
        dependency Compiler to PrintMarkLibrary_ProjectLoader::ProjectLoader;
        dependency Compiler to PrintMarkLibrary_DocumentMetadata::DocumentMetadata;
        dependency Compiler to PrintMarkLibrary_YamlReader::YamlReader;
        dependency Compiler to PrintMarkLibrary_LinkTargets::LinkTargets;
        dependency Compiler to PrintMarkLibrary_ThemeLayers::ThemeLayers;
        dependency Compiler to PrintMarkLibrary_ThemeBinder::ThemeBinder;
        dependency Compiler to PrintMarkLibrary_ImageLibrary::ImageLibrary;
        dependency Compiler to PrintMarkLibrary_MarkdownParser::MarkdownParser;
        dependency Compiler to PrintMarkLibrary_DocumentModel::DocumentModel;
        dependency Compiler to PrintMarkLibrary_ThemingSubsystem::ThemingSubsystem;
        dependency Compiler to PrintMarkLibrary_LayoutSubsystem::LayoutSubsystem;
        dependency Compiler to PrintMarkLibrary_RenderingSubsystem::RenderingSubsystem;
        dependency Compiler to SharedPackages::PdfKit;
        dependency Compiler to SharedPackages::FileScope;
    }
}
