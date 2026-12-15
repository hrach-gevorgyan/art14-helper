using System.Net;
using System.Text.Json;
using Xunit;

namespace Art14Helper.Tests;

public class PhoneTransferTests
{
    [Theory]
    [InlineData("IMG_0001.jpg", "IMG_0001.jpg")]
    [InlineData("../../Windows/evil.exe", ".._.._Windows_evil.exe")]
    [InlineData("..", "From phone 2026-12-15 120000")]
    [InlineData("report. ", "report")]
    [InlineData("con.txt", "_con.txt")]
    [InlineData("a\u0001b.png", "a_b.png")]
    [InlineData("", "From phone 2026-12-15 120000")]
    public void PhoneFileNamesAreMadeSafe(string name, string expected)
        => Assert.Equal(expected, PhoneTransferServer.SafeName(name, new DateTime(2026, 12, 15, 12, 0, 0)));

    [Fact]
    public void LongNamesKeepTheirExtension()
    {
        var safe = PhoneTransferServer.SafeName(new string('x', 300) + ".jpeg", DateTime.Now);
        Assert.Equal(150, safe.Length);
        Assert.EndsWith(".jpeg", safe);
    }

    [Fact]
    public void TakenNamesGetANumber()
    {
        var taken = new HashSet<string> { @"C:\in\photo.jpg", @"C:\in\photo (2).jpg" };
        Assert.Equal(@"C:\in\photo (3).jpg", PhoneTransferServer.FreeName(@"C:\in", "photo.jpg", taken.Contains));
    }

    [Fact]
    public async Task APhoneCanSendAndFetchFilesWithTheSecretLinkOnly()
    {
        var folder = Directory.CreateTempSubdirectory("art14-transfer-").FullName;
        try
        {
            using var server = PhoneTransferServer.StartAt(IPAddress.Loopback, Path.Combine(folder, "in"));
            var received = new TaskCompletionSource<string>();
            server.Received += path => received.TrySetResult(path);
            using var http = new HttpClient { BaseAddress = new Uri(server.Url), Timeout = TimeSpan.FromSeconds(20) };

            var page = await http.GetAsync("");
            Assert.Equal(HttpStatusCode.OK, page.StatusCode);
            var html = await page.Content.ReadAsStringAsync();
            Assert.Contains("<input id=\"pick\" type=\"file\" multiple>", html);

            // Upload, with a name that tries to leave the folder.
            var body = new byte[300_000];
            Random.Shared.NextBytes(body);
            var upload = await http.PutAsync("up?name=" + Uri.EscapeDataString(@"..\x.bin"), new ByteArrayContent(body));
            Assert.Equal(HttpStatusCode.OK, upload.StatusCode);
            var saved = await received.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Equal(Path.Combine(folder, "in"), Path.GetDirectoryName(saved));
            Assert.Equal(body, await File.ReadAllBytesAsync(saved));

            // Laptop to phone: offered files are listed and downloadable.
            var offered = Path.Combine(folder, "notes ü.txt");
            await File.WriteAllTextAsync(offered, "hello phone");
            server.Offer([offered]);
            using var list = JsonDocument.Parse(await http.GetStringAsync("list"));
            var file = list.RootElement.GetProperty("files")[0];
            Assert.Equal("notes ü.txt", file.GetProperty("name").GetString());
            Assert.Equal("hello phone", await http.GetStringAsync("f/" + file.GetProperty("id").GetString()));

            // Without the secret path: nothing.
            using var stranger = new HttpClient { BaseAddress = new Uri(new Uri(server.Url), "/t/0000/") };
            Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync("")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await stranger.GetAsync("list")).StatusCode);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }
}
