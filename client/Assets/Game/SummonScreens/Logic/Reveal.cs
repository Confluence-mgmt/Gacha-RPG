using System;
using System.Collections.Generic;
using System.Linq;
using Game.Contracts;
using Game.Menu;

namespace Game.SummonScreens
{
    /// <summary>One thing that was pulled, as the reveal shows it.</summary>
    public sealed class RevealCard
    {
        public RevealCard(string id, SummonTier tier, bool featured, bool isNew, ReceivedAs @as)
        {
            Id = id;
            Tier = tier;
            Featured = featured;
            IsNew = isNew;
            As = @as;
        }

        public string Id { get; }
        public SummonTier Tier { get; }
        public bool Featured { get; }

        /// <summary>The player has no other one of it.</summary>
        public bool IsNew { get; }
        public ReceivedAs As { get; }

        /// <summary>The run stops for it, also in a pull of eleven.</summary>
        public bool IsBig => Tier >= SummonTier.Star5;

        /// <summary>
        /// Skip stops here all the same: the rarest there is. For heroes that is an Ascended one, and the one of the banner when he is new: every other has 5 stars as well (R83), and a Skip that
        /// stopped at each new one was none. An item cannot be more than 5 stars, so a new one of those is as rare.
        /// </summary>
        public bool StopsSkip => Tier >= SummonTier.Ascended || IsNew && (Featured || IsBig && !Things.IsUnit(Id));

        /// <summary>
        /// In the order in which they are shown, the best last. Works before and after the player has taken the answer: an answer that was
        /// lost comes when the box holds its units already.
        /// </summary>
        public static RevealCard[] Of(PullReply reply, PlayerStore player)
        {
            var lines = reply.Received.Lines;
            var mine = new HashSet<long>(lines.Where(l => l.Unit != null).Select(l => l.Unit!.Id).Concat(lines.Where(l => l.Item != null).Select(l => l.Item!.Id)));
            var had = new HashSet<string>(player.Units.Where(u => !mine.Contains(u.Id)).Select(u => u.Unit).Concat(player.Items.Where(i => !mine.Contains(i.Id)).Select(i => i.Item)));
            var cards = new List<RevealCard>();
            for (var i = 0; i < reply.Pulls.Length; i++)
            {
                var pull = reply.Pulls[i];
                var how = i < lines.Length ? lines[i].As : ReceivedAs.Unit;
                cards.Add(new RevealCard(pull.Id, pull.Tier, pull.Featured, had.Add(pull.Id) && how != ReceivedAs.UnitAsTokens, how));
            }
            // Whoever is shown for the first time is new, and his others of this pull come right behind him (T-276): they came before him, as if the player had known him. Who is new and came once is later
            // still, so that the last one is new whenever there is such a one. OrderBy keeps the order of those that are equal.
            var news = new HashSet<string>(cards.Where(c => c.IsNew).Select(c => c.Id));
            return cards.GroupBy(c => (c.Tier, c.Featured, c.Id)).Select(g => g.OrderByDescending(c => c.IsNew).ToArray())
                .OrderBy(g => g[0].Tier).ThenBy(g => g[0].Featured).ThenBy(g => !news.Contains(g[0].Id) ? 0 : g.Length > 1 ? 1 : 2).SelectMany(g => g).ToArray();
        }
    }

    public enum Beat
    {
        /// <summary>The portal waits for the player, as long as it takes.</summary>
        Wait,

        /// <summary>It bursts open, and nothing else happens.</summary>
        Open,

        /// <summary>Rings of light, as many as the one that comes next has stars, in its color.</summary>
        Rings,

        /// <summary>One of the many of a pull of ten, quickly.</summary>
        Run,

        /// <summary>One of the many for whom the run stops a moment: he is new, or rarer than the others. Long enough to read his name and "New".</summary>
        Meet,

        /// <summary>Somebody steps out of it and stands before the player.</summary>
        Arrive,

        /// <summary>The whole picture and the name. Only somebody new.</summary>
        Art,

        /// <summary>All of them, until the player goes.</summary>
        All,
    }

    /// <summary>
    /// What the portal does and when (docs/DESIGN_ADDON.md, 8). No picture in it: a test plays ten thousand pulls. The light always tells the
    /// truth about the one that comes right after it, never about a later one.
    /// </summary>
    public sealed class Reveal
    {
        // Milliseconds, from the table of the add-on.
        public const float OpenTime = 400, RingsTime = 1200, ArriveTime = 1000, ArtTime = 1500, RunTime = 350;

        /// <summary>
        /// For whom the run stops. The add-on gives the whole show to the 5 stars among eleven, one or two; with R83 that was everybody, and eleven took 37 s. So the whole show is for the best one,
        /// who comes last, and for each Ascended one. At the most that is 1.6 s of opening, ten of these and 4.1 s for the last: Longest.
        /// </summary>
        public const float MeetTime = 800, Longest = 14_000;

        /// <summary>
        /// So long the one whom nobody may miss stands there before a tap leads on from him: he has landed after a third of a second, and is seen. And a second tap so soon after the one that led to him was
        /// not meant for him at all (T-281: a quick second tap on Skip ran past a new hero before he had stepped out of the light).
        /// </summary>
        public const float SeenTime = 700, TwiceTime = 350;

        private readonly List<(Beat Beat, int Card)> _steps = new List<(Beat, int)>();
        private int _at;

        /// <summary>Since the last tap that led somewhere.</summary>
        private float _sinceTap = float.PositiveInfinity;

        /// <param name="cards">In the order of RevealCard.Of.</param>
        public Reveal(IReadOnlyList<RevealCard> cards)
        {
            Cards = cards;
            _steps.Add((Beat.Wait, 0));
            // The show is for the last one. When that is only one more of somebody new, it is for him, and the others of him run by after it.
            var best = cards.Count - 1;
            while (best > 0 && !cards[best].IsNew && cards[best - 1].Id == cards[best].Id && cards[best - 1].Tier == cards[best].Tier) best--;
            if (best < 0 || !cards[best].IsNew) best = cards.Count - 1;
            for (var i = 0; i < cards.Count; i++)
            {
                var alone = i == best && (cards.Count == 1 || cards[i].IsBig) || cards[i].Tier >= SummonTier.Ascended;
                if (alone || i == 0)
                {
                    _steps.Add((Beat.Open, i));
                    _steps.Add((Beat.Rings, i));
                }
                _steps.Add((alone ? Beat.Arrive : cards[i].IsBig && (cards[i].IsNew || cards[i].Tier > cards[0].Tier) ? Beat.Meet : Beat.Run, i));
                if (alone && cards[i].IsNew) _steps.Add((Beat.Art, i));
            }
            _steps.Add((Beat.All, Math.Max(0, cards.Count - 1)));
        }

        public IReadOnlyList<RevealCard> Cards { get; }
        public Beat Beat => _steps[_at].Beat;

        /// <summary>Its number in Cards.</summary>
        public int Card => _steps[_at].Card;

        /// <summary>The card whose portal opened last, also when a long frame ran past the opening. -1: none yet.</summary>
        public int LastOpened { get; private set; } = -1;

        /// <summary>Milliseconds in this step.</summary>
        public float Since { get; private set; }

        /// <summary>3, 4 or 5. An Ascended one has five too, and the portal tears the air open.</summary>
        public static int RingsOf(SummonTier tier) => tier == SummonTier.Star3 ? 3 : tier == SummonTier.Star4 ? 4 : 5;

        /// <summary>A color of the look for each tier, for everything that tells it: rings, frames, signs.</summary>
        public static string TintOf(SummonTier tier) => tier switch
        {
            SummonTier.Star3 => "edge",
            SummonTier.Star4 => "crystal",
            SummonTier.Star5 => "gold",
            _ => "element_dark",
        };

        public static float TimeOf(Beat beat) => beat switch
        {
            Beat.Open => OpenTime,
            Beat.Rings => RingsTime,
            Beat.Run => RunTime,
            Beat.Meet => MeetTime,
            Beat.Arrive => ArriveTime,
            Beat.Art => ArtTime,
            _ => float.PositiveInfinity,
        };

        public void Advance(float milliseconds)
        {
            Since += milliseconds;
            _sinceTap += milliseconds;
            while (Since >= TimeOf(Beat))
            {
                Since -= TimeOf(Beat);
                Enter(_at + 1);
                if (Beat == Beat.All) Since = 0;
            }
        }

        /// <summary>The ring is turned all the way.</summary>
        public void Open()
        {
            if (Beat == Beat.Wait) Go(_at + 1);
        }

        /// <summary>A tap goes on at once: while the portal still opens to the one who comes, and from him to the next.</summary>
        public void Hurry()
        {
            if (Beat == Beat.Wait || Beat == Beat.All || Holds) return;
            Go(Opens ? _steps.FindIndex(_at, s => s.Beat != Beat.Open && s.Beat != Beat.Rings) : _at + 1);
        }

        /// <summary>How long it takes when nobody taps, from the moment it opens.</summary>
        public float Lasts => _steps.Where(s => s.Beat != Beat.Wait && s.Beat != Beat.All).Sum(s => TimeOf(s.Beat));

        private bool Opens => Beat == Beat.Open || Beat == Beat.Rings;

        /// <summary>A tap does not lead on from here yet: somebody whom nobody may miss has not been seen.</summary>
        private bool Holds => Beat != Beat.Wait && Beat != Beat.All && (Cards[Card].StopsSkip || Cards[Card].IsNew && (Beat == Beat.Arrive || Beat == Beat.Art)) && (Opens ? _sinceTap < TwiceTime : Since < SeenTime);

        /// <summary>To the next one that nobody may miss, or to the end. While the portal opens to such a one it leads to him, and from him on only when he has been seen.</summary>
        public void Skip()
        {
            if (Holds) return;
            if (Opens && Cards[Card].StopsSkip)
            {
                Hurry();
                return;
            }
            // To the first moment of his own, whether the portal opens for him alone or the run stops for him. From him it goes on to the next, and not to his second moment.
            var here = Beat == Beat.Wait ? -1 : Card;
            var to = _steps.FindIndex(s => s.Beat != Beat.Wait && s.Beat != Beat.All && s.Card > here && Cards[s.Card].StopsSkip);
            Go(to >= 0 ? to : _steps.Count - 1);
        }

        private void Go(int step)
        {
            Enter(step);
            (Since, _sinceTap) = (0, 0);
        }

        private void Enter(int step)
        {
            _at = step;
            if (Beat == Beat.Open) LastOpened = Card;
        }
    }
}
