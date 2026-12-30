using DemaConsulting.PrintMark.Theming;

namespace DemaConsulting.PrintMark.Tests.Theming;

/// <summary>
///     Unit tests for <see cref="FontWeight"/>: the weight keywords and numbers of a theme, the names of weights in
///     messages, and the rules that derive one weight from another (strong text, the weight class).
/// </summary>
public class FontWeightTests
{
    /// <summary>
    ///     Proves that every keyword gives its weight on the CSS scale, including <c>normal</c> as another name of
    ///     <c>regular</c>.
    /// </summary>
    [Theory]
    [InlineData("thin", 100)]
    [InlineData("extra-light", 200)]
    [InlineData("light", 300)]
    [InlineData("regular", 400)]
    [InlineData("normal", 400)]
    [InlineData("medium", 500)]
    [InlineData("semi-bold", 600)]
    [InlineData("bold", 700)]
    [InlineData("extra-bold", 800)]
    [InlineData("black", 900)]
    public void FontWeight_TryParse_Keyword_ReturnsItsWeight(string keyword, int expected)
    {
        // Act
        var parsed = FontWeight.TryParse(keyword, plain: true, out var weight);
        var quoted = FontWeight.TryParse(keyword, plain: false, out var quotedWeight);

        // Assert: a keyword is text, so it counts quoted or not
        Assert.True(parsed);
        Assert.Equal(expected, weight);
        Assert.True(quoted);
        Assert.Equal(expected, quotedWeight);
    }

    /// <summary>
    ///     Proves that every whole number from 100 to 900 is a weight, so that a value between two keywords can be
    ///     stated.
    /// </summary>
    [Theory]
    [InlineData("100", 100)]
    [InlineData("350", 350)]
    [InlineData("450", 450)]
    [InlineData("+400", 400)]
    [InlineData("900", 900)]
    public void FontWeight_TryParse_NumberInRange_ReturnsIt(string text, int expected)
    {
        // Act
        var parsed = FontWeight.TryParse(text, plain: true, out var weight);

        // Assert
        Assert.True(parsed);
        Assert.Equal(expected, weight);
    }

    /// <summary>
    ///     Proves that a value that is not a weight is refused: a number outside the range or with a fraction or a minus sign, a
    ///     quoted number, a keyword in another case or that does not exist, and an empty text.
    /// </summary>
    [Theory]
    [InlineData("99", true)]
    [InlineData("901", true)]
    [InlineData("0", true)]
    [InlineData("950", true)]
    [InlineData("400.5", true)]
    [InlineData("-400", true)]
    [InlineData("1e3", true)]
    [InlineData("400", false)]
    [InlineData("heavy", true)]
    [InlineData("Bold", true)]
    [InlineData("extra bold", true)]
    [InlineData("bolder", true)]
    [InlineData("", true)]
    public void FontWeight_TryParse_NotAWeight_ReturnsFalse(string text, bool plain)
    {
        // Act
        var parsed = FontWeight.TryParse(text, plain, out var weight);

        // Assert: a refused text gives weight 0
        Assert.False(parsed);
        Assert.Equal(0, weight);
    }

    /// <summary>
    ///     Proves that a null text is a programming error.
    /// </summary>
    [Fact]
    public void FontWeight_TryParse_NullText_Throws()
    {
        // Act and Assert
        Assert.Throws<ArgumentNullException>(() => FontWeight.TryParse(null!, plain: true, out _));
    }

    /// <summary>
    ///     Proves that the names for messages are the capitalized keywords, and a weight without a keyword is shown as
    ///     its number.
    /// </summary>
    [Theory]
    [InlineData(100, "Thin")]
    [InlineData(200, "Extra-Light")]
    [InlineData(300, "Light")]
    [InlineData(400, "Regular")]
    [InlineData(500, "Medium")]
    [InlineData(600, "Semi-Bold")]
    [InlineData(700, "Bold")]
    [InlineData(800, "Extra-Bold")]
    [InlineData(900, "Black")]
    [InlineData(350, "350")]
    [InlineData(1000, "1000")]
    public void FontWeight_NameOf_Weight_ReturnsTheNameOrTheNumber(int weight, string expected)
    {
        // Act and Assert
        Assert.Equal(expected, FontWeight.NameOf(weight));
    }

    /// <summary>
    ///     Proves that the name of a face for messages is the weight name, followed by Italic for a slanted face, only
    ///     Italic for the regular italic, and the number for a weight without a keyword.
    /// </summary>
    [Theory]
    [InlineData(400, false, "Regular")]
    [InlineData(400, true, "Italic")]
    [InlineData(300, false, "Light")]
    [InlineData(300, true, "Light Italic")]
    [InlineData(700, true, "Bold Italic")]
    [InlineData(800, true, "Extra-Bold Italic")]
    [InlineData(350, false, "weight 350")]
    [InlineData(350, true, "weight 350 italic")]
    public void FontWeight_FaceName_WeightAndSlant_ReturnsTheNameOfTheFace(int weight, bool italic, string expected)
    {
        // Act and Assert
        Assert.Equal(expected, FontWeight.FaceName(weight, italic));
    }

    /// <summary>
    ///     Proves that the list of names has one keyword for each of the nine weights, in weight order, without the alias.
    /// </summary>
    [Fact]
    public void FontWeight_Names_OneKeywordForEachOfTheNineWeightsInOrder()
    {
        // Act
        var names = FontWeight.Names;

        // Assert
        Assert.Equal(
            ["thin", "extra-light", "light", "regular", "medium", "semi-bold", "bold", "extra-bold", "black"],
            names.Select(name => name.Name));
        Assert.Equal([100, 200, 300, 400, 500, 600, 700, 800, 900], names.Select(name => name.Weight));
    }

    /// <summary>
    ///     Proves that a switch to bold never makes text lighter: it raises a weight below 700 to 700 and keeps a weight
    ///     of 700 or more.
    /// </summary>
    [Theory]
    [InlineData(100, 700)]
    [InlineData(300, 700)]
    [InlineData(400, 700)]
    [InlineData(699, 700)]
    [InlineData(700, 700)]
    [InlineData(800, 800)]
    [InlineData(900, 900)]
    public void FontWeight_Strong_RaisesToBoldAndNeverLowers(int weight, int expected)
    {
        // Act and Assert
        Assert.Equal(expected, FontWeight.Strong(weight));
    }

    /// <summary>
    ///     Proves that the weight class is bold from 600 up and regular below.
    /// </summary>
    [Theory]
    [InlineData(100, 400)]
    [InlineData(300, 400)]
    [InlineData(599, 400)]
    [InlineData(600, 700)]
    [InlineData(800, 700)]
    [InlineData(900, 700)]
    public void FontWeight_Class_IsBoldFrom600AndRegularBelow(int weight, int expected)
    {
        // Act and Assert
        Assert.Equal(expected, FontWeight.Class(weight));
    }

    /// <summary>
    ///     Proves that a fractional weight is rounded to the nearest whole weight but never across 400 or 500, which would
    ///     change the direction of the CSS search: above 500 gives at least 501, below 400 at most 399, and the result is
    ///     within 1 through 1000.
    /// </summary>
    [Theory]
    [InlineData(399.6, 399)]
    [InlineData(399.9, 399)]
    [InlineData(400.0, 400)]
    [InlineData(400.4, 400)]
    [InlineData(450.5, 451)]
    [InlineData(500.0, 500)]
    [InlineData(500.1, 501)]
    [InlineData(500.4, 501)]
    [InlineData(500.6, 501)]
    [InlineData(520.6, 521)]
    [InlineData(350.4, 350)]
    [InlineData(0.2, 1)]
    [InlineData(-5, 1)]
    [InlineData(1000.4, 1000)]
    [InlineData(5000, 1000)]
    public void FontWeight_Quantize_KeepsTheSideOf400And500(double weight, int expected)
    {
        // Act and Assert
        Assert.Equal(expected, FontWeight.Quantize(weight));
    }

    /// <summary>
    ///     Proves that the face slots name the file key of every weight and slant: the four basic keys first, then the
    ///     keywords of the other weights with their italic twins, 18 keys in all, each with its weight and slant.
    /// </summary>
    [Fact]
    public void FontWeight_FaceSlots_NameTheFileKeyOfEachWeightAndSlant()
    {
        // Act
        var slots = FontWeight.FaceSlots;

        // Assert
        Assert.Equal(["regular", "bold", "italic", "bold-italic"], slots.Take(4).Select(slot => slot.Key));
        Assert.Equal(18, slots.Count);
        Assert.Equal(18, slots.Select(slot => slot.Key).Distinct().Count());
        Assert.Equal((300, false), slots.Where(slot => slot.Key == "light").Select(slot => (slot.Weight, slot.Italic)).Single());
        Assert.Equal((800, true), slots.Where(slot => slot.Key == "extra-bold-italic").Select(slot => (slot.Weight, slot.Italic)).Single());
        Assert.Equal((400, true), slots.Where(slot => slot.Key == "italic").Select(slot => (slot.Weight, slot.Italic)).Single());
        Assert.Equal(9, slots.Select(slot => slot.Weight).Distinct().Count());
        Assert.Equal(9, slots.Count(slot => !slot.Italic));
    }

    /// <summary>
    ///     Proves that the bold flag stands for 700 and the absence of it for 400.
    /// </summary>
    [Fact]
    public void FontWeight_Of_Flag_Is700Or400()
    {
        // Act and Assert
        Assert.Equal(700, FontWeight.Of(true));
        Assert.Equal(400, FontWeight.Of(false));
    }
}
