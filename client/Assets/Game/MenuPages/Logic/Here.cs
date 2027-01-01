using System;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Grpc.Core;

namespace Game.MenuPages
{
    /// <summary>
    /// Says to the server that the player is here, so that friends see it: once after the login, then as often as the server asks for.
    /// A refusal is no trouble, somebody without friends yet gets one: it is quiet and tries again much later.
    /// </summary>
    public sealed class Here
    {
        /// <summary>After a refusal and without an answer.</summary>
        public const float Later = 600_000, Soon = 60_000;

        private static int _again;

        /// <summary>So many ask to be friends, as last heard: asked for together with the sign of life. The buttons that lead there show it.</summary>
        public static int FriendsWait { get; private set; }

        /// <summary>The app begins anew, or a test does.</summary>
        public static void Forget()
        {
            if (FriendsWait == 0) return;
            FriendsWait = 0;
            MenuPlaces.MarksAreNew();
        }

        /// <summary>The page of friends knows it too.</summary>
        internal static void Heard(GetFriendsReply friends)
        {
            if (FriendsWait == friends.Waiting.Length) return;
            FriendsWait = friends.Waiting.Length;
            MenuPlaces.MarksAreNew();
        }

        private float _wait;
        private int _seen;
        private Guid _player;
        private bool _asks;

        /// <summary>Something has changed that may have stood in the way: ask at once.</summary>
        public static void Again() => _again++;

        /// <summary>With every picture while somebody is signed in.</summary>
        public void Tick(float milliseconds, Guid player, GameConnection server)
        {
            if (server.IsSignedOut) return;
            if (_player != player) Forget(); // that was the count of somebody else
            if (_player != player || _seen != _again) (_player, _seen, _wait) = (player, _again, 0);
            _wait -= milliseconds;
            if (_wait > 0 || _asks) return;
            _ = SayAsync(server, player);
        }

        private async Task SayAsync(GameConnection server, Guid player)
        {
            _asks = true;
            _wait = Soon;
            try
            {
                _wait = Math.Max(Soon, (await server.Service<IFriendService>().SayHere(new HereRequest { RequestId = Guid.NewGuid() })).RepeatAfterMs);
                var friends = await server.Service<IFriendService>().GetFriends();
                if (_player == player) Heard(friends);
            }
            catch (RpcException e) { _wait = ServerFaults.Of(e) == ServerFault.NoAnswer ? Soon : Later; }
            finally { _asks = false; }
        }
    }
}
