package PrintMarkLibrary_YamlReader {
    private import SoftwareItemMetadata::*;
    private import ScalarValues::*;

    attribute def YamlNode {
        doc /* A node of the tree that the reader builds, with the place in the file where it starts. */
        attribute source : String;
        attribute line : Integer;
        attribute column : Integer;
    }

    attribute def YamlScalar :> YamlNode {
        doc /* A scalar text with the knowledge of whether it was written plain (without quotes); the plain word none means deliberately empty, and only a plain scalar has numeric or truth meaning when a binder reads it. */
        attribute value : String;
        attribute isPlain : Boolean;
    }

    attribute def YamlSequence :> YamlNode {
        doc /* A list of nodes. */
        attribute items : YamlNode [0..*];
    }

    attribute def YamlMap :> YamlNode {
        doc /* A map whose keys are unique text, kept in the order written. */
        attribute entries : YamlNode [0..*];
    }

    part def YamlReader {
        doc /* Reads the strict YAML 1.2 (Core schema) of project, metadata, and front matter files into a tree with positions, rejects everything that could make a value mean something other than what it shows (tags, merge keys, null values and keys, duplicate keys, a second document) or exhaust the process (text over 1,048,576 characters, nesting over 32 levels, more than 50,000 nodes; each limit inclusive), and gives typed access to the tree with diagnostics. */

        metadata info : SoftwareInfo {
            sourceFiles = (
                "src/DemaConsulting.PrintMark/Project/YamlReader.cs",
                "src/DemaConsulting.PrintMark/Project/YamlNode.cs",
                "src/DemaConsulting.PrintMark/Project/YamlBinder.cs");
            testFiles = ("test/DemaConsulting.PrintMark.Tests/Project/YamlReaderTests.cs");
            designFiles = ("docs/design/print-mark-library/project/yaml-reader.md");
            verificationFiles = ("docs/verification/print-mark-library/project/yaml-reader.md");
            requirementFiles = ("docs/reqstream/print-mark-library/project/yaml-reader.yaml");
        }

        // The reader builds its tree from the model that the serializer of the YAML library gives and reports with the diagnostic types of the compiler
        dependency YamlReader to OtsDependencies::SharpYaml;
        dependency YamlReader to PrintMarkLibrary_Compiler::Compiler;
    }
}
