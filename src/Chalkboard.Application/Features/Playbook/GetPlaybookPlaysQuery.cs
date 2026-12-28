using Chalkboard.Core.Common;
using Chalkboard.Core.Playbook;
using Chalkboard.Data.Playbook;
using Mediator;

namespace Chalkboard.Application.Features.Playbook;

public sealed record GetPlaybookPlaysQuery : IQuery<Result<IReadOnlyList<PlaybookPlay>>>;

public sealed class GetPlaybookPlaysQueryHandler(PlaybookService playbookService)
    : IQueryHandler<GetPlaybookPlaysQuery, Result<IReadOnlyList<PlaybookPlay>>>
{
    public async ValueTask<Result<IReadOnlyList<PlaybookPlay>>> Handle(
        GetPlaybookPlaysQuery query,
        CancellationToken cancellationToken) =>
        await playbookService.GetAllPlaysAsync(cancellationToken);
}
