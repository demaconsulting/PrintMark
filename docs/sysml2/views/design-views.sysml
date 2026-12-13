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

    view PrintMarkLibraryView {
        expose PrintMarkLibrarySystem;
    }

    view ThemingView {
        expose ThemingSubsystem;
    }

    view LayoutView {
        expose LayoutSubsystem;
    }

    view RenderingView {
        expose RenderingSubsystem;
    }

    view RenderingDependenciesView {
        doc /* The dependencies between the units of the Rendering subsystem and the layout units and the Shared Package that they use. */
        expose PrintMarkLibrary_PdfRenderer::PdfRenderer;
        expose PrintMarkLibrary_StructureTagger::StructureTagger;
        expose PrintMarkLibrary_PageLayout::PageLayout;
        expose PrintMarkLibrary_FontLibrary::FontLibrary;
        expose PrintMarkLibrary_Theme::Theme;
        expose SharedPackages::PdfKit;
    }

    view LayoutDependenciesView {
        doc /* The dependencies between the units of the Layout subsystem and the runtime OTS and Shared Package that the font library uses. The Theme and DocumentModel units, which most units depend on, are left out. */
        expose PrintMarkLibrary_FontLibrary::FontLibrary;
        expose PrintMarkLibrary_LineBreaker::LineBreaker;
        expose PrintMarkLibrary_BlockLayouter::BlockLayouter;
        expose PrintMarkLibrary_Paginator::Paginator;
        expose PrintMarkLibrary_PageLayout::PageLayout;
        expose OtsDependencies::LiberationFonts;
        expose SharedPackages::PdfKit;
    }

    view PrintMarkToolView {
        expose PrintMarkToolSystem;
    }

    view CliView {
        expose CliSubsystem;
    }

    view SelfTestView {
        expose SelfTestSubsystem;
    }

    view UtilitiesView {
        expose UtilitiesSubsystem;
    }

    view CliDependenciesView {
        doc /* The dependencies of the units of the Cli subsystem, the Program that dispatches to them, and the units that they use. */
        expose PrintMarkTool_Program::Program;
        expose PrintMarkTool_Context::Context;
        expose PrintMarkTool_HelpCommand::HelpCommand;
        expose PrintMarkTool_CompileCommand::CompileCommand;
        expose PrintMarkTool_FileIdentity::FileIdentity;
        expose PrintMarkTool_PathHelpers::PathHelpers;
        expose PrintMarkLibrary_Compiler::Compiler;
        expose OtsDependencies::HelpCards;
    }

    view ToolchainView : InterconnectionView {
        expose OtsTools::Toolchain;
        filter not (@SysML::Documentation);
    }
}
