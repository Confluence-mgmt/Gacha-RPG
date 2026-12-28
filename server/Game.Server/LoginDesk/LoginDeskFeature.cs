using Game.Server.Admin;
using Game.Server.Hosting;
using Game.Server.Privacy;
using static Game.Server.Privacy.PlayerField;

namespace Game.Server.LoginDesk;

internal sealed class LoginDeskFeature : IFeature
{
    public void AddServices(IServiceCollection services)
    {
        services.AddScoped<SupportLogins>();
        services.AddScoped<IPlayerPanel, LoginPanel>();
        services.AddPlayerTables(
            PlayerTable.Removed("link_days", "What happened to the logins at Apple or Google of this account, for support.", ["player_id"],
                Show("link_id", "The number of the login."),
                Show("provider", "Whose login it is."),
                Show("what", $"What happened: {(int)LinkDay.Linked} linked, {(int)LinkDay.TakenOff} taken off, {(int)LinkDay.CameBack} came back, {(int)LinkDay.Ended} ended by support, {(int)LinkDay.WasThere} it was there before this was written down."),
                Hide("day", "Support asks for it to tell you from somebody who has your phone. It is a part of the lock of your account."),
                Hide("times", "How often that was on the day. It goes with the day.")),
            PlayerTable.Removed("link_phones", "Which of your devices came in with which login at Apple or Google.", ["player_id"],
                Show("login_id", "The number of the device, as in the list of your devices."),
                Show("link_id", "The number of the login.")));
    }
}
