using BilApp.Web.Sources;
using Microsoft.Extensions.Configuration;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace BilApp.Tests;

public class AdReaderTests
{
    private sealed class Reply(string quote) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var text = JsonSerializer.Serialize(new { findings = new[] { new { topic = "service", quote } } });
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { status = "completed", output = new[] {
                    new { type = "message", content = new[] { new { type = "output_text", text } } } } })
            });
        }
    }

    private static AdReader Reader(string quote) => new(new HttpClient(new Reply(quote)),
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["OPENAI_API_KEY"] = "test" }).Build());

    [Fact]
    public async Task ReturnsOriginalQuote()
    {
        var result = await Reader("Siste service i mai").ReadAsync("Siste service i mai.", default);
        Assert.Equal("Siste service i mai", Assert.Single(result).Quote);
    }

    [Fact]
    public async Task RejectsInventedQuote()
    {
        await Assert.ThrowsAsync<UserFacingException>(() => Reader("Full servicehistorikk").ReadAsync("Pen bil.", default));
    }

    [Fact]
    public async Task RejectsLongInput()
    {
        await Assert.ThrowsAsync<UserFacingException>(() => Reader("test").ReadAsync(new string('a', 6001), default));
    }
}
