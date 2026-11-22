using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using AuthService.Contracts.Communication;
using FileService.Contracts.Photos;
using FluentAssertions;
using Godleback.Shared.Framework.Results;
using Xunit;

namespace FileService.IntegrationTests.Photos.Commands;

public sealed class UploadPhotoTests(FileServiceTestWebFactory factory)
    : IClassFixture<FileServiceTestWebFactory>, IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateClient();

    public async ValueTask InitializeAsync() => await factory.ResetDatabaseAsync();

    public ValueTask DisposeAsync()
    {
        _client.Dispose();
        return ValueTask.CompletedTask;
    }

    [Theory]
    [InlineData("Administrator", "image/png")]
    [InlineData("Manager", "image/jpeg")]
    public async Task AuthorizedUploaderCanUploadAndAnyoneCanReadTheOriginalPhoto(string role, string mediaType)
    {
        factory.AuthService.Role = role;
        var photo = mediaType == "image/png" ? PhotoSamples.Png : PhotoSamples.Jpeg;
        using var uploader = factory.CreateUploadClient();
        using var upload = await UploadAsync(uploader, photo, "application/octet-stream");

        upload.StatusCode.Should().Be(HttpStatusCode.Created);
        var envelope = await upload.Content.ReadFromJsonAsync<Envelope<UploadPhotoResponse>>(TestContext.Current.CancellationToken);
        var photoId = envelope!.Result!.PhotoId;
        photoId.Should().NotBeEmpty();

        using var read = await _client.GetAsync($"/photos/{photoId}", TestContext.Current.CancellationToken);

        read.StatusCode.Should().Be(HttpStatusCode.OK);
        read.Content.Headers.ContentType!.MediaType.Should().Be(mediaType);
        var content = await read.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken);
        content.Should().Equal(photo);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("malformed")]
    [InlineData(AuthServiceDouble.RejectedToken)]
    public async Task UploadRequiresAValidSession(string? token)
    {
        using var client = token is null ? factory.CreateClient() : factory.CreateUploadClient(token);
        using var response = await UploadAsync(client, PhotoSamples.Png, "image/png");

        await AssertErrorAsync(response, HttpStatusCode.Unauthorized, "session.invalid");
        response.Headers.WwwAuthenticate.Should().ContainSingle(header => header.Scheme == "Bearer");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ChefCannotUploadPhotos(bool afterRoleChange)
    {
        using var client = factory.CreateUploadClient();
        factory.AuthService.Role = afterRoleChange ? "Manager" : "Chef";
        if (afterRoleChange)
        {
            using var allowed = await UploadAsync(client, PhotoSamples.Png, "image/png");
            allowed.StatusCode.Should().Be(HttpStatusCode.Created);
            factory.AuthService.Role = "Chef";
        }

        using var response = await UploadAsync(client, PhotoSamples.Png, "image/png");

        await AssertErrorAsync(response, HttpStatusCode.Forbidden, "access.forbidden");
        response.Headers.GetValues("X-Current-Role").Should().Equal("Chef");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UploadReturnsTemporaryErrorWhenAccessCannotBeChecked(bool invalidResponse)
    {
        using var client = factory.CreateUploadClient();
        factory.AuthService.SessionError = invalidResponse
            ? CommunicationErrors.InvalidResponse()
            : CommunicationErrors.ServiceUnavailable();

        try
        {
            using var response = await UploadAsync(client, PhotoSamples.Png, "image/png");

            await AssertErrorAsync(response, HttpStatusCode.ServiceUnavailable, "session.unavailable");
            response.Headers.WwwAuthenticate.Should().BeEmpty();
        }
        finally
        {
            factory.AuthService.SessionError = null;
        }
    }

    [Fact]
    public async Task UploadRejectsNonMultipartContent()
    {
        factory.AuthService.Role = "Manager";
        using var client = factory.CreateUploadClient();
        using var content = new StringContent("Not multipart content");

        using var response = await client.PostAsync("/photos", content, TestContext.Current.CancellationToken);

        await AssertErrorAsync(response, HttpStatusCode.UnsupportedMediaType, "request.invalid");
    }

    [Fact]
    public async Task UploadRejectsMultipleFiles()
    {
        factory.AuthService.Role = "Manager";
        using var client = factory.CreateUploadClient();
        using var form = new MultipartFormDataContent();
        form.Add(new ByteArrayContent(PhotoSamples.Png), "photo", "first.png");
        form.Add(new ByteArrayContent(PhotoSamples.Png), "photo", "second.png");

        using var response = await client.PostAsync("/photos", form, TestContext.Current.CancellationToken);

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "photo.file_required");
    }

    [Theory]
    [InlineData("empty")]
    [InlineData("text")]
    [InlineData("truncated")]
    [InlineData("no_end_chunk")]
    [InlineData("bad_end_checksum")]
    public async Task UploadRejectsInvalidImages(string kind)
    {
        factory.AuthService.Role = "Manager";
        var bytes = kind switch
        {
            "empty" => [],
            "text" => Encoding.UTF8.GetBytes("Not a photo"),
            "no_end_chunk" => PhotoSamples.Png[..^12],
            "bad_end_checksum" => [.. PhotoSamples.Png.AsSpan(0, PhotoSamples.Png.Length - 1), 0],
            _ => PhotoSamples.Png[..40],
        };
        using var client = factory.CreateUploadClient();
        using var response = await UploadAsync(client, bytes, "image/png");

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "photo.invalid_image");
    }

    [Fact]
    public async Task UploadRejectsPhotosOverThePixelLimit()
    {
        factory.AuthService.Role = "Manager";
        var photo = Convert.FromBase64String(
            "iVBORw0KGgoAAAANSUhEUgAAD6EAAA+gCAIAAACO3x9rAAAADElEQVR4nGM4FaAAAAMiATvmUqYLAAAAAElFTkSuQmCC");
        using var client = factory.CreateUploadClient();
        using var response = await UploadAsync(client, photo, "image/png");

        await AssertErrorAsync(response, HttpStatusCode.BadRequest, "photo.too_many_pixels");
    }

    [Fact]
    public async Task UploadRejectsFilesLargerThanFiveMebibytes()
    {
        factory.AuthService.Role = "Manager";
        var oversized = new byte[5 * 1024 * 1024 + 1];
        using var client = factory.CreateUploadClient();
        using var response = await UploadAsync(client, oversized, "image/png");

        await AssertErrorAsync(response, HttpStatusCode.RequestEntityTooLarge, "photo.too_large");
    }

    [Fact]
    public async Task UploadDoesNotReturnAnIdWhenSavingFails()
    {
        factory.AuthService.Role = "Manager";
        using var client = factory.CreateUploadClient();
        await factory.PauseDatabaseAsync();

        try
        {
            using var response = await UploadAsync(client, PhotoSamples.Png, "image/png");

            response.StatusCode.Should().Be(HttpStatusCode.InternalServerError);
            var envelope = await response.Content.ReadFromJsonAsync<Envelope<UploadPhotoResponse>>(
                TestContext.Current.CancellationToken);
            envelope!.Result.Should().BeNull();
            envelope.Error.Should().NotBeNull();
        }
        finally
        {
            await factory.ResumeDatabaseAsync();
        }
    }

    private static async Task AssertErrorAsync(HttpResponseMessage response, HttpStatusCode status, string code)
    {
        response.StatusCode.Should().Be(status);
        var envelope = await response.Content.ReadFromJsonAsync<Envelope<UploadPhotoResponse>>(
            TestContext.Current.CancellationToken);
        envelope!.Result.Should().BeNull();
        envelope.Error!.Messages.Should().ContainSingle(message => message.Code == code);
    }

    private static async Task<HttpResponseMessage> UploadAsync(HttpClient client, byte[] bytes, string mediaType)
    {
        using var form = new MultipartFormDataContent();
        using var photo = new ByteArrayContent(bytes);
        photo.Headers.ContentType = new MediaTypeHeaderValue(mediaType);
        form.Add(photo, "photo", "photo");
        return await client.PostAsync("/photos", form, TestContext.Current.CancellationToken);
    }
}
