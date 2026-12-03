// ---------------------------------------------------------------
// Copyright (c) Hassan Habib All rights reserved.
// Licensed under the The Standard Software License (TSSL)
// ---------------------------------------------------------------

using System.Net;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Xunit;

namespace Standard.Agents.Tests.Unit.Acceptance.Host;

public partial class HostAcceptanceTests
{
    // A page served from another origin - a studio on GitHub Pages, a dashboard - reaches the
    // host only when the host names that origin (Host:Cors:Origins). Name none and no page
    // from elsewhere is answered, exactly as before.
    private WebApplicationFactory<Program> CreateHostNaming(string origin) =>
        this.hostFactory.WithWebHostBuilder(builder =>
            builder.UseSetting("Host:Cors:Origins:0", origin)
                .UseSetting("Host:ApiKey", "psk-test"));

    private static HttpRequestMessage CreatePreflight(string origin)
    {
        var preflight = new HttpRequestMessage(HttpMethod.Options, "api/V1/agents/streams");
        preflight.Headers.Add("Origin", origin);
        preflight.Headers.Add("Access-Control-Request-Method", "POST");
        preflight.Headers.Add("Access-Control-Request-Headers", "content-type,x-api-key");

        return preflight;
    }

    [Fact]
    public async Task ShouldAnswerAPreflightFromANamedOriginThroughHttpAsync()
    {
        // given
        string origin = "https://studio.example.com";
        using WebApplicationFactory<Program> host = CreateHostNaming(origin);
        using HttpClient client = host.CreateClient();

        // when
        using HttpResponseMessage response = await client.SendAsync(CreatePreflight(origin));

        // then — answered before the key gate, which a preflight cannot pass
        response.StatusCode.Should().Be(HttpStatusCode.NoContent);
        response.Headers.GetValues("Access-Control-Allow-Origin").Should().Equal(origin);
    }

    [Fact]
    public async Task ShouldNotAnswerAnOriginTheHostDoesNotNameThroughHttpAsync()
    {
        // given
        using WebApplicationFactory<Program> host = CreateHostNaming("https://studio.example.com");
        using HttpClient client = host.CreateClient();

        // when
        using HttpResponseMessage response = await client.SendAsync(CreatePreflight("https://elsewhere.example.com"));

        // then
        response.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
    }
}
