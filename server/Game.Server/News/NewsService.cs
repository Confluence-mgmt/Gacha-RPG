using Game.Config;
using Game.Contracts;
using Game.Server.Privacy;
using MagicOnion;
using MagicOnion.Server;

namespace Game.Server.News;

[AsksNobody("the news are the same for everybody and offer nothing for money", nameof(GetNews))]
public sealed class NewsService(GameConfig config, TimeProvider clock) : ServiceBase<INewsService>, INewsService
{
    public UnaryResult<GetNewsReply> GetNews()
    {
        var now = clock.GetUtcNow();
        return UnaryResult.FromResult(new GetNewsReply
        {
            NowMs = now.ToUnixTimeMilliseconds(),
            News =
            [
                .. config.Tables.NewsItemTable.All.Select(one => (News: one, Starts: Moment.Read(one.StartsAt), Ends: Moment.Read(one.EndsAt)))
                    .Where(one => one.Starts <= now && now < one.Ends)
                    .OrderByDescending(one => one.Starts).ThenBy(one => one.News.Id, StringComparer.Ordinal)
                    .Select(one => new NewsInfo
                    {
                        Id = one.News.Id,
                        Kind = one.News.Kind,
                        StartsAtMs = one.Starts.ToUnixTimeMilliseconds(),
                        EndsAtMs = one.Ends.ToUnixTimeMilliseconds(),
                        Title = one.News.Title,
                        Text = one.News.Text,
                        Picture = one.News.Picture,
                        Place = one.News.Place,
                    }),
            ],
        });
    }
}
