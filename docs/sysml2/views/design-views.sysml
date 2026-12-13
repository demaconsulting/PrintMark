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

    view ToolchainView : InterconnectionView {
        expose OtsTools::Toolchain;
        filter not (@SysML::Documentation);
    }
}
