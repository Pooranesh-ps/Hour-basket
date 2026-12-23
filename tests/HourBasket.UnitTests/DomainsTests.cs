using HourBasket.Core;

namespace HourBasket.UnitTests;

public class DomainsTests
{
    [Theory]
    [InlineData("www.YouTube.com", "youtube.com")]
    [InlineData(" github.com. ", "github.com")]
    [InlineData("docs.google.com", "docs.google.com")]
    [InlineData("xn--bcher-kva.example", "xn--bcher-kva.example")]
    [InlineData("localhost", "localhost")]
    [InlineData("www.com", "www.com")]
    [InlineData("https://github.com/private/path", null)]
    [InlineData("github.com/path", null)]
    [InlineData("user@github.com", null)]
    [InlineData("a..b", null)]
    [InlineData("'; DROP TABLE websites; --", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Only_host_names_are_accepted(string? input, string? expected) =>
        Assert.Equal(expected, Domains.Normalize(input));

    [Theory]
    [InlineData("example.com", true)]
    [InlineData("mail.example.com", true)]
    [InlineData("notexample.com", false)]
    [InlineData("com", false)]
    public void Excluding_a_domain_covers_its_subdomains(string domain, bool expected) =>
        Assert.Equal(expected, Domains.IsExcluded(domain, new HashSet<string> { "example.com" }));
}
