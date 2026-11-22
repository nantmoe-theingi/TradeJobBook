using TradeJobbook.Application.Accounts;

namespace TradeJobbook.UnitTests.Application;

public class TemporaryPasswordTests
{
    [Fact]
    public void Generate_Is16LettersAndDigits_WithUppercaseLowercaseAndDigit()
    {
        for (var i = 0; i < 200; i++)
        {
            var password = TemporaryPassword.Generate().Value;

            Assert.Equal(TemporaryPassword.Length, password.Length);
            Assert.All(password, c => Assert.True(char.IsAsciiLetterOrDigit(c)));
            Assert.Contains(password, char.IsAsciiLetterUpper);
            Assert.Contains(password, char.IsAsciiLetterLower);
            Assert.Contains(password, char.IsAsciiDigit);
        }
    }

    [Fact]
    public void Generate_LeavesOutCharactersThatAreEasyToConfuse()
    {
        var characters = string.Concat(Enumerable.Range(0, 200).Select(_ => TemporaryPassword.Generate().Value));

        Assert.DoesNotContain(characters, c => "0O1lI".Contains(c));
    }

    [Fact]
    public void Generate_GivesADifferentPasswordEachTime()
    {
        var passwords = Enumerable.Range(0, 500).Select(_ => TemporaryPassword.Generate().Value).ToList();

        Assert.Equal(passwords.Count, passwords.Distinct().Count());
    }

    [Fact]
    public void ToString_NeverRevealsThePassword()
    {
        var password = TemporaryPassword.Generate();

        Assert.DoesNotContain(password.Value, password.ToString());
        Assert.DoesNotContain(password.Value, $"Issued {password}");
    }
}
