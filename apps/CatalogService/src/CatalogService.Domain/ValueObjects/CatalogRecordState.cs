using CSharpFunctionalExtensions;
using Godleback.Shared.Kernel.Errors;

namespace CatalogService.Domain.ValueObjects;

public sealed record CatalogRecordState
{
    public Guid? AuthorId { get; private init; }
    public Guid? LastEditorId { get; private init; }
    public DateTimeOffset LastModifiedAt { get; private init; }
    public DateTimeOffset? DeletedAt { get; private init; }
    public bool IsDeleted => DeletedAt.HasValue;

    private CatalogRecordState() { }

    internal static Result<CatalogRecordState, Error> Create(Guid authorId, DateTimeOffset createdAt)
    {
        if (authorId == Guid.Empty)
        {
            return Error.Validation(new ErrorMessage("catalog.author.required", "Укажите автора."));
        }

        return new CatalogRecordState
        {
            AuthorId = authorId,
            LastEditorId = authorId,
            LastModifiedAt = createdAt,
        };
    }

    internal Result<CatalogRecordState, Error> Edit(Guid editorId, DateTimeOffset modifiedAt)
    {
        if (IsDeleted)
        {
            return Error.NotFound(new ErrorMessage("catalog.record.not_found", "Запись не найдена."));
        }

        if (editorId == Guid.Empty)
        {
            return Error.Validation(new ErrorMessage("catalog.editor.required", "Укажите редактора."));
        }

        return this with { LastEditorId = editorId, LastModifiedAt = modifiedAt };
    }

    internal CatalogRecordState MarkDeleted(DateTimeOffset deletedAt) =>
        IsDeleted ? this : this with { DeletedAt = deletedAt };

    internal CatalogRecordState ClearAccountReferences(Guid accountId) => this with
    {
        AuthorId = AuthorId == accountId ? null : AuthorId,
        LastEditorId = LastEditorId == accountId ? null : LastEditorId,
    };
}
