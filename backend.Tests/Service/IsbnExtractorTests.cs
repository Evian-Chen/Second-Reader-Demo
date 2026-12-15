using backend.Service;

namespace backend.Tests.Service;

public class IsbnExtractorTests
{
    // 978-4-06-519981-7 與 0-306-40615-2 都是有效的 ISBN
    private const string Valid13 = "9784065199817";
    private const string Valid10 = "0306406152";
    private const string Valid10As13 = "9780306406157";

    [Theory]
    [InlineData("ISBN 978-4-06-519981-7")]
    [InlineData("ISBN: 9784065199817")]
    [InlineData("foo bar 978 4 06 519981 7 baz")]
    public void Extracts_a_valid_isbn13_with_separators(string text)
        => Assert.Equal(Valid13, IsbnExtractor.TryExtractIsbn(text));

    [Fact]
    public void Isbn13_with_a_wrong_check_digit_is_rejected()
        => Assert.Null(IsbnExtractor.TryExtractIsbn("9784065199818"));

    [Theory]
    [InlineData("ISBN 0-306-40615-2")]
    [InlineData("0306406152")]
    public void Valid_isbn10_is_converted_to_isbn13(string text)
        => Assert.Equal(Valid10As13, IsbnExtractor.TryExtractIsbn(text));

    [Fact]
    public void Isbn10_ending_in_x_is_supported()
    {
        // 0-8044-2957-X 是有效的 ISBN-10（檢查碼 10）
        Assert.Equal("9780804429573", IsbnExtractor.TryExtractIsbn("ISBN 0-8044-2957-X"));
        Assert.Equal("9780804429573", IsbnExtractor.TryExtractIsbn("ISBN 0-8044-2957-x"));
    }

    [Fact]
    public void Isbn10_with_a_wrong_check_digit_is_rejected()
        => Assert.Null(IsbnExtractor.TryExtractIsbn("0306406153"));

    [Fact]
    public void Common_ocr_letter_confusions_are_corrected()
    {
        // O→0、I/l→1
        Assert.Equal(Valid10As13, IsbnExtractor.TryExtractIsbn("ISBN O3O64O6l52"));
    }

    [Fact]
    public void Isbn13_is_preferred_over_isbn10_when_both_are_present()
        => Assert.Equal(Valid13, IsbnExtractor.TryExtractIsbn($"0306406152 and {Valid13}"));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("no digits here")]
    [InlineData("12345")]
    public void Text_without_an_isbn_returns_null(string? text)
        => Assert.Null(IsbnExtractor.TryExtractIsbn(text!));
}
