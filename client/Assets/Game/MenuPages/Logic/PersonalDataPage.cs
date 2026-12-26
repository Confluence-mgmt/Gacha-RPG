using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Game.Contracts;
using Game.Menu;
using Game.Net;
using Game.UiKit;

namespace Game.MenuPages
{
    /// <summary>What the server holds about the player, as a file to take along, and the way to delete all of it. Open to everybody.</summary>
    public sealed class PersonalDataPage : MenuPage
    {
        /// <summary>
        /// Gives the file to the player and says where it is. Null: nobody can yet, and then the page has no row for it. It needs the
        /// window of the phone where the player chooses the place (T-090). A folder of the app is no such place: the player does not
        /// get there, and the file would lie there for ever. Only tests set it now. Whoever needs the file on the phone for a moment
        /// puts it into the folder "export" beside the others: Boot takes that one away when the account is deleted.
        /// </summary>
        public static Func<string, byte[], string>? Save { get; set; }

        private PrivacyInfo? _privacy;
        private string? _file;
        private int? _loading;
        private long _asked;

        public override string? Title => Desk.Words.Text(TextIds.PersonalData);

        public override IEnumerable<Element> Parts()
        {
            var words = Desk.Words;
            if (!(_privacy is { } now))
            {
                for (var i = 0; i < 2; i++) yield return Make.Part("Coming " + i, "panel", "list", 60, 563 + 480 * i, 960, 460, e => (e.Text, e.State) = ("", State.Loading));
                yield break;
            }
            var y = 563f;
            if (now.Deletion.IsRunning)
            {
                // It comes first: this is what the player must not miss.
                yield return Make.Part("Running", "panel", "list", 60, y, 960, 440, e => (e.Text, e.Text2) = (words.Text(TextIds.Running),
                    words.Text(now.Deletion.CanTakeBack ? TextIds.RunningUntil : TextIds.RunningNoWay, ("day", Said.Day(now.Deletion.EndsAtMs)), ("time", Desk.Left(now.Deletion.EndsAtMs)), ("latest", Said.Day(now.Deletion.LatestAtMs)))));
                if (now.Deletion.CanTakeBack) yield return Make.Part("Keep", "main-button", "list", 188, y + 290, 704, 130, e => e.Text = words.Text(TextIds.Keep));
                y += 460;
            }
            if (Save != null)
            {
                foreach (var e in Export(now, y)) yield return e;
                y += 540;
            }
            if (now.Deletion.IsRunning) yield break;
            yield return Make.Part("Delete/About", "panel", "list", 60, y, 960, 400, e => (e.Text, e.Text2) = (words.Text(TextIds.Delete), words.Text(TextIds.DeleteAbout)));
            yield return Make.Part("Delete", "danger-button", "list", 188, y + 250, 704, 130, e => e.Text = words.Text(TextIds.DeleteOpen));
        }

        private IEnumerable<Element> Export(PrivacyInfo now, float y)
        {
            var words = Desk.Words;
            yield return Make.Part("Export/About", "panel", "list", 60, y, 960, 520, e => (e.Text, e.Text2) = (words.Text(TextIds.Export), words.Text(TextIds.ExportAbout)));
            var line = _loading is { } part ? words.Text(TextIds.ExportLoads, ("part", part + 1), ("parts", now.Export?.Parts ?? 1))
                : _file != null ? words.Text(TextIds.ExportSaved, ("file", _file))
                : now.Export is { } there ? words.Text(TextIds.ExportThere, ("day", Said.Day(there.MadeAtMs)), ("next", Said.Day(there.NextAtMs))) : null;
            yield return Make.Text("Export/State", "list", 92, y + 262, 896, 100, line, "quiet", "left", true);
            yield return Make.Part("Export", "second-button", "list", 92, y + 372, 430, 126, e =>
            {
                e.Text = words.Text(now.ExportRefused == null ? TextIds.ExportMake : TextIds.ExportLoad);
                if (_loading != null || now.ExportRefused != null && now.Export == null) e.Tint = "off";
            });
        }

        public override async Task LoadAsync()
        {
            _privacy = await Desk.Server.Service<IPrivacyService>().GetPrivacy();
            Show();
        }

        public override void Tick(float milliseconds)
        {
            // Another file can be made from a moment on, and the page may stand there then.
            if (!(_privacy is { ExportRefused: { }, Export: { } export }) || export.NextAtMs == _asked || Desk.Now.ToUnixTimeMilliseconds() < export.NextAtMs) return;
            _asked = export.NextAtMs;
            Desk.Load(this);
        }

        public override void Tapped(string id)
        {
            if (!(_privacy is { } now)) return;
            if (id == "Delete") Desk.Go(new DeletionPage());
            else if (id == "Keep")
                _ = Desk.ChangeAsync(new KeepAccountRequest { RequestId = Guid.NewGuid() }, (s, r) => s.Service<IPrivacyService>().KeepAccount(r), deletion =>
                {
                    now.Deletion = deletion;
                    Show();
                    Here.Again();
                    Desk.Load(this);
                }, Refused);
            else if (id != "Export" || _loading != null) return;
            else if (now.ExportRefused == null)
                _ = Desk.ChangeAsync(new ExportDataRequest { RequestId = Guid.NewGuid() }, (s, r) => s.Service<IPrivacyService>().ExportData(r), export =>
                {
                    (now.Export, now.ExportRefused) = (export, PrivacyErrorCodes.ExportTooSoon);
                    Fetch(export);
                }, Refused);
            else if (now.Export != null) Fetch(now.Export);
            else Desk.Say(now.ExportRefused);
        }

        private bool Refused(Grpc.Core.RpcException refusal)
        {
            if (PrivacyRefused.Of(refusal) is { } it) _privacy = it.Now;
            Show();
            return false;
        }

        private async void Fetch(ExportInfo export)
        {
            try
            {
                var server = Desk.Server.Service<IPrivacyService>();
                var all = new List<byte>((int)Math.Min(export.Bytes, 1 << 24));
                for (var part = 0; part < export.Parts; part++)
                {
                    _loading = part;
                    Show();
                    all.AddRange((await server.GetExportPart(new GetExportPartRequest { Id = export.Id, Part = part })).Content);
                }
                _file = Save!("my-data-" + Said.Day(export.MadeAtMs) + ".json", all.ToArray());
            }
            catch (Exception e)
            {
                // No answer and no room: the file is still on the server, the button loads it again. A no: it is not there any more.
                var no = e is Grpc.Core.RpcException fault ? ServerFaults.Of(fault) : (ServerFault?)null;
                Desk.Open(new MessagePopUp(Desk.Words.Text(Menu.TextIds.TroubleTitle),
                    Desk.Words.Text(no == null ? TextIds.ExportFailed : no == ServerFault.NoAnswer ? Menu.TextIds.OfflineBody : Menu.TextIds.TroubleBody), Desk.Words.Text(Menu.TextIds.Close)));
                if (no != null && no != ServerFault.NoAnswer) Desk.Load(this);
            }
            _loading = null;
            Show();
        }
    }
}
