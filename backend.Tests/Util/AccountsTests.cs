using System.Text.RegularExpressions;
using backend.Util;

namespace backend.Tests.Util;

public class AccountsTests
{
    private static bool Valid(string id) => Regex.IsMatch(id, Accounts.AccountIdPattern);

    [Theory]
    [InlineData("abc")]
    [InlineData("a_b.c")]
    [InlineData("user123")]
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]  // 30 字
    public void Valid_account_ids_match_the_pattern(string id) => Assert.True(Valid(id));

    [Theory]
    [InlineData("ab")]                                  // 太短
    [InlineData("aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa")]     // 31 字
    [InlineData("ABC")]                                 // 大寫
    [InlineData("a b")]
    [InlineData("a-b")]
    [InlineData("中文帳號")]
    [InlineData("abc\n")]
    [InlineData("")]
    public void Invalid_account_ids_do_not_match_the_pattern(string id) => Assert.False(Valid(id));

    [Theory]
    [InlineData("search")]
    [InlineData("SEARCH")]
    [InlineData("Me")]
    [InlineData("system")]
    [InlineData("books")]
    public void Reserved_words_are_case_insensitive(string id) => Assert.Contains(id, Accounts.Reserved);

    [Fact]
    public void Every_reserved_word_that_fits_the_pattern_is_lowercase()
    {
        // 保留字是用來擋「路由 / 系統帳號」，若有大寫字會讓清單看起來能擋、實際格式規則早就擋掉了，保持一致
        Assert.All(Accounts.Reserved, w => Assert.Equal(w.ToLowerInvariant(), w));
    }

    [Fact]
    public void The_system_account_name_is_reserved()
        => Assert.Contains(Accounts.System, Accounts.Reserved);

    [Fact]
    public void Random_generated_account_ids_always_match_the_pattern()
    {
        for (var i = 0; i < 200; i++)
        {
            var id = backend.Util.Random.RandomStringGenerator(15);
            Assert.Equal(15, id.Length);
            Assert.True(Valid(id), id);
            Assert.DoesNotContain(id, Accounts.Reserved);
        }
    }
}
