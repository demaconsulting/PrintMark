// Views rendered into docs/design/generated/ for the Design document.
// Per SysML2Tools syntax, 'expose' is only valid inside a named 'view' usage
// (not a 'view def' definition), and it - not 'render' - is what scopes the
// rendered diagram content.
package PrintMarkDesignViews {
    private import StandardViewDefinitions::*;
    private import PrintMarkLibrary::*;
    private import PrintMarkTool::*;

    view SoftwareStructureView : InterconnectionView {
        expose PrintMarkLibrary::PrintMarkLibrarySystem;
        expose PrintMarkTool::PrintMarkToolSystem;
        filter not (@SysML::Documentation);
    }

    view PrintMarkLibraryView : InterconnectionView {
        expose PrintMarkLibrarySystem;
    }

    view ThemingView : InterconnectionView {
        expose ThemingSubsystem;
    }

    view ProjectView : InterconnectionView {
        expose ProjectSubsystem;
    }

    view NavigationView {
        expose NavigationSubsystem;
    }

    view LayoutView : InterconnectionView {
        expose LayoutSubsystem;
    }

    view RenderingView {
        expose RenderingSubsystem;
    }

    view RenderingDependenciesView {
        doc /* The dependencies between the units of the Rendering subsystem (the PDF renderer, the structure tagger, and the vector painter) and the layout units and the Shared Package that they use. */
        expose PrintMarkLibrary_PdfRenderer::PdfRenderer;
        expose PrintMarkLibrary_StructureTagger::StructureTagger;
        expose PrintMarkLibrary_VectorPainter::VectorPainter;
        expose PrintMarkLibrary_PageLayout::PageLayout;
        expose PrintMarkLibrary_FontLibrary::FontLibrary;
        expose PrintMarkLibrary_Theme::Theme;
        expose PrintMarkLibrary_ProjectFile::ProjectFile;
        expose SharedPackages::PdfKit;
    }

    view LayoutTextDependenciesView {
        doc /* The dependencies of the text units of the Layout subsystem (fonts, line breaking, the block layouter and its table, picture, equation, and signatory helpers, and the SVG translator that the picture and equation helpers use) and of the runtime OTS and Shared Packages that the font library uses. The Theme, DocumentModel, and Compiler units, which most units depend on, are left out. */
        expose PrintMarkLibrary_FontLibrary::FontLibrary;
        expose PrintMarkLibrary_LineBreaker::LineBreaker;
        expose PrintMarkLibrary_BlockLayouter::BlockLayouter;
        expose PrintMarkLibrary_TableLayouter::TableLayouter;
        expose PrintMarkLibrary_ImageLibrary::ImageLibrary;
        expose PrintMarkLibrary_MathRenderer::MathRenderer;
        expose PrintMarkLibrary_SvgTranslator::SvgTranslator;
        expose PrintMarkLibrary_SignatoryModel::SignatoryModel;
        expose SharedPackages::Fonts;
        expose SharedPackages::PdfKit;
        expose SharedPackages::FileScope;
    }

    view LayoutPageDependenciesView {
        doc /* The dependencies of the page units of the Layout subsystem: pagination, page numbering, layers, box arithmetic, and the layout types, with the block layouter and the font library they use. The Theme, DocumentModel, Compiler, and Project units are left out. */
        expose PrintMarkLibrary_Paginator::Paginator;
        expose PrintMarkLibrary_PageNumbering::PageNumbering;
        expose PrintMarkLibrary_PageLayerPainter::PageLayerPainter;
        expose PrintMarkLibrary_BoxMath::BoxMath;
        expose PrintMarkLibrary_PageLayout::PageLayout;
        expose PrintMarkLibrary_BlockLayouter::BlockLayouter;
        expose PrintMarkLibrary_FontLibrary::FontLibrary;
    }

    view PrintMarkToolView : InterconnectionView {
        expose PrintMarkToolSystem;
    }

    view CliView {
        expose CliSubsystem;
    }

    view SelfTestView {
        expose SelfTestSubsystem;
    }

    view CliDependenciesView {
        doc /* The dependencies of the units of the Cli subsystem, the Program that dispatches to them, and the units that they use. */
        expose PrintMarkTool_Program::Program;
        expose PrintMarkTool_Context::Context;
        expose PrintMarkTool_HelpCommand::HelpCommand;
        expose PrintMarkTool_CompileCommand::CompileCommand;
        expose SharedPackages::FileScope;
        expose PrintMarkLibrary_Compiler::Compiler;
        expose OtsDependencies::HelpCards;
    }

    view ToolchainView : InterconnectionView {
        expose OtsTools::Toolchain;
        filter not (@SysML::Documentation);
    }
}
