using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Converters;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

namespace Game.Config
{
    public sealed class ConfigFormatException : Exception
    {
        public ConfigFormatException(string file, string reason, Exception? inner = null) : base(file + ".json: " + reason, inner)
        {
            File = file;
            Reason = reason;
        }

        public string File { get; }
        public string Reason { get; }
    }

    /// <summary>Turns the JSON files into tables. Whether they make sense is the validator's question (tools/validator).</summary>
    public static class ConfigLoader
    {
        private static readonly JsonSerializer Serializer = JsonSerializer.Create(new JsonSerializerSettings
        {
            ContractResolver = new CamelCasePropertyNamesContractResolver(),
            Converters = { new StringEnumConverter(new SnakeCaseNamingStrategy(), allowIntegerValues: false) },
            // A key that no record knows would be a number the game silently ignores.
            MissingMemberHandling = MissingMemberHandling.Error,
            // Else a list in the file is added to the list that is already there.
            ObjectCreationHandling = ObjectCreationHandling.Replace,
        });

        public static GameConfig Load(ConfigFiles files)
        {
            var builder = new DatabaseBuilder();
            builder.Append(Rows<Unit>(files, "units", "units"));
            builder.Append(Rows<Skill>(files, "skills", "skills"));
            builder.Append(Rows<Effect>(files, "effects", "effects"));
            builder.Append(Rows<Equipment>(files, "equipment", "equipment"));
            builder.Append(OneIfThere<EquipmentRules>(files, "equipment", "rules"));
            builder.Append(HasKey(files, "equipment", "recipes") ? Rows<CraftRecipe>(files, "equipment", "recipes") : new List<CraftRecipe>());
            builder.Append(Rows<Enemy>(files, "enemies", "enemies"));
            builder.Append(Rows<Stage>(files, "stages", "stages"));
            builder.Append(OneIfThere<StoryRules>(files, "stages", "rules"));
            builder.Append(One<BossRules>(files, "bosses", "rules"));
            builder.Append(Rows<Boss>(files, "bosses", "bosses"));
            builder.Append(Rows<Banner>(files, "banners", "banners"));
            builder.Append(OneIfThere<BannerRules>(files, "banners", "rules"));
            builder.Append(Rows<Drop>(files, "drops", "drops"));
            builder.Append(OneIfThere<DropRules>(files, "drops", "rules"));
            builder.Append(Rows<Material>(files, "growth", "materials"));
            builder.Append(Rows<GrowthStep>(files, "growth", "steps"));
            builder.Append(OneIfThere<UnitGrowthRules>(files, "growth", "rules"));
            builder.Append(OneIfThere<BoxLimits>(files, "growth", "box"));
            builder.Append(One<EnergyRules>(files, "energy", "rules"));
            // Versions from before this file stay readable, for their battles.
            builder.Append(files.Text("player_ranks") == null ? new PlayerRankRules[0] : One<PlayerRankRules>(files, "player_ranks", "rules"));
            builder.Append(files.Text("player_names") == null ? new PlayerNameRules[0] : One<PlayerNameRules>(files, "player_names", "rules"));
            builder.Append(files.Text("impact") == null ? new ImpactRules[0] : One<ImpactRules>(files, "impact", "rules"));
            builder.Append(Rows<Currency>(files, "shop", "currencies"));
            builder.Append(OneIfThere<ShopNumbers>(files, "shop", "rules"));
            builder.Append(HasKey(files, "shop", "shops") ? Rows<ShopRow>(files, "shop", "shops") : new List<ShopRow>());
            builder.Append(WholeIfNew<DailyContent>(files, "missions", "rules"));
            builder.Append(files.Text("expedition") == null ? new ExpeditionContent[0] : WholeIfNew<ExpeditionContent>(files, "expedition", "places"));
            builder.Append(OneIfThere<EventNumbers>(files, "events", "rules"));
            builder.Append(Rows<GameEvent>(files, "events", "events"));
            builder.Append(WholeIfNew<ArenaContent>(files, "arena", "rules"));
            builder.Append(Rows<Raid>(files, "raids", "raids"));
            builder.Append(WholeIfNew<WeeklyRaidContent>(files, "raids", "rules", "raids"));
            builder.Append(One<StatusRules>(files, "status", "rules"));
            builder.Append(Rows<StatusEffect>(files, "status", "effects"));
            builder.Append(One<CombatRules>(files, "combat", "rules"));
            builder.Append(Rows<Region>(files, "regions", "regions"));
            builder.Append(OneIfThere<AgeRules>(files, "regions", "ages"));
            builder.Append(OneIfThere<PrivacyNumbers>(files, "regions", "privacy"));
            builder.Append(files.Text("social") == null ? new SocialNumbers[0] : WholeIfNew<SocialNumbers>(files, "social", "friends"));
            builder.Append(files.Text("rooms") == null ? new RoomNumbers[0] : One<RoomNumbers>(files, "rooms", "rules"));
            builder.Append(files.Text("matching") == null ? new MatchNumbers[0] : WholeIfNew<MatchNumbers>(files, "matching", "steps"));
            builder.Append(files.Text("money") == null ? new MoneyNumbers[0] : One<MoneyNumbers>(files, "money", "rules"));
            builder.Append(files.Text("money") == null ? new List<MoneyOffer>() : Rows<MoneyOffer>(files, "money", "offers"));
            builder.Append(files.Text("power") == null ? new BudgetRules[0] : One<BudgetRules>(files, "power", "rules"));
            builder.Append(files.Text("power") == null ? new List<HeroPower>() : Rows<HeroPower>(files, "power", "heroes"));
            builder.Append(Rows<Flag>(files, "flags", "flags"));
            builder.Append(files.Text("news") == null ? new List<NewsItem>() : Rows<NewsItem>(files, "news", "news"));
            return new GameConfig(files.Version, files.OfFights().Version, new MemoryDatabase(builder.Build()));
        }

        /// <summary>The file as JSON. Refuses a key that stands twice, which JSON readers normally let pass.</summary>
        public static JObject Parse(ConfigFiles files, string file)
        {
            var text = files.Text(file) ?? throw new ConfigFormatException(file, "the file is missing");
            try
            {
                using var reader = new JsonTextReader(new StringReader(text)) { DateParseHandling = DateParseHandling.None };
                var root = JObject.Load(reader, new JsonLoadSettings { DuplicatePropertyNameHandling = DuplicatePropertyNameHandling.Error });
                while (reader.Read())
                {
                    if (reader.TokenType != JsonToken.Comment) throw new ConfigFormatException(file, "there is text after the last bracket");
                }
                return root;
            }
            catch (JsonException e)
            {
                throw new ConfigFormatException(file, "not readable as JSON: " + e.Message, e);
            }
        }

        private static List<T> Rows<T>(ConfigFiles files, string file, string key) where T : class
        {
            if (!(Parse(files, file)[key] is JArray rows)) throw new ConfigFormatException(file, "the list \"" + key + "\" is missing");
            var result = new List<T>(rows.Count);
            foreach (var row in rows) result.Add(Read<T>(file, row));
            return result;
        }

        private static T[] One<T>(ConfigFiles files, string file, string key) where T : class =>
            new[] { Read<T>(file, Parse(files, file)[key] ?? throw new ConfigFormatException(file, "\"" + key + "\" is missing")) };

        /// <summary>For keys that versions from before them do not have. Such a version stays readable, for its battles.</summary>
        private static T[] OneIfThere<T>(ConfigFiles files, string file, string key) where T : class =>
            HasKey(files, file, key) ? One<T>(files, file, key) : new T[0];

        /// <summary>
        /// The whole file as one row, for lists that have an order: a table would sort them by their ids. A version from before the
        /// file had this key gives none.
        /// </summary>
        /// <param name="table">A list in the same file that is a table of its own.</param>
        private static T[] WholeIfNew<T>(ConfigFiles files, string file, string key, string? table = null) where T : class
        {
            var root = Parse(files, file);
            root.Remove("$schema");
            if (table != null) root.Remove(table);
            return root[key] == null ? new T[0] : new[] { Read<T>(file, root) };
        }

        private static bool HasKey(ConfigFiles files, string file, string key) => Parse(files, file)[key] != null;

        private static T Read<T>(string file, JToken token) where T : class
        {
            try
            {
                return token.ToObject<T>(Serializer) ?? throw new ConfigFormatException(file, "an entry is empty");
            }
            catch (Exception e) when (e is JsonException || e is OverflowException || e is FormatException)
            {
                throw new ConfigFormatException(file, e.Message, e);
            }
        }
    }
}
