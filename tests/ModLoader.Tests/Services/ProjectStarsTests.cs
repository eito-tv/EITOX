using System.Net;
using ModLoader.Services;

namespace ModLoader.Tests.Services;

/// <summary>«Califica nuestra app»: how many stars the project has on GitHub, said only when it is known.</summary>
public class ProjectStarsTests
{
    private sealed class Answer(HttpStatusCode status, string body) : HttpMessageHandler
    {
        public Uri? Asked { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Asked = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(body) });
        }
    }

    private sealed class Offline(Exception error) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => throw error;
    }

    private static async Task<ProjectStars> Ask(HttpMessageHandler handler)
    {
        using var http = new HttpClient(handler);
        return await ProjectStars.CountAsync(http, "eito-tv/EITOX");
    }

    [Fact]
    public async Task TheCountComesFromThePublicPageOfTheProject()
    {
        using var answer = new Answer(HttpStatusCode.OK, """{"full_name":"eito-tv/EITOX","stargazers_count":128}""");

        Assert.Equal(new ProjectStars(StarsAnswer.Known, 128), await Ask(answer));
        Assert.Equal("https://api.github.com/repos/eito-tv/EITOX", answer.Asked?.AbsoluteUri);
    }

    [Fact]
    public async Task AProjectThatIsNotOpenYetIsNotZeroStars()
    {
        using var answer = new Answer(HttpStatusCode.NotFound, """{"message":"Not Found"}""");

        Assert.Equal(new ProjectStars(StarsAnswer.NotPublic, 0), await Ask(answer));
    }

    [Theory]
    [InlineData(HttpStatusCode.Forbidden, "{}")]
    [InlineData(HttpStatusCode.OK, "<html>la red del hotel</html>")]
    [InlineData(HttpStatusCode.OK, "[]")]
    [InlineData(HttpStatusCode.OK, """{"stargazers_count":"muchas"}""")]
    [InlineData(HttpStatusCode.OK, """{"stargazers_count":-1}""")]
    public async Task WhatIsNotACountIsNotShown(HttpStatusCode status, string body)
    {
        using var answer = new Answer(status, body);

        Assert.Equal(StarsAnswer.Unknown, (await Ask(answer)).Answer);
    }

    [Fact]
    public async Task WithoutInternetThereIsNoCountAndNoError()
    {
        using var down = new Offline(new HttpRequestException("sin red"));
        using var slow = new Offline(new TaskCanceledException("tardó"));

        Assert.Equal(StarsAnswer.Unknown, (await Ask(down)).Answer);
        Assert.Equal(StarsAnswer.Unknown, (await Ask(slow)).Answer);
    }
}
