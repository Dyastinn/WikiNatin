using WikiNatin.Web.Features.Search;

namespace WikiNatin.Tests;

public class SearchPieceTests
{
    [Theory]
    [InlineData("reset  wifi", "Word:reset", "Word:wifi")]
    [InlineData("\"reset the\" wifi", "Exact:\"reset the\"", "Word:wifi")]
    [InlineData("wifi -guest -\"old one\"", "Word:wifi", "Exact:-guest", "Exact:-\"old one\"")]
    [InlineData("a OR b", "Word:a", "Or:OR", "Word:b")]
    [InlineData("not \"closed or", "Word:not", "Exact:\"closed or")]
    [InlineData("nag-login", "Word:nag-login")]
    [InlineData("(bakit?) D, ñ! nag-login.", "Word:bakit", "Word:D", "Word:ñ", "Word:nag-login")]
    [InlineData("? & -", "Word:", "Word:", "Exact:-")]
    [InlineData(" ")]
    public void Splits_what_was_typed(string text, params string[] pieces) =>
        Assert.Equal(pieces, SearchPiece.Split(text).Select(piece => $"{piece.Kind}:{piece.Text}"));
}
