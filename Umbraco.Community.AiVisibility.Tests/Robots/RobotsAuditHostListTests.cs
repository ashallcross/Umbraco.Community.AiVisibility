using Microsoft.Extensions.Logging.Abstractions;
using Umbraco.Community.AiVisibility.Robots;

namespace Umbraco.Community.AiVisibility.Tests.Robots;

[TestFixture]
public class RobotsAuditHostListTests
{
    private static bool Resolve(string[]? configured, out IReadOnlyList<(string Host, string Scheme)> hosts) =>
        RobotsAuditHostList.TryResolve(configured, NullLogger.Instance, out hosts);

    [Test]
    public void NothingConfigured_IsNotPinned_SoDiscoveryRuns()
    {
        foreach (var configured in new string[]?[] { null, Array.Empty<string>(), new[] { "", "   " } })
        {
            Assert.That(Resolve(configured, out var hosts), Is.False);
            Assert.That(hosts, Is.Empty);
        }
    }

    [Test]
    public void AbsoluteUrl_UsesItsHostAndScheme()
    {
        Assert.That(Resolve(new[] { "http://www.example.com" }, out var hosts), Is.True);
        Assert.That(hosts, Is.EqualTo(new[] { ("www.example.com", "http") }));
    }

    [Test]
    public void BareHost_DefaultsToHttps()
    {
        Assert.That(Resolve(new[] { "www.example.com" }, out var hosts), Is.True);
        Assert.That(hosts, Is.EqualTo(new[] { ("www.example.com", "https") }));
    }

    [Test]
    public void PortPathAndWhitespace_AreIgnoredAroundTheHost()
    {
        Assert.That(Resolve(new[] { "  https://www.example.com:8443/some/path?x=1  ", "other.example.com:444" }, out var hosts), Is.True);
        Assert.That(hosts, Is.EquivalentTo(new[] { ("www.example.com", "https"), ("other.example.com", "https") }));
    }

    [Test]
    public void Duplicates_AreDroppedCaseInsensitively_FirstSchemeWins()
    {
        Assert.That(Resolve(new[] { "http://WWW.example.com", "https://www.example.com", "www.example.com" }, out var hosts), Is.True);
        Assert.That(hosts, Has.Count.EqualTo(1));
        Assert.That(hosts[0].Scheme, Is.EqualTo("http"));
    }

    [Test]
    public void InvalidEntries_AreSkipped_ValidOnesKept()
    {
        Assert.That(Resolve(new[] { "ftp://files.example.com", "not a host", "www.example.com" }, out var hosts), Is.True);
        Assert.That(hosts, Is.EqualTo(new[] { ("www.example.com", "https") }));
    }

    [Test]
    public void AllEntriesInvalid_IsStillPinned_WithNoHosts_SoDiscoveryDoesNotRun()
    {
        Assert.That(Resolve(new[] { "ftp://files.example.com", "not a host" }, out var hosts), Is.True);
        Assert.That(hosts, Is.Empty);
    }
}
