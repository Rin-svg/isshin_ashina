using IsshinAsshina.Infrastructure.Security;

namespace IsshinAsshina.Infrastructure.Tests;

public sealed class Pbkdf2PasswordHasherTests
{
    private readonly Pbkdf2PasswordHasher _hasher = new();

    [Fact]
    public void Hash_ProducesUniqueSaltAndVerifiesPassword()
    {
        var firstHash = _hasher.Hash("Correct-Horse-Battery-1");
        var secondHash = _hasher.Hash("Correct-Horse-Battery-1");

        Assert.NotEqual(firstHash, secondHash);
        Assert.True(_hasher.Verify("Correct-Horse-Battery-1", firstHash));
        Assert.True(_hasher.Verify("Correct-Horse-Battery-1", secondHash));
    }

    [Fact]
    public void Verify_ReturnsFalseForIncorrectPassword()
    {
        var hash = _hasher.Hash("Correct-Horse-Battery-1");

        Assert.False(_hasher.Verify("wrong-password", hash));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-a-hash")]
    [InlineData("$pbkdf2-sha512$1$AA==$AA==")]
    [InlineData("$pbkdf2-sha512$220000$invalid$invalid")]
    [InlineData("$pbkdf2-sha512$220000$AAAAAAAAAAAAAAAAAAAAAA==$AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA==extra")]
    public void Verify_ReturnsFalseForMalformedHash(string storedHash)
    {
        Assert.False(_hasher.Verify("some-password", storedHash));
    }

    [Fact]
    public void Hash_RejectsEmptyPassword()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => _hasher.Hash(string.Empty));
    }

    [Fact]
    public void Hash_RejectsPasswordExceedingByteLimit()
    {
        var password = new string('é', 513);

        Assert.Throws<ArgumentOutOfRangeException>(() => _hasher.Hash(password));
    }
}
