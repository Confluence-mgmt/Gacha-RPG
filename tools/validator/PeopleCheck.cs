namespace Game.Config.Validator;

/// <summary>social.json, and "privacy" in regions.json. rooms.json has only numbers, which its schema holds.</summary>
internal sealed partial class LinkCheck
{
    /// <summary>GDPR 12(3): one month, and February has 28 days.</summary>
    private const int LongestDeletionDays = 28;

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
        foreach (var (name, text) in new[] { ("names", social.Names), ("texts", social.Texts) })
        {
            if (text.MinLetters > text.MaxLetters || text.MaxBytes < text.MaxLetters) Bad("social", name, $"{text.MinLetters} to {text.MaxLetters} letters do not fit, or not into {text.MaxBytes} bytes");
            foreach (var mark in text.Marks.Where(mark => !char.IsPunctuation(mark) && !char.IsSymbol(mark))) Bad("social", name, $"the mark \"{mark}\" is none");
        }
        foreach (var word in social.BadWords.Select(bad => bad.Word).Concat(social.AllowedWords).Where(word => !word.All(char.IsLetter))) Bad("social", "badWords", $"\"{word}\" has other signs than letters");
        foreach (var word in social.BadWords.Select(bad => bad.Word).Intersect(social.AllowedWords, StringComparer.OrdinalIgnoreCase)) Bad("social", "allowedWords", $"\"{word}\" is bad and allowed");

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
