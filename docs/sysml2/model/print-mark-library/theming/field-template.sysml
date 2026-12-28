package PrintMarkLibrary_FieldTemplate {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    attribute def FieldContext {
        doc /* The values a field template is expanded against: the metadata, the fields of the current part, and whether a missing field is a warning; a derived context supplies the fields that are only known while pages are laid out. */
        // The fields of the current part by name without the prefix part and a dot
        attribute partFields : String [0..*];
        attribute strict : Boolean;
        // The file and line of the metadata of the document, where a report of a missing field is located when no existing key lies above the field (an existing key keeps the file and line it was written at, per key)
        attribute metadataPlace : String [0..1];
        // The names of the fields that have no value, which a caller that must not go on with one (the output path) reads
        attribute missingFields : String [0..*];
        // The files and lines of the theme templates, so that a report can name the template
        attribute templateOrigins : String [0..*];
    }

    part def FieldTemplate {
        doc /* Expands text that contains fields in braces, such as {title}, {docnumber}, {version}, {date}, {page}, {pages}, {section}, or any metadata key, with paths, wildcards, defaults, and literal braces; decides conditional groups (a group of text and fields that is left out with its literal text when every field in it is empty); turns the line breaks of a value (break tags and line endings) into line feeds; lists the fields of a template without values; for a caller that opts in (the rows of a stacked signatory block) reads a width after the colon of a field name (such as {group:60pt}) and ignores it when it expands or decides a group; reports missing fields and malformed text as diagnostics. */

        attribute context : FieldContext;

        metadata info : SoftwareInfo {
            sourceFiles = ("src/DemaConsulting.PrintMark/Theming/FieldTemplate.cs");
            testFiles = (
                "test/DemaConsulting.PrintMark.Tests/Theming/FieldTemplateTests.cs",
                "test/DemaConsulting.PrintMark.Tests/Theming/FieldTemplateLocationTests.cs");
            designFiles = ("docs/design/print-mark-library/theming/field-template.md");
            verificationFiles = ("docs/verification/print-mark-library/theming/field-template.md");
            requirementFiles = ("docs/reqstream/print-mark-library/theming/field-template.yaml");
        }

        // The values come from the metadata tree of the document, and the problems found are reported with the
        // diagnostic type and codes of the compiler
        dependency FieldTemplate to PrintMarkLibrary_DocumentMetadata::DocumentMetadata;
        dependency FieldTemplate to PrintMarkLibrary_Compiler::Compiler;
    }
}
