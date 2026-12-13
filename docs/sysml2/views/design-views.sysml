// Views rendered into docs/design/generated/ for the Design document.
// Per SysML2Tools syntax, 'expose' is only valid inside a named 'view' usage
// (not a 'view def' definition), and it - not 'render' - is what scopes the
// rendered diagram content.
package PrintMarkLibraryDesignViews {
    private import StandardViewDefinitions::*;
    private import PrintMarkLibrary::*;

    view SoftwareStructureView : InterconnectionView {
        expose PrintMarkLibrary::PrintMarkLibrarySystem;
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

    view ToolchainView : InterconnectionView {
        expose OtsTools::Toolchain;
        filter not (@SysML::Documentation);
    }
}
