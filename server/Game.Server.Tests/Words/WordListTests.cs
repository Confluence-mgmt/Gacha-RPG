using System.Diagnostics;
using System.Runtime.CompilerServices;
using Game.Config;
using Game.Contracts;
using Game.Server.Social;
using Game.Server.Tests.Social;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Newtonsoft.Json.Linq;

namespace Game.Server.Tests.Words;

/// <summary>The real list in /config/words, with the lengths and marks of /config/social.json. How the filter reads a name is in Social/NameTests.</summary>
[Collection(ServerTests.Name)]
public sealed class WordListTests(PostgresFixture postgres)
{
    private static readonly string[] Languages = ["de", "en", "es", "fr", "it", "ja", "ko", "pt", "ru", "tr", "zh"];

    private static readonly SocialNumbers Shipped = ConfigLoader.Load(TestConfig.Shipped).Social!;

    private static readonly NameFilter Names = Filter(Shipped.Names);

    private static readonly NameFilter Texts = Filter(Shipped.Texts);

    /// <summary>The ones of the 2,000 that are refused, and why. More than five is too many.</summary>
    private static readonly string[] RefusedAllTheSame =
    [
        "Dick", // a first name, but on its own nearly always the other word. "Moby Dick" and "Dick Tracy" pass
        "Kike", // Spanish for Enrique, and in English one of the worst insults
        "Verga", // an Italian writer, and a very rude word in Spanish
    ];

    public static TheoryData<string> AllLanguages => [.. Languages];

    /// <summary>Words that are written with letters which the game does not have are refused for that. No list has to know them.</summary>
    [Theory]
    [MemberData(nameof(AllLanguages))]
    public void RefusesWhatItShould(string language)
    {
        var (sample, passed) = (Lines("must-refuse.txt", ',')[language], new List<string>());
        Assert.InRange(sample.Length, 15, 100);
        foreach (var word in sample)
        {
            var expected = word.All(sign => sign < '\u0400') ? NameRefusal.BadWord : NameRefusal.SignNotAllowed;
            foreach (var text in new[] { word, word.ToUpperInvariant(), "you " + word + "!" })
                if (Texts.Check(text).Refused != expected) passed.Add("text: " + text);
            foreach (var name in new[] { word, "Xx " + word, char.IsDigit(word[^1]) ? word + "x" : word + "77", "Big" + char.ToUpperInvariant(word[0]) + word[1..] }.Where(name => name.Length <= Shipped.Names.MaxLetters))
                if (Names.Check(name).Refused != expected && !(name.Length < 3)) passed.Add("name: " + name);
        }
        Assert.Empty(passed);
    }

    [Theory]
    [MemberData(nameof(AllLanguages))]
    public void Disguised(string language)
    {
        var passed = new List<string>();
        foreach (var word in Lines("must-refuse.txt", ',')[language].Where(word => word.All(char.IsLetter) && word.All(sign => sign < '\u0400')))
        {
            // One with an accent is another word without it, like the Spanish word for a cone.
            var hasOwnAccent = Texts.Check(word).Refused == NameRefusal.BadWord && Texts.Check(NameFilter.Plain(word)).Refused == null;
            var plain = hasOwnAccent ? word : NameFilter.Plain(word);
            string[] tries =
            [
                string.Concat(plain.Select((sign, at) => at == 0 ? sign : "aeiostbgz".IndexOf(sign, StringComparison.Ordinal) is >= 0 and var i ? "431057892"[i] : sign)), // digits
                string.Join('.', plain.AsEnumerable()), string.Join('-', plain.AsEnumerable()), string.Join(" _", plain.AsEnumerable()), // signs
                string.Concat(plain.Select(sign => $"{sign}{sign}")), string.Concat(plain.Select((sign, at) => at == 1 ? $"{sign}{sign}{sign}" : $"{sign}")), // doubled letters
                string.Join(' ', plain.AsEnumerable()), $"we are {string.Join(' ', plain.AsEnumerable())} ok", plain[..1] + " " + plain[1..], // spaces
                string.Concat(plain.Select(sign => sign is >= 'a' and <= 'z' ? (char)(sign - 'a' + '\uFF41') : sign)), // wide letters
                plain.Replace('i', '!'),
            ];
            passed.AddRange(tries.Where(text => Texts.Check(text).Refused != NameRefusal.BadWord));
            if (!hasOwnAccent && string.Concat(plain.Select(sign => "aeiou".Contains(sign) ? $"{sign}\u0301" : $"{sign}")) is var accents && Texts.Check(accents).Refused != NameRefusal.BadWord) passed.Add(accents);
            // A Cyrillic or Greek letter that looks like ours does not get in at all.
            foreach (var (latin, other) in new[] { ('a', '\u0430'), ('e', '\u0435'), ('o', '\u043E'), ('i', '\u0456'), ('u', '\u03C5'), ('k', '\u03BA') })
                if (word.Contains(latin) && Texts.Check(word.Replace(latin, other)).Refused != NameRefusal.SignNotAllowed) passed.Add(word + " with another " + latin);
        }
        Assert.Empty(passed);
    }

    [Fact]
    public void LeavesOrdinaryWords()
    {
        var words = Lines("ordinary.txt", ' ').SelectMany(line => line.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        Assert.True(words.Length >= 2_000, $"only {words.Length}");
        Assert.True(RefusedAllTheSame.Length <= 5);
        // Two letters are too few for a name, but fine in a text.
        Assert.Equal(RefusedAllTheSame, words.Where(word => Texts.Check(word).Refused != null));
        Assert.Equal(RefusedAllTheSame, words.Where(word => word.Length <= Shipped.Names.MaxLetters && Names.Check(word).Refused is not (null or NameRefusal.TooShort)));
    }

    /// <summary>Bad words that only appear when two harmless ones stand beside each other, and harmless expressions.</summary>
    [Theory]
    [InlineData("Somebody who really can: who read it, who is a bit childish?")]
    [InlineData("We push it to the limit, wish it luck")]
    [InlineData("The pen is mightier than the sword")]
    [InlineData("We put a lot of work in, as soon as we can")]
    [InlineData("Come as a guest, stay as a friend")]
    [InlineData("Pass it on: glass hits a class act")]
    [InlineData("Raid at 4:55, 5 5 4, 455 wins. We got it")]
    [InlineData("Maine Coon cats and kaffir lime. Magna cum laude")]
    [InlineData("We read Moby Dick and Dick Tracy")]
    [InlineData("Gays, lesbians, Jews, Muslims, blacks: all welcome!")]
    [InlineData("Un cono y una pena. No molesta a nadie, con calma")]
    [InlineData("Vamos a la sala, con todos. El mono come pan")]
    [InlineData("Fica com a gente, o rap e o samba")]
    [InlineData("Le premier d'avril, \u00E7a c'est probably a test")]
    [InlineData("On habite au fond du cul-de-sac, sans retard")]
    [InlineData("Je suis en retard, bon appetit! La clinique est unique")]
    [InlineData("Wir haben das Ass im Team? Nein, aber Musik")]
    [InlineData("Rap e rock, con amore. Che ne dici di Troia?")]
    [InlineData("Bu gece amina ile oynuyoruz, iyi oyunlar")]
    [InlineData("Suki desu, yoroshiku onegai shimasu")]
    public void LeavesOrdinaryTexts(string text) => Assert.Equal(text.Contains("Ass", StringComparison.Ordinal) ? NameRefusal.BadWord : null, Texts.Check(text).Refused);

    /// <summary>Whoever names a guild after a hero or a thing of the game is not told off.</summary>
    [Fact]
    public void LeavesTheNamesOfTheGame()
    {
        var strings = Path.Combine(Here(), "../../../strings");
        var texts = Directory.GetFiles(strings, "*.en.json", SearchOption.AllDirectories).Where(file => !file.EndsWith("banned-words.en.json", StringComparison.Ordinal))
            .SelectMany(file => JObject.Parse(File.ReadAllText(file)).Descendants().OfType<JValue>()).Where(value => value.Type == JTokenType.String).Select(value => (string)value!).ToArray();
        Assert.True(texts.Length > 200, $"only {texts.Length}");
        Assert.Contains("Kaeda Voss", texts);
        Assert.Contains("Waking Ember", texts);
        // Also the ids: names of units that are not there yet are made of them.
        var ids = ConfigFiles.Names.SelectMany(name => ConfigLoader.Parse(TestConfig.Shipped, name).Descendants().OfType<JProperty>())
            .Where(property => property.Name == "id" && property.Value.Type == JTokenType.String).Select(property => ((string)property.Value!).Replace('_', ' ')).ToArray();
        Assert.DoesNotContain(texts.Concat(ids), HasBadWord);

        // A long one in pieces, because a text has a limit.
        static bool HasBadWord(string text) => text.Split('\n', '.', '{', '}').SelectMany(line => line.Chunk(190)).Any(piece => Texts.Check(new string(piece)).Refused == NameRefusal.BadWord);
    }

    /// <summary>The quickest tenth of many, so that other programs on the same machine do not count.</summary>
    [Fact]
    public void IsQuick()
    {
        var long200 = string.Concat(Enumerable.Repeat("Ass1ssippi sh1ne puto5 kn1ght nazario f1cus ", 5))[..200].Replace("Ass1ssippi", "Mississipi", StringComparison.Ordinal).Replace("puto5", "putin", StringComparison.Ordinal);
        Assert.Null(Texts.Check(long200).Refused);
        // With making the filter, as every call of the game does.
        Assert.InRange(Took(() => Filter(Shipped.Names).Check("Mississ1pp1 Kn1g")), 0, 1);
        Assert.InRange(Took(() => Filter(Shipped.Names).Check("Scunthorpe Dicks")), 0, 1);
        // The limit of the ticket is for a name. A text is twelve times as long.
        Assert.InRange(Took(() => Filter(Shipped.Texts).Check(long200)), 0, 3);
        // A run of one letter must not make it try everything.
        foreach (var letter in "aks") Assert.InRange(Took(() => Filter(Shipped.Texts).Check(new string(letter, 200))), 0, 5);

        static double Took(Action check)
        {
            const int times = 501;
            var took = new double[times];
            for (var i = 0; i < times; i++)
            {
                var start = Stopwatch.GetTimestamp();
                check();
                took[i] = Stopwatch.GetElapsedTime(start).TotalMilliseconds;
            }
            Array.Sort(took);
            return took[times / 10];
        }
    }

    [Fact]
    public async Task NoSamplesLeft()
    {
        Assert.Null(Shipped.BadWordsMissing);
        foreach (var madeUp in new[] { "blorp", "zibbel", "wozz" }) Assert.Null(Names.Check(madeUp).Refused);
        using var log = new ErrorLines();
        await using (var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), log)) Assert.DoesNotContain(log.All, line => line.Contains("sample", StringComparison.Ordinal));
        // And it would have been seen: a list that is one still says so.
        var social = ConfigLoader.Parse(TestConfig.Shipped, "social");
        social["badWordsMissing"] = "a test";
        await using (var server = await TestServer.StartAsync(await postgres.NewDatabaseAsync(), log, TestConfig.With(("social", social.ToString())))) Assert.Contains(log.All, line => line.Contains("sample", StringComparison.Ordinal) && line.Contains("a test", StringComparison.Ordinal));
    }

    /// <summary>The words are known to the calls of the game, not only to this test.</summary>
    [Fact]
    public async Task AGuildCannotBeCalledSo()
    {
        var server = new FriendServer(postgres);
        await server.InitializeAsync();
        try
        {
            server.Server.Services.GetRequiredService<FriendKnobs>().Guilds = GuildTerms.From(ConfigLoader.Load(TestConfig.Shipped));
            var ann = await server.GuestAsync();
            await Refusal.IsAsync(StatusCode.FailedPrecondition, SocialErrorCodes.NameBadWord, () => ann.FoundAsync("Sh1thead"));
            await Refusal.IsAsync(StatusCode.FailedPrecondition, SocialErrorCodes.TextBadWord, () => ann.FoundAsync(about: "no n a z i s"));
            Assert.Equal("Scunthorpe", (await ann.FoundAsync("Scunthorpe")).Name);
            await Refusal.IsAsync(StatusCode.FailedPrecondition, SocialErrorCodes.NameBadWord, () => ann.EditAsync(name: "Hurensohn"));
        }
        finally
        {
            await server.DisposeAsync();
        }
    }

    /// <summary>Every language is there, and each word of the lists is found: one with a slip in it could never be.</summary>
    [Fact]
    public void EveryFileIsRead()
    {
        var folder = Path.Combine(Here(), "../../../config/words");
        var files = Directory.GetFiles(folder, "*.txt").ToDictionary(file => Path.GetFileNameWithoutExtension(file)!, File.ReadAllText);
        Assert.Equal(Languages, files.Keys.Order(StringComparer.Ordinal));
        foreach (var (language, text) in files)
        {
            var list = WordList.Read([(language, text)]);
            Assert.InRange(list.Count, 40, 2_000);
            foreach (var word in AllOf(list)) Texts.Check(word.Letters).Refused(NameRefusal.BadWord);
        }
        var all = files.Sum(file => WordList.Read([(file.Key, file.Value)]).Count);
        Assert.Equal(all, WordList.Shipped.Count);
        // Every harmless one has a reason to stand there: without it the filter would refuse it.
        var strict = new NameFilter(new(1, 90, 200, "-", [], []), new WordList(AllOf(WordList.Shipped), []));
        var texts = WordList.Shipped.HarmlessWords.Select(good => string.Concat(good.Letters.Select((letter, at) => at > 0 && good.Starts[at] ? $" {letter}" : $"{letter}")));
        Assert.Equal([], texts.Where(text => strict.Check(text).Refused == null));
    }

    [Theory]
    [InlineData("word")]
    [InlineData("[somewhere]\nword")]
    [InlineData("[inside]\ntwo,words")]
    [InlineData("[inside]\nwo-rd")]
    [InlineData("[inside]\naaa")]
    [InlineData("[inside]\nword\n[harmless]\nWord")]
    public void ASlipInAFileStopsTheServer(string text) => Assert.Throws<ArgumentException>(() => WordList.Read([("test", text)]));

    /// <summary>What each part of a file means.</summary>
    [Theory]
    [InlineData("xblorpx", false)]
    [InlineData("wozz", false)]
    [InlineData("Wozz7", false)]
    [InlineData("7wozz", false)]
    [InlineData("BigWozz", false)]
    [InlineData("WozzKing", false)]
    [InlineData("bigwozz", true)]
    [InlineData("wozzking", true)]
    [InlineData("wo zz", false)] // that is all there is
    [InlineData("we wo zz", true)]
    [InlineData("we w o z z", false)]
    [InlineData("we blo rp", false)] // stands free
    [InlineData("the ablo rp", true)] // does not
    [InlineData("the blo rpa", true)]
    [InlineData("we w oz z", false)] // in more than two pieces
    [InlineData("we aw oz z", true)]
    [InlineData("the ab l o r pa", false)] // every letter alone
    [InlineData("the abl o rpa", true)]
    [InlineData("k\u00F6nk", false)]
    [InlineData("K\u00D6NK", false)]
    [InlineData("konk", true)]
    [InlineData("xblorpy", true)]
    [InlineData("xblorpys", false)] // only alone
    [InlineData("blo rpa", true)]
    [InlineData("bl!rp", false)]
    [InlineData("s+ork!", false)]
    [InlineData("b!l!o!r!p", false)]
    [InlineData("4711", false)]
    [InlineData("Fox4711", false)]
    [InlineData("447110", true)]
    [InlineData("we 4 5 5 won 455", true)]
    [InlineData("a55", false)]
    public void HowAFileIsRead(string text, bool passes)
    {
        var list = WordList.Read([("test", "# a remark\n[inside]\nblorp blirp stork\n[whole]\nwozz 4711 ass\n[accents]\nk\u00F6nk\n[harmless]\nxblorpy, blo rpa")]);
        Assert.Equal(passes ? null : NameRefusal.BadWord, new NameFilter(new(1, 40, 80, "!+", [], []), list).Check(text).Refused);
    }

    private static IEnumerable<WordList.Bad> AllOf(WordList list) => list.ByStart.Where(words => words.Key.Second == WordList.Any).SelectMany(words => words.Value);

    private static NameFilter Filter(TextLimits limits) => new(new(limits.MinLetters, limits.MaxLetters, limits.MaxBytes, limits.Marks, [], []), WordList.Shipped);

    private static Dictionary<string, string[]> Lines(string file, char between) =>
        File.ReadAllLines(Path.Combine(Here(), file)).Where(line => line.Length > 0 && line[0] != '#').Select(line => line.Split(':', 2))
            .ToDictionary(line => line[0], line => line[1].Split(between, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));

    private static string Here([CallerFilePath] string file = "") => Path.GetDirectoryName(file)!;

    private sealed class ErrorLines : ILoggerProvider, ILogger
    {
        public List<string> All { get; } = [];

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Error;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (!IsEnabled(logLevel)) return;
            lock (All) All.Add(formatter(state, exception));
        }

        public void Dispose()
        {
        }
    }
}
