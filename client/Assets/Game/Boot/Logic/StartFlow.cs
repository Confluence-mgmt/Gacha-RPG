using System;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Game.App;
using Game.Contracts;
using Game.Net;
using Grpc.Core;

namespace Game.Boot
{
    public enum StartStep
    {
        Connecting,
        LoggingIn,

        /// <summary>State, Daily and Clock are there: Home can be shown.</summary>
        Ready,

        /// <summary>No answer. The waiting requests are kept, Retry sends the same bytes.</summary>
        Offline,

        /// <summary>The server is there and could not do it.</summary>
        Trouble,

        UpdateNeeded,

        /// <summary>The phone does not give out the secret now. The account is safe.</summary>
        SecretLater,

        /// <summary>The phone has lost the secret. The player decides.</summary>
        SecretLost,

        /// <summary>The account is deleted, the server said so. Nobody is signed in before the player taps Start.</summary>
        AccountGone,

        /// <summary>It was to be deleted, and nobody knows whether it is. Only a login shows it, and that would make a new account: so the player begins it.</summary>
        AccountUnsure,

        /// <summary>After Start: the same account answered. It was not deleted.</summary>
        StillThere,

        /// <summary>The old account is gone, and this is another one.</summary>
        NewGame,

        /// <summary>A deletion with a wait runs. Shown at every start.</summary>
        Leaving,

        /// <summary>The month and year of birth, as long as the server has no answer. There is no way round it.</summary>
        AgeQuestion,

        /// <summary>A phone without an account, before any is made: a new game, or "I already have an account". Not where no window for a sign-in is.</summary>
        FirstStart,

        /// <summary>With Apple or with Google. Nothing is made yet.</summary>
        ChooseLogin,

        /// <summary>The login is good, and no account is linked with it. Nothing was made.</summary>
        NothingLinked,
    }

    /// <summary>From the start of the app to Home. No Unity in it, so that every way through it is tested.</summary>
    public sealed class StartFlow
    {
        private readonly DeviceAccount _account;
        private readonly GameConnection _server;
        private readonly Action<Exception> _report;
        private readonly PhoneNotes _notes;
        private readonly Func<long> _nowMs;
        private int _closed, _notClean;
        private bool _gaveUp, _newGame, _keyLost, _switched;
        private bool _openDue;
        private bool _running;
        private StartStep? _told;
        private bool _leavingRead, _loadDue;
        private long _leadMs;
        private PrivacyInfo _privacy = new PrivacyInfo();

        /// <summary>After so many tries in a row with a closed storage the player may give up. The app never does it by itself.</summary>
        private const int ClosedTries = 3;

        /// <summary>After so many tries files of the old account that the phone does not let go of hold up nobody.</summary>
        private const int CleanTries = 3;

        /// <param name="notes">What this phone knows from before. Null: nothing, and it writes nothing down.</param>
        /// <param name="nowMs">The clock of the phone, for the day of a deletion. A test has its own.</param>
        public StartFlow(DeviceAccount account, GameConnection server, Action<Exception> report, PhoneNotes? notes = null, Func<long>? nowMs = null)
        {
            _account = account;
            _server = server;
            _report = report;
            _notes = notes ?? new PhoneNotes(null, _ => { });
            _nowMs = nowMs ?? (() => DateTimeOffset.UtcNow.ToUnixTimeMilliseconds());
            server.AccountEndsAtMs = _notes.Deletion?.EndsAtMs;
            _leadMs = _notes.Deletion?.LeadMs ?? 0;
            // The clock of the server may stand still while the phone sleeps, and that of the phone can be turned: the later one counts.
            server.ServerNowMs = () => Math.Max(Clock?.Now.ToUnixTimeMilliseconds() ?? long.MinValue, _nowMs() + _leadMs);
            server.PhoneBand = () => _notes.Band;
            server.BandHeard += band => _notes.Band = band;
            server.DeletionMoved += WriteDown;
            server.Replaced += Replaced;
            account.Switched += Switched;
            if (_notes.Deletion?.Kind == DeletionKind.Done) Clean(); // the app may have ended in the middle of it
            server.Renewed += () =>
            {
                _openDue = true;
                if (!_running) _ = OpenInTheBackgroundAsync();
            };
        }

        /// <summary>After each change of Step, and when State is a newer one.</summary>
        public event Action? Changed;

        public StartStep Step { get; private set; } = StartStep.Connecting;

        public GetStateReply? State { get; private set; }

        public DailyInfo? Daily { get; private set; }

        public ServerClock? Clock { get; private set; }

        /// <summary>The windows of Apple and Google, for a phone without an account. Without one of them the first start asks nothing and makes a guest.</summary>
        public Func<ILoginWindows> Windows { get; set; } = () => LoginWindows.Now;

        /// <summary>On ChooseLogin: with these there is a way.</summary>
        public LoginProvider[] Logins => Array.FindAll(LoginWindows.Both, Windows().Has);

        /// <summary>
        /// SecretLost, and a sign-in may bring the account back. Not after GiveUp: the old key may still come back, and a new one would take its place. Not while
        /// nobody knows whether the account was deleted: that question comes first, so the sign-in could not go on.
        /// </summary>
        public bool CanSignIn => Step == StartStep.SecretLost && !_gaveUp && Logins.Length > 0 && Gone() == null;

        /// <summary>On NewGame: nobody on this phone had asked for a deletion. It may be deleted, or another phone has signed this one out.</summary>
        public bool IsUnasked => _notes.Deletion?.Kind == DeletionKind.Elsewhere;

        /// <summary>For SecretLost: with this number support can find the old account.</summary>
        public Guid? OldPlayer => _account.KnownPlayer;

        /// <summary>On SecretLater, and when Start needs the key: the storage was closed again and again. Some phones never say that a key is broken for good.</summary>
        public bool CanGiveUp => (Step == StartStep.SecretLater || WaitsForStart) && _closed >= ClosedTries;

        /// <summary>On SecretLost: the player came here with GiveUp, so the old account may still come back.</summary>
        public bool GaveUp => Step == StartStep.SecretLost && _gaveUp;

        /// <summary>What is typed for AgeQuestion.</summary>
        public AgeQuestion Age { get; private set; } = new AgeQuestion();

        /// <summary>For Leaving.</summary>
        public DeletionInfo Deletion => _privacy.Deletion;

        /// <summary>For AccountUnsure and StillThere: the day that was promised. Null: it was to be at once.</summary>
        public long? PromisedMs => _notes.Deletion is { Kind: DeletionKind.Promised } note ? note.EndsAtMs : null;

        /// <summary>With PromisedMs: that hour has not come yet. The latest time that was ever seen counts, for a clock can be turned back.</summary>
        public bool IsDayAhead => PromisedMs > Math.Max(_server.ServerNowMs(), _notes.Deletion?.SeenMs ?? 0);

        /// <summary>On AccountGone, AccountUnsure and ChooseLogin: the id of the words why it did not work, or null.</summary>
        public string? Problem { get; private set; }

        /// <summary>Nobody is signed in, and nobody will be without a tap on Start.</summary>
        public bool WaitsForStart => Step == StartStep.AccountGone || Step == StartStep.AccountUnsure;

        /// <summary>The account that was signed in is gone. Until another one is signed in the start screen stands in front, wherever the player was.</summary>
        public bool IsCutOff { get; private set; }

        /// <summary>Says to Game.App.SignIn who is signed in: after the login, with each newer state of the player, and when the account is gone. counts: false for a flow that is no longer the one of the app.</summary>
        public void TellSignIn(Func<bool> counts)
        {
            GetStateReply? told = null;
            Changed += () =>
            {
                if ((WaitsForStart || IsCutOff) && counts()) SignIn.Leave();
                if (Step != StartStep.Ready || State == null || State == told || !counts()) return;
                told = State;
                var clock = Clock!; // a flow that was put away sets nobody's clock any more
                SignIn.Enter(State.PlayerId, () => clock.Now);
            };
        }

        /// <summary>The cold start, and each press of Retry. A second press while it runs does nothing. After a deletion it only shows the first page.</summary>
        public Task RunAsync(CancellationToken stop = default)
        {
            if (!_running) _gaveUp = false;
            return InTurnAsync(() => BeginAsync(stop), stop);
        }

        /// <summary>"New game", on a phone without an account. Only from here on there is a guest. After a lost key it leads back to that question.</summary>
        public Task NewGameAsync(CancellationToken stop = default) => IsBeforeAnAccount ? InTurnAsync(() =>
        {
            Problem = null;
            if (_keyLost) return Task.FromResult(StartStep.SecretLost);
            _newGame = true;
            return BeginAsync(stop);
        }, stop) : Task.CompletedTask;

        /// <summary>"I already have an account".</summary>
        public void HaveAccount()
        {
            if (_running || Step != StartStep.FirstStart && Step != StartStep.NothingLinked && !CanSignIn) return;
            if (Step != StartStep.NothingLinked) _keyLost = Step == StartStep.SecretLost;
            Problem = null;
            Go(StartStep.ChooseLogin);
        }

        /// <summary>On ChooseLogin and NothingLinked: the key to the old account is lost, so the other way leads back to that page.</summary>
        public bool IsKeyLost => _keyLost;

        /// <summary>Opens the account of a login on this phone. Whatever goes wrong, nothing was made and the page stays.</summary>
        public Task SignInWithAsync(LoginProvider provider, CancellationToken stop = default) => Step == StartStep.ChooseLogin ? InTurnAsync(async () =>
        {
            Problem = null;
            try { return await SignInWithInTurnAsync(provider, stop); }
            catch (RpcException e) when (!stop.IsCancellationRequested && ServerFaults.Of(e) != ServerFault.UpdateNeeded)
            {
                // An answer was lost before, and the key opens the account of the other login by now. With a fresh one this login works too.
                if (ServerFaults.CodeOf(e) == LinkingErrorCodes.SecretTaken) _account.DropNext();
                Problem = ServerFaults.Of(e) == ServerFault.NoAnswer ? TextIds.OfflineBody : ServerFaults.CodeOf(e) is { } code && Array.IndexOf(LoginNo, code) >= 0 ? TextIds.Refused + code : TextIds.TroubleBody;
                return StartStep.ChooseLogin;
            }
        }, stop) : Task.CompletedTask;

        private bool IsBeforeAnAccount => Step == StartStep.FirstStart || Step == StartStep.ChooseLogin || Step == StartStep.NothingLinked;

        /// <summary>What the server may say to a sign-in, with words for each.</summary>
        private static readonly string[] LoginNo =
        {
            LinkingErrorCodes.Off, LinkingErrorCodes.NotProven, LinkingErrorCodes.NumberOver, LinkingErrorCodes.ProviderAway, LinkingErrorCodes.SecretTaken, PrivacyErrorCodes.NotForThisAccount, PrivacyErrorCodes.Closed,
        };

        /// <summary>Before the login nobody knows the time of the server, and the clock of the phone may be wrong. The number is fresh, so that is what counts.</summary>
        private static readonly TimeSpan FreshNumber = TimeSpan.FromMinutes(9);

        private async Task<StartStep> SignInWithInTurnAsync(LoginProvider provider, CancellationToken stop)
        {
            // It lies on the phone before the server hears of it: from the answer on it is a way into the account.
            if (!(_account.NextForSignIn() is { } next))
            {
                Problem = TextIds.PhoneLocked;
                return StartStep.ChooseLogin;
            }
            var server = _server.Service<ISignInService>().WithCancellationToken(stop);
            var number = await server.BeginSignIn(new BeginSignInRequest { RequestId = Guid.NewGuid(), Provider = provider, DeviceSecret = next.Secret });
            var answer = await Windows().AskAsync(provider, number, DateTimeOffset.FromUnixTimeMilliseconds(number.EndsAtMs) - FreshNumber);
            stop.ThrowIfCancellationRequested();
            if (answer.End != LoginEnd.Done || answer.Proof == null)
            {
                Problem = answer.End == LoginEnd.Cancelled ? null : TextIds.LoginEnds + answer.End.ToString().ToLowerInvariant();
                return StartStep.ChooseLogin;
            }
            Go(StartStep.LoggingIn);
            var reply = await server.SignIn(new SignInRequest { RequestId = Guid.NewGuid(), DeviceSecret = next.Secret, Login = answer.Proof, PhoneSays = _notes.Band });
            if (!reply.Found || reply.Session == null) return StartStep.NothingLinked;
            if (!_account.Arrive(reply.Session.PlayerId, _server.ServerNowMs()))
            {
                Problem = TextIds.PhoneLocked;
                return StartStep.ChooseLogin;
            }
            return await BeginAsync(stop);
        }

        /// <summary>Every start, every Retry, and after a switch to another account of this phone.</summary>
        private async Task<StartStep> BeginAsync(CancellationToken stop)
        {
            _switched = false;
            var isNew = _account.IsNew(); // it looks at the phone, so it comes first
            if (_account.IsArriving) LeaveTheOther();
            if (Gone() is { } gone) return gone;
            if (isNew && !_newGame && Logins.Length > 0) return StartStep.FirstStart;
            return await SignInAsync(_account.Open(), stop);
        }

        /// <summary>
        /// The key in use is another one since the last login, because the player chose it: what the other account has on this phone goes. That account is
        /// not deleted, so the age band stays, and nothing is said. It comes before the login, and again at the next start when the app ends in it.
        /// </summary>
        private void LeaveTheOther()
        {
            _server.AccountEndsAtMs = null;
            if (!_server.DropWaiting() | !MayGoOn(_notes.ForgetAccount(false))) throw new System.IO.IOException("something of the account before is still there");
            (_notes.Deletion, _notes.Anew, _told) = (null, false, null);
        }

        /// <summary>The phone has another key in use. Nothing of the account before stays on the screen, and the start begins anew.</summary>
        private void Switched()
        {
            _switched = true;
            Forget();
            Changed?.Invoke(); // the menus end before the connection leaves the player
            _server.Leave();
            if (_running) return; // whatever runs ends with it: InTurnAsync
            Go(StartStep.Connecting);
            _ = RunAsync();
        }

        /// <summary>
        /// The app ended between the yes to a switch and its answer. The same request is sent once more: it gets the first answer, or does it now, or the
        /// choice is over and nothing has happened. True: the other key is in use.
        /// </summary>
        private async Task<bool> FinishSwitchAsync(Guid player, CancellationToken stop)
        {
            if (!(_account.Next is { } next)) return false;
            if (next.Player != player)
            {
                _account.DropNext();
                return false;
            }
            try { return _account.Arrive((await _server.Service<IAccountChoiceService>().WithCancellationToken(stop).GoOn(next.Request())).PlayerId, _server.ServerNowMs()); }
            catch (RpcException e) when (!stop.IsCancellationRequested && ServerFaults.Of(e) == ServerFault.Refused)
            {
                // A fault of the server says nothing about it. The game goes on, and the next start asks again.
                if (ServerFaults.CodeOf(e) != ErrorCodes.Internal) _account.DropNext();
                return false;
            }
        }

        /// <summary>The button on AccountGone and AccountUnsure, and the only way on from there.</summary>
        public Task StartAsync(CancellationToken stop = default) => WaitsForStart ? InTurnAsync(async () =>
        {
            Problem = null;
            if (Gone() == StartStep.AccountGone && (!MayGoOn(Clean()) || !_server.DropWaiting()))
            {
                Problem = TextIds.GoneTrouble;
                return StartStep.AccountGone;
            }
            // When it is gone for sure, a lost secret stops nobody: there is nothing left that it could open.
            var device = Gone() == StartStep.AccountGone ? _account.StartAnew() : _account.Open();
            if (device.State == SecretState.Later)
            {
                _closed++;
                Problem = TextIds.PhoneLocked;
                return Gone()!.Value;
            }
            try { return await SignInAsync(device, stop); }
            catch (RpcException e) when (!stop.IsCancellationRequested && ServerFaults.Of(e) == ServerFault.NoAnswer && Gone() is { } still)
            {
                Problem = TextIds.OfflineBody;
                return still;
            }
        }, stop) : Task.CompletedTask;

        /// <summary>The button of StillThere, NewGame and Leaving: the player has read it.</summary>
        public Task GoOn(CancellationToken stop = default)
        {
            if (_running) return Task.CompletedTask;
            if (Step == StartStep.Leaving) _leavingRead = true;
            else if (Step == StartStep.StillThere || Step == StartStep.NewGame)
            {
                _told = null;
                WriteDown();
            }
            else return Task.CompletedTask;
            if (_loadDue) return InTurnAsync(() => OnAsync(stop), stop);
            Go(Next());
            return Task.CompletedTask;
        }

        /// <summary>The other button of Leaving, while there is a way back.</summary>
        public Task KeepAsync(CancellationToken stop = default) => Step == StartStep.Leaving && Deletion.CanTakeBack ? InTurnAsync(async () =>
        {
            try { _privacy.Deletion = await _server.Service<IPrivacyService>().WithCancellationToken(stop).KeepAccount(new KeepAccountRequest { RequestId = Guid.NewGuid() }); }
            catch (RpcException e) when (PrivacyRefused.Of(e) is { } no) { _privacy = no.Now; }
            _server.AccountEndsAtMs = EndsAt(_privacy);
            WriteDown();
            return await OnAsync(stop);
        }, stop) : Task.CompletedTask;

        /// <summary>A tap on the question of the month and year of birth. After the yes to both they go to the server, once.</summary>
        public Task TapAgeAsync(string id, CancellationToken stop = default)
        {
            if (Step != StartStep.AgeQuestion || _running) return Task.CompletedTask;
            if (Age.Tap(id)) return InTurnAsync(() => AnswerAsync(stop), stop);
            Changed?.Invoke();
            return Task.CompletedTask;
        }

        /// <summary>The button on SecretLater. It changes nothing yet, it only leads to the question of SecretLost.</summary>
        public void GiveUp()
        {
            if (!CanGiveUp || _running) return;
            _gaveUp = true;
            Go(StartStep.SecretLost);
        }

        /// <summary>The button on SecretLost. It cannot be reached from anywhere else.</summary>
        public Task StartAnewAsync(CancellationToken stop = default) =>
            Step == StartStep.SecretLost ? InTurnAsync(() =>
            {
                _notes.Anew = true; // before the new key is there: whoever finds that one has to know why
                return SignInAsync(_account.StartAnew(_gaveUp), stop);
            }, stop) : Task.CompletedTask;

        /// <summary>
        /// When the app comes back to the front: the clock may have stood still. Home stays where it is meanwhile. Not when the
        /// account was deleted: the first page stands there and waits for Start.
        /// </summary>
        public Task RefreshAsync(CancellationToken stop = default) =>
            Step == StartStep.Ready && !_server.IsSignedOut ? InTurnAsync(() => LoadStateAsync(stop), stop) : Task.CompletedTask;

        private async Task<StartStep> SignInAsync(SecretRead device, CancellationToken stop)
        {
            if (device.State == SecretState.Lost) return StartStep.SecretLost;
            _closed = device.State == SecretState.Found ? 0 : _closed + 1;
            if (device.State != SecretState.Found) return StartStep.SecretLater;
            Go(StartStep.LoggingIn);
            // The player chose another account, because the key to the old one is lost.
            var anew = _notes.Anew;
            var before = _notes.Deletion;
            var old = before?.Player ?? _account.KnownPlayer;
            var login = _server.IsSignedOut ? await _server.SignInAnewAsync(device.Secret!, stop) : await _server.LoginAsync(device.Secret!, stop);
            _openDue = _loadDue = true;
            var asked = before != null && before.Kind != DeletionKind.Elsewhere;
            // What the old one had typed never lands on this one, also when the phone has forgotten whose it was. For this there is no third try.
            if (asked && old != login.PlayerId && !_server.DropWaiting()) throw new System.IO.IOException("what waited for the old account cannot be stopped");
            if (before?.Kind == DeletionKind.Done)
            {
                if (!MayGoOn(Clean())) throw new System.IO.IOException("something of the deleted account is still there");
                _notes.Deletion = null; // that was said, and the player asked for this one
            }
            else if (old != null && old != login.PlayerId)
            {
                _server.AccountEndsAtMs = null;
                // The band goes only with a deletion, and not when the key was lost as well: then the server does not know this phone.
                if (!MayGoOn(_notes.ForgetAccount(asked && !anew))) throw new System.IO.IOException("something of the old account is still there");
                if (!anew)
                {
                    _told = StartStep.NewGame;
                    // It is told once more when the app ends before the player has read it.
                    _notes.Deletion = before ?? new DeletionNote(DeletionKind.Elsewhere, old);
                }
            }
            else if (asked && old == login.PlayerId) _told = StartStep.StillThere;
            _notClean = 0;
            _account.Remember(login.PlayerId);
            await _server.ResendWaitingAsync(stop);
            if (await FinishSwitchAsync(login.PlayerId, stop)) return await BeginAsync(stop);
            _privacy = await _server.Service<IPrivacyService>().WithCancellationToken(stop).GetPrivacy();
            if (_privacy.NowMs > 0) _leadMs = _privacy.NowMs - _nowMs();
            _notes.Anew = false;
            // The promise still holds: that is what there is to say.
            if (_told == StartStep.StillThere && _privacy.Deletion.IsRunning) _told = null;
            _server.AccountEndsAtMs = EndsAt(_privacy);
            if (_told == null) WriteDown();
            if (_privacy.Band != null) _notes.Band = _privacy.Band;
            if (_privacy.AgeAnswered) Age = new AgeQuestion();
            // Whoever wants to keep the account need not wait for the game itself, which may be closed for repairs.
            return Next() == StartStep.Leaving ? StartStep.Leaving : await OnAsync(stop);
        }

        /// <summary>The state of the player, if it is not there yet, and then what comes next.</summary>
        private async Task<StartStep> OnAsync(CancellationToken stop)
        {
            if (_loadDue) await LoadStateAsync(stop);
            return Next();
        }

        /// <summary>What there is to read or to answer before Home, one after the other.</summary>
        private StartStep Next() =>
            _told ?? (_privacy.Deletion.IsRunning && !_leavingRead ? StartStep.Leaving
                : !_privacy.AgeAnswered && _privacy.AgeRefused == null && !_server.IsAgeWaiting ? StartStep.AgeQuestion : StartStep.Ready);

        private async Task<StartStep> AnswerAsync(CancellationToken stop)
        {
            var salt = new byte[32];
            using (var random = RandomNumberGenerator.Create()) random.GetBytes(salt);
            var request = new AnswerAgeRequest { RequestId = Guid.NewGuid(), Year = Age.Year, Month = Age.Month, Salt = salt };
            try { _privacy = await _server.Service<IPrivacyService>().WithCancellationToken(stop).AnswerAge(request); }
            catch (RpcException e) when (PrivacyRefused.Of(e) is { } no)
            {
                _privacy = no.Now;
                if (ServerFaults.CodeOf(e) is { } code && Array.IndexOf(TypedWrong, code) >= 0)
                {
                    Age.Wrong(code);
                    return StartStep.AgeQuestion;
                }
            }
            // The app forgets the date, and keeps the band. While the server takes no answers the request waits (WaitingRequests.AgeCall).
            Age = new AgeQuestion();
            if (_privacy.Band != null) _notes.Band = _privacy.Band;
            return Next();
        }

        private static readonly string[] TypedWrong = { PrivacyErrorCodes.NoSuchMonth, PrivacyErrorCodes.NotBornYet, PrivacyErrorCodes.TooLongAgo };

        /// <summary>Is the account deleted, or was it to be by now? Then nothing may log in by itself. Null: no, or the connection can still ask.</summary>
        private StartStep? Gone()
        {
            var note = _notes.Deletion;
            if (_server.IsSignedOut) return _server.IsDeletionSure ? StartStep.AccountGone : StartStep.AccountUnsure;
            if (note == null || note.Kind == DeletionKind.Elsewhere || _server.IsDeletionOpen) return null;
            if (note.Kind == DeletionKind.Done) return StartStep.AccountGone;
            if (note.Kind == DeletionKind.Asked) return StartStep.AccountUnsure;
            // Before the day, with a day to spare, and with a clock that nobody has turned back: only then it is there for certain.
            var now = _server.ServerNowMs();
            return now >= note.SeenMs - (long)WaitingRequests.ClockSlip.TotalMilliseconds && now + (long)GameConnection.DeletionSlack.TotalMilliseconds < note.EndsAtMs ? (StartStep?)null : StartStep.AccountUnsure;
        }

        /// <summary>Everything of a deleted account that lies on the phone. False: something is still there.</summary>
        private bool Clean()
        {
            _server.DropWaiting();
            return _account.Forget() & _notes.ForgetAccount();
        }

        /// <summary>False: something of the old account is still there, so try again. After some tries the rest is noted for a later start.</summary>
        private bool MayGoOn(bool isClean)
        {
            if (isClean) return true;
            if (++_notClean < CleanTries) return false;
            _notes.LeaveTheRest();
            return true;
        }

        /// <summary>The account went while the app runs, and the connection has another one already. It is said, and what the new one needs is asked, as at a start.</summary>
        private void Replaced()
        {
            _notes.Deletion ??= new DeletionNote(DeletionKind.Elsewhere, State?.PlayerId ?? _account.KnownPlayer);
            Forget();
            Go(StartStep.Connecting);
            if (!_running) _ = RunAsync();
        }

        /// <summary>What is in memory of the account that is gone.</summary>
        private void Forget()
        {
            (State, Daily, _privacy, _told, _leavingRead, Problem) = (null, null, new PrivacyInfo(), null, false, null);
            Age = new AgeQuestion();
            IsCutOff = true;
        }

        /// <summary>The connection knows something new about a deletion. This comes before it goes out, so that the next start knows it too, whatever happens now.</summary>
        private void WriteDown()
        {
            if (_server.IsSignedOut)
            {
                if (_server.IsDeletionSure)
                {
                    _notes.Deletion = new DeletionNote(DeletionKind.Done); // first, or a start in between would log in
                    Clean();
                }
                Forget();
                if (!_running) Go(Gone()!.Value);
            }
            else if (_server.IsDeletionOpen) _notes.Deletion = Note(DeletionKind.Asked);
            else _notes.Deletion = _server.AccountEndsAtMs != null ? Note(DeletionKind.Promised) : null;
        }

        private DeletionNote Note(DeletionKind kind) => new DeletionNote(kind, _account.KnownPlayer ?? State?.PlayerId, _server.AccountEndsAtMs, _leadMs, _server.ServerNowMs());

        private static long? EndsAt(PrivacyInfo now) => now.Deletion.IsRunning ? now.Deletion.EndsAtMs : (long?)null;

        private async Task<StartStep> LoadStateAsync(CancellationToken stop)
        {
            await OpenIfDueAsync(stop);
            var state = await _server.Service<IPlayerService>().WithCancellationToken(stop).GetState();
            State = state;
            Clock = new ServerClock(state.ServerTimeMs);
            _leadMs = state.ServerTimeMs - _nowMs();
            await OpenIfDueAsync(stop); // when that very call had to log in again
            await OpenIfDueAsync(stop); // when another call had to while that one was on its way
            _loadDue = false;
            return StartStep.Ready;
        }

        /// <summary>Once after each login, before the first screen (IDailyService).</summary>
        private async Task OpenIfDueAsync(CancellationToken stop)
        {
            if (!_openDue) return;
            // Before the call and not after it: a login while its answer is on the way makes the next one due.
            _openDue = false;
            try { Daily = (await _server.Service<IDailyService>().WithCancellationToken(stop).Open(new OpenDailyRequest { RequestId = Guid.NewGuid() })).Daily; }
            catch
            {
                _openDue = true;
                throw;
            }
        }

        /// <summary>After a login in the middle of the game. No screen changes: when it does not work, it stays due for the next refresh.</summary>
        private async Task OpenInTheBackgroundAsync()
        {
            try
            {
                await OpenIfDueAsync(default);
                Changed?.Invoke();
            }
            catch (RpcException e) when (ServerFaults.Of(e) == ServerFault.NoAnswer || _server.IsSignedOut) { }
            catch (Exception e) { _report(e); }
        }

        private async Task InTurnAsync(Func<Task<StartStep>> steps, CancellationToken stop)
        {
            if (_running) return;
            _running = true;
            StartStep end;
            try
            {
                if (Step != StartStep.Ready) Go(StartStep.Connecting);
                try { end = await steps(); }
                catch (RpcException e) when (IsCutOff && !_server.IsSignedOut && ServerFaults.CodeOf(e) == GameConnection.SignedOutCode)
                {
                    end = await BeginAsync(stop); // Replaced or Switched, found out by this very call
                }
            }
            catch (Exception) when (stop.IsCancellationRequested) { return; } // the app ends
            catch (RpcException e) when (ServerFaults.CodeOf(e) == GameConnection.SignedOutCode && Gone() is { } gone) { end = gone; } // found out by this very call
            catch (RpcException e) when (ServerFaults.Of(e) == ServerFault.NoAnswer) { end = StartStep.Offline; }
            catch (RpcException e) when (ServerFaults.Of(e) == ServerFault.UpdateNeeded) { end = StartStep.UpdateNeeded; }
            catch (Exception e)
            {
                _report(e);
                end = StartStep.Trouble;
            }
            finally { _running = false; }
            if (_switched)
            {
                // It came while this ran, and what this found belongs to the account before.
                Forget();
                Go(StartStep.Connecting);
                await RunAsync(stop);
                return;
            }
            // Whatever else happened: with the account gone nothing leads on but Start, and what Start itself needs first.
            if (_server.IsSignedOut && end != StartStep.UpdateNeeded && end != StartStep.SecretLost)
            {
                if (end == StartStep.Trouble) Problem = TextIds.GoneTrouble;
                end = Gone()!.Value;
            }
            Go(end);
        }

        private void Go(StartStep step)
        {
            Step = step;
            if (step == StartStep.Ready) IsCutOff = false;
            Changed?.Invoke();
        }
    }
}
