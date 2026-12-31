using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using Chaos.NaCl;
using ModLoader.Core;
using ModLoader.Logging;
using ModLoader.Services;
using ModLoader.Tests.TestSupport;

namespace ModLoader.Tests.Services;

/// <summary>The updates of EITOX against a local server, with files signed by a key made for each test.</summary>
public sealed class AppUpdaterTests : IDisposable
{
    private const string Setup = "EITOX-Setup.exe";

    private readonly TempDir _dir = new();
    private readonly HttpListener _server = new();
    private readonly Dictionary<string, byte[]> _files = [];
    private readonly MemoryOperationLog _log = new();
    private readonly string _root;
    private readonly byte[] _publicKey;
    private readonly byte[] _privateKey;

    public AppUpdaterTests()
    {
        Ed25519.KeyPairFromSeed(out _publicKey, out _privateKey, RandomNumberGenerator.GetBytes(32));
        using (var probe = new TcpListener(IPAddress.Loopback, 0))
        {
            probe.Start();
            _root = $"http://127.0.0.1:{((IPEndPoint)probe.LocalEndpoint).Port}/";
        }

        _server.Prefixes.Add(_root);
        _server.Start();
        _ = ServeAsync();
        Publish("0.6.0-beta.10");
    }

    public void Dispose()
    {
        _server.Close();
        _dir.Dispose();
    }

    [Theory]
    [InlineData("0.6.0-beta.3", "0.6.0-beta.10")] // not alphabetical: 10 comes after 3
    [InlineData("0.6.0-beta.10", null)]
    [InlineData("0.6.0", null)] // the final version is newer than its betas
    public async Task CheckAsync_offers_only_a_newer_version(string installed, string? offered)
    {
        using var updater = Create(installed);

        Assert.Equal(offered, await updater.CheckAsync());
    }

    [Fact]
    public async Task CheckAsync_ignores_a_list_that_was_changed_after_signing()
    {
        _files["appcast.xml"] = Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(_files["appcast.xml"]).Replace("beta.10", "beta.11", StringComparison.Ordinal));
        using var updater = Create("0.6.0-beta.3");

        Assert.Null(await updater.CheckAsync());
        Assert.Contains(_log.Entries, e => e.Level == LogLevel.Warning);
    }

    [Fact]
    public async Task CheckAsync_without_a_server_answers_nothing()
    {
        _server.Stop();
        using var updater = Create("0.6.0-beta.3");

        Assert.Null(await updater.CheckAsync());
    }

    [Fact]
    public async Task DownloadAsync_leaves_the_signed_installer_and_reports_the_progress()
    {
        using var updater = Create("0.6.0-beta.3");
        await updater.CheckAsync();
        var last = 0d;

        var file = await updater.DownloadAsync(new Report(p => last = p));

        Assert.Equal(_files[Setup], await File.ReadAllBytesAsync(file));
        Assert.Equal(1, last);
    }

    [Fact]
    public async Task DownloadAsync_rejects_and_deletes_an_installer_that_is_not_the_signed_one()
    {
        _files[Setup][100] ^= 1;
        using var updater = Create("0.6.0-beta.3");
        await updater.CheckAsync();

        var error = await Assert.ThrowsAsync<ModLoaderException>(() => updater.DownloadAsync(null));

        Assert.Equal(ErrorCode.IntegrityMismatch, error.Code);
        Assert.Empty(Directory.GetFiles(_dir.Path, "*.exe", SearchOption.AllDirectories));
    }

    [Fact]
    public async Task DownloadAsync_can_be_cancelled_half_way()
    {
        using var updater = Create("0.6.0-beta.3");
        await updater.CheckAsync();
        using var cancel = new CancellationTokenSource();

        var download = updater.DownloadAsync(new Report(p =>
        {
            if (p > 0.1)
            {
                cancel.Cancel(); // between two writes, with more data on the way
            }
        }), cancel.Token);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => download.WaitAsync(TimeSpan.FromSeconds(20)));
    }

    [Fact]
    public async Task DownloadAsync_explains_a_download_that_fails()
    {
        _files.Remove(Setup);
        using var updater = Create("0.6.0-beta.3");
        await updater.CheckAsync();

        var error = await Assert.ThrowsAsync<ModLoaderException>(() => updater.DownloadAsync(null));

        Assert.Contains("internet", error.Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(true, true, "key", true)]
    [InlineData(false, true, "key", false)] // Developer: an update would replace it with the Beta
    [InlineData(true, false, "key", false)] // a loose EITOX.exe or a build
    [InlineData(true, true, "", false)] // nobody could have signed anything
    public void IsOffered_only_to_an_installed_beta(bool beta, bool installed, string key, bool expected)
    {
        if (installed)
        {
            _dir.WriteFile("unins000.exe", "x");
        }

        Assert.Equal(expected, AppUpdater.IsOffered(beta, _dir.Path, key));
    }

    [Fact]
    public void PublicKey_is_in_the_build()
    {
        Assert.Equal(32, Convert.FromBase64String(AppUpdater.PublicKey).Length); // without it no version would ever be offered
    }

    private AppUpdater Create(string installed) =>
        new(_root + "appcast.xml", Convert.ToBase64String(_publicKey), installed, "es", new AppDataPaths(_dir.Combine("data")), _log);

    private string Sign(byte[] content) => Convert.ToBase64String(Ed25519.Sign(content, _privateKey));

    private void Publish(string version)
    {
        _files[Setup] = RandomNumberGenerator.GetBytes(200_000);
        _files["appcast.xml"] = Encoding.UTF8.GetBytes($"""
            <?xml version="1.0" encoding="utf-8"?>
            <rss version="2.0" xmlns:sparkle="http://www.andymatuschak.org/xml-namespaces/sparkle">
              <channel>
                <title>EITOX</title>
                <item>
                  <title>EITOX {version}</title>
                  <sparkle:version>{version}</sparkle:version>
                  <enclosure url="{_root}{Setup}" sparkle:version="{version}" length="200000" sparkle:os="windows" type="application/octet-stream" sparkle:signature="{Sign(_files[Setup])}" />
                </item>
              </channel>
            </rss>
            """);
        _files["appcast.xml.signature"] = Encoding.UTF8.GetBytes(Sign(_files["appcast.xml"]));
    }

    private async Task ServeAsync()
    {
        while (_server.IsListening)
        {
            HttpListenerContext request;
            try
            {
                request = await _server.GetContextAsync();
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException or InvalidOperationException)
            {
                return;
            }

            if (_files.TryGetValue(request.Request.Url!.AbsolutePath.TrimStart('/'), out var content))
            {
                request.Response.ContentLength64 = content.Length;
                try
                {
                    await request.Response.OutputStream.WriteAsync(content);
                }
                catch (HttpListenerException)
                {
                    continue; // the download was cancelled
                }
            }
            else
            {
                request.Response.StatusCode = 404;
            }

            request.Response.Close();
        }
    }

    /// <summary>Unlike Progress&lt;T&gt;, tells it at once.</summary>
    private sealed class Report(Action<double> tell) : IProgress<double>
    {
        void IProgress<double>.Report(double value) => tell(value);
    }
}
