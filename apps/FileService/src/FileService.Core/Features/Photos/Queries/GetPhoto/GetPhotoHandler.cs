using CSharpFunctionalExtensions;
using Dapper;
using FileService.Contracts.Photos;
using FileService.Core.Database;
using Godleback.Shared.Core.Abstractions;
using Godleback.Shared.Kernel.Errors;

namespace FileService.Core.Features.Photos.Queries.GetPhoto;

public sealed class GetPhotoHandler(IDbConnectionFactory connectionFactory)
    : IQueryHandler<GetPhotoQuery, Result<PhotoContent, Error>>
{
    public async Task<Result<PhotoContent, Error>> Handle(
        GetPhotoQuery query, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT media_type AS MediaType, content
            FROM photos
            WHERE id = @PhotoId
            """;

        using var connection = await connectionFactory.OpenConnectionAsync(cancellationToken);
        var command = new CommandDefinition(sql, new { query.PhotoId }, cancellationToken: cancellationToken);
        var photo = await connection.QuerySingleOrDefaultAsync<PhotoContent>(command);
        return photo is null ? PhotoErrors.NotFound() : photo;
    }
}
