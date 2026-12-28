using Game.Contracts;
using Game.Server.Data;
using Game.Server.Hosting;
using Game.Server.Privacy;
using MagicOnion;

namespace Game.Server.PlayerNames;

[AsksNobody("whoever sees a bad name may say so, a child most of all. It types nothing and meets nobody by it", nameof(ReportName))]
public sealed class NameReportService(ChangeHandler changes, NamePlaces places, NameTermsNow terms, TimeProvider clock) : PlayerServiceBase<INameReportService>(changes), INameReportService
{
    [Switch(StaysOpen = "Nobody waits with the report of a bad name until something is open again, and least of all while names are switched off because of them")]
    public async UnaryResult<NameReportedReply> ReportName(ReportNameRequest request)
    {
        if (request is null || request.From == NamePlace.None || !Enum.IsDefined(request.From)) throw RefusedException.BadRequest();
        // What was sent decides this, before anybody is looked for.
        if (string.IsNullOrEmpty(request.Name)) throw NameTerms.Refused(NameReportsErrorCodes.NoName);
        return await ChangeAsync("PlayerNames.Report", request, mine => places.FindAsync(mine, request), async (mine, other) =>
        {
            // Once more under the locks of both: the name may be another one by now, and the account gone.
            if (await places.FindAsync(mine, request) is not { } about) throw RefusedException.NotFound();
            if (about == mine.PlayerId) throw NameTerms.Refused(NameReportsErrorCodes.Self);
            if (about != other?.PlayerId || await NameStore.FindAsync(mine.Command, about, mine.Cancel) is not { Name: { } name, Mark: var mark }) throw RefusedException.NotFound();
            if (terms.Now?.Reports is not { } rules) throw NameTerms.Refused(PrivacyErrorCodes.Closed);
            var now = clock.GetUtcNow();
            if (!await NameReports.HasAsync(mine, about, mark))
            {
                if (await NameReports.CountAsync(mine, now.AddDays(-1)) >= rules.PerDay) throw NameTerms.Refused(NameReportsErrorCodes.TooMany);
                await NameReports.AddAsync(mine, about, mark, name, request.From, now);
            }
            return new NameReportedReply { Done = true };
        });
    }
}
