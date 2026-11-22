using System.Net;
using System.Net.Http.Json;
using FileService.Domain.Models;
using FileService.Infrastructure.Postgres;
using FluentAssertions;
using Godleback.Shared.Framework.Results;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace FileService.IntegrationTests.Photos.Queries;

public sealed class GetPhotoTests(FileServiceTestWebFactory factory)
    : IClassFixture<FileServiceTestWebFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateClient();

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }

    [Fact]
    public async Task KnownPhotoReturnsOriginalBytesWithoutASession()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<FileServiceDbContext>();
        var photo = Photo.Create(PhotoSamples.Png).Value;
        dbContext.Photos.Add(photo);
        await dbContext.SaveChangesAsync(TestContext.Current.CancellationToken);

        using var response = await _client.GetAsync($"/photos/{photo.Id}", TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.Should().Be("image/png");
        var bytes = await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
        bytes.Should().Equal(PhotoSamples.Png);
    }

    [Fact]
    public async Task UnknownPhotoReturnsNotFoundWithoutASession()
    {
        using var response = await _client.GetAsync($"/photos/{Guid.NewGuid()}", TestContext.Current.CancellationToken);

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var envelope = await response.Content.ReadFromJsonAsync<Envelope>(TestContext.Current.CancellationToken);
        envelope!.Error!.Messages.Should().ContainSingle(message => message.Code == "photo.not_found");
    }
}
