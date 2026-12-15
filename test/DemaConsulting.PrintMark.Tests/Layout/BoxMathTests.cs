using DemaConsulting.PrintMark.Layout;
using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the arithmetic of page layers: box resolution (edges, anchors, units, percentages, the content
///     reference) and the fit of an image in its box.
/// </summary>
public class BoxMathTests
{
    private static readonly Area Page = new(0, 0, 600, 800);

    private static readonly Area Content = new(100, 50, 400, 700);

    private static Length Pt(double value) => Length.Points(value);

    private static Length Pct(double value) => new(value, LengthUnit.Percent);

    /// <summary>
    ///     Proves that two edges per axis fix the box and that percentages are of the page along their own axis.
    /// </summary>
    [Fact]
    public void BoxMath_Edges_ResolveAgainstThePage()
    {
        // Arrange: left 10, right 10% of the width, top 20, height 25% of the height
        var box = new EdgeBox(BoxReference.Page, Pt(10), Pct(10), Pt(20), null, null, Pct(25));

        // Act
        var area = BoxMath.Resolve(box, Page, Content);

        // Assert
        Assert.Equal(new Area(10, 20, 530, 200), area);
    }

    /// <summary>
    ///     Proves that the content reference moves the box into the frame.
    /// </summary>
    [Fact]
    public void BoxMath_ContentReference_UsesTheFrame()
    {
        // Arrange
        var box = new EdgeBox(BoxReference.Content, Pt(0), Pt(0), null, Pt(0), null, Pt(100));

        // Act
        var area = BoxMath.Resolve(box, Page, Content);

        // Assert: full frame width, 100 high, standing on the bottom edge of the frame
        Assert.Equal(new Area(100, 650, 400, 100), area);
    }

    /// <summary>
    ///     Proves that a missing height is the automatic height when there is one, and what is left otherwise.
    /// </summary>
    [Fact]
    public void BoxMath_MissingSize_IsAutoOrWhatIsLeft()
    {
        // Arrange
        var box = new EdgeBox(BoxReference.Page, Pt(0), Pt(0), Pt(100), null, null, null);

        // Act
        var auto = BoxMath.Resolve(box, Page, Content, null, 42);
        var rest = BoxMath.Resolve(box, Page, Content);

        // Assert
        Assert.Equal(42, auto.Height);
        Assert.Equal(700, rest.Height);
    }

    /// <summary>
    ///     Proves that an anchored box is centered on its axis and that offsets move inward from the anchor.
    /// </summary>
    [Fact]
    public void BoxMath_Anchor_PlacesTheBoxInwardFromThePoint()
    {
        // Arrange
        var top = new AnchorBox(BoxReference.Page, Anchor.Top, Pt(0), Pct(22), Pct(70), null);
        var bottomRight = new AnchorBox(BoxReference.Page, Anchor.BottomRight, Pt(10), Pt(20), Pt(100), Pt(50));

        // Act
        var a = BoxMath.Resolve(top, Page, Content, null, 30);
        var b = BoxMath.Resolve(bottomRight, Page, Content);

        // Assert
        Assert.Equal(new Area(90, 176, 420, 30), a);
        Assert.Equal(new Area(490, 730, 100, 50), b);
    }

    /// <summary>
    ///     Proves that an anchor at the center places the box in the middle of the reference.
    /// </summary>
    [Fact]
    public void BoxMath_AnchorCenter_IsCentered()
    {
        // Arrange
        var box = new AnchorBox(BoxReference.Content, Anchor.Center, Pt(0), Pt(0), Pt(100), Pt(100));

        // Act
        var area = BoxMath.Resolve(box, Page, Content);

        // Assert
        Assert.Equal(new Area(250, 350, 100, 100), area);
    }

    /// <summary>
    ///     Proves that a negative size is never produced, on either axis, and that boxes whose edges leave nothing have no area.
    /// </summary>
    [Fact]
    public void BoxMath_NegativeRemainder_ClampsToZero()
    {
        // Arrange: the edges leave less than nothing, horizontally and vertically
        var wide = new EdgeBox(BoxReference.Page, Pt(400), Pt(400), null, null, null, null);
        var tall = new EdgeBox(BoxReference.Page, null, null, Pt(500), Pt(500), null, null);
        var both = new EdgeBox(BoxReference.Content, Pt(300), Pt(300), Pt(400), Pt(400), null, null);
        var negativeSize = new EdgeBox(BoxReference.Page, Pt(0), null, Pt(0), null, Pt(-50), Pt(-50));

        // Act
        var wideArea = BoxMath.Resolve(wide, Page, Content);
        var tallArea = BoxMath.Resolve(tall, Page, Content);
        var bothArea = BoxMath.Resolve(both, Page, Content);
        var negativeArea = BoxMath.Resolve(negativeSize, Page, Content);

        // Assert
        Assert.Equal(0, wideArea.Width);
        Assert.Equal(800, wideArea.Height);
        Assert.Equal(0, tallArea.Height);
        Assert.Equal(600, tallArea.Width);
        Assert.Equal((0.0, 0.0), (bothArea.Width, bothArea.Height));
        Assert.Equal((0.0, 0.0), (negativeArea.Width, negativeArea.Height));
    }

    /// <summary>
    ///     Proves that a negative offset (which would put the box outside its page or frame) counts as zero for edges and
    ///     for anchors, so that a box always lies inward of the edge or point it refers to.
    /// </summary>
    [Fact]
    public void BoxMath_NegativeOffsets_AreCountedAsZeroSoTheBoxStaysInside()
    {
        // Arrange
        var edges = new EdgeBox(BoxReference.Page, Pt(-30), null, Pt(-20), null, Pt(100), Pt(50));
        var rightEdge = new EdgeBox(BoxReference.Page, null, Pt(-30), null, Pt(-20), Pt(100), Pt(50));
        var anchored = new AnchorBox(BoxReference.Content, Anchor.BottomRight, Pt(-10), Pt(-10), Pt(100), Pt(50));
        var centered = new AnchorBox(BoxReference.Content, Anchor.Center, Pt(-10), Pt(-10), Pt(100), Pt(100));

        // Act
        var a = BoxMath.Resolve(edges, Page, Content);
        var b = BoxMath.Resolve(rightEdge, Page, Content);
        var c = BoxMath.Resolve(anchored, Page, Content);
        var d = BoxMath.Resolve(centered, Page, Content);

        // Assert: nothing leaves the page, the frame, or the reference it is placed in
        Assert.Equal(new Area(0, 0, 100, 50), a);
        Assert.Equal(new Area(500, 750, 100, 50), b);
        Assert.Equal(new Area(400, 700, 100, 50), c);
        Assert.Equal(new Area(250, 350, 100, 100), d);
    }

    /// <summary>
    ///     Proves that a length in em in a box is of the font size that the caller gives (the body text of the theme), not
    ///     of a fixed default, so that the same box scales with the text size.
    /// </summary>
    [Fact]
    public void BoxMath_EmLengths_UseTheFontSizeGiven()
    {
        // Arrange: 2em from the left, 3em wide
        var box = new EdgeBox(BoxReference.Page, new Length(2, LengthUnit.Em), null, Pt(0), null, new Length(3, LengthUnit.Em), Pt(10));

        // Act
        var small = BoxMath.Resolve(box, Page, Content, null, null, 10);
        var large = BoxMath.Resolve(box, Page, Content, null, null, 20);
        var byDefault = BoxMath.Resolve(box, Page, Content);

        // Assert
        Assert.Equal((20.0, 30.0), (small.X, small.Width));
        Assert.Equal((40.0, 60.0), (large.X, large.Width));
        Assert.Equal((2 * BoxMath.DefaultFontSize, 3 * BoxMath.DefaultFontSize), (byDefault.X, byDefault.Width));
    }

    /// <summary>
    ///     Proves the fit of an image: cover scales up to fill and overflows evenly (centered), contain scales down and
    ///     sits inside, stretch is the box.
    /// </summary>
    [Fact]
    public void BoxMath_FitImage_CoverContainStretch()
    {
        // Arrange: a wide image 200 x 100 in a square box 100 x 100 at (10, 20)
        var box = new Area(10, 20, 100, 100);

        // Act
        var cover = BoxMath.FitImage(box, 200, 100, ImageFit.Cover, 0.5, 0.5);
        var contain = BoxMath.FitImage(box, 200, 100, ImageFit.Contain, 0.5, 0.5);
        var stretch = BoxMath.FitImage(box, 200, 100, ImageFit.Stretch, 0.5, 0.5);

        // Assert
        Assert.Equal(new Area(-40, 20, 200, 100), cover);
        Assert.Equal(new Area(10, 45, 100, 50), contain);
        Assert.Equal(box, stretch);
    }

    /// <summary>
    ///     Proves that a picture that covers its box fills the box in both directions with the proportions kept: a wide
    ///     picture in a square box is as high as the box and wider than it, centered.
    /// </summary>
    [Fact]
    public void BoxMath_FitImage_Cover_FillsTheBoxKeepingProportions()
    {
        // Arrange: a wide image 200 x 100 in a square box 100 x 100 at (10, 20), and a tall one 100 x 200
        var box = new Area(10, 20, 100, 100);

        // Act
        var wide = BoxMath.FitImage(box, 200, 100, ImageFit.Cover, 0.5, 0.5);
        var tall = BoxMath.FitImage(box, 100, 200, ImageFit.Cover, 0.5, 0.5);

        // Assert
        Assert.Equal(new Area(-40, 20, 200, 100), wide);
        Assert.Equal(new Area(10, -30, 100, 200), tall);
        Assert.Equal(2.0, wide.Width / wide.Height, 6);
        Assert.Equal(0.5, tall.Width / tall.Height, 6);
    }

    /// <summary>
    ///     Proves that a picture that is contained in its box is all inside the box with the proportions kept, at the
    ///     largest size that fits.
    /// </summary>
    [Fact]
    public void BoxMath_FitImage_Contain_ShowsAllOfThePictureKeepingProportions()
    {
        // Arrange
        var box = new Area(10, 20, 100, 100);

        // Act
        var wide = BoxMath.FitImage(box, 200, 100, ImageFit.Contain, 0.5, 0.5);
        var tall = BoxMath.FitImage(box, 100, 200, ImageFit.Contain, 0.5, 0.5);

        // Assert
        Assert.Equal(new Area(10, 45, 100, 50), wide);
        Assert.Equal(new Area(35, 20, 50, 100), tall);
    }

    /// <summary>
    ///     Proves that a stretched picture is exactly the box, whatever its proportions, and so is a picture of no size.
    /// </summary>
    [Fact]
    public void BoxMath_FitImage_Stretch_IsTheBox()
    {
        // Arrange
        var box = new Area(10, 20, 100, 60);

        // Act / Assert
        Assert.Equal(box, BoxMath.FitImage(box, 200, 100, ImageFit.Stretch, 0.5, 0.5));
        Assert.Equal(box, BoxMath.FitImage(box, 30, 300, ImageFit.Stretch, 0, 1));
        Assert.Equal(box, BoxMath.FitImage(box, 0, 0, ImageFit.Cover, 0.5, 0.5));
    }

    /// <summary>
    ///     Proves that the focus chooses which part of an overflowing image stays visible.
    /// </summary>
    [Theory]
    [InlineData(0.0, 10)]
    [InlineData(1.0, -90)]
    [InlineData(-3.0, 10)]
    [InlineData(5.0, -90)]
    public void BoxMath_FitImage_CoverFocus(double focus, double expectedLeft)
    {
        // Arrange
        var box = new Area(10, 20, 100, 100);

        // Act
        var cover = BoxMath.FitImage(box, 200, 100, ImageFit.Cover, focus, 0.5);

        // Assert
        Assert.Equal(expectedLeft, cover.X, 0.001);
        Assert.Equal(200, cover.Width, 0.001);
    }
}
