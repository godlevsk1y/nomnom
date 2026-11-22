using Godleback.Shared.Core.Abstractions;

namespace FileService.Core.Features.Photos.Queries.GetPhoto;

public record GetPhotoQuery(Guid PhotoId) : IQuery;
