using BluePointLilac.Methods;
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace BluePointLilac.Controls
{
    sealed class DownloadDialog : CommonDialog
    {
        public string Text { get; set; }
        public string Url { get; set; }
        public string FilePath { get; set; }
        public override void Reset() { }

        protected override bool RunDialog(IntPtr hwndOwner)
        {
            using(Process process = Process.GetCurrentProcess())
            using(DownloadForm frm = new DownloadForm())
            {
                frm.Url = this.Url;
                frm.Text = this.Text;
                frm.FilePath = this.FilePath;
                return frm.ShowDialog() == DialogResult.OK;
            }
        }

        sealed class DownloadForm : Form
        {
            private readonly CancellationTokenSource cts = new CancellationTokenSource();

            public DownloadForm()
            {
                this.SuspendLayout();
                this.Font = SystemFonts.MessageBoxFont;
                this.FormBorderStyle = FormBorderStyle.FixedSingle;
                this.MinimizeBox = this.MaximizeBox = this.ShowInTaskbar = false;
                this.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                this.Controls.AddRange(new Control[] { pgbDownload, btnCancel });
                this.Load += async (sender, e) => await DownloadFileAsync(Url, FilePath);
                this.InitializeComponents();
                this.ResumeLayout();
            }

            readonly ProgressBar pgbDownload = new ProgressBar
            {
                Width = 200.DpiZoom(),
                Maximum = 100
            };

            readonly Button btnCancel = new Button
            {
                Text = ResourceString.Cancel,
                AutoSize = true
            };

            public string Url { get; set; }
            public string FilePath { get; set; }

            private void InitializeComponents()
            {
                btnCancel.Click += (sender, e) =>
                {
                    btnCancel.Enabled = false;
                    cts.Cancel();
                };
                int a = 20.DpiZoom();
                pgbDownload.Left = pgbDownload.Top = btnCancel.Top = a;
                pgbDownload.Height = btnCancel.Height;
                btnCancel.Left = pgbDownload.Right + a;
                this.ClientSize = new Size(btnCancel.Right + a, btnCancel.Bottom + a);
            }

            private async Task DownloadFileAsync(string url, string filePath)
            {
                try
                {
                    Progress<int> progress = new Progress<int>(value =>
                    {
                        if(this.IsDisposed) return;
                        this.Text = $"Downloading: {value}%";
                        pgbDownload.Value = Math.Min(value, pgbDownload.Maximum);
                    });
                    using(UAWebClient client = new UAWebClient())
                    {
                        await client.DownloadFileAsync(url, filePath, progress, cts.Token);
                    }
                    if(this.IsDisposed) return;
                    this.DialogResult = DialogResult.OK;
                    this.Close();
                }
                catch(OperationCanceledException)
                {
                    TryDelete(filePath);
                    if(this.IsDisposed) return;
                    this.DialogResult = DialogResult.Cancel;
                    this.Close();
                }
                catch(Exception e)
                {
                    TryDelete(filePath);
                    if(this.IsDisposed) return;
                    MessageBox.Show(this, e.Message, this.Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    this.DialogResult = DialogResult.Cancel;
                    this.Close();
                }
            }

            private static void TryDelete(string filePath)
            {
                try { if(File.Exists(filePath)) File.Delete(filePath); }
                catch { }
            }

            protected override void OnFormClosed(FormClosedEventArgs e)
            {
                cts.Cancel();
                base.OnFormClosed(e);
            }

            protected override void OnLoad(EventArgs e)
            {
                if(this.Owner == null && Form.ActiveForm != this) this.Owner = Form.ActiveForm;
                if(this.Owner == null) this.StartPosition = FormStartPosition.CenterScreen;
                else
                {
                    this.TopMost = this.Owner.TopMost;
                    this.StartPosition = FormStartPosition.CenterParent;
                }
                base.OnLoad(e);
            }
        }
    }
}
