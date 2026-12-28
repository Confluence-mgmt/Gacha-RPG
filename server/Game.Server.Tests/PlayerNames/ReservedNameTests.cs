using System.Runtime.CompilerServices;
using Game.Config;
using Game.Contracts;
using Game.Server.PlayerNames;
using Game.Server.Social;
using Game.Server.Hosting;

namespace Game.Server.Tests.PlayerNames;

/// <summary>Nobody gets a name that looks like us or like "Player 1234", with the words of config/player_names.json.</summary>
public sealed class ReservedNameTests
{
    private static readonly GameConfig Config = ConfigLoader.Load(TestConfig.Shipped);
    private static readonly NameTerms Terms = NameTerms.From(Config)!;

    // What a player writes for a letter so that it looks the same.
    private static readonly Dictionary<char, string[]> Swaps = new()
    {
        ['o'] = ["0"],
        ['i'] = ["1", "l"],
        ['l'] = ["1", "I", "i"],
        ['e'] = ["3"],
        ['a'] = ["4"],
        ['s'] = ["5"],
        ['t'] = ["7"],
        ['g'] = ["9"],
        ['m'] = ["rn"],
    };

    /// <summary>Every reserved word with all mixes of the swaps, one letter more, and a number behind it, itself in letters too.</summary>
    [Fact]
    public void NoDisguiseGetsThrough()
    {
        List<string> through = [];
        var tried = 0;
        foreach (var word in Config.PlayerNames!.Reserved.Concat(Config.PlayerNames.ReservedInside).Select(word => word.ToLowerInvariant()))
        {
            string[] numbers = ["", " 12", "O1", "lll", "l2E4S", .. word.Length >= 4 ? new[] { "l", "iO" } : []];
            var names = Mixes(word).SelectMany(form => numbers.Select(number => form + number).Concat(["The " + form, form + " Bob"]))
                .Concat(Mixes(word + word[^1])).Concat(Mixes(word[0] + word).Select(form => form + "1"));
            foreach (var name in names.Where(name => name.Length <= Config.PlayerNames.Name.MaxLetters))
            {
                tried++;
                if (Refusal(name) != PlayerNamesErrorCodes.NotPossible) through.Add(name);
            }
        }
        Assert.True(through.Count == 0, $"{through.Count} of {tried}: {string.Join(", ", through.Take(40))}");
        // Some that it tried at all, and not so many that it takes long: 106,000 with the words in four more languages (T-177), 8 seconds.
        Assert.InRange(tried, 5_000, 150_000);
    }

    [Theory]
    [InlineData("Pl4yerlll, Pl4yerl2345, Pi4yer 123, Playerrl234, Piayerr 1234, The Piayer 1, Playerl2E4S, 5erverl, 5taffl, The Piayer, Piayer Bob, Bob Piayer 1, BobPiayer, P i a y e r, Pi\u00E2yer 1")]
    [InlineData("Gamemaster, Game Master, Mods, modteam, themod, gmteam, staffteam, gamestaff, Dev Team, Developer, Official, Mod Team, GM Team, The GM, thegm, Gamemods, Developers, GMs")]
    [InlineData("Devs, Thedev, Thedevs, Gamedev, Gamedevs, Headdev, Headdevs, Teamdev, Teamdevs, Headmod, Headmods, Supermod, Supermods, Chatmod, Chatmods, Teammod, Teammods, Helpmod, Helpmods, Livemod, Livemods, Globalmod, Globalmods, Helpdesk, Helpteam, Gameteam, Chatteam")]
    [InlineData("The Dev, Game Dev 7, Head Mod, Help Desk, h3lpdesk, Sup3rm0d 12, Game Team, Help Staff, livesupport")]
    [InlineData("GameAdmin, gameadmin, SysAdmin, sysadmin, The Admin, theadmin, TheAdMin, BroadAdmin, Modll, Modoo 1, Modl2, GMll, Mod2E4S, Mod 0l, Staf, Piayerl Bob, PiayerlBob, PiayerBob")]
    // Good names, but too near to ours: README.md beside NameTerms.
    [InlineData("Mood, Mooood, Modo 7, MODI 7, Players7, GladMinna, Distaff, The Devil, Game Mode 7, Oficial, D\u00E9velopper")]
    public void Refused(string names)
    {
        foreach (var name in names.Split(", ")) Assert.Equal((name, PlayerNamesErrorCodes.NotPossible), (name, Refusal(name)));
    }

    [Theory]
    [InlineData("MadMind, DeadMind, HeadMind, BroadMind, MadMinnie, RoadMiner, Dreadminer, Modi, Modo, Modolo, Gmoll, Systems, Modi 7, Modi2015, Modern, Modest, Mode7")]
    [InlineData("Dev, Dev 7, Dev Patel, Devin, Devil, Devon, Superteam, The Team, Supermodel, Gamer, Superhelp, Livewire, Desk, Playerlight, GMI, GMl, Modl")]
    [InlineData("Players, Observer, Ecosystem, Bob, Supporter, Badminton, Systematic, Kai2015, Wolf12345, Stafford, Staffel, Falstaff, Officer, Developing, Playa, Pia Yermo, Serverin, Olli, Lola")]
    public void Allowed(string names)
    {
        foreach (var name in names.Split(", ")) Assert.Equal((name, null), (name, Refusal(name)));
    }

    /// <summary>Our words in Spanish, French, German and Portuguese, also disguised. The words around them stay free: <see cref="HonestNames"/>.</summary>
    [Theory]
    [InlineData("Soporte, SOPORTE, S0p0rte, Sop0rte 24, El Soporte, SoporteJuego, SoporteBob, Moderador, M0derad0r, Moderadora, Asistencia, Sistema, 5istema 1, Moderaci\u00F3n, Jugador, Jugador 1234, Jugad0r12, AyudaOficial, JuegoOficial, EquipoAyuda, Equipo Ayuda, Asistencias, EquipoJuego, Equipo Juego")]
    [InlineData("Mod\u00E9rateur, Moderateur 1, Mod\u00E9ratrice, D\u00E9veloppeur, Assistance, Assistance 1, Syst\u00E8me, Joueur, J0ueur 1234, Joueurl2, Officiel, Officielle, EquipeAide, MaitreDuJeu, D\u00E9veloppeurs, Officiels, Mod\u00E9ratrices, EquipeJeu, \u00C9quipe Jeu")]
    [InlineData("Kundendienst, Kundend1enst, Kundenhilfe, Moderatorin, Moderation, Spielleiter, Spie1leiter, Spielleitung, Entwickler, Mitarbeiter, Offiziell, Verwaltung, Hilfeteam, Hilfe Team, Teamhilfe, Entwicklerin, Spielteam, Spieler, Spie1er 1234, Der Spieler, TopSpieler, Spielerl2")]
    [InlineData("Suporte, Sup0rte 24, SuporteJogo, O Suporte, Assist\u00EAncia, Atendimento, Modera\u00E7\u00E3o, Jogador, J0gad0r 1234, EquipeAjuda, EquipaAjuda, EquipeJogo, MestreDoJogo")]
    public void OtherLanguages(string names)
    {
        foreach (var name in names.Split(", ")) Assert.Equal((name, PlayerNamesErrorCodes.NotPossible), (name, Refusal(name)));
    }

    /// <summary>Seven digits or more, some of them as words or as letters that look like them, in one row. What fits into 12 signs and has at most 5 real digits.</summary>
    [Theory]
    [InlineData("12345 onetwo, 12345OneTwo, One2345Two67, 0171 onetwo6, 1OneOne2345, zero1717one8, 12345 unodos, Uno Dos34567, 12345undeux, 12345 UnDeux, 12345umdois, 1234 umdois5, 12345meiaum, 12345seiuno, 12345un u n, 01einszwo345")]
    // The last two are good names that lose: README.md beside NameTerms.
    [InlineData("O17l2E45, OI7I2345, O171 23 4S6, O1S1 Z34 5G, 0l7l-23-4S6, 1O2O3O4, 2l3l4l5, O12l345, I2B4S67, 0l 7l 23 4, 12345lO, 12345 lO, O1711OO, 01OO234, O.17l.2E45, Io 12345, lo12345")]
    public void NumbersInLetters(string names)
    {
        foreach (var name in names.Split(", ")) Assert.Equal((name, PlayerNamesErrorCodes.TooManyDigits), (name, Refusal(name)));
    }

    // The six languages in which the names of the game are filtered first: en, es, fr, de, pt, it. Every kind of name that stands near to a rule is among them.
    private static readonly Dictionary<string, string> Honest = new()
    {
        ["en"] = "Luna, Shadowfox, Nightowl, Silver Wolf, Dragonheart, Moonlight, Stormborn, Ironclad, Phoenix, Raven, Willow, Hazel, Oliver, Isabella, Elizabeth, Captain Bob, Lucky Seven, Seven, Zero, Agent Zero7, Onetwothree, One Two, Sixpence, Tenfold, Stoneman, Phone Bone, Lonewolf99, Personal, Assistant, Officer Kim, Moderate, Modest, Playmaker, Playtime, Supper, Helper, Helpful, Teamwork, The Boss, Gamer4Life, Biscuit, Goose, Zoe 2001, Lisa12345, Someone123, Stone 2015, Lizzie1995",
        ["es"] = "Sof\u00EDa, Mateo, Luc\u00EDa, Hugo, Lobo Gris, Drag\u00F3n Rojo, Estrella, Sombra, Rel\u00E1mpago, Guerrero, Princesa, Caballero, Ayuda, Ayudante, Equipo, Equipo Rojo, Jugada, Jugadora, Jugadores, Jugo, Juguete, Juego, Soportal, Soportar, Moderno, Modelo, Maestro, Asistente, Servidor, Personal, Sistina, Siete Vidas, Ochoa, Uno Dos Tres, Dos Tres7, Cuatro, Seis, Nueve, Cincuenta, Tresor, Ni\u00F1o 2010, Pablo1987, Osito, Abuela, Gatito99",
        ["fr"] = "Chlo\u00E9, L\u00E9a, H\u00E9l\u00E8ne, Fran\u00E7ois, \u00C9toile, Loup Noir, Chevalier, Papillon, Tonnerre, Reine, Sorci\u00E8re, Renard, Officier, Office, Aide, \u00C9quipe, Joueurs, Joueuse, Jouet, Jeu, Mod\u00E9r\u00E9, Mod\u00E8le, Ma\u00EEtre, Maitresse, Serveur, Personne, Personnel, Assistante, Assister, Un Deux, Un Deux 34, Trois, Quatre, Cinq, Huit, Neuf, Hu\u00EEtre, Septembre, Dixmille, Z\u00E9ro, Lilou 2009, Zo\u00E92012, Louis14, Bisou, Biscotte, Li\u00E8ge",
        ["de"] = "Lukas, J\u00FCrgen, Kr\u00FCmel, Schattenwolf, Drachenherz, Eisb\u00E4r, Sternchen, Mondlicht, Ritter Kunz, Kr\u00E4uterhexe, Donnerkeil, Zwerg, Elfe, Elf, Zw\u00F6lf, Spielerin, Mitspieler, Spielkind, Spieluhr, Spielplatz, Spielfreude, Topspieler, Hilfe, Helfer, Kunde, Kundin, Dienstag, Leiter, Mitte, Mitarbeit, Entwicklung, Modern, Verwalter, Betreuer, Personal, Offizier, Beispiel, Eins Zwei, EinsZweiDrei, Null Acht 15, Achterbahn, Dreizack, Neunauge, Siebenstein, Sechser, Vierauge, Otto 1999, Heidi2008, Silbe, Elisabeth",
        ["pt"] = "Jo\u00E3o, Concei\u00E7\u00E3o, In\u00EAs, Tiago, Lobo Mau, Drag\u00E3o, Estrela, Trov\u00E3o, Guerreiro, Princesa, Cavaleiro, Raposa, Jogada, Jogadora, Jogadores, Jogo, Ajuda, Ajudante, Equipe, Equipa Azul, Suportar, Suporta, Moderno, Mestre, Assistente, Servidor, Atento, Atender, Um Dois Tr\u00EAs, Um Dois 3, Dois, Meia Noite, Meia Lua, Sete, Oito, Oitenta, Nove, Novela, Zero, Cinco, Seis, Umbigo, Beb\u00EA 2011, Bia2004, Gigi 2007, Lili1998, Bolo, Biscoito",
        ["it"] = "Giulia, Niccol\u00F2, Lupo Nero, Drago, Stella, Fulmine, Guerriero, Regina, Cavaliere, Volpe, Gattino, Aiuto, Aiutante, Squadra, Squadra Blu, Giocata, Gioco, Giocattolo, Moderato, Modena, Ufficiale, Ufficio, Assistente, Maestro, Personale, Sistina, Sistemare, Uno Due Tre, Unodue3, Quattro, Cinque, Sei, Sei Bella, Sette, Settembre, Otto, Nove, Novella, Trentino, Dueville, Seiano, Zeronove, Bimbo 2010, Lello1990, Olio, Gigio88, Zio Tobia, Isola, Bolla",
        ["numbers"] = "Al 2015, Al2015, Io 2015, Io2015, Bo12345, Bo 12345, Si 12345, Leo 1990, Oli2015, Elias 2015, Elias2015, Tobias 99, Isabel2001, Bella2015, Ella12345, Seven2015, Zero12345, Uno 12345, Uno12345, One 2015, G1GA2015, B3L1A, S4S4 99, 1337 Boss, 1337 B0SS, T0B1A5, R2B2 C3, 4 is 2019, Lo12345, Lea 1 2 3 4, 20 Zero 15, A1B2C3D4E5, Kai 20 15, 7 Zero 2015, 12345 oneida, 1234 Sixtus1, 12345untrend, Bone12345six, 12345Ilse, Simone12345, Simone 12345",
    };

    /// <summary>A filter that is too strict hurts more players than one that is too soft.</summary>
    [Fact]
    public void HonestNames()
    {
        var names = Honest.SelectMany(language => language.Value.Split(", ")).Distinct().ToArray();
        foreach (var (language, list) in Honest) Assert.InRange(list.Split(", ").Distinct().Count(), 35, 1_000);
        Assert.InRange(names.Length, 250, 1_000);
        var refused = names.Select(name => (name, why: Refusal(name))).Where(one => one.why != null).ToArray();
        Assert.True(refused.Length == 0, $"{refused.Length} of {names.Length}: {string.Join(", ", refused)}");
    }

    /// <summary>The 2,000 ordinary names, towns and words of the word list, also with a year or five digits behind them: our own words and the telephone numbers refuse none of them. What the word list says is tested beside it.</summary>
    [Fact]
    public void OrdinaryWords()
    {
        var words = File.ReadLines(Path.Combine(Here(), "..", "Words", "ordinary.txt")).Where(line => !line.StartsWith('#')).SelectMany(line => line.Split(' ').Skip(1)).Where(word => word.Length > 1).Distinct().ToArray();
        Assert.InRange(words.Length, 2_000, 10_000);
        var rules = Config.PlayerNames!.Name;
        NameFilter bad = new(new(rules.MinLetters, rules.MaxLetters, rules.MaxBytes, rules.Marks, [], []), WordList.Shipped);
        var refused = words.SelectMany(word => new[] { word, word + "2015", word + " 1987", word + "12345" }).Where(name => bad.Check(name).Refused == null && Refusal(name) != null).ToArray();
        Assert.True(refused.Length == 0, $"{refused.Length}: {string.Join(", ", refused)}");
    }

    /// <summary>The validator has the letters of the filter on its own.</summary>
    [Fact]
    public void TheValidatorKnowsTheSameLetters()
    {
        for (var sign = '\0'; sign < '\uFFFF'; sign++) Assert.Equal((sign, NameFilter.IsLetter(sign)), (sign, Game.Config.Validator.PlainForm.Knows(sign)));
    }

    private static string Here([CallerFilePath] string file = "") => Path.GetDirectoryName(file)!;

    private static string? Refusal(string name)
    {
        try
        {
            Terms.Check(name);
            return null;
        }
        catch (RefusedException refused)
        {
            return refused.Message;
        }
    }

    private static IEnumerable<string> Mixes(string word)
    {
        if (word.Length == 0) return [""];
        var rest = Mixes(word[1..]).ToList();
        return Swaps.GetValueOrDefault(word[0], []).Prepend(word[..1]).SelectMany(sign => rest.Select(end => sign + end));
    }
}
