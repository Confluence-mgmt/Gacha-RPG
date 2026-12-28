using Game.Contracts;
using Game.Server.Hosting;
using Game.Server.Privacy;
using Microsoft.Extensions.Options;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.Linking;

internal sealed class LinkingFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddOptions<LinkingSettings>().BindConfiguration("Linking").ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<IValidateOptions<LinkingSettings>, LinkingSettings.Check>();
        services.AddSingleton(s => new LinkStandIns(s.GetRequiredService<IHostEnvironment>().IsDevelopment()));
        services.AddSingleton<ProviderKeys>();
        services.AddSingleton<TokenCheck>();
        services.AddSingleton<LinkTries>();
        services.AddSingleton<LinkNumbersJob>();
        services.AddHostedService(s => s.GetRequiredService<LinkNumbersJob>());
        services.AddSingleton<LoginProofs>();
        services.AddSingleton<LivePhones>();
        services.AddScoped<LinkDesk>();
        services.AddPlayerTables(Tables);
    }

    private static readonly string[] Player = ["player_id"];

    private static PlayerTable[] Tables =>
    [
        PlayerTable.Removed("account_links", "The logins at Apple or Google that open this account, also those that were taken off and still open it for some days.", Player,
            Show("provider", "Whose login it is."),
            Hide("subject", "The number by which Apple or Google calls you. It is a part of the lock of your account."),
            Show("id", "The number of this entry."),
            Show("kept_until", "It was taken off. Until then it still opens this account. Empty: it is linked."),
            Show("signed_in_at", "When you last signed in with it."),
            Show("provider_ended_at", "Since when the link is over on the side of Apple or Google. It still opens this account. Empty: we know of no end."),
            Show("provider_gone", "Apple told us that your account there is to be deleted.")),
        // An account that goes removes its tables in the order of their names, so this one after account_links, and it must stay so: then it
        // waits there for whoever is taking over a login of it that ran out, and what they write here goes too.
        PlayerTable.Removed("link_left", "A login that opened this account once and does so no more. Nobody has told us that the link ended at Apple or Google too, so you can look there.", Player,
            Show("provider", "Whose login it was.")),
        PlayerTable.Removed("link_numbers", "One-time numbers for a sign-in with Apple or Google. They are gone after some minutes.", Player,
            Hide("number_hash", "A check sum of the number. It is a part of the lock of your account."),
            Show("provider", "For whose login it is."),
            Hide("device", "Only for a phone that has no account yet."),
            Show("ends_at", "Until when it is good."),
            Hide("used_by", "A check sum of the call that used it.")),
        PlayerTable.Removed("link_news", "What your other phones have not told you yet about the logins of this account.", Player,
            Show("id", "The number of this entry."),
            Show("login_id", "The number of the phone that it is for, as in the list of your devices."),
            Show("kind", $"What it was: {(int)LinkNewsKind.PhoneAdded} a new phone, {(int)LinkNewsKind.Linked} a new link, {(int)LinkNewsKind.Unlinked} a link that was taken away, {(int)LinkNewsKind.DeletionPlanned} somebody asked to delete the account, {(int)LinkNewsKind.EndedByProvider} a link that ended at Apple or Google, {(int)LinkNewsKind.DeletionTakenBack} somebody took the deletion back."),
            Show("provider", "With whose login."),
            Show("at", "When it was.")),
    ];
}
