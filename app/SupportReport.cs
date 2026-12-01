using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace AutomaticMusic
{
    // Diagnostics are generated locally, without sending anything over the network.
    // Exclude settings.json, playlists, audio device identifiers and history files.
    public static class SupportReport
    {
        public const string NewIssueUrl = "https://github.com/roytt-ebug/mpv-radio-automation/issues/new";
        private const int MaximumLogBytes = 48 * 1024;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        public static string Build(AppPaths paths, string description)
        {
            if (paths == null) throw new ArgumentNullException("paths");
            var text = new StringBuilder();
            text.AppendLine("AUTOMATIC MUSIC - SUPPORT DIAGNOSTICS");
            text.AppendLine("Review and remove private information before sharing. GitHub issues are public.");
            text.AppendLine("No files were uploaded. Playlist URLs, settings and listening history are not intentionally collected.");
            text.AppendLine();
            text.AppendLine("App version: " + Product.Version);
            text.AppendLine("Report generated (UTC): " + DateTime.UtcNow.ToString("yyyy-MM-dd HH:mm:ss 'UTC'"));
            text.AppendLine("Windows version: " + Environment.OSVersion.Version);
            text.AppendLine("Windows architecture: " + (Environment.Is64BitOperatingSystem ? "64-bit" : "32-bit"));
            text.AppendLine("Application process: " + (Environment.Is64BitProcess ? "64-bit" : "32-bit"));
            text.AppendLine();
            text.AppendLine("WHAT HAPPENED");
            string summary = (description ?? "").Trim();
            if (summary.Length > 2500) summary = summary.Substring(0, 2500) + " [truncated]";
            text.AppendLine(summary.Length == 0 ? "(No description entered.)" : summary);
            text.AppendLine();
            AppendLog(text, "RECENT APP LOG", paths.LogPath);
            AppendLog(text, "PREVIOUS APP LOG", paths.LogPath + ".previous");
            return Redact(text.ToString());
        }

        private static void AppendLog(StringBuilder text, string label, string path)
        {
            text.AppendLine("==== " + label + " ====");
            try
            {
                if (!File.Exists(path))
                {
                    text.AppendLine("(No log file found.)");
                }
                else
                {
                    var file = new FileInfo(path);
                    if ((file.Attributes & FileAttributes.ReparsePoint) != 0)
                    {
                        text.AppendLine("(Linked log skipped to avoid reading an unrelated file.)");
                    }
                    else
                    {
                        using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        {
                            long count = Math.Min(stream.Length, MaximumLogBytes);
                            if (stream.Length > count) text.AppendLine("[Only the last 48 KB of this log are included.]");
                            stream.Seek(-count, SeekOrigin.End);
                            byte[] bytes = new byte[(int)count];
                            int filled = 0;
                            while (filled < bytes.Length)
                            {
                                int n = stream.Read(bytes, filled, bytes.Length - filled);
                                if (n == 0) break;
                                filled += n;
                            }
                            text.AppendLine(filled == 0 ? "(Log is empty.)" : Encoding.UTF8.GetString(bytes, 0, filled));
                        }
                    }
                }
            }
            catch (IOException) { text.AppendLine("(Log is currently unavailable. Try again after playback stops.)"); }
            catch (UnauthorizedAccessException) { text.AppendLine("(Permission denied reading this log.)"); }
            text.AppendLine();
        }

        public static string Redact(string source)
        {
            string value = source ?? "";
            // Do not send playlist URLs, tokens in URLs, or other internet addresses.
            value = Regex.Replace(value, @"(?i)\b(?:https?://|www\.)[^\s<>""']+", "[URL REDACTED]");
            // Also remove bare Windows home directory names (including names containing spaces).
            value = Regex.Replace(value, @"(?i)\b[a-z]:[\\/](?:users|documents and settings)[\\/][^\\/\r\n]+", "[USER FOLDER]");
            value = Regex.Replace(value, @"(?i)\\\\[^\\/\r\n]+\\[^\\/\r\n]+", "[NETWORK SHARE]");
            value = Regex.Replace(value, @"(?i)\b[A-Z0-9._%+-]+@[A-Z0-9.-]+\.[A-Z]{2,}\b", "[EMAIL REDACTED]");
            value = Regex.Replace(value, @"(?im)(\b(?:authorization|cookie|set-cookie|api[_-]?key|access[_-]?token|refresh[_-]?token|password|secret|session[_-]?id)\s*[:=]\s*)[^\r\n]+", "$1[REDACTED]");
            value = Regex.Replace(value, @"(?i)\bBearer\s+[A-Za-z0-9._~+/-]+=*", "[TOKEN REDACTED]");
            return value;
        }
    }

    // Safe even when saved settings are broken or playback components cannot load.
    public sealed class ReportProblemForm : Form
    {
        private readonly AppPaths paths;
        private readonly TextBox description;
        private readonly TextBox report;

        public ReportProblemForm(AppPaths paths)
        {
            if (paths == null) throw new ArgumentNullException("paths");
            this.paths = paths;
            Text = "Report a problem - Automatic Music";
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(790, 690);
            MinimumSize = new Size(650, 540);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 9.5F);
            BackColor = Color.FromArgb(248, 249, 247);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath) ?? SystemIcons.Application; }
            catch { Icon = SystemIcons.Application; }

            var layout = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 9, Padding = new Padding(18, 15, 18, 15) };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            foreach (int height in new int[] { 36, 47, 24, 76, 44, 24 })
                layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 49));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
            Controls.Add(layout);

            layout.Controls.Add(new Label
            {
                Text = "Help us fix the problem", Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 17F, FontStyle.Bold),
                ForeColor = Color.FromArgb(29, 44, 59), AutoSize = false
            }, 0, 0);
            layout.Controls.Add(new Label
            {
                Text = "Describe what went wrong. The report includes Windows/app versions and recent error logs.\r\nNothing is sent automatically. Please review the report before sharing it.",
                Dock = DockStyle.Fill, AutoSize = false, ForeColor = Color.FromArgb(78, 92, 106)
            }, 0, 1);
            layout.Controls.Add(new Label
            {
                Text = "What happened? What were you doing when it failed?", Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), AutoSize = false
            }, 0, 2);
            description = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, ScrollBars = ScrollBars.Vertical,
                MaxLength = 2500, AccessibleName = "What happened before the error"
            };
            layout.Controls.Add(description, 0, 3);

            var refreshRow = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, FlowDirection = FlowDirection.LeftToRight };
            Button refresh = Button("Update report", 130);
            refresh.Click += delegate { RefreshReport(); };
            refreshRow.Controls.Add(refresh);
            layout.Controls.Add(refreshRow, 0, 4);

            layout.Controls.Add(new Label
            {
                Text = "Review your report (you can edit or remove anything private):", Dock = DockStyle.Fill,
                Font = new Font("Segoe UI", 9.5F, FontStyle.Bold), AutoSize = false
            }, 0, 5);
            report = new TextBox
            {
                Dock = DockStyle.Fill, Multiline = true, WordWrap = false, ScrollBars = ScrollBars.Both,
                Font = new Font("Consolas", 9F), AcceptsReturn = true, HideSelection = false,
                AccessibleName = "Editable support diagnostics report"
            };
            layout.Controls.Add(report, 0, 6);

            var actions = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, FlowDirection = FlowDirection.LeftToRight };
            Button copy = Button("Copy report", 131);
            Button save = Button("Save report...", 139);
            Button github = Button("Open GitHub issue", 163);
            copy.Click += delegate { CopyReport(); };
            save.Click += delegate { SaveReport(); };
            github.Click += delegate { OpenIssue(); };
            actions.Controls.Add(copy);
            actions.Controls.Add(save);
            actions.Controls.Add(github);
            layout.Controls.Add(actions, 0, 7);

            layout.Controls.Add(new Label
            {
                Dock = DockStyle.Fill, AutoSize = false,
                Text = "GitHub issues are public and require a GitHub account. Click Copy or Save to send the reviewed report\r\nprivately to your support contact instead. No settings or listening-history files are attached. Review log text for secrets before sharing.",
                ForeColor = Color.FromArgb(100, 67, 34)
            }, 0, 8);
            RefreshReport();
        }

        private static Button Button(string text, int width)
        {
            return new Button
            {
                Text = text, UseMnemonic = false, Width = width, Height = 35,
                Margin = new Padding(0, 0, 10, 0), FlatStyle = FlatStyle.System
            };
        }

        private void RefreshReport()
        {
            try { report.Text = SupportReport.Build(paths, description.Text); }
            catch (Exception error)
            {
                MessageBox.Show(this, "Could not prepare diagnostics: " + error.Message, "Automatic Music", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void CopyReport()
        {
            try
            {
                Clipboard.SetText(report.Text);
                MessageBox.Show(this, "The reviewed report is copied. Paste it into a message or a GitHub issue.", "Automatic Music", MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            catch (Exception error)
            {
                MessageBox.Show(this, "Could not copy the report: " + error.Message + "\r\nYou can select the report and use Ctrl+C.", "Automatic Music", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        private void SaveReport()
        {
            using (var dialog = new SaveFileDialog
            {
                Title = "Save Automatic Music diagnostics",
                FileName = "Automatic-Music-Diagnostics-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".txt",
                Filter = "Text files (*.txt)|*.txt",
                AddExtension = true, DefaultExt = "txt", OverwritePrompt = true
            })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    File.WriteAllText(dialog.FileName, report.Text, new UTF8Encoding(false));
                    MessageBox.Show(this, "Report saved. Send that text file to your support contact, or attach it to a GitHub issue.", "Automatic Music", MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
                catch (Exception error)
                {
                    MessageBox.Show(this, "Could not save the report: " + error.Message, "Automatic Music", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
        }

        private void OpenIssue()
        {
            if (MessageBox.Show(this,
                "GitHub issues are public. Review the report for private information before posting.\r\n\r\nCopy the report and paste it into a new issue, or save it as a text file and attach it there.\r\n\r\nOpen GitHub now?",
                "Share a support report", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;
            try { Process.Start(new ProcessStartInfo(SupportReport.NewIssueUrl) { UseShellExecute = true }); }
            catch (Exception error)
            {
                MessageBox.Show(this, "Could not open GitHub: " + error.Message + "\r\nYou can still save and share the report privately.", "Automatic Music", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }
    }
}
