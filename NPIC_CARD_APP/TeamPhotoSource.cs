using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using NPIC_CARD_APP.Services;

namespace NPIC_CARD_APP
{
    /// <summary>
    /// Photos from the photo folder of the team's host PC (<see cref="TeamLink.OpenPhotos"/>). Only for a PC that joined a team:
    /// there is nothing to fill in, the connection is the team's.
    /// </summary>
    public sealed class TeamPhotoSource : PhotoSource
    {
        private readonly TeamLink.PhotoReader _photos;
        private readonly string _teamName, _host;

        public TeamPhotoSource(TeamLink team, AppSettings settings)
        {
            _photos = team.OpenPhotos();
            _teamName = settings.TeamName;
            _host = settings.TeamHostName;
        }

        public override string Name { get { return "Team"; } }
        public override string ShortName { get { return "Team"; } }
        public override string Subtitle { get { return "Download student photos from the host PC of the team"; } }
        public override string Glyph { get { return Theme.IcoPeople; } }
        public override string RootFolderName { get { return Lang.F("Photo folder of {0}", _host); } }
        /// <summary>Every PC of the team can take photos.</summary>
        public override bool KeepNewer { get { return true; } }

        public override string SetupSteps
        {
            get
            {
                return
                    "1.  Card Studio must be open on the host PC, with the photos in its photo folder.\n" +
                    "2.  Click Scan Folder (F5), check the Student Photos tab, then Download.\n\n" +
                    "Only new and changed photos are downloaded. A photo that is newer on this PC, or was edited here, is kept.\n" +
                    "A photo that is replaced is kept in _replaced in the photo folder. Photos of this PC are not sent to the host.";
            }
        }

        public override string NotConnectedText { get { return "This PC is not connected to a team."; } }

        public override string NoPicturesText
        {
            get { return "The photo folder of the host PC has no pictures.\nAdd the photos there, then scan again."; }
        }

        public override IList<SourceRow> CreateRows()
        {
            return new[]
            {
                new SourceRow { Caption = "Team", Field = Value(_teamName), SpanField = true },
                new SourceRow { Caption = "Host PC", Field = Value(_host), SpanField = true }
            };
        }

        private static Label Value(string text)
        {
            var label = new Label
            {
                Dock = DockStyle.Fill, Text = text, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false,
                Margin = new Padding(0, 4, 10, 0)
            };
            Lang.Keep(label);
            return label;
        }

        public override Control FirstMissingField() { return null; }

        public override string Validate(string photoFolder, out Control field)
        {
            field = null;
            return null;
        }

        public override Task<List<DriveFile>> ListAsync(string photoFolder, CancellationToken cancel)
        {
            return Task.Run(() => _photos.List(cancel), cancel);
        }

        public override void Save(AppSettings settings) { }

        public override Task FetchAsync(IList<PhotoSyncItem> items, string photoFolder, IProgress<int> progress, CancellationToken cancel)
        {
            // Each photo is fetched on a worker thread of its own, so reading may wait there.
            return GoogleDrivePhotoSync.SaveAllAsync(items, photoFolder, (f, ct) => Task.FromResult(_photos.Read(f, ct)), progress, cancel, true);
        }

        public override void Dispose() { _photos.Dispose(); }
    }
}
