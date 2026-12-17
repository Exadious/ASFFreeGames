using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Text.Json.Nodes;
using Maxisoft.ASF.FreeGames.Strategies;
using Maxisoft.ASF.Reddit;
using Maxisoft.ASF.Redlib.Html;
using Xunit;

namespace ASFFreeGames.Tests;

public class SourceDiagnosticsTests {
    [Fact]
    public void MultilineCommentWithTitle() {
        const string html = """
            <a
              class="comment_link"
              href="/r/FreeGamesOnSteam/comments/abc/game/xyz/#xyz"
              title="Game"
            >Game</a>
            <span class="created" title="Dec 17 2026, 00:45:52 UTC">7h ago</span>
            <pre><code>!addlicense asf a/5633100</code></pre>
            <p>This game is currently free to play.</p><sup>bot | Info</sup>
            """;
        var entry = Assert.Single(RedlibHtmlParser.ParseGamesFromHtml(html));
        Assert.Equal("a/5633100", entry.ToRedditGameEntry().Identifier);
        Assert.Equal(2026, entry.Date.Year);
        Assert.Empty(RedlibHtmlParser.ParseGamesFromHtml(html.Replace("/comments/", "/other/")));
    }

    [Theory]
    [InlineData("Making sure you're not a bot", "bot challenge")]
    [InlineData(" ", "empty response")]
    [InlineData("!addlicense", "unrecognized command markup")]
    [InlineData("<html></html>", "no addlicense commands")]
    public void Classify(string page, string reason) =>
        Assert.Equal(reason, RedlibListFreeGamesStrategy.EmptyReason(page));

    [Fact]
    public void ListingValidation() {
        Assert.Empty(RedditHelper.ParseListing(JsonNode.Parse("""{"data":{"children":[]}}""")));
        Assert.Throws<JsonException>(() => RedditHelper.ParseListing(JsonNode.Parse("{}")));
    }

    [Fact]
    public void ErrorsHideSecrets() =>
        Assert.Equal("HTTP 403 Forbidden", SourceReport.Error(new HttpRequestException("secret", null, HttpStatusCode.Forbidden)));
}
