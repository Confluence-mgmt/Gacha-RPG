namespace Game.Config.Validator;

/// <summary>social.json, player_names.json, and "privacy" in regions.json. rooms.json has only numbers, which its schema holds.</summary>
internal sealed partial class LinkCheck
{
    /// <summary>GDPR 12(3): one month, and February has 28 days.</summary>
    private const int LongestDeletionDays = 28;

    /// <summary>matching.json. The server would not start with what stands here.</summary>
    [Check]
    private void Matching()
    {
        var matching = config.Matching!;
        if (matching.Steps[0].AfterMs != 0) Bad("matching", "steps", "the first step does not begin at 0");
        foreach (var (before, after) in matching.Steps.Zip(matching.Steps.Skip(1)))
        {
            if (after.AfterMs <= before.AfterMs) Bad("matching", "steps", $"the step after {after.AfterMs} is not later than the one before it");
            if (after.PowerBp < before.PowerBp || after.DelayMs < before.DelayMs) Bad("matching", "steps", $"the step after {after.AfterMs} looks less far than the one before it");
        }
        Once("matching", "regions", matching.Regions);
        if (matching.FreeLosses < matching.FreeLeaves) Bad("matching", "freeLosses", $"{matching.FreeLosses} lost connections are free but {matching.FreeLeaves} times leaving: most losses are bad networks");
        if (matching.GatherMs >= config.Rooms!.HoldSeatMs) Bad("matching", "gatherMs", $"{matching.GatherMs} is not less than the {config.Rooms.HoldSeatMs} for which a room holds a seat");
    }

    private const string Unknown = "has letters or signs that no name has";

    /// <summary>player_names.json.</summary>
    [Check]
    private void PlayerNames()
    {
        var names = config.PlayerNames!;
        CheckText("player_names", "name", names.Name);
        if (names.LeastLetters > names.Name.MaxLetters) Bad("player_names", "leastLetters", $"{names.LeastLetters} letters do not fit into {names.Name.MaxLetters}");
        foreach (var (id, words) in new[] { ("reserved", names.Reserved), ("reservedInside", names.ReservedInside) })
        {
            foreach (var word in words.Where(word => !word.All(char.IsAsciiLetter))) Bad("player_names", id, $"\"{word}\" has other signs than A to Z");
            // The filter takes these for bad words, and does not start with one that has a single letter or is allowed too.
            foreach (var word in words.Where(word => word.ToUpperInvariant().Distinct().Count() < 2)) Bad("player_names", id, $"\"{word}\" has only one letter");
            // It would be cut off as the number behind a name, and nothing is left to compare.
            foreach (var word in words.Where(word => word.All(letter => "ilo".Contains(char.ToLowerInvariant(letter))))) Bad("player_names", id, $"\"{word}\" looks like a number");
            foreach (var word in words.Where(word => word.Length > names.Name.MaxLetters)) Bad("player_names", id, $"\"{word}\" does not fit into a name of {names.Name.MaxLetters} letters");
        }
        var reserved = names.Reserved.Concat(names.ReservedInside).Select(PlainForm.Of).ToHashSet();
        foreach (var word in config.Social!.AllowedWords.Where(word => reserved.Contains(PlainForm.Of(word)))) Bad("social", "allowedWords", $"\"{word}\" is reserved and allowed");
        var bad = config.Social!.BadWords.Select(word => PlainForm.Of(word.Word)).ToHashSet();
        foreach (var word in names.Harmless)
        {
            if (!word.All(PlainForm.Knows)) Bad("player_names", "harmless", $"\"{word}\" {Unknown}");
            if (reserved.Contains(PlainForm.Of(word))) Bad("player_names", "harmless", $"\"{word}\" is reserved and allowed");
            else if (bad.Contains(PlainForm.Of(word))) Bad("player_names", "harmless", $"\"{word}\" is bad and allowed");
            else if (!names.ReservedInside.Any(inside => PlainForm.Of(word).Contains(PlainForm.Of(inside), StringComparison.Ordinal))) Bad("player_names", "harmless", $"\"{word}\" has no reserved word in it");
        }
    }

    private void CheckText(string file, string id, TextLimits text)
    {
        if (text.MinLetters > text.MaxLetters || text.MaxBytes < text.MaxLetters) Bad(file, id, $"{text.MinLetters} to {text.MaxLetters} letters do not fit, or not into {text.MaxBytes} bytes");
        foreach (var mark in text.Marks.Where(mark => !char.IsPunctuation(mark) && !char.IsSymbol(mark))) Bad(file, id, $"the mark \"{mark}\" is none");
    }

    [Check]
    private void People()
    {
        var social = config.Social!;
        CheckGood("friends.firstBattle", social.Friends.FirstBattle);
        var guilds = social.Guilds;
        if (guilds.MostOfficers >= guilds.MostMembers) Bad("social", "guilds", $"{guilds.MostOfficers} officers do not fit into {guilds.MostMembers} places with a leader");
        foreach (var (before, after) in guilds.GoalSteps.Zip(guilds.GoalSteps.Skip(1)))
            if (after.Wins <= before.Wins) Bad("social", "guilds.goalSteps", $"the step at {after.Wins} wins is not above the one before it");
        foreach (var step in guilds.GoalSteps)
        {
            foreach (var good in step.Gives) CheckGood("guilds.goalSteps", good);
            Once("social", "guilds.goalSteps", step.Gives.Select(good => good.Id));
        }
        foreach (var (name, text) in new[] { ("names", social.Names), ("texts", social.Texts) }) CheckText("social", name, text);
        foreach (var (id, words) in new[] { ("badWords", social.BadWords.Select(bad => bad.Word)), ("allowedWords", social.AllowedWords) })
            foreach (var word in words.Where(word => !word.All(PlainForm.Knows))) Bad("social", id, $"\"{word}\" {Unknown}");
        foreach (var word in social.AllowedWords.Where(word => social.BadWords.Any(bad => PlainForm.Of(bad.Word) == PlainForm.Of(word)))) Bad("social", "allowedWords", $"\"{word}\" is bad and allowed");

        var privacy = config.Privacy!;
        Once("regions", "privacy.access", privacy.Access.Select(row => row.Feature.ToString()));
        var open = privacy.Access.Where(row => row.Closed == null).ToLookup(row => row.Feature, row => row.From);
        foreach (var pull in privacy.Access.Where(row => row.Feature == GatedFeature.PaidPull))
        {
            if (pull.From < YoungestBand.OldTeen) Bad("regions", "privacy.access", "PaidPull is open from YoungTeen, spec 18.4 allows it from OldTeen");
            if (pull.Closed == null && !open[GatedFeature.Purchase].Any(buy => buy <= pull.From)) Bad("regions", "privacy.access", "somebody could buy a pull but nothing else: Purchase is closed, or opens later than PaidPull");
        }
        if (privacy.DeletionWaitDays + privacy.PaymentWaitDays > LongestDeletionDays)
            Bad("regions", "privacy", $"a deletion could take {privacy.DeletionWaitDays + privacy.PaymentWaitDays} days with an open payment, more than {LongestDeletionDays}");

        void CheckGood(string id, Cost good) => Need("social", id, Exists(good.Kind, good.Id), $"{Name(good.Kind)} \"{good.Id}\"");
    }
}
