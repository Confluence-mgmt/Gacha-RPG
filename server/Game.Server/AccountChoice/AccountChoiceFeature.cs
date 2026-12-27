using System.ComponentModel.DataAnnotations;
using Game.Server.Hosting;
using Game.Server.Privacy;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.AccountChoice;

/// <summary>The "AccountChoice" section of the settings.</summary>
public sealed class AccountChoiceSettings
{
    /// <summary>How long the two accounts that were shown can be chosen from: long enough to read both, short enough that the sign-in is still fresh.</summary>
    [Range(1, 60)] public int ChoiceMinutes { get; set; } = 10;
}

internal sealed class AccountChoiceFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddOptions<AccountChoiceSettings>().BindConfiguration("AccountChoice").ValidateDataAnnotations().ValidateOnStart();
        services.AddSingleton<ChoicesJob>();
        services.AddHostedService(s => s.GetRequiredService<ChoicesJob>());
        services.AddScoped<ChoiceStore>();
        services.AddScoped<AccountCards>();
        services.AddScoped<ILeavingAccount, ChoicesLeave>();
        services.AddPlayerTables(PlayerTable.Removed("account_choices", "That a phone of yours was shown another account for a login at Apple or Google. It is gone after some minutes.", ["player_id"],
            Show("login_id", "The number of the phone, as in the list of your devices."),
            Hide("id", "It is a part of the lock of the other account."),
            Hide("login_hash", "A check sum of the login. It is a part of the lock of the other account."),
            Hide("younger_to", "It is about the other account."),
            Show("ends_at", "Until when it could be chosen.")) with
        { AlsoRemovedBy = ["other_id"] });
    }
}
