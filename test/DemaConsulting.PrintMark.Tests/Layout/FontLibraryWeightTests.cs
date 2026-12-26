using DemaConsulting.PrintMark.Layout;

namespace DemaConsulting.PrintMark.Tests.Layout;

/// <summary>
///     Unit tests for the weight requests of <see cref="FontLibrary"/> and the weight of <see cref="FontFace"/>: a
///     weight on the CSS scale picks the face of the family that is nearest to it, and a request by the bold flag is a
///     request for 700 or 400. The bundled fonts are used for real.
/// </summary>
public class FontLibraryWeightTests
{
    /// <summary>
    ///     Proves that each weight that Montserrat has a face for gives exactly that face.
    /// </summary>
    [Theory]
    [InlineData(300)]
    [InlineData(400)]
    [InlineData(700)]
    [InlineData(800)]
    public void FontLibrary_Resolve_MontserratWeightItHas_ReturnsThatFace(int weight)
    {
        // Arrange
        var library = new FontLibrary();

        // Act
        var face = library.Resolve("Montserrat", weight, false);

        // Assert: the face is the one of the weight, and the request is kept
        Assert.Equal("Montserrat", face.Family);
        Assert.Equal(weight, face.Weight);
        Assert.Equal(weight, face.Font.Weight);
        Assert.False(face.Italic);
    }

    /// <summary>
    ///     Proves that a weight that Montserrat has no face for gives the nearest face by the CSS rules: below 400 the
    ///     lighter faces first, above 500 the heavier ones first, and 400 and 500 look at each other first.
    /// </summary>
    [Theory]
    [InlineData(100, 300)]
    [InlineData(200, 300)]
    [InlineData(350, 300)]
    [InlineData(500, 400)]
    [InlineData(600, 700)]
    [InlineData(750, 800)]
    [InlineData(900, 800)]
    public void FontLibrary_Resolve_MontserratWeightItLacks_ReturnsNearestFace(int requested, int expected)
    {
        // Arrange
        var library = new FontLibrary();

        // Act
        var face = library.Resolve("Montserrat", requested, false);

        // Assert: the face drawn is the nearest one, and the weight that was asked for is kept for the layout
        Assert.Equal(expected, face.Font.Weight);
        Assert.Equal(requested, face.Weight);
    }

    /// <summary>
    ///     Proves that a family with a regular and a bold face gives the regular face up to 500 and the bold face from
    ///     501 up (CSS: above 500 the heavier faces come first).
    /// </summary>
    [Theory]
    [InlineData("Liberation Sans", 100, 400)]
    [InlineData("Liberation Serif", 300, 400)]
    [InlineData("Liberation Mono", 500, 400)]
    [InlineData("Noto Sans", 600, 700)]
    [InlineData("Noto Sans", 800, 700)]
    [InlineData("Noto Sans", 900, 700)]
    public void FontLibrary_Resolve_FamilyWithRegularAndBold_ReturnsTheNearerOfTheTwo(string family, int requested, int expected)
    {
        // Arrange
        var library = new FontLibrary();

        // Act
        var face = library.Resolve(family, requested, false);

        // Assert
        Assert.Equal(expected, face.Font.Weight);
    }

    /// <summary>
    ///     Proves that the italic faces of Montserrat are chosen by weight too, the italic state matching first.
    /// </summary>
    [Fact]
    public void FontLibrary_Resolve_MontserratItalicWeights_ReturnsItalicFaces()
    {
        // Arrange
        var library = new FontLibrary();

        // Act
        var regular = library.Resolve("Montserrat", 400, true);
        var bold = library.Resolve("Montserrat", 700, true);
        var extraBold = library.Resolve("Montserrat", 800, true);

        // Assert: Montserrat has an italic and a bold italic, so 800 italic is the nearest bold italic
        Assert.True(regular.Italic);
        Assert.Equal(400, regular.Font.Weight);
        Assert.Equal(700, bold.Font.Weight);
        Assert.Equal(700, extraBold.Font.Weight);
        Assert.NotSame(regular, bold);
    }

    /// <summary>
    ///     Proves that a request by the bold flag is a request for the weight 700 or 400: the same face instance comes
    ///     back, for a family and for a family list.
    /// </summary>
    [Fact]
    public void FontLibrary_Resolve_BoldFlagAndWeight_ReturnSameInstance()
    {
        // Arrange
        var library = new FontLibrary();

        // Act
        var byFlag = library.Resolve("Liberation Sans", true, false);
        var byWeight = library.Resolve("Liberation Sans", 700, false);
        var regularByFlag = library.ResolveList("Montserrat, sans-serif", false, true);
        var regularByWeight = library.ResolveList("Montserrat, sans-serif", 400, true);

        // Assert
        Assert.Same(byFlag, byWeight);
        Assert.Same(regularByFlag, regularByWeight);
        Assert.True(byFlag.Bold);
    }

    /// <summary>
    ///     Proves that the weight of a face is the weight that was asked for, and that it counts as bold from 600 up.
    /// </summary>
    [Theory]
    [InlineData(300, false)]
    [InlineData(500, false)]
    [InlineData(599, false)]
    [InlineData(600, true)]
    [InlineData(900, true)]
    public void FontFace_Bold_FollowsTheRequestedWeight(int weight, bool bold)
    {
        // Arrange
        var library = new FontLibrary();

        // Act
        var face = library.Resolve("Montserrat", weight, false);

        // Assert
        Assert.Equal(weight, face.Weight);
        Assert.Equal(bold, face.Bold);
    }

    /// <summary>
    ///     Proves that a family list is resolved by weight: the first family that is found wins and the weight picks the
    ///     face within it.
    /// </summary>
    [Fact]
    public void FontLibrary_ResolveList_WeightInFamilyList_PicksTheFaceOfTheFirstKnownFamily()
    {
        // Arrange
        var library = new FontLibrary();

        // Act
        var face = library.ResolveList("\"No Such Family\", Montserrat, Arial", 800, false);

        // Assert
        Assert.Equal("Montserrat", face.Family);
        Assert.Equal(800, face.Font.Weight);
    }

    /// <summary>
    ///     Proves that a weight outside the CSS scale is refused.
    /// </summary>
    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1001)]
    public void FontLibrary_Resolve_WeightOutsideTheScale_Throws(int weight)
    {
        // Arrange
        var library = new FontLibrary();

        // Act and Assert
        Assert.Throws<ArgumentOutOfRangeException>(() => library.Resolve("Liberation Sans", weight, false));
        Assert.Throws<ArgumentOutOfRangeException>(() => library.ResolveList("Liberation Sans", weight, false));
    }
}
